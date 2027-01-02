using System.Numerics;
using System.Runtime.InteropServices;
namespace MacLook;

/// Mission Control: every open window as a small live picture, side by side. One of these covers each screen while it is open.
sealed class Mission : Surface
{
    /// A window. At = where it really is, To = its place in the overview (x, y, width, height). Out = fades away, because only the windows of one app are wanted.
    sealed class Card { public IntPtr H; public string Title = ""; public Art Icon; public bool Full, Out; public Tex Pic; public int Count; public Vector4 At, To; public Vector4 Part = new(0, 0, 1, 1); public float Boost; }
    static readonly List<Mission> all = new(); static bool leaving, ready, one; readonly Mon mon; readonly List<Card> cards = new(); readonly List<(Tex pic, Vector4 at)> widgets = new(); readonly Tex desk; int deskCount = -1;
    public static bool On => all.Count > 0;
    /// True while it covers the screens.
    public static bool Shown => On && ready;

    Mission(Mon m) : base(m, 0, 0, m.Wd, m.Hg, false) { mon = m; desk = G.Target(PW, PH); foreach (var w in Board.Shown) if (w.Visible && w.On.R.Equals(m.R)) widgets.Add((w.Copy(), new((w.X - X) / Z, (w.Y - Y) / Z, w.PW / Z, w.PH / Z))); }
    Vector4 Units(RECT r) => new((r.L - X) / Z, (r.T - Y) / Z, r.W / Z, r.H / Z);

