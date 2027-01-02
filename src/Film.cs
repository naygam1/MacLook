using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;
namespace MacLook;

/// Records a screen, with the sound of the computer, into an MP4. A second copy of this program does it: what Windows' encoder leaves behind goes with it, and should it ever crash, nothing else does.
sealed class Film
{
    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    const int Fps = 60, Rate = 48000; const long Sec = 10_000_000; static Process run; static EventWaitHandle halt; static long since;
    public static bool On => since > 0;
    public static string Time { get { var t = TimeSpan.FromMilliseconds(On ? Environment.TickCount64 - since : 0); return t.ToString(t.TotalHours < 1 ? @"m\:ss" : @"h\:mm\:ss"); } }
    public static void Toggle(Mon m)
    {
        if (On) { Stop(); return; } if (run == null) Shot.Clear(() =>
        {
            string to = Shot.Name(Environment.SpecialFolder.MyVideos, "Screen Recording", ".mp4"), bad = null; halt ??= new(false, EventResetMode.ManualReset, "MacLook.film"); halt.Reset(); var p = new Process { StartInfo = new(Environment.ProcessPath, ["--film", m.H.ToString(), Environment.ProcessId.ToString(), to]) { RedirectStandardOutput = true } };
            p.OutputDataReceived += (_, e) => { if (e.Data == "on") App.Post(() => { since = Environment.TickCount64; Shown(); }); else bad ??= e.Data; }; p.Start(); p.BeginOutputReadLine(); run = p;
            Task.Run(() => { p.WaitForExit(); App.Post(() => { run = null; since = 0; Shown(); if (p.ExitCode != 0) Shot.Failed("recording", new Exception(bad ?? "It ended by itself.")); else { using var b = Shot.Grab(m); Thumb.Show(m, Shot.Picture(b), to); } }); });
        });
    }
    public static void Stop() { since = 0; halt?.Set(); Shown(); }
    /// Before the program ends: the file can only be played once its last part is written.
    public static void Quit() { var p = run; Stop(); p?.WaitForExit(8000); }
    static void Shown() { Island.Check(); foreach (var b in Shell.Bars) b.Dirty = true; if (Pop.Cur != null) Pop.Cur.Dirty = true; }
    /// The second copy: records until it is told to stop, or until the first one is gone.
    public static int Work(IntPtr screen, int parent, string to)
    {
        try { using var halt = EventWaitHandle.OpenExisting("MacLook.film"); using var p = Process.GetProcessById(parent); var f = new Film(screen, to); Console.WriteLine("on"); Task.Run(() => { while (!halt.WaitOne(500) && !p.HasExited) { } f.Finish(); }); f.done.Wait(); return 0; }
        catch (Exception e) { App.Log(e); Console.WriteLine(e.GetBaseException().Message); return 1; }
    }

    /// One track: a piece waits here until the encoder asks for it, or the encoder waits for the next piece.
    sealed class Track
    {
        readonly Queue<MediaStreamSample> ready = new(); MediaStreamSourceSampleRequest ask; MediaStreamSourceSampleRequestDeferral wait; bool over;
        void Answer(MediaStreamSample s) { var (a, w) = (ask, wait); ask = null; wait = null; if (s != null) a.Sample = s; w.Complete(); }
        public void Add(MediaStreamSample s) { lock (this) if (wait != null) Answer(s); else ready.Enqueue(s); }
        public void End() { lock (this) { over = true; if (wait != null) Answer(null); } }
        public void Give(MediaStreamSourceSampleRequest r) { lock (this) if (ready.TryDequeue(out var s)) r.Sample = s; else if (!over) { ask = r; wait = r.GetDeferral(); } }
    }

    readonly string to; readonly int w, h; readonly ID3D11Device dev; readonly ID3D11DeviceContext ctx; readonly GraphicsCaptureItem item; readonly Direct3D11CaptureFramePool pool; readonly GraphicsCaptureSession ses; readonly MediaStreamSource src; readonly Track video = new(), audio = new(); readonly Thread look, listen; readonly Task done; readonly long t0; long last, end = long.MaxValue;
    readonly ConcurrentQueue<byte[]> free = new(); public int Made, Missed;

