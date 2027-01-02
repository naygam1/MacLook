using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;
namespace MacLook;

static unsafe partial class N
{
    public delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct WNDCLASSEX { public int cb; public uint style; public WndProc proc; public int a, b; public IntPtr inst, icon, cursor, back; public string menu, name; public IntPtr small; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public POINT p; }
    [StructLayout(LayoutKind.Sequential)] struct TRACK { public int cb; public uint f; public IntPtr h; public uint t; }
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern ushort RegisterClassExW(ref WNDCLASSEX c);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr CreateWindowExW(uint ex, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
    [DllImport(U)] public static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport(U)] public static extern bool DestroyWindow(IntPtr h);
    [DllImport(U)] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport(U)] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte a, uint f);
    [DllImport(U)] public static extern bool PeekMessageW(out MSG m, IntPtr h, uint a, uint b, uint r);
    [DllImport(U)] public static extern int GetMessageW(out MSG m, IntPtr h, uint a, uint b);
    [DllImport(U)] public static extern bool TranslateMessage(ref MSG m);
    [DllImport(U)] public static extern IntPtr DispatchMessageW(ref MSG m);
    [DllImport(U)] public static extern uint MsgWaitForMultipleObjectsEx(uint n, IntPtr* h, uint ms, uint mask, uint f);
    [DllImport(U)] static extern bool TrackMouseEvent(ref TRACK t);
    [DllImport(U)] public static extern IntPtr SetCapture(IntPtr h);
    [DllImport(U)] public static extern bool ReleaseCapture();
    [DllImport(U)] public static extern bool GetCursorPos(out POINT p);
    [DllImport(U)] public static extern IntPtr LoadCursorW(IntPtr i, IntPtr n);
    [DllImport(U)] public static extern IntPtr LoadIconW(IntPtr i, IntPtr n);
    [DllImport("dcomp.dll")] public static extern uint DCompositionWaitForCompositorClock(uint n, IntPtr h, uint ms);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    /// Switches Windows' own effects for one window off, or on again.
    public static void Still(IntPtr h, bool on) { int v = on ? 1 : 0; DwmSetWindowAttribute(h, 3, ref v, 4); }
    public static void Leave(IntPtr h) { var t = new TRACK { cb = sizeof(TRACK), f = 2, h = h }; TrackMouseEvent(ref t); }
    /// Where a window really is, without its invisible borders.
    public static RECT Frame(IntPtr h) { if (DwmGetWindowAttribute(h, 9, out RECT r, 16) != 0) GetWindowRect(h, out r); return r; }
    /// How many pixels two places have in common.
    public static long Share(RECT a, RECT b) => Math.Max(0, Math.Min(a.R, b.R) - Math.Max(a.L, b.L)) * (long)Math.Max(0, Math.Min(a.B, b.B) - Math.Max(a.T, b.T));
    public static bool Hits(RECT a, RECT b) => a.L < b.R && b.L < a.R && a.T < b.B && b.T < a.B;
}

/// A see-through picture on the screen with an invisible window under it that takes the mouse. Kept apart so the picture can be
/// larger than what can be clicked (shadows, labels, icons that jump), and clicks next to it still reach the app behind.
abstract unsafe partial class Surface
{
    public static readonly List<Surface> All = new(); static readonly Dictionary<IntPtr, Surface> map = new(); static N.WndProc proc; static bool made;
    /// Low = lies on the desktop, below all other windows. Covered = a window hides all of it, so it is not drawn.
    public readonly bool Low; public bool Covered; public IntPtr In, Out; readonly bool quiet; protected RECT zone;
    /// X, Y, PW, PH = place and size on the screen in its own pixels. W, H and everything that is drawn = in units that are Z pixels large, so it looks the same on every screen.
    public int X, Y; public readonly int PW, PH; public readonly float W, H, Z; public virtual int Mg => (int)MathF.Ceiling(G.M * Z);
    protected int SX(float x) => X + (int)MathF.Round(x * Z); protected int SY(float y) => Y + (int)MathF.Round(y * Z);
    IDXGISwapChain1 chain; IDCompositionTarget target; public ID3D11Texture2D Back; public ID3D11RenderTargetView Rtv; public ID2D1Bitmap1 Bmp; public Scene Scene; protected bool Reserved;
    public bool Visible { get; private set; } /// Calm = something in it goes on moving for as long as it is there. It is drawn 60 times a second, and nothing has to wait for it.
    public bool Calm; public long Next; public bool Dirty = true, Busy, Gone, Behind; /* Behind = the picture under the glass has changed */ bool drawing; long last; protected float Dt;
    protected float MX = -9999, MY = -9999, Wheel; protected bool Down, Up, RUp, Held; protected string Active; float downX, downY;
    readonly Dictionary<string, Spring> springs = new();
    public virtual float Sigma => Look.Sigma;
    /// Whether the picture behind the glass is needed right now.
    public virtual bool Live => Scene != null; public virtual RECT GlassZone => new() { L = X, T = Y, R = X + PW, B = Y + PH };

