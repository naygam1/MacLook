using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Vortice.Mathematics;
namespace MacLook;

/// The bar at the top of a screen.
sealed class Bar : Surface
{
    const int Under0 = 48; public readonly Mon Mon; static bool all; readonly List<(string name, Func<List<MI>> items)> titles = new(); float inkL = 1, inkR = 1; long inkAt, langAt; string clock = "", lang = "", tip; float tipX, tipW; int openAt = -1; bool over; Art face;
    static readonly int layouts = N.GetKeyboardLayoutList(0, null);
    public int Room => Set.I.BarHide ? 0 : (int)MathF.Round(Set.I.BarSize * Z);
    public Bar(Mon m) : base(m, 0, 0, m.Wd, 40 + Under0, true) { Mon = m; Kick("gone", 0); Reload(); Titles(); clock = Now(); }
    public void Reload() { face = Art.Get(256, Dock.OwnIcon("Menu Bar"), Skin.Pic(Skin.I.Logo), Dock.Asset("Face")); Dirty = true; }
    public override float Sigma => 12; public override bool Live => Set.I.BarBack > 0 || over; // without a background there is only glass while a label shows
    public override RECT GlassZone => new() { L = X, T = Y, R = X + PW, B = SY(Set.I.BarSize) };
    public void Claim() { if (Set.I.BarHide) { Release(); return; } var r = Mon.R; r.B = r.T + Room; Reserve(1, r); }
    public void Recheck() => inkAt = 0;
    public void Front() { Titles(); langAt = 0; Dirty = true; }

    static string Now()
    {
        var o = Set.I; string f = (o.Weekday ? "ddd " : "") + (o.Date ? "MMM d" : ""); f = f.Trim(); return ((f == "" ? "" : DateTime.Now.ToString(f == "ddd" ? "ddd" : f, CultureInfo.InvariantCulture) + "  ") + DateTime.Now.ToString((o.H24 ? "HH:mm" : "h:mm") + (o.Seconds ? ":ss" : "") + (o.H24 ? "" : " tt"), CultureInfo.InvariantCulture));
    }
    public void Tick()
    {
        var c = Now(); if (c != clock || Film.On) { clock = c; Dirty = true; } long now = Environment.TickCount64;
        if (Set.I.Lang && layouts > 1 && now > langAt) { langAt = now + 700; var id = (int)(N.GetKeyboardLayout(N.GetWindowThreadProcessId(N.GetForegroundWindow(), out _)) & 0xFFFF); string l = lang; try { l = new CultureInfo(id).TwoLetterISOLanguageName.ToUpperInvariant(); } catch (CultureNotFoundException) { } if (l != lang) { lang = l; Dirty = true; } }
        if (now > inkAt && !App.Moving) Ink();
    }
    /// Black or white text, whichever can be read on the desktop picture.
    void Ink()
    {
        inkAt = Environment.TickCount64 + 2000; float h = Set.I.BarSize, l0 = inkL, r0 = inkR; float Pick(float old, float x, float w) { float l = Desk.Luma(SX(x), Y, w * Z, h * Z); if (Set.I.BarBack == 2) l = l * .45f + (Look.Dark ? .06f : .52f); return old > .5f ? l > .62f ? 0 : 1 : l < .50f ? 1 : 0; }
        inkL = Pick(inkL, 0, Math.Min(W / 2, 420)); inkR = Pick(inkR, W - Math.Min(W / 2, 360), Math.Min(W / 2, 360)); if (l0 != inkL || r0 != inkR) Dirty = true;
    }