    /// Opens or closes it. app = only the windows of this app.
    public static void Toggle(Item app = null)
    {
        if (On) { Leave(); return; } if (Shell.Gaming) return; if (Stage.Up()) { App.After("mission", 250, () => Toggle(app)); return; } Pop.Down(); Genie.Land(); leaving = ready = false; one = app != null; var open = N.Windows().Where(w => !N.IsIconic(w.H)).Reverse().ToList(); Desk.Extra = open.Select(w => w.H).Where(h => !Games.Is(h)).ToList(); Peek(true); foreach (var m in N.Monitors()) all.Add(new Mission(m));
        void Add(Card c, RECT r) { long Share(Mission m) => Math.Max(0, Math.Min(m.mon.R.R, r.R) - Math.Max(m.mon.R.L, r.L)) * (long)Math.Max(0, Math.Min(m.mon.R.B, r.B) - Math.Max(m.mon.R.T, r.T)); var on = all.MaxBy(Share); c.At = c.To = on.Units(r); on.cards.Add(c); }
        foreach (var w in open) { var i = Dock.Match(w); Add(new Card { H = w.H, Title = w.Title, Icon = i?.Art, Full = N.IsZoomed(w.H), Out = one && i != app }, Stage.Card(w.H) ?? N.Frame(w.H)); }
        if (SettingsWindow.Open is { Visible: true } s) { var r = s.Inner; Add(new Card { H = s.In, Title = "System Settings", Icon = Dock.Apps.FirstOrDefault(a => a.Launch == Dock.SettingsApp)?.Art, Pic = s.Copy(), Out = one && app.Launch != Dock.SettingsApp, Part = new((r.L - s.X) / (float)s.PW, (r.T - s.Y) / (float)s.PH, (r.R - s.X) / (float)s.PW, (r.B - s.Y) / (float)s.PH) }, r); }
        foreach (var m in all) m.Arrange(); if (App.Shots) { ready = true; return; } Desk.Search(); long t = Environment.TickCount64; App.Every("mission", 4, () => { if (!Desk.Extra.All(Desk.Has) && Environment.TickCount64 - t < 300) return; App.Stop("mission"); Go(); }); // each window has to be copied once first
    }
    static IntPtr peek; static readonly N.WndProc plain = N.DefWindowProcW;
    /// Browsers and apps built like them, such as Claude, leave a window blank while others cover it, except while Windows shows its previews. They know those by the name of their window, so one with that name, out of sight, makes them draw.
    public static void Peek(bool on)
    {
        if (App.Shots) return; if (peek == 0) { var c = new N.WNDCLASSEX { cb = Marshal.SizeOf<N.WNDCLASSEX>(), proc = plain, name = "TaskListThumbnailWnd" }; N.RegisterClassExW(ref c); peek = N.CreateWindowExW(0x8000080, c.name, "", 0x80000000, -32000, -32000, 1, 1, 0, 0, 0, 0); }
        N.ShowWindow(peek, on ? 8 : 0); // hidden, never destroyed: they have to be able to read its name when it goes away
    }
    /// The windows of the app in front.
    public static void Front() { if (On) Leave(); else if (Shell.Front is { } w && (w.Exe == "" ? Dock.Apps.FirstOrDefault(a => a.Launch == Dock.SettingsApp) : Dock.Match(w)) is { } i) Toggle(i); }
    static void Go()
    {
        ready = true; Lights.Follow(); Desk.Search(); Shell.Dock.Layer(-1); foreach (var b in Shell.Bars) b.Layer(-1); foreach (var m in all) { m.Show(true); foreach (var h in new[] { m.In, m.Out }) N.SetWindowPos(h, Shell.Dock.In, 0, 0, 0, 0, 0x213); } HotKeys.Put(9, true, 0, 27, () => Leave()); // showing a window puts it on top, so it goes under the dock after that
    }
    /// Everything flies back to its place, the chosen window on top.
    public static void Leave(IntPtr h = 0)
    {
        if (!On) return; if (!ready) { End(); return; } foreach (var m in all)
        {
            m.Dirty = true; m.cards.RemoveAll(c => !N.IsWindow(c.H)); foreach (var c in m.cards) if (N.IsIconic(c.H)) c.Out = true; else if (c.H != SettingsWindow.Open?.In) c.At = m.Units(Stage.Card(c.H) ?? N.Frame(c.H)); if (h != 0 && m.cards.Find(c => c.H == h) is { } top) { m.cards.Remove(top); m.cards.Add(top); }
        }
        leaving = true; HotKeys.Put(9, false, 0, 27, null);
    }
    /// Gone at once.
    public static void End() { if (!On) return; App.Stop("mission"); HotKeys.Put(9, false, 0, 27, null); foreach (var m in all.ToArray()) m.Destroy(); all.Clear(); ready = false; Desk.Extra = []; Peek(Stage.On); if (App.Shots) return; App.After("stage", 60, Stage.Sync); Lights.Follow(); Desk.Search(); App.After("tidy", 2000, Names.Sweep); }
    public override void Destroy() { base.Destroy(); desk.Dispose(); foreach (var c in cards) c.Pic?.Dispose(); foreach (var w in widgets) w.pic.Dispose(); }
    /// New pictures have come in.
    public static void Wake() { if (Shown) foreach (var m in all) m.Dirty = true; }

    /// Rows of windows, about where they really are, as large as they fit.
    void Arrange()
    {
        var a = Shell.Area(mon); float x = (a.L - X) / Z + 44, y = (a.T - Y) / Z + 30, w = a.W / Z - 88, h = a.H / Z - 82, best = 0; const float gx = 36, gy = 48; List<Card[]> rows = []; var l = cards.Where(c => !c.Out).OrderBy(c => c.At.Y + c.At.W / 2).ToList(); if (l.Count == 0) return;
        foreach (var c in l) c.Boost = 1.5f - .5f * Math.Min(1, c.At.W / H); float total = l.Sum(c => c.At.Z * c.Boost); // small windows are made smaller by less
        for (int n = 1; n <= l.Count; n++)
        {
            var r = new List<Card[]>(); for (int k = 0, i = 0; k < n && i < l.Count; k++) { var row = new List<Card>(); float sum = 0; for (; i < l.Count; i++) { float cw = l[i].At.Z * l[i].Boost; if (k < n - 1 && row.Count > 0 && Math.Abs(sum + cw - total / n) > Math.Abs(sum - total / n)) break; row.Add(l[i]); sum += cw; } r.Add(row.OrderBy(c => c.At.X + c.At.Z / 2).ToArray()); }
            float s = Math.Min(r.Min(q => (w - (q.Length - 1) * gx) / q.Sum(c => c.At.Z * c.Boost)), (h - (r.Count - 1) * gy) / r.Sum(q => q.Max(c => c.At.W * c.Boost))); if (s > best) { best = s; rows = r; }
        }
        best = Math.Min(best, .74f); float Size(Card c) => Math.Min(best * c.Boost, .92f); y += (h - rows.Sum(q => q.Max(c => c.At.W * Size(c))) - (rows.Count - 1) * gy) / 2;
        foreach (var q in rows) { float high = q.Max(c => c.At.W * Size(c)), at = x + (w - q.Sum(c => c.At.Z * Size(c)) - (q.Length - 1) * gx) / 2; foreach (var c in q) { float s = Size(c); c.To = new(at, y + (high - c.At.W * s) / 2, c.At.Z * s, c.At.W * s); at += c.To.Z + gx; } y += high + gy; }
    }