    /// x, y = from the corner of the screen m. quiet = clicking it does not take the focus from the app you are using.
    protected Surface(Mon m, float x, float y, float w, float h, bool glass, bool quiet = true, bool app = false, string title = "MacLook", bool low = false)
    {
        Z = m.Z; X = m.R.L; Y = m.R.T; X = SX(x); Y = SY(y); W = w; H = h; PW = (int)MathF.Round(w * Z); PH = (int)MathF.Round(h * Z); this.quiet = quiet; Low = low; if (glass) Scene = new Scene();
        if (App.Shots) { var t = G.Target(PW, PH); Back = t.T; Rtv = t.R; t.S.Dispose(); }
        else
        {
            if (!made) { made = true; proc = Route; var c = new N.WNDCLASSEX { cb = Marshal.SizeOf<N.WNDCLASSEX>(), proc = proc, name = "MacLookWindow", cursor = N.LoadCursorW(0, 32512) }; N.RegisterClassExW(ref c); }
            uint ex = 0x00200000u | (app ? 0x40000u : low ? 0x80u : 0x80u | 8u); In = N.CreateWindowExW(ex | (quiet ? 0x8000000u : 0), "MacLookWindow", title, 0x80000000, X, Y, PW, PH, 0, 0, 0, 0); map[In] = this;
            Out = N.CreateWindowExW(0x00200000u | 0x80000u | 0x20u | 0x8000000u | 0x80u | (app || low ? 0 : 8u), "MacLookWindow", title, 0x80000000, X, Y, PW, PH, In, 0, 0, 0); N.SetLayeredWindowAttributes(Out, 0, 255, 2);
            chain = G.Chain(Out, PW, PH, out target); Back = chain.GetBuffer<ID3D11Texture2D>(0); Rtv = G.Dev.CreateRenderTargetView(Back);
        }
        Bmp = G.Paper(Back); zone = new RECT { L = X, T = Y, R = X + PW, B = Y + PH }; All.Add(this);
    }

    public void Show(bool on)
    {
        if (on == Visible) return; Visible = on; Dirty = true; if (App.Shots) return;
        if (on) Render(); N.ShowWindow(Out, on ? 8 : 0); N.ShowWindow(In, on ? 8 : 0); if (on && Low) Layer(1);
    }
    /// 1 = below all windows, -1 = above all windows.
    public void Layer(int where) { if (where < 0) { N.SetWindowPos(In, where, 0, 0, 0, 0, 0x213); N.SetWindowPos(Out, where, 0, 0, 0, 0, 0x213); return; } foreach (var h in new[] { Out, In }) { N.SetWindowPos(h, -2, 0, 0, 0, 0, 0x213); N.SetWindowPos(h, Stage.Floor, 0, 0, 0, 0, 0x213); } }
    /// The part of the screen that takes the mouse.
    protected void Zone(float l, float t, float r, float b)
    {
        var z = new RECT { L = X + (int)MathF.Floor(l * Z), T = Y + (int)MathF.Floor(t * Z), R = X + (int)MathF.Ceiling(r * Z), B = Y + (int)MathF.Ceiling(b * Z) }; if (z.Equals(zone)) return; zone = z; if (!App.Shots) N.SetWindowPos(In, 0, z.L, z.T, z.W, z.H, 0x14);
    }
    public void Move(int x, int y) { zone.L += x - X; zone.R += x - X; zone.T += y - Y; zone.B += y - Y; X = x; Y = y; N.SetWindowPos(In, 0, zone.L, zone.T, 0, 0, 0x15); N.SetWindowPos(Out, 0, X, Y, 0, 0, 0x15); Dirty = true; }