    protected override void Draw()
    {
        var o = Set.I; float h = o.BarSize; over = MX > -9000; bool inside = over || Menu.Owner == this; float gone = Ease("gone", o.BarHide && !inside ? 1 : 0, .36f), top = -(h + 6) * gone, y = h / 2 + top; if (Down) Pop.Down(); if (inkAt == 0) Ink();
        float il = Ease("inkL", inkL, .5f), ir = Ease("inkR", inkR, .5f); var pen = Look.Gray(il, .95f); // the picture under the bar is blurred, and a little darker or lighter than the text needs
        if (o.BarBack == 1) G.Glass(-20, top - 20, W + 40, h + 21, 0, new(new(1 - (il + ir) / 2), .20f, 1, 0, 0, 1.1f, 0, 0, 1, 11)); else if (o.BarBack == 2) G.Glass(-20, top - 20, W + 40, h + 20, 0, Look.Panel with { Bezel = 1, Bend = 0, Rim = 0, Shadow = .10f, TintA = Look.Panel.TintA * .62f });
        if (Menu.Owner != this) openAt = -1; float x = 10;

        // the round buttons of the window in front, if it leaves no room for them above it
        float lights = Ease("lights", Lights.InBar is { } s && s.Equals(Mon.R), .30f); if (lights > .01f) { G.Alpha = lights; int hit = Buttons(x + 12, y, Lights.Works); G.Alpha = 1; Lights.Do(hit); x += 66 * lights; }

        // left: the logo, the app in front and its menus
        for (int i = 0; i < titles.Count; i++)
        {
            var (name, _) = titles[i]; int weight = i == 1 ? 700 : 500; float w = i == 0 ? 34 : G.Wide(name, 13, weight) + 20; bool hot = Over(x, 0, w, h); float a = Ease("t" + i, openAt == i, .14f); if (a > .01f) G.Box(x, y - 11.5f, w, 23, 11.5f, pen.At(.17f * a));
            if (i == 0) { G.Icon(face, x + 7, y - 10, 20, .5f, new(0), 0, 1, false); G.Circle(x + 17, y, 10.6f, pen, 1.2f); } else G.Text(name, x + w / 2, y - .5f, 13, pen, weight, 0);
            if (hot && (Down || (openAt >= 0 && openAt != i))) { int n = i; float at = x; bool down = Down; openAt = i; App.Post(() => OpenMenu(n, at, down)); }
            x += w;
        }

        // right: clock, control center, search, language, the apps next to the clock
        pen = Look.Gray(ir, .95f); float r = W - 8; string newTip = null;
        bool Part(string id, float w, bool lit, out float mid) { r -= w; mid = r + w / 2; float a = Ease(id, lit ? 1 : Over(r, 0, w, h) ? .45f : 0, .16f); if (a > .01f) G.Box(r, y - 11.5f, w, 23, 11.5f, pen.At(.17f * a)); return Click(id, r, 0, w, h); }
        if (Part("clock", G.Wide(clock, 13, 500) + 16, Pop.Cur?.Id == "clock", out float m)) App.Post(() => Pop.Toggle("clock", () => new ClockPanel(Mon)));
        G.Text(clock, m, y - .5f, 13, pen, 500, 0);
        if (o.Center) { if (Part("center", 32, Pop.Cur?.Id == "center", out m)) App.Post(() => Pop.Toggle("center", () => new Center(Mon))); G.Ring(m - 8, y - 7, 16, 6.4f, 3.2f, pen, 1.2f); G.Dot(m + 4.7f, y - 3.8f, 1.9f, pen); G.Box(m - 8, y + .6f, 16, 6.4f, 3.2f, pen); G.Dot(m - 4.7f, y + 3.8f, 1.9f, pen.R > .5f ? Look.Gray(0, .75f) : Look.Gray(1)); }
        if (o.Search) { if (Part("search", 30, Pop.Cur?.Id == "search", out m)) App.Post(() => Pop.Toggle("search", () => new AppsPanel(Mon, false))); G.Sym("search", m, y, 15.5f, pen); }
        if (Ears.Any) { bool cam = Ears.Camera.Count > 0; if (Part("ears", 38, false, out m)) App.Post(() => Pop.Toggle("center", () => new Center(Mon))); float pop = Ease("earsin", 1, .34f, .7f, 0); G.Box(m - 15 * pop, y - 9.5f * pop, 30 * pop, 19 * pop, 9.5f * pop, cam ? Look.C(0x30D158) : Look.C(0xFF9F0A)); G.Sym(cam ? "videocam_fill" : "mic_fill", m, y, 12.5f * pop, Look.Gray(1)); if (Over(r, 0, 38, h)) { newTip = string.Join(", ", Ears.Mic.Concat(Ears.Camera).Distinct()); tipX = m; } } else Kick("earsin", 0);
        if (o.Lang && layouts > 1 && lang != "") { if (Part("lang", 34, false, out m)) App.Post(() => { N.Keys(0x5B, 0x20); langAt = 0; }); float w = 24; G.Ring(m - w / 2, y - 8, w, 16, 4.5f, pen, 1.2f); G.Text(lang, m, y - .3f, 10, pen, 700, 0); }
        if (Film.On && !(Set.I.IsleFilm && Mon.Primary && Island.At != null)) { float w = G.Wide("0:00:00"[..Film.Time.Length], 12, 600) + 32; if (Part("film", w + 8, false, out m)) App.Post(Film.Stop); G.Box(m - w / 2, y - 10, w, 20, 10, Look.C(0xFF3B30)); G.Box(m - w / 2 + 9, y - 4, 8, 8, 2, Look.Gray(1)); G.Text(Film.Time, m - w / 2 + 23, y - .3f, 12, Look.Gray(1), 600); }
        var icons = Tray.Shown.ToList(); float open = Ease("all", all || o.AllTray ? 1 : 0, .42f, .88f);
        if (icons.Count > 0 && !o.AllTray) { if (Part("more", 28, false, out m)) { all = !all; if (all) Tray.Look(); foreach (var b in Shell.Bars) b.Dirty = true; } Sym("all", all ? "chevron_right_2" : "chevron_left_2", m, y, 13, pen); }
        if (open > .01f) for (int i = icons.Count - 1; i >= 0; i--)
            {
                var t = icons[i]; float k = Math.Clamp(open * (1 + .5f * i / icons.Count) - .5f * i / icons.Count, 0, 1.1f), w = 27 * k; r -= w; m = r + w / 2; if (k < .4f) { t.X = -9999; continue; } float a = Math.Clamp(k * 1.6f - .6f, 0, 1); bool hot = Over(r, 0, w, h) && open > .95f;
                float lit = Ease("i" + t.Wnd + "." + t.Id, hot, .14f); if (lit > .01f) G.Box(r, y - 11.5f, w, 23, 8, pen.At(.10f * lit)); float q = 16f / Math.Max(t.Pic.W, t.Pic.H), iw = t.Pic.W * q, ih = t.Pic.H * q; G.Image(t.Pic, MathF.Round(m - iw / 2), MathF.Round(y - ih / 2), iw, ih, a, t.Plain ? pen : null); if (over || Mon.Primary) { t.X = SX(m - 8); t.Y = SY(6); }
                if (hot) { newTip = t.Tip; tipX = m; N.GetCursorPos(out var c); if (Click("tray" + t.Wnd + t.Id, r, 0, w, h)) App.Post(() => t.Click(false, c.X, c.Y)); if (RUp) App.Post(() => t.Click(true, c.X, c.Y)); }
            }
        if (!string.IsNullOrEmpty(newTip)) tip = newTip; float show = Ease("tip", !string.IsNullOrEmpty(newTip) && !Held, .16f); if (show > .01f && tip != null && Scene.Full != null) { tipW = Math.Min(G.Wide(tip, 12, 500), 320) + 20; float tx = Math.Clamp(tipX - tipW / 2, 6, W - tipW - 6); G.Glass(tx, h + 5, tipW, 25, 8, Look.Label, show); G.Text(tip, tx + 10, h + 17.5f, 12, Look.Ink.At(show), 500, -1, 322); }
        Zone(0, 0, W, gone > .5f ? 2 : h);
    }

