using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;
namespace MacLook;

/// The live picture of what is behind our glass: the desktop (Wallpaper Engine included) and the windows lying on it.
static unsafe class Desk
{
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr d, out IntPtr o);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int n, out IntPtr h);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr s, ref Guid g, out IntPtr f);
    static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
    static void* Fn(IntPtr o, int i) => (*(void***)o)[i];

    // our things in the form that Windows' newer classes want, and back
    static T From<T>(int hr, IntPtr p) { Check(hr); var r = MarshalInterface<T>.FromAbi(p); Marshal.Release(p); return r; }
    public static IDirect3DDevice Device(ID3D11Device d) { using var x = d.QueryInterface<IDXGIDevice>(); int hr = CreateDirect3D11DeviceFromDXGIDevice(x.NativePointer, out var p); return From<IDirect3DDevice>(hr, p); }
    public static ID3D11Texture2D Unwrap(IDirect3DSurface s)
    {
        var access = new Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"); var tg = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); IntPtr t; Check(Marshal.QueryInterface(((IWinRTObject)s).NativeObject.ThisPtr, in access, out var acc)); int hr = ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Fn(acc, 3))(acc, &tg, &t); Marshal.Release(acc); Check(hr); return new ID3D11Texture2D(t);
    }
    /// A window, or a whole screen, that can be captured.
    public static GraphicsCaptureItem Item(IntPtr h, bool screen = false)
    {
        const string cls = "Windows.Graphics.Capture.GraphicsCaptureItem"; var gi = new Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"); Check(WindowsCreateString(cls, cls.Length, out var hs)); Check(RoGetActivationFactory(hs, ref gi, out var fac)); WindowsDeleteString(hs);
        var ii = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760"); IntPtr p; int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)Fn(fac, screen ? 4 : 3))(fac, h, &ii, &p); Marshal.Release(fac); Check(hr); var item = GraphicsCaptureItem.FromAbi(p); Marshal.Release(p); return item;
    }

    static IDirect3DDevice rt;
    /// Copies one window (or the desktop) every time it changes.
    sealed class Cap : IDisposable
    {
        public readonly IntPtr H; public ID3D11ShaderResourceView Srv; public RECT R, Place; public long Seen; public volatile bool Lost; public volatile bool Fresh; public int Count; public Windows.Graphics.SizeInt32 Size => size; public readonly List<RECT> Changed = new();
        readonly GraphicsCaptureItem item; readonly Direct3D11CaptureFramePool pool; readonly GraphicsCaptureSession ses; Direct3D11CaptureFrame frame; ID3D11Texture2D tex; Windows.Graphics.SizeInt32 size; int pace;
        public Cap(IntPtr h, int ms)
        {
            H = h; item = Item(h); size = item.Size; item.Closed += (_, _) => { Lost = true; App.Wake(); };
            pool = Direct3D11CaptureFramePool.CreateFreeThreaded(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, size); pool.FrameArrived += (_, _) => { Fresh = true; App.Wake(); };
            ses = pool.CreateCaptureSession(item); ses.IsCursorCaptureEnabled = false; ses.IsBorderRequired = false; Pace(ms); ses.DirtyRegionMode = GraphicsCaptureDirtyRegionMode.ReportOnly; ses.StartCapture();
        }
        /// At most one new picture every so many milliseconds.
        public void Pace(int ms) { if (pace != ms) ses.MinUpdateInterval = TimeSpan.FromMilliseconds(pace = ms); }
        public bool Poll()
        {
            if (!Fresh) return false; Fresh = false; Direct3D11CaptureFrame f = null; Changed.Clear(); while (pool.TryGetNextFrame() is { } n) { f?.Dispose(); f = n; int had = Changed.Count; foreach (var d in n.DirtyRegions) Add(d.X, d.Y, d.Width, d.Height); if (Changed.Count == had) Add(0, 0, R.W, R.H); } if (f == null) return false;
            if (f.ContentSize != size) { size = f.ContentSize; f.Dispose(); pool.Recreate(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, size); return false; }
            Drop(); frame = f; tex = Unwrap(f.Surface);
            Lids.Clean(H, tex, size.Width); Srv = G.Dev.CreateShaderResourceView(tex); Count++; return true;
        }
        const int Near = 24; // blur and bending reach this far past the edge of the glass
        void Add(int x, int y, int w, int h) => Changed.Add(new() { L = R.L + x - Near, T = R.T + y - Near, R = R.L + x + w + Near, B = R.T + y + h + Near });
        void Drop() { Srv?.Dispose(); Srv = null; tex?.Dispose(); tex = null; frame?.Dispose(); frame = null; }
        public void Dispose() { ses.Dispose(); pool.Dispose(); Drop(); }
    }

    static Cap wall; static readonly Dictionary<IntPtr, Cap> caps = new(); static readonly HashSet<IntPtr> starting = new(); static List<Cap> under = new(); static bool on; static long retry;
    /// Goes up every time the picture has changed.
    public static long Stamp { get; private set; } public static bool On => on || Stand != null;
    /// False while a window behind the glass has not been captured yet.
    public static bool Ready => starting.Count == 0 && under.All(c => c.Srv != null) && wall?.Srv != null;

    public static void Start()
    {
        on = true; if (wall != null) return;
        try
        {
            rt ??= Device(G.Dev);
            var desk = N.FindWindowEx(0, 0, "Progman", null); if (desk == 0) throw new InvalidOperationException("no desktop window yet"); wall = new Cap(desk, 33); N.GetWindowRect(desk, out wall.R);
        }
        catch (Exception e) { App.Log(e); retry = Environment.TickCount64 + 3000; }
    }
    public static void Stop()
    {
        on = false; wall?.Dispose(); wall = null; foreach (var c in caps.Values) c.Dispose(); caps.Clear(); under.Clear(); Stamp++;
        GC.Collect(); // the graphics driver's memory is only given back once .NET has cleaned up its wrappers
    }

    /// Picks up new pictures; called on every turn of the main loop.
    public static void Poll()
    {
        if (!on) return; if (wall == null || wall.Lost) { if (Environment.TickCount64 < retry) return; retry = Environment.TickCount64 + 3000; wall?.Dispose(); wall = null; Start(); return; } // Explorer restarts and driver resets land here
        bool any = false, fresh = false; void Take(Cap c, bool moved) { if (c.Poll() | moved && (fresh = true)) foreach (var s in Surface.All) if (s.Live && !(s.Low && c != wall) && (moved || c.Changed.Any(r => N.Hits(s.GlassZone, r)))) any = s.Dirty = true; }
        Take(wall, false); foreach (var c in under) { var r = N.Frame(c.H); bool moved = !r.Equals(c.R); c.R = r; Take(c, moved); }
        foreach (var c in caps.Values) { if (!N.IsIconic(c.H) && N.Frame(c.H) is { L: > -30000 } r) c.Place = r; if (!under.Contains(c) && c.Poll()) fresh = true; }
        if (any) Stamp++; if (fresh) Mission.Wake();
    }

    /// Only for the test pictures: a picture that stands in for the desktop, without any windows.
    public static Tex Stand; static RECT standAt;
    public static void Pretend(string file) { using var b = new System.Drawing.Bitmap(file); var d = b.LockBits(new(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb); var px = new int[b.Width * b.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d); for (int i = 0; i < px.Length; i++) px[i] |= unchecked((int)0xFF000000); Stop(); Stand = G.Picture(px, b.Width, b.Height); standAt = N.Monitors().First(m => m.Primary).R; Stamp++; }
    /// Finds the windows that lie behind our glass and starts copying them.
    public static void Search()
    {
        if (!on) return; var zones = Surface.All.Where(s => s.Visible && s.Live && !s.Low).Select(s => s.GlassZone).ToList(); var now = new List<IntPtr>(); var open = N.Handles(); var shown = open.Where(h => !N.IsIconic(h)).Select(h => (h, r: N.Frame(h))).ToList(); if (N.Bare || Mission.Shown) shown.Clear(); Board.Lift(N.Bare); // "show desktop": the windows lie under it then
        foreach (var s in Surface.All) if (s.Low) { var z = s.GlassZone; s.Covered = Mission.Shown || shown.Any(w => w.r.L <= z.L && w.r.T <= z.T && w.r.R >= z.R && w.r.B >= z.B); }
        if (zones.Count > 0) foreach (var (h, r) in shown)
            {
                if (!zones.Any(z => N.Hits(z, r))) continue; now.Add(h);
                if (now.Count == 6 || zones.All(z => r.L <= z.L && r.T <= z.T && r.R >= z.R && r.B >= z.B)) break; // nothing behind this one can be seen
            }
        var front = N.GetForegroundWindow(); bool more = Set.I.Genie && !now.Contains(front) && shown.Any(w => w.h == front); // the window in front is always copied, so there is a picture of it the moment it is minimized
        long t = Environment.TickCount64; var list = new List<Cap>();
        foreach (var h in (more ? now.Append(front) : now).Concat(Extra).Distinct())
        {
            if (caps.TryGetValue(h, out var c)) { bool seen = now.Contains(h); c.Seen = t; c.Pace(seen || Extra.Contains(h) ? 33 : 100); if (!c.Lost && seen) list.Insert(0, c); continue; }
            if (starting.Add(h)) Task.Run(() => { Cap n = null; try { n = new Cap(h, 33); } catch { } App.Post(() => { starting.Remove(h); if (n == null) return; if (!on) { n.Dispose(); return; } n.Seen = Environment.TickCount64; caps[h] = n; Search(); }); });
        }
        if (!list.SequenceEqual(under)) { under = list; foreach (var c in under) { c.Fresh = true; c.R = N.Frame(c.H); } Stamp++; foreach (var s in Surface.All) if (s.Live) s.Dirty = true; }
        foreach (var c in caps.Values.Where(c => c.Lost || t - c.Seen > 2000).ToList()) { c.Dispose(); caps.Remove(c.H); }
    }
    /// More windows that have to be copied, wherever they are.
    public static List<IntPtr> Extra = [];
    public static bool Has(IntPtr h) => caps.TryGetValue(h, out var c) && c.Srv != null;
    /// The picture of a window (0 = the desktop), if it is newer than the one already known.
    public static (ID3D11ShaderResourceView pic, int w, int h)? Newer(IntPtr h, ref int count) { var c = h == 0 ? wall : caps.GetValueOrDefault(h); if (c?.Srv == null || c.Count == count) return null; count = c.Count; return (c.Srv, c.Size.Width, c.Size.Height); }
    /// The newest picture of a window and where it stood; null if it is not being copied.
    public static (ID3D11ShaderResourceView pic, RECT at)? Grab(IntPtr h) { if (!on || !caps.TryGetValue(h, out var c)) return null; c.Poll(); return c.Srv == null || c.Place.W < 2 ? null : (c.Srv, c.Place); }
    /// True while windows lie behind the glass, so their movements have to be followed.
    public static bool Following => under.Count > 0;

    /// Paints the part of the screen that starts at x, y into a texture. scale = how much of the screen one pixel covers. low = without the windows.
    public static void Paint(Tex to, float x, float y, float scale, float scaleY = 0, bool low = false)
    {
        if (scaleY == 0) scaleY = scale; if (Stand != null) { G.Paste(to, Stand.S, (standAt.L - x) / scale, (standAt.T - y) / scaleY, standAt.W / scale, standAt.H / scaleY, true); return; } if (wall?.Srv == null) { G.Ctx.ClearRenderTargetView(to.R, new Vortice.Mathematics.Color4(.35f, .38f, .42f, 1)); return; }
        G.Paste(to, wall.Srv, (wall.R.L - x) / scale, (wall.R.T - y) / scaleY, wall.R.W / scale, wall.R.H / scaleY, true);
        if (!low) foreach (var c in under) if (c.Srv != null) G.Paste(to, c.Srv, (c.R.L - x) / scale, (c.R.T - y) / scaleY, c.R.W / scale, c.R.H / scaleY, false);
    }
    /// The middle of a screen's desktop picture, without windows, as a sample.
    public static void Wall(Tex to, float x, float y, float w, float h, RECT mon) { if (Stand != null) { G.Paste(to, Stand.S, x, y, w, h, true, .5f - w / mon.W / 2, .5f - h / mon.H / 2, .5f + w / mon.W / 2, .5f + h / mon.H / 2); return; } if (wall?.Srv == null) return; float W = wall.R.W, H = wall.R.H, u = (mon.L - wall.R.L + (mon.W - w) / 2) / W, v = (mon.T - wall.R.T + (mon.H - h) / 2) / H; G.Paste(to, wall.Srv, x, y, w, h, true, u, v, u + w / W, v + h / H); }
    public static float Luma(float x, float y, float w, float h, bool low = false) => G.Luma(t => Paint(t, x, y, w / t.W, h / t.H, low));
}