    public virtual void Destroy()
    {
        if (Gone) return; Gone = true; Visible = false; All.Remove(this); if (Reserved) { var d = new N.APPBARDATA { cb = 48, hWnd = In }; N.SHAppBarMessage(1, ref d); }
        Scene?.Dispose(); Bmp?.Dispose(); Rtv?.Dispose(); Back?.Dispose(); target?.Dispose(); chain?.Dispose(); if (In != 0) { map.Remove(In); N.DestroyWindow(Out); N.DestroyWindow(In); }
    }

    /// Keeps maximized windows out of this strip of the screen.
    public void Reserve(uint edge, RECT r)
    {
        if (App.Trial) return; var d = new N.APPBARDATA { cb = 48, hWnd = In, msg = 0x8001, edge = edge, rc = r };
        N.SHAppBarMessage(0, ref d); Reserved = true; // every time: a restarted Explorer has forgotten us, and asking twice does no harm
        d.rc = r; N.SHAppBarMessage(3, ref d);
    }
    public void Release() { if (!Reserved) return; Reserved = false; var d = new N.APPBARDATA { cb = 48, hWnd = In }; N.SHAppBarMessage(1, ref d); }

    // ---- drawing ----
    protected abstract void Draw();
    /// Gets pictures ready before anything is drawn.
    protected virtual void Before() { }
    /// Paints things of this window that lie under its own glass.
    public virtual void Under(Tex t) { }
    public void Render()
    {
        if (drawing || Gone) return; drawing = true;
        try
        {
            long now = Stopwatch.GetTimestamp(); Dt = Busy || Calm ? Math.Clamp((now - last) / (float)Stopwatch.Frequency, .0005f, .034f) : .004f; last = now; Dirty = Behind = Busy = false;
            if (Live) Scene.Update(this); if (Pace.On) Pace.Lap("glass of " + GetType().Name); Before(); G.Begin(this); Draw(); if (Pace.On) Pace.Lap("draw " + GetType().Name); G.End(); if (Pace.On) Pace.Lap("finish " + GetType().Name); chain?.Present(0, PresentFlags.None).CheckError(); if (Pace.On) Pace.Lap("show " + GetType().Name);
        }
        catch (Exception e) { App.Log(e); if (G.Dev.DeviceRemovedReason is { Failure: true } r) App.Restart($"the graphics card was lost, {r.Code:X8}", true); }
        drawing = false; Wheel = 0; if (Up) Active = null;
    }
    /// What the window shows now, as a picture of its own.
    public Tex Copy() { if (Live) Scene.Update(this); G.Begin(this); Draw(); G.End(); using var s = G.Dev.CreateShaderResourceView(Back); return G.Keep(s, PW, PH); }
    /// A number that glides to its goal instead of jumping. The name keeps them apart.
    internal protected float Ease(string id, float goal, float time = .3f, float damp = 1, float from = float.NaN)
    {
        ref var s = ref CollectionsMarshal.GetValueRefOrAddDefault(springs, id, out bool had); if (!had) s.X = float.IsNaN(from) ? goal : from; if (s.To(goal, Dt, time, damp)) Busy = true; return s.X;
    }
    protected void Kick(string id, float x, float v = 0) => springs[id] = new Spring { X = x, V = v };
    internal protected float Ease(string id, bool on, float time = .22f) => Ease(id, on ? 1 : 0, time);

    // ---- mouse ----
    internal protected bool Over(float x, float y, float w, float h) => MX >= x && MX < x + w && MY >= y && MY < y + h;
    /// True when the button was pressed and let go inside the box.
    internal protected bool Click(string id, float x, float y, float w, float h) { bool o = Over(x, y, w, h); if (Down && o) Active = id; return Up && o && Active == id; }
    /// While the button is held on it: true, with where the mouse is.
    internal protected bool Drag(string id, float x, float y, float w, float h) { if (Down && Over(x, y, w, h)) Active = id; return Active == id && (Held || Up); }
    /// For the faces of the widgets, which are drawn by someone else: the time since the last picture, the mouse, and whether the button was let go just now.
    internal float Step => Dt; internal float MouseX => MX; internal float MouseY => MY; internal bool Let => Up; internal bool Is(string id) => Active == id; internal void Put(string id, float x) => springs[id] = new Spring { X = x };
    protected float DragX => MX - downX; protected float DragY => MY - downY;