    // ---- menus ----
    void OpenMenu(int i, float x, bool click)
    {
        if (i >= titles.Count) return; var id = "bar" + i; if (click ? !Pop.Wanted(id) : Menu.Owner != this) { openAt = -1; Dirty = true; return; } Menu.Open(this, id, titles[i].items(), SX(x), SY(Set.I.BarSize + 3), 1); openAt = i; Dirty = true;
    }
    static void Press(params ushort[] k) => App.After("keys", 60, () => N.Keys(k)); // the app needs a moment to get the keyboard back

    void Titles()
    {
        var f = Shell.Front; bool finder = Shell.Finder(f); string name = Shell.NameOf(f); titles.Clear(); titles.Add(("", Logo)); titles.Add((name, () => AppMenu(f, finder, name))); if (!Set.I.Titles || f?.Exe == "" || f != null && Games.Is(f.H)) return;
        titles.Add(("File", () => { var l = new List<MI>(); if (finder) l.Add(new("New Finder Window", () => N.Open("explorer.exe"))); else if (!Set.I.Alone.Contains(f.Exe)) l.Add(new("New Window", () => Dock.Another(Dock.Match(f)?.Launch ?? f.Exe, f.Exe))); if (f != null) { if (l.Count > 0) l.Add(null); l.Add(new("Close Window", () => N.PostMessageW(f.H, 0x10, 0, 0))); } return l; }));
        titles.Add(("Edit", () => [new("Undo", () => Press(0x11, 0x5A), "⌃Z"), new("Redo", () => Press(0x11, 0x59), "⌃Y"), null, new("Cut", () => Press(0x11, 0x58), "⌃X"), new("Copy", () => Press(0x11, 0x43), "⌃C"), new("Paste", () => Press(0x11, 0x56), "⌃V"), new("Select All", () => Press(0x11, 0x41), "⌃A")]));
        if (finder) titles.Add(("Go", () => [Go("Home", "shell:Profile"), Go("Desktop", "shell:Desktop"), Go("Documents", "shell:Personal"), Go("Downloads", "shell:Downloads"), Go("Pictures", "shell:My Pictures"), Go("Music", "shell:My Music"), Go("Movies", "shell:My Video"), null, Go("Computer", "shell:MyComputerFolder"), Go("Trash", "shell:RecycleBinFolder")]));
        if (f != null) titles.Add(("Window", () => Windows(f)));
    }
    static MI Go(string name, string where) => new(name, () => N.Open("explorer.exe", where));
    internal static List<MI> Logo() => [new("System Settings…", () => SettingsWindow.Toggle(Shell.Dock.Screen, 0, true)), null, new("Sleep", () => SetSuspendState(false, false, false)), new("Restart…", () => Ask.Show("Restart your computer now?", "Anything you haven’t saved will be lost.", "Restart", () => Power("/r /t 0"))), new("Shut Down…", () => Ask.Show("Shut down your computer now?", "Anything you haven’t saved will be lost.", "Shut Down", () => Power("/s /hybrid /t 0"))), null, new("Lock Screen", () => N.LockWorkStation()), new("Log Out…", () => Ask.Show("Log out now?", "Your apps will be closed.", "Log Out", () => Power("/l")))];
    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    static void Power(string how) => Process.Start(new ProcessStartInfo("shutdown.exe", how) { CreateNoWindow = true });

