using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
namespace MacLook;

/// Windows are sucked into the dock when they are minimized, and come out of it again.
/// Windows asks where a window flies to right before it plays its own effect. At that moment our picture of the window goes on top, and the real one is sent out of sight.
sealed class Genie : Surface
{
    /// T: 0 = in its place, 1 = in the dock. Way: 1 = going down, -1 = coming up, 0 = waiting in the dock.
    sealed class Fly { public IntPtr H; public Tex Pic, Sky; public RECT R, To, SkyR; public int Way; public float T = Wait, Gone; public long Landed, Seen; public bool Ours; public Action Open; }
    const float Time = .49f, Wait = -.12f; // read off a recording of macOS; the short wait lets the real window get out of sight first
    const int Soft = 40; static Genie one; static readonly Dictionary<IntPtr, Fly> all = new(); readonly RECT whole;
    static List<Fly> Moving => all.Values.Where(f => f.Way != 0).ToList();

    public Genie(RECT r) : base(new Mon(0, r, r, false, 1), 0, 0, r.W, r.H, false) { one = this; whole = r; Zone(0, 0, 0, 0); }

    // ---- what Windows wants to know ----
    /// l = the window, and four short numbers for the place it flies to or comes from. True = answered.
    public static bool Ask(IntPtr l)
    {
        var h = Marshal.ReadIntPtr(l); if (Games.Is(h)) return false; if (N.IsIconic(h) && Set.I.Genie && Desk.Has(h)) Shell.Dock.Expect(h); if (Shell.Dock.Slot(h) is not { } to) return false; all.TryGetValue(h, out var f);
        if (N.IsIconic(h) && Down(h, to)) { var r = all[h].R; to = new RECT { L = r.L, T = -30000, R = r.R, B = r.H - 30000 }; } // so far away that it is gone at once
        else if (f?.Landed > 0) to = f.R; else Forget(h);
        Marshal.Copy(new[] { (short)to.L, (short)to.T, (short)to.R, (short)to.B }, 0, l + 8, 4); return true;
    }
    static bool Down(IntPtr h, RECT to)
    {
        if (!Set.I.Genie || one == null || Shell.Gaming || Desk.Grab(h) is not { } g) return false;
        Forget(h); var f = new Fly { H = h, Way = 1, R = g.at, To = to, Pic = G.Keep(g.pic, g.at.W, g.at.H), Open = () => { N.Still(h, true); N.ShowWindowAsync(h, 9); } }; f.SkyR = Above(f.R); Go(f); App.Post(() => Sky(f)); return true;
    }
    /// The real window leaves upwards, so for a moment what is above it is covered with its own picture.
    static RECT Above(RECT r)
    {
        int x = (r.L + r.R) / 2, y = (r.T + r.B) / 2; var m = N.Monitors().FirstOrDefault(m => x >= m.R.L && x < m.R.R && y >= m.R.T && y < m.R.B)?.R ?? r; return r.T - m.T < 40 ? default : new RECT { L = Math.Max(r.L - Soft, m.L), T = m.T, R = Math.Min(r.R + Soft, m.R), B = r.T - 3 };
    }
    /// Only after the answer: until then Windows lets nobody read the screen. The window needs about 15 ms to start moving.
    static void Sky(Fly f)
    {
        var s = f.SkyR; if (s.H == 0 || f.T > 0) return;
        using var b = new System.Drawing.Bitmap(s.W, s.H, PixelFormat.Format32bppRgb); using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(s.L, s.T, 0, 0, b.Size);
        var d = b.LockBits(new(0, 0, s.W, s.H), ImageLockMode.ReadOnly, b.PixelFormat); var px = new int[s.W * s.H]; Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d); for (int i = 0; i < px.Length; i++) px[i] |= unchecked((int)0xFF000000); f.Sky = G.Picture(px, s.W, s.H);
    }
    /// Runs once without showing anything: code and graphics driver are slow the first time, and Windows waits only a tenth of a second for the answer.
    public static void Practice()
    {
        using var t = G.Target(64, 64); G.Ctx.ClearRenderTargetView(t.R, new Vortice.Mathematics.Color4(0, 0, 0, 0)); var r = Shell.Dock.Screen.Work; r = new RECT { L = r.L + 100, T = r.T + 100, R = r.L + 164, B = r.T + 164 };
        var f = new Fly { H = -1, Way = 1, R = r, To = r, SkyR = Above(r), Pic = G.Keep(t.S, 64, 64) }; Sky(f); f.T = .97f; Go(f); var l = Marshal.AllocHGlobal(24); Marshal.WriteIntPtr(l, 0); Ask(l); Marshal.FreeHGlobal(l);
    }
    /// One of our own windows. False = it has no icon in the dock.
    public static bool Own(Surface s, Action open)
    {
        if (!Set.I.Genie || one == null || Shell.Dock.Slot(s.In) is not { } to) return false;
        Forget(s.In); Go(new Fly { H = s.In, Way = 1, T = 0, R = new RECT { L = s.X, T = s.Y, R = s.X + s.PW, B = s.Y + s.PH }, To = to, Pic = s.Copy(), Ours = true, Open = open }); s.Show(false); return true;
    }
    /// Lets a window come out of the dock; it is really opened once it has arrived. False = there is no picture of it.
    public static bool Up(IntPtr h)
    {
        if (!Set.I.Genie || Shell.Gaming || !all.TryGetValue(h, out var f) || f.Landed != 0) return false;
        f.Way = -1; f.Sky?.Dispose(); f.Sky = null; if (!f.Ours) N.SetForegroundWindow(h); Go(f); return true; // the keyboard goes there now: Windows only allows that right after the click
    }
    static void Forget(IntPtr h) { if (!all.Remove(h, out var f)) return; f.Pic.Dispose(); f.Sky?.Dispose(); if (f.Landed != 0 && !f.Ours) N.Still(h, false); }
    /// Drops the pictures of windows that came back in another way, or are closed.
    public static void Tidy() { foreach (var f in all.Values.Where(f => f.Way == 0 && (f.Ours ? SettingsWindow.Open == null : !N.IsIconic(f.H))).ToList()) Forget(f.H); }

    /// Windows that lie in the dock and of which there is a picture.
    public static IEnumerable<IntPtr> Lying => all.Values.Where(f => !f.Ours && f.Way >= 0 && f.Landed == 0).Select(f => f.H); public static bool Lies(IntPtr h) => all.TryGetValue(h, out var f) && f.Landed == 0 && N.IsWindow(h); public static bool Flies(IntPtr h) => all.TryGetValue(h, out var f) && f.Way != 0;
    /// A window that was minimized without the effect, with the keyboard for example: its last picture is kept all the same.
    public static void Remember(IntPtr h) { if (one == null || all.ContainsKey(h) || Desk.Grab(h) is not { } g) return; all[h] = new Fly { H = h, T = 1, R = g.at, To = g.at, Pic = G.Keep(g.pic, g.at.W, g.at.H), Open = () => { N.Still(h, true); N.ShowWindowAsync(h, 9); } }; }
    public static Tex Picture(IntPtr h) => all.TryGetValue(h, out var f) ? f.Pic : null;

    // ---- windows that change places, for Stage Manager ----
    /// From, To = the four corners of a picture on the screen in pixels. S0, S1 = its size at both ends without being turned. R0, R1 = how round its corners are.
    public sealed class Trip { public Tex Pic; public Vector2[] From, To; public Vector2 S0, S1; public float R0, R1; }
    const float Span = .45f; static List<Trip> trips = []; static Action start, end; static float run, gone; static long there; static bool carried;
    public static bool Cards => end != null || carried;
    /// first = the pictures lie over the real windows now, so those can change their order. arrived = the pictures are in their places.
    public static void Send(List<Trip> l, Action first, Action arrived)
    {
        Land(); if (one == null || l.Count == 0) { foreach (var t in l) t.Pic.Dispose(); first(); arrived(); return; } trips = l; start = first; end = arrived; run = -.035f; gone = there = 0; Cover(); Lights.Follow();
    }
    /// Pictures that hang on the mouse: To is where they belong now.
    public static void Carry(List<Trip> l) { if (trips == l) { one.Dirty = true; return; } Land(); trips = l; carried = true; run = gone = 0; Cover(); }
    /// Everything is in its place at once.
    public static void Land() { bool had = Cards; Do(ref start); Do(ref end); Drop(); if (had) Lights.Follow(); }
    public static void Drop() { foreach (var t in trips) t.Pic.Dispose(); trips = []; start = end = null; carried = false; }
    static void Do(ref Action a) { var b = a; a = null; b?.Invoke(); }
    static void Step()
    {
        var l = trips; run += Dt0; if (carried) return; if (start != null && run >= 0) App.Post(() => { if (trips == l) Do(ref start); });
        if (end != null && run >= Span) App.Post(() => { if (trips != l || end == null) return; Do(ref start); there = Environment.TickCount64; Do(ref end); Lights.Follow(); }); else if (end == null && Environment.TickCount64 - there > 50 && (gone += Dt0 / .10f) >= 1) Drop();
    }
    static float Dt0 => one.Dt;

    // ---- drawing ----
    static void Go(Fly f) { all[f.H] = f; Cover(); }
    /// Covers just the part of the screen that is needed, under the dock and the bar.
    static void Cover()
    {
        var w = one.whole; var l = new List<RECT>(); foreach (var m in Moving) { l.Add(m.R); int more = Set.I.Tiles ? 2 * Math.Max(m.To.W, m.To.H) : 0; l.Add(new RECT { L = m.To.L - more, T = m.To.T - more, R = m.To.R + more, B = m.To.B + more }); /* the dock may still grow, and its icons move */ if (m.SkyR.H > 0) l.Add(m.SkyR); } if (carried) l.Add(w); foreach (var p in trips.SelectMany(t => t.From.Concat(t.To))) l.Add(new RECT { L = (int)p.X, T = (int)p.Y, R = (int)p.X + 1, B = (int)p.Y + 1 });
        var b = new RECT { L = l.Min(r => r.L), T = l.Min(r => r.T), R = l.Max(r => r.R), B = l.Max(r => r.B) }; b = new RECT { L = Math.Max(b.L - Soft, w.L), T = Math.Max(b.T - Soft, w.T), R = Math.Min(b.R + Soft, w.R), B = Math.Min(b.B + Soft, w.B) };
        one.X = b.L; one.Y = b.T; N.SetWindowPos(one.Out, Shell.Dock.In, b.L, b.T, b.W, b.H, 0x10); if (one.Visible) one.Render(); else one.Show(true); if (trips.Count > 0) N.SetWindowPos(one.Out, Shell.Dock.In, 0, 0, 0, 0, 0x13);
    }
    protected override void Draw()
    {
        if (Shell.Dock == null) return; long now = Environment.TickCount64; if (trips.Count > 0) Step();
        foreach (var f in Moving)
        {
            if (Shell.Dock.Slot(f.H) is { } to) f.To = to;
            if (f.Way > 0) { if ((f.T += Dt / Time) >= 1) { f.T = 1; f.Way = 0; } }
            else if (f.Landed == 0) { if ((f.T -= Dt / Time) <= 0) { f.T = 0; f.Landed = now; App.Post(f.Open); } }
            else // the picture stays until the real window is there and has painted itself
            {
                if (f.Seen == 0 && (f.Ours || !N.IsIconic(f.H) || now - f.Landed > 1200)) f.Seen = now; if (f.Seen != 0 && now - f.Seen > 50) f.Gone += Dt / .10f; if (f.Gone >= 1) Forget(f.H);
            }
            if (f.Sky != null) { float a = 1 - Smooth((f.T - .06f) / .07f); if (a > 0) G.Image(f.Sky, f.SkyR.L - X, f.SkyR.T - Y, f.SkyR.W, f.SkyR.H, a); else { f.Sky.Dispose(); f.Sky = null; } }
        }
        Paint(false); if (Moving.Count > 0) Shell.Dock.Dirty = true; if (Moving.Count > 0 || trips.Count > 0) Busy = true; else { Shell.Dock.Dirty = true; App.Post(() => { if (Moving.Count == 0 && trips.Count == 0) Show(false); }); }
    }
    static float Glide(float x) { x = 1 - Math.Clamp(x, 0, 1); return 1 - x * x * x * (4 - 3 * x); }
    static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
    /// Draws the windows that are on their way. The dock calls it too, for the part that lies on its glass.
    public static void Paint(bool dock)
    {
        Span<Vector2> p = stackalloc Vector2[4]; float q = carried ? Smooth(run / .16f) : Glide(run / Span); if (!dock) foreach (var t in trips)
        {
            for (int i = 0; i < 4; i++) p[i] = G.Here(Vector2.Lerp(t.From[i], t.To[i], q)); var s = Vector2.Lerp(t.S0, t.S1, q) / G.Unit; bool away = t.S1.X < t.S0.X; float big = t.S0.X == t.S1.X ? 1 : away ? 1 - q : q; // once it is a card again the strip draws it
            G.Pane(t.Pic.S, p, s.X, s.Y, Look.Mix(t.R0, t.R1, q) / G.Unit, away ? gone > 0 ? 0 : 1 : 1 - gone, .34f, 1, null, null, 0, Look.Mix(16, 30, big), Look.Mix(5, 8, big));
        }
        foreach (var f in Moving)
        {
            float t = Math.Max(f.T, 0); int d = f.To.W * 15 / 100; var icon = new RECT { L = f.To.L + d, T = f.To.T + d, R = f.To.R - d, B = f.To.B - d };
            G.Suck(f.Pic, f.R, icon, Set.I.Side, Smooth(t / .36f), Smooth((t - .2f) / .8f), 1 - f.Gone, f.Ours ? 0 : .30f * (f.Way < 0 ? 1 : Smooth(t * 10)) * (1 - t * t));
        }
    }
    /// Only for the test pictures: one window at one moment.
    public static void Pose(Tex pic, RECT r, RECT to, float t) => all[-1] = new Fly { H = -1, Pic = pic, R = r, To = to, Way = 1, T = t };
}