    static IntPtr Route(IntPtr h, uint m, IntPtr w, IntPtr l) { try { if (map.TryGetValue(h, out var s) && s.Message(m, w, l) is { } r) return r; } catch (Exception e) { App.Log(e); } return N.DefWindowProcW(h, m, w, l); }
    protected virtual IntPtr? Message(uint m, IntPtr w, IntPtr l)
    {
        void At() { MX = ((short)(l & 0xFFFF) + zone.L - X) / Z; MY = ((short)(l >> 16 & 0xFFFF) + zone.T - Y) / Z; }
        switch (m)
        {
            case 0x21: return quiet ? 3 : 1;
            case 0x200: if (MX < -9000) N.Leave(In); At(); Dirty = true; return 0;
            case 0x2A3: if (!Held) { MX = MY = -9999; Dirty = true; } return 0;
            case 0x201: case 0x203: At(); downX = MX; downY = MY; N.SetCapture(In); Held = Down = true; Render(); Down = false; Dirty = true; return 0;
            case 0x202: At(); Held = false; Up = true; Render(); Up = false; Active = null; Dirty = true; N.ReleaseCapture(); return 0;
            case 0x215: if (Held) { Held = false; Active = null; Dirty = true; } return 0;
            case 0x205: At(); RUp = true; Render(); RUp = false; Dirty = true; return 0;
            case 0x20A: Wheel += (short)(w >> 16 & 0xFFFF) / 120f; Dirty = true; return 0;
            case 0x100: Key((int)w); return 0;
            case 0x102: Char((char)w); return 0;
            case 6: Focus((w & 0xFFFF) != 0); return 0;
            case 0x10: Close(); return 0;
            case 0x16: if (w != 0) Film.Quit(); return 0; // Windows is shutting down
        }
        return null;
    }
    /// Only for the test pictures: puts the mouse somewhere.
    public void Point(float x, float y) { MX = x; MY = y; Dirty = true; }
    public void Hold(bool on) { if (on) { downX = MX; downY = MY; Held = Down = true; Render(); Down = false; } else { Held = false; Up = true; Render(); Up = false; } }
    public void Roll(float by) { Point(W / 2f, H / 2f); Wheel = by; Render(); }
    public void Type(string s) { foreach (var c in s) Char(c); } public void Tap(params int[] keys) { foreach (int k in keys) Key(k); }
    public void Press(float x, float y = 14) { Point(x, y); downX = x; downY = y; Held = Down = true; Render(); Down = Held = false; Up = true; Render(); Up = false; Dirty = true; }
    protected virtual void Key(int k) { }
    protected virtual void Char(char c) { }
    protected virtual void Focus(bool on) { }
    public virtual void Close() => Destroy();
}

/// The picture behind one window, sharp and blurred.
sealed class Scene : IDisposable
{
    public Tex Full, Soft; Tex half; long stamp = -1; float sigma; int x, y;
    /// The part of the picture that lies on the screen; past the edge of the screen the last pixels go on.
    public Vector4 Edge = new(0, 0, 1, 1);
    public void Update(Surface s)
    {
        int mg = s.Mg, w = s.PW + 2 * mg, h = s.PH + 2 * mg; if (Full == null) { Full = G.Target(w, h); half = G.Target((w + 1) / 2, (h + 1) / 2); Soft = G.Target((w + 1) / 2, (h + 1) / 2); }
        long now = s.Low ? Desk.Ground : Desk.Stamp; if (stamp >= 0 && !Desk.On || stamp == now && sigma == s.Sigma * s.Z && x == s.X && y == s.Y) return; stamp = now; sigma = s.Sigma * s.Z; x = s.X; y = s.Y;
        int l = x - mg, t = y - mg; var m = N.Monitors().OrderByDescending(m => Math.Max(0, Math.Min(m.R.R, x + s.PW) - Math.Max(m.R.L, x)) * (long)Math.Max(0, Math.Min(m.R.B, y + s.PH) - Math.Max(m.R.T, y))).First().R;
        Edge = Vector4.Clamp(new((m.L - l + 1f) / w, (m.T - t + 1f) / h, (m.R - l - 1f) / w, (m.B - t - 1f) / h), Vector4.Zero, Vector4.One); Desk.Paint(Full, l, t, 1, 0, s.Low); s.Under(Full); G.Blur(Full, half, Soft, sigma, Edge);
    }
    public void Again() => stamp = -1;
    public void Dispose() { Full?.Dispose(); half?.Dispose(); Soft?.Dispose(); }
}