    static List<MI> AppMenu(Win f, bool finder, string name)
    {
        if (f?.Exe == "") return [new("Quit " + name, () => SettingsWindow.Open?.Close())]; var all = N.Windows(); List<Win> Same() => N.Windows().Where(w => f != null && w.Exe == f.Exe).ToList(); var l = new List<MI>();
        if (f != null) l.Add(new("Hide " + name, () => Same().ForEach(w => Lids.Down(w.H)))); l.Add(new("Hide Others", () => N.Windows().Where(w => w.Exe != f?.Exe).ToList().ForEach(w => Lids.Down(w.H)), On: all.Any(w => w.Exe != f?.Exe && !N.IsIconic(w.H)))); l.Add(new("Show All", () => { foreach (var w in N.Windows().AsEnumerable().Reverse()) if (N.IsIconic(w.H)) N.ShowWindowAsync(w.H, 9); }, On: all.Any(w => N.IsIconic(w.H))));
        if (finder) { l.Add(null); l.Add(new("Edit Widgets…", Board.Edit)); l.Add(new("Empty Trash…", () => N.SHEmptyRecycleBinW(0, null, 0), On: N.TrashFull())); } else { l.Add(null); l.Add(new("Quit " + name, () => Same().ForEach(w => N.PostMessageW(w.H, 0x10, 0, 0)))); }
        return l;
    }
    static List<MI> Windows(Win f)
    {
        void Put(float l, float t, float r, float b)
        {
            if (N.IsZoomed(f.H)) N.ShowWindow(f.H, 9); N.GetWindowRect(f.H, out var w); var v = N.Frame(f.H); var a = N.Monitors().OrderByDescending(m => Math.Max(0, Math.Min(m.R.R, v.R) - Math.Max(m.R.L, v.L)) * (long)Math.Max(0, Math.Min(m.R.B, v.B) - Math.Max(m.R.T, v.T))).First().Work; int L = a.L + (int)(a.W * l), T = a.T + (int)(a.H * t), R = a.L + (int)(a.W * r), B = a.T + (int)(a.H * b);
            L -= v.L - w.L; T -= v.T - w.T; R += w.R - v.R; B += w.B - v.B; N.SetWindowPos(f.H, 0, L, T, R - L, B - T, 0x4014); // Windows keeps an invisible border around windows; this makes up for it
        }
        long can = N.GetWindowLongPtrW(f.H, -16); bool size = (can & 0x50000) != 0; // a window says itself whether it can be made small, large or another size
        var l = new List<MI> { new("Minimize", () => Lids.Down(f.H), On: (can & 0x20000) != 0), new("Zoom", () => N.ShowWindowAsync(f.H, N.IsZoomed(f.H) ? 9 : 3), On: (can & 0x10000) != 0), null, new("Left Half", () => Put(0, 0, .5f, 1), On: size), new("Right Half", () => Put(.5f, 0, 1, 1), On: size), new("Top Half", () => Put(0, 0, 1, .5f), On: size), new("Bottom Half", () => Put(0, .5f, 1, 1), On: size), null, new("Mission Control", () => Mission.Toggle(), Set.I.KeyMission ? "⌃↑" : ""), new("App Windows", Mission.Front, Set.I.KeyApp ? "⌃↓" : ""), null };
        foreach (var w in N.Windows().Where(w => w.Exe == f.Exe).Take(12)) l.Add(new(w.Title, () => Dock.Raise(w.H), Tick: w.H == f.H)); if (l[^1] == null) l.RemoveAt(l.Count - 1); return l;
    }
}