    Film(IntPtr screen, string to)
    {
        this.to = to; D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, null, out dev, out ctx).CheckError(); using (var mt = ctx.QueryInterface<ID3D11Multithread>()) mt.SetMultithreadProtected(true);
        var rt = Desk.Device(dev); item = Desk.Item(screen, true); w = item.Size.Width & ~1; h = item.Size.Height & ~1; item.Closed += (_, _) => Finish(); for (int i = 0; i < 10; i++) free.Enqueue(new byte[w * h * 4]);
        pool = Direct3D11CaptureFramePool.CreateFreeThreaded(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size); var first = new ManualResetEventSlim(); pool.FrameArrived += (_, _) => first.Set(); ses = pool.CreateCaptureSession(item); ses.IsBorderRequired = false; ses.MinUpdateInterval = TimeSpan.FromMilliseconds(8);
        var v = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)w, (uint)h); v.FrameRate.Numerator = Fps; v.FrameRate.Denominator = 1; src = new MediaStreamSource(new VideoStreamDescriptor(v), new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm(Rate, 2, 16))) { BufferTime = TimeSpan.Zero };
        src.Starting += (_, e) => e.Request.SetActualStartPosition(TimeSpan.Zero); var ready = new TaskCompletionSource(); src.SampleRequested += (_, e) => { ready.TrySetResult(); (e.Request.StreamDescriptor is VideoStreamDescriptor ? video : audio).Give(e.Request); };
        ses.StartCapture(); first.Wait(1000); Task.WaitAny(done = Save(), ready.Task); t0 = Stopwatch.GetTimestamp(); // it starts when the encoder has
        look = new Thread(Look) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; listen = new Thread(Listen) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; look.Start(); listen.Start();
    }
    /// How long it has been going, in steps of 100 ns. If everything stood still for long, the PC was asleep: then it ends where that began.
    long Now() { lock (free) { long t = (long)((Stopwatch.GetTimestamp() - t0) * ((double)Sec / Stopwatch.Frequency)); if (t - last > 20 * Sec) end = Math.Min(end, last); last = t; return Math.Min(t, end); } }
    void Finish() { long t = Now(); lock (free) end = Math.Min(end, t); }

    /// Sixty pictures a second, also when nothing moves: video editors want them evenly. They go through normal memory: handed over on the graphics card, Windows gave the encoder some of them with black parts.
    void Look()
    {
        timeBeginPeriod(1);
        try
        {
            var rest = new Queue<ID3D11Texture2D>(); for (int i = 0; i < 6; i++) rest.Enqueue(dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)));
            var way = new Queue<ID3D11Texture2D>(); ID3D11Texture2D seen = null; MappedSubresource m = default; Direct3D11CaptureFrame f = null; for (long n = 0, now; (now = Now()) < end;)
            {
                long wait = n * Sec / Fps - now, k = now * Fps / Sec; if (wait > 0) { Thread.Sleep((int)(wait / 10000) + 1); continue; } if (k - n > Fps) { Missed += (int)(k - n); n = k; } if (!free.TryDequeue(out var p)) { Thread.Sleep(1); continue; } // a slow encoder may catch up; a whole second behind, pictures are left out
                while (pool.TryGetNextFrame() is { } g) { f?.Dispose(); f = g; }
                if (f != null && rest.TryDequeue(out var c)) { using var t = Desk.Unwrap(f.Surface); ctx.CopySubresourceRegion(c, 0, 0, 0, 0, t, 0, new Box(0, 0, 0, w, h, 1)); ctx.Flush(); way.Enqueue(c); f.Dispose(); f = null; }
                // a graphics card busy with a game takes its time for the copy: until it is there, the picture before it is shown
                while (way.TryPeek(out c) && ctx.Map(c, 0, MapMode.Read, seen == null ? Vortice.Direct3D11.MapFlags.None : Vortice.Direct3D11.MapFlags.DoNotWait, out var x).Success) { if (seen != null) { ctx.Unmap(seen, 0); rest.Enqueue(seen); } seen = way.Dequeue(); m = x; }
                if (seen != null) for (int y = 0; y < h; y++) Marshal.Copy(m.DataPointer + (nint)(y * m.RowPitch), p, (h - 1 - y) * w * 4, w * 4); // in memory a picture begins with its bottom line
                var s = MediaStreamSample.CreateFromBuffer(p.AsBuffer(), TimeSpan.FromTicks(n++ * Sec / Fps)); s.Duration = TimeSpan.FromTicks(Sec / Fps); s.Processed += (_, _) => free.Enqueue(p); video.Add(s); Made++;
            }
        }
        catch (Exception e) { App.Log(e); Finish(); }
        video.End();
    }

    /// The sound, each piece at the moment it was played. While nothing plays Windows sends nothing, so that is filled with silence.
    unsafe void Listen()
    {
        long at = 0; bool told = false; long Due() => Now() * Rate / Sec;
        void Put(byte* p, long n) { for (; n > 0;) { int k = (int)Math.Min(n, Rate / 50); var b = new byte[k * 4]; if (p != null) { Marshal.Copy((IntPtr)p, b, 0, b.Length); p += b.Length; } var s = MediaStreamSample.CreateFromBuffer(b.AsBuffer(), TimeSpan.FromTicks(at * Sec / Rate)); s.Duration = TimeSpan.FromTicks(k * Sec / Rate); audio.Add(s); at += k; n -= k; } }
        while (Now() < end)
        {
            Hw.IAudioClient c = null;
            try
            {
                c = Hw.Hear(out var r); double start = t0 * ((double)Sec / Stopwatch.Frequency); while (Now() < end)
                {
                    Thread.Sleep(10); int hr; uint n;
                    while ((hr = r.GetNextPacketSize(out n)) == 0 && n > 0)
                    {
                        Marshal.ThrowExceptionForHR(r.GetBuffer(out var p, out n, out uint how, out _, out ulong q)); long was = (long)((q - start) * Rate / Sec), skip = 0; if (was > at + Rate / 100) Put(null, was - at); else if (was < at - Rate / 100) skip = Math.Min(n, at - was);
                        Put((how & 2) != 0 ? null : (byte*)p + skip * 4, n - skip); r.ReleaseBuffer(n);
                    }
                    Marshal.ThrowExceptionForHR(hr); long due = Due(); if (at < due - Rate / 5) Put(null, due - Rate / 10 - at);
                }
            }
            catch (Exception e) { if (!told) App.Log(e); told = true; Thread.Sleep(300); if (at < Due()) Put(null, Due() - at); }
            finally { c?.Stop(); }
        }
        Put(null, Due() - at); audio.End();
    }

    async Task Save()
    {
        var p = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); p.Video.Width = (uint)w; p.Video.Height = (uint)h; p.Video.Bitrate = (uint)(w * h * 6); p.Video.FrameRate.Numerator = Fps; p.Video.FrameRate.Denominator = 1; p.Audio = AudioEncodingProperties.CreateAac(Rate, 2, 192000);
        foreach (var (k, n) in new[] { ("3e23d450-2c75-4d25-a00e-b91670d12327", 1u), ("dbfbe4d7-0740-4ee0-8192-850ab0e21935", 2u), ("5fb0fce9-be5c-4935-a811-ec838f8eed93", 5u), ("c21b8ee5-b956-4071-8daf-325edf5cab11", 2u) }) p.Video.Properties[new Guid(k)] = n; // the colours are those of HD video
        using var file = await FileRandomAccessStream.OpenAsync(to, FileAccessMode.ReadWrite, StorageOpenOptions.None, FileOpenDisposition.CreateNew).AsTask().ConfigureAwait(false);
        var r = await new MediaTranscoder { HardwareAccelerationEnabled = true }.PrepareMediaStreamSourceTranscodeAsync(src, file, p).AsTask().ConfigureAwait(false); if (!r.CanTranscode) throw new InvalidOperationException("Windows cannot make the video: " + r.FailureReason); await r.TranscodeAsync().AsTask().ConfigureAwait(false);
    }
    /// For the self-check: records for a while.
    public static Film Try(Mon m, string to, int ms) { var f = new Film(m.H, to); Thread.Sleep(ms); f.Finish(); f.done.Wait(); return f; }
}