/// Colours and glass that follow the settings.
static class Look
{
    public static bool Dark; static float g => Set.I.Glass;
    public static readonly uint[] Accents = [0x007AFF, 0x9A4BC4, 0xF74F9E, 0xE0383E, 0xF7821B, 0xFFC726, 0x62BA46, 0x8C8C8C];
    public static Vector3 Rgb(uint c) => new((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
    public static Color4 C(uint c, float a = 1) { var v = Rgb(c); return new Color4(v.X, v.Y, v.Z, a); }
    public static Color4 At(this Color4 c, float a) => new(c.R, c.G, c.B, a);
    public static Color4 Gray(float v, float a = 1) => new(v, v, v, a);
    public static Color4 Ink => Gray(Dark ? 1 : 0, Dark ? .95f : .87f); public static Color4 Soft => Gray(Dark ? 1 : 0, Dark ? .60f : .52f); public static Color4 Line => Gray(Dark ? 1 : 0, Dark ? .13f : .11f);
    public static Color4 Fill(float a = 1) => Gray(Dark ? 1 : 0, (Dark ? .13f : .075f) * a);
    /// A surface that would be this grey, with a little of the theme's colour in it.
    public static Vector3 Base(float v)
    {
        if (Set.I.Tone == 0 && tone == default) return new(v); var c = gliding ? tone : Rgb(Set.I.Tone); if (c == default) return new(v); float l = c.X * .3f + c.Y * .59f + c.Z * .11f, k = v < .5f ? Math.Min(2.3f * v, .5f) : .16f; if (v > .96f) v = .97f; return Vector3.Clamp(new Vector3(v) + (c - new Vector3(l)) * k, Vector3.Zero, Vector3.One);
    }
    // colours that change glide from the old ones to the new ones
    static Vector3 tone, accent, tone0, accent0; static bool gliding; static long from;
    public static void Glide()
    {
        if (App.Shots) return; if (accent == default) { (accent, tone) = (Rgb(Set.I.Accent), Rgb(Set.I.Tone)); return; } (accent0, tone0, from, gliding) = (accent, tone, Environment.TickCount64, true); App.Every("glide", 4, () =>
        {
            float t = Math.Clamp((Environment.TickCount64 - from) / 450f, 0, 1), s = t * t * (3 - 2 * t); accent = Vector3.Lerp(accent0, Rgb(Set.I.Accent), s); tone = Vector3.Lerp(tone0, Rgb(Set.I.Tone), s); foreach (var f in Surface.All) f.Dirty = true; if (t >= 1) { gliding = false; App.Stop("glide"); }
        });
    }
    public static Color4 Accent => gliding ? new(accent.X, accent.Y, accent.Z, 1) : C(Set.I.Accent); public static float Mix(float a, float b, float t) => a + (b - a) * t;
    public static float Sigma => Mix(1.2f, 13, g);
    /// The dock: clear enough to see the desktop through it.
    public static Glass Dock { get { var t = Set.I.DockTint; return new(t != 0 ? Rgb(t) : Base(Dark ? .08f : 1), t != 0 ? Mix(.30f, .78f, g) : Dark ? Mix(.06f, .72f, g) : Mix(.05f, .66f, g), 17, 34, Mix(.45f, 0, g), 1.25f, .62f, .34f); } }
    /// Menus and panels: calmer, so the text on them can be read.
    public static Glass Panel => new(Base(Dark ? .10f : 1), Dark ? Mix(.44f, .88f, g) : Mix(.50f, .90f, g), 13, 24, 0, 1.45f, .55f, .42f);
    public static Glass Label => Panel with { Bezel = 7, Bend = 9, Shadow = .25f, TintA = MathF.Min(.92f, Panel.TintA + .12f) };
}