/// A question in the middle of the screen, for things that cannot be undone.
sealed class Ask : Pop
{
    const int Pad = 40, Wd = 264, Hg = 158; readonly string title, text, yes; readonly Action act;
    Ask(Mon m, string title, string text, string yes, Action act) : base("ask", m, (m.Wd - Wd) / 2 - Pad, m.Hg / 3 - Pad, Wd + 2 * Pad, Hg + 2 * Pad) { this.title = title; this.text = text; this.yes = yes; this.act = act; Zone(Pad, Pad, Pad + Wd, Pad + Hg); }
    public static void Show(string title, string text, string yes, Action act) => new Ask(N.Monitors().First(m => m.Primary), title, text, yes, act).Open();
    protected override void Body()
    {
        G.Zoom(.9f + .1f * Seen, Pad + Wd / 2f, Pad + Hg / 2f); G.Glass(Pad, Pad, Wd, Hg, 26, Look.Panel); G.Text(title, Pad + 20, Pad + 32, 14, Look.Ink, 700, -1, Wd - 30); G.Text(text, Pad + 20, Pad + 58, 12.5f, Look.Soft, 400, -1, Wd - 30); float w = (Wd - 40) / 2f, y = Pad + Hg - 48;
        if (Button("no", Pad + 16, y, w, "Cancel", false)) Back(); if (Button("yes", Pad + 24 + w, y, w, yes, true)) Go();
    }
    bool Button(string id, float x, float y, float w, string s, bool main) { bool r = Click(id, x, y, w, 32); float p = Ease(id, Active == id && Over(x, y, w, 32), .12f); G.Box(x, y, w, 32, 16, main ? Look.Accent : Look.Fill(1.4f)); if (p > .01f) G.Box(x, y, w, 32, 16, Look.Gray(0, .16f * p)); G.Text(s, x + w / 2, y + 16, 13, main ? Look.Gray(1) : Look.Ink, 600, 0); return r; }
    void Go() { Close(); App.Post(act); }
    protected override void Key(int k) { if (k == 13) Go(); else base.Key(k); }
}
