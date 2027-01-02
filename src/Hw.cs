using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Media.Control;
namespace MacLook;

/// Sound, focus and dark mode of this PC.
static class Hw
{
    const string UK = "00000000-0000-0000-C000-000000000046";
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfig { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDeviceEnumerator { [PreserveSig] int All(int flow, int state, out IDevices d); [PreserveSig] int GetDefault(int flow, int role, out IDevice d); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevices { [PreserveSig] int Count(out int n); [PreserveSig] int Item(int i, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid i, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int Open(int access, out IStore s); [PreserveSig] int Id([MarshalAs(UnmanagedType.LPWStr)] out string id); }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { void a(); void b(); [PreserveSig] int Get(ref Key k, out Var v); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume { void a(); void b(); void c(); void d(); [PreserveSig] int Set(float v, IntPtr g); void e(); [PreserveSig] int Get(out float v); void f(); void h(); void i(); void j(); [PreserveSig] int SetMute(bool m, IntPtr g); [PreserveSig] int GetMute(out bool m); }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); [PreserveSig] int SetDefault([MarshalAs(UnmanagedType.LPWStr)] string id, int role); }
    [ComImport, Guid("f53321fa-34f8-4b7f-b9a3-361877cb94cf")] class QuietHours { }
    [ComImport, Guid("6bff4732-81ec-4ffb-ae67-b6c1bc29631f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IQuietHours { [PreserveSig] int Get([MarshalAs(UnmanagedType.LPWStr)] out string p); [PreserveSig] int Set([MarshalAs(UnmanagedType.LPWStr)] string p); }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Key { public Guid g; public int id; }
    [StructLayout(LayoutKind.Sequential)] struct Var { public ushort vt, a, b, c; public IntPtr p, q; }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IAudioClient { [PreserveSig] int Initialize(int share, uint how, long buffer, long period, ref Wave f, IntPtr session); void a(); void b(); void c(); void d(); void e(); void f(); [PreserveSig] int Start(); [PreserveSig] int Stop(); void g(); void h(); [PreserveSig] int GetService(ref Guid i, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IAudioCapture { [PreserveSig] int GetBuffer(out IntPtr p, out uint n, out uint how, out ulong at, out ulong when); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int GetNextPacketSize(out uint n); }
    [StructLayout(LayoutKind.Sequential, Pack = 2)] public struct Wave { public ushort Tag, Channels; public int Rate, Bytes; public ushort Align, Bits, More; }

    [DllImport("mmdevapi.dll")] static extern int ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string what, ref Guid i, ref Blob how, IActivated done, out IActivation op);
    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IActivation { [PreserveSig] int Result(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IActivated { void Done(IActivation op); }
    [ComImport, Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAgileObject { }
    sealed class Activated : IActivated, IAgileObject { public readonly ManualResetEventSlim Yes = new(); public void Done(IActivation op) => Yes.Set(); }
    [StructLayout(LayoutKind.Sequential)] unsafe struct Blob { public long Type; public long Size; public int* Data; }
    /// Listens to what all apps play, before the volume and whichever speaker it goes to: 48000 samples a second, two channels, 16 bits.
    public static unsafe IAudioClient Hear(out IAudioCapture r)
    {
        int* all = stackalloc int[] { 1, Environment.ProcessId, 1 }; var how = new Blob { Type = 65, Size = 12, Data = all }; var g = typeof(IAudioClient).GUID; var done = new Activated(); Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref g, ref how, done, out var op)); // 1, id, 1 = every program but this one
        if (!done.Yes.Wait(3000)) throw new TimeoutException("the sound of the computer"); Marshal.ThrowExceptionForHR(op.Result(out int hr, out var o)); Marshal.ThrowExceptionForHR(hr); var c = (IAudioClient)o; var f = new Wave { Tag = 1, Channels = 2, Rate = 48000, Bytes = 192000, Align = 4, Bits = 16 };
        Marshal.ThrowExceptionForHR(c.Initialize(0, 0x88020000, 2_000_000, 0, ref f, 0)); g = typeof(IAudioCapture).GUID; Marshal.ThrowExceptionForHR(c.GetService(ref g, out o)); r = (IAudioCapture)o; Marshal.ThrowExceptionForHR(c.Start()); return c;
    }

    static IDevice Default(int flow) => ((IDeviceEnumerator)new DeviceEnumerator()).GetDefault(flow, 1, out var d) == 0 ? d : null;
    static IVolume Vol(int flow) { var g = typeof(IVolume).GUID; return Default(flow) is { } d && d.Activate(ref g, 23, 0, out var o) == 0 ? (IVolume)o : null; }
    public static float Volume
    {
        get { float v = 0; bool m = false; var s = Vol(0); s?.Get(out v); s?.GetMute(out m); return m ? 0 : v; }
        set { var s = Vol(0); s?.Set(Math.Clamp(value, 0, 1), 0); s?.SetMute(value <= 0, 0); }
    }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMeter { [PreserveSig] int Peak(out float v); }
    static IMeter meter; static long meterAt;
    /// How loud the computer is right now, 0 to 1.
    public static float Loud
    {
        get { long now = Environment.TickCount64; if (meter == null || now - meterAt > 4000) { meterAt = now; var g = typeof(IMeter).GUID; meter = Default(0) is { } d && d.Activate(ref g, 23, 0, out var o) == 0 ? (IMeter)o : null; } return meter != null && meter.Peak(out float v) == 0 ? v : 0; }
    }
    public static bool HasMic => Default(1) != null;
    public static bool MicOff { get { bool m = false; Vol(1)?.GetMute(out m); return m; } set => Vol(1)?.SetMute(value, 0); }

    static string NameOf(IDevice d)
    {
        if (d.Open(0, out var s) != 0) return ""; var k = new Key { g = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), id = 2 }; return s.Get(ref k, out var v) == 0 && v.vt == 31 ? Marshal.PtrToStringUni(v.p) : ""; // the short name: "Speakers", "Headphones"
    }
    public static string Speaker => Default(0) is { } d ? NameOf(d) : "";
    /// Every speaker and headphone that is connected.
    public static List<(string id, string name, bool on)> Speakers()
    {
        var l = new List<(string, string, bool)>(); if (((IDeviceEnumerator)new DeviceEnumerator()).All(0, 1, out var all) != 0) return l; string now = null; Default(0)?.Id(out now); all.Count(out int n);
        for (int i = 0; i < n; i++) if (all.Item(i, out var d) == 0 && d.Id(out var id) == 0) { var k = new Key { g = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), id = 14 }; var name = d.Open(0, out var s) == 0 && s.Get(ref k, out var v) == 0 && v.vt == 31 ? Marshal.PtrToStringUni(v.p) : NameOf(d); l.Add((id, name, id == now)); }
        string Short(string s) => s.Split(" (")[0]; return l.Select(o => l.Count(p => Short(p.Item2) == Short(o.Item2)) > 1 ? o : (o.Item1, Short(o.Item2), o.Item3)).ToList(); // "Speakers (Realtek Audio)": the part in brackets only where it is needed
    }
    public static bool UseSpeaker(string id) { var p = (IPolicyConfig)new PolicyConfig(); bool ok = true; for (int r = 0; r < 3; r++) ok &= p.SetDefault(id, r) == 0; return ok; }

    const string Theme = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public static bool Dark
    {
        get => Registry.GetValue(Theme, "AppsUseLightTheme", 1) is 0;
        set { foreach (var n in new[] { "AppsUseLightTheme", "SystemUsesLightTheme" }) Registry.SetValue(Theme, n, value ? 0 : 1, RegistryValueKind.DWord); Look.Dark = value; Set.Changed(); Task.Run(() => N.SendMessageTimeoutW(0xFFFF, 0x1A, 0, "ImmersiveColorSet", 2, 200, out _)); }
    }
    /// null = Windows would not say (this switch is not documented by Microsoft).
    public static bool? Quiet
    {
        get { try { return ((IQuietHours)new QuietHours()).Get(out var p) == 0 ? !p.EndsWith("Unrestricted") : null; } catch { return null; } }
        set { try { ((IQuietHours)new QuietHours()).Set("Microsoft.QuietHoursProfile." + (value == true ? "PriorityOnly" : "Unrestricted")); } catch (Exception e) { App.Log(e); } }
    }
}

/// What is playing right now, from whichever app plays it.
static class Player
{
    public static string Title = "", By = "", Album = ""; public static bool On, Any, Can; public static Art Cover, Was; public static int Turn; static int tries; // Was = the cover before this one
    /// The colours of the cover, for everything that shows it: the strong one, and the one that lies over all of it.
    public static uint Tint = 0xFFFFFF, Tone = 0x3A3A40; public static string From = ""; public static long Since; // From = the app that plays it, Since = when this piece began to be shown
    /// How long the piece is and where it is now. Zero = the app does not say.
    public static TimeSpan Long; static TimeSpan at0; static DateTimeOffset when; static double rate = 1; public static bool Seeks; static GlobalSystemMediaTransportControlsSession heard; static long again;
    public static TimeSpan? Pretend; // only for pictures
    public static TimeSpan At { get { if (Pretend is { } p) return p; if (Long <= TimeSpan.Zero) return TimeSpan.Zero; var t = at0 + (On ? (DateTimeOffset.Now - when) * rate : TimeSpan.Zero); return t < TimeSpan.Zero ? TimeSpan.Zero : t > Long ? Long : t; } }
    public static string Say(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
    /// Goes to a place in the piece; share = 0 is its start, 1 its end.
    public static void Seek(float share) { if (!Seeks) return; at0 = Long * Math.Clamp(share, 0, 1); when = DateTimeOffset.Now; again = Environment.TickCount64 + 1500; var to = at0; Do(async s => await s.TryChangePlaybackPositionAsync(to.Ticks)); }
    /// Windows tells by itself when something changes; asking now and then is only the net below.
    static void Listen(GlobalSystemMediaTransportControlsSession s)
    {
        if (ReferenceEquals(s, heard) || s != null && heard != null && s.SourceAppUserModelId == heard.SourceAppUserModelId) return; heard = s; if (s == null) return; void Soon() => App.Post(Look); s.MediaPropertiesChanged += (_, _) => Soon(); s.PlaybackInfoChanged += (_, _) => Soon(); s.TimelinePropertiesChanged += (_, _) => Soon();
    }
    /// What the buttons beside "play" do: 1 = another piece, 2 = ten seconds back or on, as with a video, 0 = nothing; then they are grey.
    public static int Left, Right; static GlobalSystemMediaTransportControlsSessionManager all; static string shown = ""; static bool busy;
    public static async void Look()
    {
        if (busy) return; busy = true;
        try
        {
            if (all == null) { all = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); all.CurrentSessionChanged += (_, _) => App.Post(Look); } var s = all.GetCurrentSession(); Listen(s); var i = s == null ? null : await s.TryGetMediaPropertiesAsync(); var p = s?.GetPlaybackInfo(); var c = p?.Controls; bool on = p?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, any = c != null && !string.IsNullOrEmpty(i?.Title), can = any && (c.IsPlayPauseToggleEnabled || c.IsPlayEnabled || c.IsPauseEnabled); int jump = any && c.IsPlaybackPositionEnabled ? 2 : 0, left = any && c.IsPreviousEnabled ? 1 : jump, right = any && c.IsNextEnabled ? 1 : jump;
            if (s?.GetTimelineProperties() is { } line && Environment.TickCount64 > again) { var end = line.EndTime - line.StartTime; Long = any && end > TimeSpan.FromSeconds(1) ? end : TimeSpan.Zero; at0 = line.Position - line.StartTime; when = line.LastUpdatedTime.Year > 2000 ? line.LastUpdatedTime : DateTimeOffset.Now; rate = p?.PlaybackRate ?? 1; Seeks = Long > TimeSpan.Zero && c?.IsPlaybackPositionEnabled == true; } From = s?.SourceAppUserModelId ?? "";
            var key = i?.Title + "\n" + i?.Artist; if (key != shown) tries = 0; bool late = Cover == null && i?.Thumbnail != null && tries++ < 5; if (key == shown && !late && (on, any, can, left, right) == (On, Any, Can, Left, Right)) return; (On, Any, Can, Left, Right) = (on, any, can, left, right); Title = i?.Title ?? ""; By = i?.Artist ?? ""; Album = i?.AlbumTitle ?? "";
            if (key != shown || late) { if (key != shown) Since = Environment.TickCount64; shown = key; Art next = null; try { if (i?.Thumbnail != null) { using var from = await i.Thumbnail.OpenReadAsync(); var mem = new MemoryStream(); await from.AsStreamForRead().CopyToAsync(mem); mem.Position = 0; next = await Task.Run(() => Art.From(mem)); (Tint, Tone) = next.Colours ?? (0xFFFFFF, 0x3A3A40); next.Upload(); } else (Tint, Tone) = (0xFFFFFF, 0x3A3A40); } catch (Exception e) { App.Log("cover: " + e.Message); } Was?.Free(); (Was, Cover) = (Cover, next); Turn++; }
            Board.Touch("music"); Board.Touch("record"); Island.Check(); if (Pop.Cur != null) Pop.Cur.Dirty = true;
        }
        catch (Exception e) { App.Log("player: " + e.Message); }
        finally { busy = false; }
    }
    static async void Do(Func<GlobalSystemMediaTransportControlsSession, Task> f) { try { if (all?.GetCurrentSession() is { } s) await f(s); } catch (Exception e) { App.Log("player: " + e.Message); } Look(); }
    public static void Toggle() => Do(async s => await s.TryTogglePlayPauseAsync()); public static void Next() { if (Right == 1) Do(async s => await s.TrySkipNextAsync()); else Jump(10); } public static void Previous() { if (Left == 1) Do(async s => await s.TrySkipPreviousAsync()); else Jump(-10); }
    static TimeSpan aim; static long aimed; static bool jumping; // a player needs a moment until it says where it is now
    static void Jump(int by) => Do(async s =>
    {
        var t = s.GetTimelineProperties(); var p = s.GetPlaybackInfo(); long now = Environment.TickCount64; var end = t.MaxSeekTime > t.MinSeekTime ? t.MaxSeekTime : t.EndTime; var at = (now - aimed < 900 ? aim : t.Position + (On ? (DateTimeOffset.Now - t.LastUpdatedTime) * (p.PlaybackRate ?? 1) : default)) + TimeSpan.FromSeconds(by);
        aimed = now; aim = at < t.MinSeekTime ? t.MinSeekTime : at > end ? end : at; if (jumping) return; jumping = true;
        try { TimeSpan to; do { to = aim; await s.TryChangePlaybackPositionAsync(to.Ticks); } while (to != aim); } finally { jumping = false; } // one at a time: Windows does not keep them in order
    });
}