    protected override void Before()
    {
        if (Desk.Newer(0, ref deskCount) != null || deskCount == -1) { Desk.Paint(desk, X, Y, 1, 0, true); if (deskCount == -1) deskCount = 0; }
        foreach (var c in cards) if (Desk.Newer(c.H, ref c.Count) is { } n) G.Renew(ref c.Pic, n.pic, n.w, n.h);
    }
    protected override void Draw()
    {
        float t = Ease("t", leaving ? 0 : 1, leaving ? .30f : .40f, 1, App.Shots ? 1 : 0); if (leaving && t < .003f) App.Post(End); G.Image(desk, 0, 0, W, H); foreach (var (pic, r) in widgets) G.Image(pic, r.X, r.Y, r.Z, r.W);
        var over = leaving || t < .5f ? null : cards.FindLast(c => !c.Out && Over(c.To.X, c.To.Y, c.To.Z, c.To.W)); if (all.All(m => m.cards.Count == 0)) { float n = G.Wide("No open windows", 17, 600) + 44; G.Box((W - n) / 2, H / 2 - 22, n, 44, 22, Look.Gray(.08f, .74f * t)); G.Text("No open windows", W / 2, H / 2, 17, Look.Gray(1, t), 600, 0); }
        foreach (var c in cards)
        {
            var r = Vector4.Lerp(c.At, c.To, t); float lit = Ease("lit" + c.H, over == c, .14f), a = c.Out ? 1 - t : 1, round = Look.Mix(c.Full ? 0 : 8, 9, t); Span<Vector2> p = [new(r.X, r.Y), new(r.X + r.Z, r.Y), new(r.X + r.Z, r.Y + r.W), new(r.X, r.Y + r.W)];
            if (c.Pic != null) G.Pane(c.Pic.S, p, r.Z, r.W, round, a, .34f, 1, c.Part, Look.Accent, 4 * lit * t, 26, 9); else { G.Box(r.X, r.Y, r.Z, r.W, round, Look.Gray(.16f, a)); if (c.Icon != null) G.Icon(c.Icon, r.X + r.Z / 2 - 32, r.Y + r.W / 2 - 32, 64, .225f, new(0), 0, a); }
            float tell = c.Out ? 0 : Math.Max(lit, one ? 1 : 0) * t; if (tell < .01f) continue; float iw = c.Icon != null ? 24 : 0, w = Math.Min(G.Wide(c.Title, 13, 600), Math.Max(120, r.Z - 40)) + iw + 24, x = Math.Clamp(r.X + (r.Z - w) / 2, 8, W - w - 8), y = r.Y + r.W + 9;
            G.Box(x, y, w, 28, 14, Look.Gray(.08f, .74f * tell)); if (c.Icon != null) G.Icon(c.Icon, x + 10, y + 5, 18, .225f, new(0), 0, tell, false); G.Text(c.Title, x + 11 + iw, y + 13.5f, 13, Look.Gray(1, tell), 600, -1, w - iw - 22);
        }
        if (Up && !leaving) App.Post(() => { if (over == null) Leave(); else Pick(over.H); });
    }
    void Pick(IntPtr h) { if (h == SettingsWindow.Open?.In) SettingsWindow.Toggle(mon); else { Stage.Swap(h); N.SetForegroundWindow(h); } Leave(h); }
}
