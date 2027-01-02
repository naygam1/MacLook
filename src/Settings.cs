using System.Numerics;
using Vortice.Mathematics;
namespace MacLook;

/// The settings window. Everything in it changes the dock, the bars and the panels at once.
sealed partial class SettingsWindow : Surface
{
    public static SettingsWindow Open; const int Pad = 44, Wd = 790, Hg = 640, Side = 212, CW = 512; const float X0 = Pad + Side + 30, Top = Pad + 56; static readonly (string name, string icon)[] pages = [("Appearance", "paintbrush_fill"), ("Themes", "wand_stars"), ("Dock", "rectangle_dock"), ("Menu Bar", "macwindow"), ("Island", "capsule_fill"), ("Icons", "app_fill"), ("Widgets", "square_grid_2x2_fill"), ("Mission Control", "rectangle_3_offgrid"), ("Stage Manager", "sidebar_left"), ("Control Center", "slider_horizontal_3"), ("General", "gear_alt_fill")];
    static readonly uint[] tints = [0x007AFF, 0x5E5CE6, 0xAF52DE, 0xFF2D55, 0xFF3B30, 0xFF9500, 0xFFCC00, 0x34C759, 0x30B0C7, 0x8E8E93];
    int page, shown = -1; readonly Mon mon; float scroll, tall, cy; bool closing, hiding, reset; string edit = "", app = "Finder"; int ask; bool got; Action<int> heard; POINT grab; bool moving; static (bool focus, bool mic, bool pick) can = (true, true, true); (float x, float y, float w, float h) view; Art face;

    /// The pages, for the search.
    public static List<Entry> Pages(Mon m) => pages.Select((p, i) => new Entry { Name = p.name, Sym = p.icon, Say = "System Settings", Group = 1, Act = () => Toggle(m, i, true) }).ToList();
    public static int Count => pages.Length;
    public static void Toggle(Mon m, string page) => Toggle(m, Array.FindIndex(pages, p => p.name == page), true);
    /// Opens the window, or brings it back to the front.
    public static void Toggle(Mon m, int page = -1, bool stay = false)
    {
        if (Open == null) { Open = new SettingsWindow(m); Open.Kick("seen", 0); } if (page >= 0) Open.page = page; if (Genie.Up(Open.In)) return; Open.hiding = false; Open.Dirty = true; Open.Show(true); if (!App.Shots) { N.ShowWindow(Open.In, 5); N.SetForegroundWindow(Open.In); Desk.Search(); } Shell.Dock?.Refresh();
    }
    SettingsWindow(Mon m) : base(m, (m.Wd - Wd) / 2 - Pad, (m.Hg - Hg) / 2 - 30 - Pad, Wd + 2 * Pad, Hg + 2 * Pad, true, false, true, "System Settings") { mon = m; Zone(Pad, Pad, Pad + Wd, Pad + Hg); Faces(); }
    void Faces() => face = Art.Get(256, Dock.OwnIcon("Menu Bar"), Skin.Pic(Skin.I.Logo), Dock.Asset("Face"));
    /// The window itself, without its shadow.
    public RECT Inner => new() { L = SX(Pad), T = SY(Pad), R = SX(Pad + Wd), B = SY(Pad + Hg) };
    public override void Destroy() { base.Destroy(); Leave0(); Open = null; Shell.Own(null); Shell.Dock?.Refresh(); }
    public override void Close() { closing = true; Dirty = true; }
    protected override void Focus(bool on) { if (on) Shell.Own(this); else Ask(0); }
    protected override void Key(int k) { if (k == 27) Close(); }
    /// New keys are being chosen for a shortcut; until then every key comes here.
    public bool Asking => ask != 0;
    void Ask(int id) { if (ask == id) return; ask = id; got = false; HotKeys.Update(); Dirty = true; }
    protected override IntPtr? Message(uint m, IntPtr w, IntPtr l)
    {
        if (m == 0x106) return 0; if (m == 0x201) Ask(0); if (ask == 0 || m is not (0x100 or 0x101 or 0x104 or 0x105)) return base.Message(m, w, l); // 0x106: Windows would beep for Alt and a letter
        if (m is 0x101 or 0x105) { if (got) Ask(0); return 0; } // not before the keys are let go, or holding them would open something at once
        int k = HotKeys.With((int)w); if (k != 0) { heard(k); got = true; Set.Changed(); } else if (w == 27) Ask(0); return 0;
    }

    // ---- frame ----
    protected override void Draw()
    {
        bool away = closing || hiding; float s = Ease("seen", away ? 0 : 1, away ? .18f : .34f, away ? 1 : .86f, App.Shots ? 1 : 0); if (away && s < .02f) { if (closing) App.Post(Destroy); else App.Post(() => { if (hiding) Show(false); }); return; }
        if (shown != page) { Leave0(); shown = page; scroll = 0; Kick("scroll", 0); Kick("page", 0); edit = ""; Task.Run(() => { var c = (Hw.Quiet != null, Hw.HasMic, Hw.Speakers().Count > 1); App.Post(() => { can = c; Dirty = true; }); }); } G.Alpha = Math.Clamp(s * 1.4f, 0, 1); G.Zoom(.94f + .06f * s, Pad + Wd / 2f, Pad + Hg / 2f); bool dark = Look.Dark;
        G.Glass(Pad, Pad, Wd, Hg, 26, new(Look.Base(dark ? .115f : .965f), 1, 8, 0, 0, 1, dark ? .30f : .5f, .50f)); G.Glass(Pad + 8, Pad + 8, Side, Hg - 16, 19, Look.Panel with { Shadow = .10f, TintA = MathF.Max(.62f, Look.Panel.TintA) }); Move0();

        for (int i = 0; i < pages.Length; i++)
        {
            float y = Pad + 62 + i * 34, x = Pad + 18; bool on = page == i; float a = Ease("p" + i, on, .16f); if (a > .01f) G.Box(x, y, Side - 20, 32, 10, Look.Accent.At(a)); var c = on ? Look.Gray(1) : Look.Ink; if (!on) G.Box(x + 7, y + 6, 20, 20, 5.5f, Look.Fill(1.3f)); G.Sym(pages[i].icon, x + 17, y + 16, 14, c); G.Text(pages[i].name, x + 36, y + 15.5f, 13, c, 500); if (Down && Over(x, y, Side - 20, 32)) { page = i; Dirty = true; }
        }
        G.Text(pages[page].name, X0 + 4, Pad + 32, 16, Look.Ink, 700);

        float h = Hg - 56 - 4, most = Math.Max(0, tall - h + 18); if (Over(X0 - 20, Top, CW + 40, h)) scroll -= Wheel * 90; scroll = Math.Clamp(scroll, 0, most); float at = Ease("scroll", scroll, .20f), inn = Ease("page", 1, .30f), all = G.Alpha; G.Alpha = all * inn; G.Clip(new(X0 - 16, Top, CW + 32, h)); cy = Top + 4 - at; float from = cy; var old = view; view = default;
        if (!Over(X0 - 16, Top, CW + 32, h) && Active == null) { float mx = MX, my = MY; MX = MY = -9999; Page(); MX = mx; MY = my; } else Page(); tall = cy - from; G.Clip(null); G.Alpha = all; if (old != view) { Scene.Again(); Dirty = true; }
        if (most > 0) { float bh = Math.Max(36, h * h / (h + most)); G.Box(Pad + Wd - 11, Top + (h - 16 - bh) * at / most, 5, bh, 2.5f, Look.Soft.At(.30f)); }
    }
    /// The three round buttons, and dragging the window by its top.
    void Move0()
    {
        bool near = Over(Pad + 16, Pad + 14, 66, 32); int hit = Buttons(Pad + 28, Pad + 30, 3); if (hit >= 0) Dirty = true; if (hit == 0) closing = true; else if (hit == 1) App.Post(() => { if (!Genie.Own(this, () => Toggle(mon))) hiding = Dirty = true; });
        if (Down && MY < Top && MY > Pad && !near || Down && MX < Pad + Side && MY > Pad + 62 + pages.Length * 34) { N.GetCursorPos(out grab); grab.X -= X; grab.Y -= Y; moving = true; }
        if (moving && Held) { N.GetCursorPos(out var c); int x = c.X - grab.X, y1 = Math.Max(c.Y - grab.Y, mon.Work.T - (int)(Pad * Z)); if (x != X || y1 != Y) Move(x, y1); } if (!Held) moving = false;
    }
    /// The desktop picture for the glass preview.
    public override void Under(Tex t) { if (view.w > 0) Desk.Wall(t, view.x * Z + Mg, view.y * Z + Mg, view.w * Z, view.h * Z, mon.R); }

    // ---- building blocks ----
    readonly record struct Row(float H, Action<float> Draw);
    void Head(string s) { G.Text(s, X0 + 6, cy + 12, 13, Look.Ink, 600); cy += 30; }
    void Card(params Row[] rows)
    {
        rows = rows.Where(r => r.Draw != null).ToArray(); float h = rows.Sum(r => r.H); G.Box(X0, cy, CW, h, 14, Look.Dark ? Look.Gray(1, .055f) : Look.Gray(0, .035f)); float y = cy; for (int i = 0; i < rows.Length; i++) { if (i > 0) G.Box(X0 + 14, y, CW - 28, 1, 0, Look.Line.At(Look.Line.A * .75f)); if (y < Pad + Hg && y + rows[i].H > Top) rows[i].Draw(y); y += rows[i].H; } cy = y + 20;
    }
    void Say(float y, string s, string sub = null) { if (sub == null) G.Text(s, X0 + 14, y + 20, 13, Look.Ink, 400); else { G.Text(s, X0 + 14, y + 17, 13, Look.Ink, 400); G.Text(sub, X0 + 14, y + 34, 11.5f, Look.Soft, 400, -1, CW - 90); } }
    Row On(string s, bool v, Action<bool> set, string sub = null, bool place = false) => new(sub == null ? 40 : 50, y => { Say(y, s, sub); if (Switch("on" + s, X0 + CW - 52, y + (sub == null ? 20 : 25), v)) { set(!v); Set.Changed(place); } });
    Row Slide(string s, float v, float lo, float hi, Action<float> set, string a = null, string b = null, bool place = false) => new(a == null ? 42 : 54, y =>
    {
        Say(y, s); float n = Math.Clamp((v - lo) / (hi - lo), 0, 1), x = X0 + CW - 268, w = 254; if (Slider("sl" + s, x, y + 21, w, ref n)) { set(lo + n * (hi - lo)); Set.Changed(place); } if (a != null) { G.Text(a, x + 4, y + 41, 10.5f, Look.Soft); G.Text(b, x + w - 4, y + 41, 10.5f, Look.Soft, 400, 1); }
    });
    Row Choice(string s, string[] names, int v, Action<int> set, bool place = false) => new(44, y => { Say(y + 2, s); float w = names.Sum(n => G.Wide(n, 12.5f, 500) + 26); int n = v; if (Pick("ch" + s, X0 + CW - w - 12, y + 22, w, names, ref n)) { set(n); Set.Changed(place); } });
    /// A shortcut: a switch, and a button that waits for other keys.
    Row Keys(int id, string s, string sub, bool v, Action<bool> set, int keys, Action<int> put)
    {
        bool me = ask == id; var on = On(s, v, b => { set(b); HotKeys.Update(); }, me ? "With Ctrl, Alt or Win. Esc to cancel" : HotKeys.Taken.Contains(id) ? "These keys are taken already" : sub);
        return on with { Draw = y => { on.Draw(y); if (Push("keys" + id, X0 + CW - 222, y + 25, 158, me && !got ? "Press the new keys" : HotKeys.Name(keys), me)) { heard = k => { put(k); set(true); }; Ask(id); } } };
    }
    /// One of many: a button that opens a list.
    Row Drop(string s, string[] names, int v, Action<int> set) => new(40, y =>
    {
        Say(y, s); float w = 178, x = X0 + CW - w - 12; bool lit = Over(x, y + 7, w, 26) || Menu.Owner == this && Pop.Cur.Id == "drop" + s; G.Box(x, y + 7, w, 26, 8, Look.Fill(lit ? 1.7f : 1.1f)); G.Text(names[v], x + 11, y + 19.5f, 12.5f, Look.Ink, 500, -1, w - 34); G.Sym("chevron_up_chevron_down", x + w - 13, y + 20, 12, Look.Soft);
        if (Click("drop" + s, x, y + 7, w, 26)) { int ax = SX(x), ay = SY(y + 36); App.Post(() => Pop.Toggle("drop" + s, () => Menu.Make(this, "drop" + s, names.Select((n, i) => new MI(n, () => { set(i); Set.Changed(); }, Tick: i == v)).ToList(), ax, ay, 1))); }
    });
    bool Pick(string id, float x, float y, float w, string[] names, ref int v)
    {
        G.Box(x, y - 13, w, 26, 13, Look.Fill(1.1f)); float px = x, sx = 0, sw = 0; bool hit = false; for (int i = 0; i < names.Length; i++) { float iw = G.Wide(names[i], 12.5f, 500) + 26; if (i == v) { sx = px; sw = iw; } px += iw; }
        float ax = Ease(id + "x", sx - x, .26f, .86f) + x, aw = Ease(id + "w", sw, .26f, .86f); G.Box(ax + 1.5f, y - 11.5f, aw - 3, 23, 11.5f, Look.Accent); px = x; for (int i = 0; i < names.Length; i++) { float iw = G.Wide(names[i], 12.5f, 500) + 26; G.Text(names[i], px + iw / 2, y - .5f, 12.5f, i == v ? Look.Gray(1) : Look.Ink, 500, 0); if (Click(id + i, px, y - 13, iw, 26) && v != i) { v = i; hit = true; } px += iw; } return hit;
    }
    /// A line of colours; the rainbow one opens two bars for any other colour. none = there may be no colour at all.
    Row Colors(string s, uint v, uint[] list, Action<uint> set, bool none = false)
    {
        bool own = edit == s; return new(own ? 104 : 42, y =>
        {
            Say(y, s); float x = X0 + CW - 24; bool other = v != 0 && !list.Contains(v) || own; if (Click("own" + s, x - 11, y + 10, 22, 22)) { edit = own ? "" : s; Dirty = true; } for (int i = 0; i < 24; i++) { float a = i * MathF.PI / 12; G.Line(x, y + 21, x + MathF.Cos(a) * 9, y + 21 + MathF.Sin(a) * 9, Hue(i / 24f, .5f), 3.2f); } if (other) G.Circle(x, y + 21, 11.4f, Look.Ink, 1.6f);
            for (int i = list.Length - 1; i >= 0; i--) { x -= 25; G.Dot(x, y + 21, 9, Look.C(list[i])); if (v == list[i]) G.Circle(x, y + 21, 11.4f, Look.Ink, 1.6f); if (Click("c" + s + i, x - 12, y + 9, 24, 24)) { edit = ""; set(list[i]); Set.Changed(); } }
            if (none) { x -= 25; G.Circle(x, y + 21, 8.5f, Look.Soft, 1.4f); G.Line(x - 6, y + 27, x + 6, y + 15, Look.C(0xFF453A), 1.6f); if (v == 0) G.Circle(x, y + 21, 11.4f, Look.Ink, 1.6f); if (Click("n" + s, x - 12, y + 9, 24, 24)) { edit = ""; set(0); Set.Changed(); } }
            if (!own) return; var (h, l) = Hsl(v == 0 ? 0x3478F6 : v); float bx = X0 + 24, bw = CW - 48; bool to = Bar("hue" + s, bx, y + 58, bw, ref h, t => Hue(t, .5f)); to |= Bar("lum" + s, bx, y + 84, bw, ref l, t => Hue(h, t)); if (to) { var c = Hue(h, l); set(Math.Max(1, (uint)(c.R * 255) << 16 | (uint)(c.G * 255) << 8 | (uint)(c.B * 255))); Set.Changed(); }
        });
    }
    bool Bar(string id, float x, float y, float w, ref float v, Func<float, Color4> col)
    {
        G.Dot(x, y, 7, col(0)); G.Dot(x + w, y, 7, col(1)); for (int i = 0; i < 80; i++) G.Box(x + w * i / 80, y - 7, w / 80 + .8f, 14, 0, col(i / 79f)); bool hit = false; if (Drag(id, x - 8, y - 11, w + 16, 22)) { float n = Math.Clamp((MX - x) / w, 0, 1); hit = n != v; v = n; } G.Dot(x + w * v, y, 9.5f, Look.Gray(1)); G.Dot(x + w * v, y, 7, col(v)); return hit;
    }
    /// hue 0 to 1; light 0 = black, .5 = the pure colour, 1 = white
    static Color4 Hue(float h, float l) { float F(float n) { float k = (n + h * 12) % 12; return l - Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)); } return new(F(0), F(8), F(4)); }
    static (float h, float l) Hsl(uint c) { var v = Look.Rgb(c); float a = Math.Max(v.X, Math.Max(v.Y, v.Z)), b = Math.Min(v.X, Math.Min(v.Y, v.Z)), d = a - b; if (d < .001f) return (0, a); float h = a == v.X ? (v.Y - v.Z) / d + 6 : a == v.Y ? (v.Z - v.X) / d + 2 : (v.X - v.Y) / d + 4; return (h % 6 / 6, (a + b) / 2); }
    void Chosen(float x, float y, float w, float h, float r, bool on, string s) { if (on) G.Ring(x - 4, y - 4, w + 8, h + 8, r + 4, Look.Accent, 2.4f); G.Text(s, x + w / 2, y + h + 17, 12, on ? Look.Ink : Look.Soft, on ? 600 : 400, 0); }

    // ---- pages ----
    void Page() { switch (pages[page].name) { case "Appearance": Appearance(); break; case "Themes": ThemePage(); break; case "Dock": DockPage(); break; case "Menu Bar": BarPage(); break; case "Island": IslandPage(); break; case "Icons": Icons(); break; case "Widgets": WidgetPage(); break; case "Mission Control": MissionPage(); break; case "Stage Manager": StagePage(); break; case "Control Center": CenterPage(); break; default: General(); break; } }

    void Appearance()
    {
        var o = Set.I; Card(new Row(118, y =>
        {
            int now = o.AutoDark ? 2 : Look.Dark ? 1 : 0; string[] n = ["Light", "Dark", "Auto"]; for (int i = 0; i < 3; i++)
            {
                float x = X0 + 76 + i * 130, w = 100, h = 64, t = y + 18; void Mini(bool d, float l, float cw) { G.Clip(new(l, Math.Max(t, Top), cw, Math.Max(0, Math.Min(h, t + h - Top)))); G.Box(x, t, w, h, 9, Look.C(d ? 0x1D3557u : 0x9CCBFFu)); G.Box(x + 14, t + 14, 72, 60, 6, Look.C(d ? 0x2A2A2Eu : 0xFFFFFFu)); G.Dot(x + 21, t + 21, 2, Look.C(0xFF5F57)); G.Dot(x + 28, t + 21, 2, Look.C(0xFEBC2E)); G.Dot(x + 35, t + 21, 2, Look.C(0x28C840)); G.Box(x + 20, t + 32, 60, 5, 2.5f, Look.Accent); G.Box(x + 20, t + 42, 44, 5, 2.5f, Look.Gray(d ? 1 : 0, .16f)); }
                if (i < 2) Mini(i == 1, x, w); else { Mini(false, x, w / 2); Mini(true, x + w / 2, w / 2); } G.Clip(new(X0 - 16, Top, CW + 32, Hg - 60)); Chosen(x, t, w, h, 9, now == i, n[i]); if (Click("mode" + i, x - 6, t - 6, w + 12, h + 34)) { int k = i; App.Post(() => { o.AutoDark = k == 2; Hw.Dark = k == 1 || k == 2 && Shell.Night; }); }
            }
        }));
        Head("Liquid Glass"); Card(new Row(150, y =>
        {
            float x = X0 + 10, t = y + 10, w = CW - 20, h = 130; view = (x, t, w, h); G.Glass(x, t, w, h, 9, new(Vector3.Zero, 0, 1, 0, 1, 1, 0, 0)); var row = Dock.Apps.Where(a => a.Pin).Take(7).ToList(); float s = 40, g = s * o.DockGap, e = s * .31f, dw = row.Count * (s + g) - g + 2 * e, dx = x + (w - dw) / 2, dy = t + h - s - 2 * e - 18; G.Glass(dx, dy, dw, s + 2 * e, (s + 2 * e) * o.DockRound, Look.Dock); for (int i = 0; i < row.Count; i++) G.Icon(row[i].Art, dx + e + i * (s + g), dy + e, s, o.IconRound, Set.Of(row[i].Name));
        }), new Row(54, y => { float v = o.Glass; G.Text("Clear", X0 + 14, y + 27, 12.5f, Look.Soft); G.Text("Tinted", X0 + CW - 14, y + 27, 12.5f, Look.Soft, 400, 1); if (Slider("glass", X0 + 62, y + 27, CW - 134, ref v)) { o.Glass = v; Set.Changed(); } }));
        Head("Color"); Card(Colors("Accent color", o.Accent, Look.Accents, c => o.Accent = c), Colors("Dock color", o.DockTint, tints, c => o.DockTint = c, true), Colors("Color of surfaces", o.Tone, tints, c => o.Tone = c, true), Skin.Here ? On("Hearts", o.Hearts, v => o.Hearts = v, "On switches and in menus") : default); Head("Icon style"); Styles("all", o.Icons, l => o.Icons = l, ["Finder", Dock.Apps.FirstOrDefault(a => a.Pin && a.Name != "Finder")?.Name ?? "Finder"], false);
    }

    /// Pictures of the four icon styles; own = there is also "like the others" for one app alone.
    void Styles(string id, IconLook now, Action<IconLook> set, string[] names, bool own, bool same = false, Action like = null)
    {
        string[] n = ["Default", "Dark", "Clear", "Tinted"]; var pics = names.Select(a => Dock.Apps.FirstOrDefault(i => i.Name == a)?.Art).ToArray(); int count = own ? 5 : 4; float step = CW / (float)count; var rows = new List<Row> { new(own ? 104 : 108, y =>
        {
            for (int i = 0; i < count; i++)
            {
                int st = own ? i - 1 : i; float w = own ? 58 : 98, h = 58, x = X0 + step * i + (step - w) / 2, t = y + 16; bool on = own ? st < 0 ? same : !same && now.Style == st : now.Style == st; var look = st < 0 ? Set.I.Icons : new IconLook(st, now.Tint, now.Dark);
                for (int k = 0; k < pics.Length; k++) G.Icon(pics[k], x + (w - pics.Length * 40 - (pics.Length - 1) * 8) / 2 + k * 48, t + 9, 40, Set.I.IconRound, look, 0, 1, false); Chosen(x, t, w, h, 12, on, st < 0 ? "Like the rest" : n[st]); if (Click(id + i, x - 6, t - 6, w + 12, h + 32)) { if (st < 0) like(); else set(new(st, now.Tint, now.Dark)); Set.Changed(); }
            }
        }) }; if (now.Style == 3 && !same) { rows.Add(Colors("Icon color", now.Tint, tints, c => set(now with { Tint = c }))); rows.Add(On("Dark background", now.Dark, d => set(now with { Dark = d }), "The color goes to the symbol, the plate turns black")); } Card(rows.ToArray());
    }

    void DockPage()
    {
        var o = Set.I; Card(Slide("Size", o.DockSize, 28, 80, v => { o.DockSize = MathF.Round(v); }, "Small", "Large", true), On("Magnification", o.Magnify, v => o.Magnify = v), o.Magnify ? Slide("Magnified size", o.DockMag, 40, 150, v => o.DockMag = v, "Small", "Large") : default, Choice("Position on screen", ["Left", "Bottom", "Right"], o.Side switch { 1 => 0, 0 => 1, _ => 2 }, v => { o.Side = v switch { 0 => 1, 1 => 0, _ => 2 }; App.Post(Shell.Build); }), On("Automatically hide the dock", o.DockHide, v => o.DockHide = v, place: true));
        Head("Shape"); Card(Slide("Space between icons", o.DockGap, .06f, .80f, v => o.DockGap = v), Slide("Round corners", o.DockRound, .08f, .5f, v => o.DockRound = v, "Square", "Round"), Slide("Distance from the edge", o.DockEdge, 0, 30, v => o.DockEdge = MathF.Round(v), null, null, true), Colors("Color", o.DockTint, tints, c => o.DockTint = c, true));
        Head("Windows"); Card(On("Genie effect when a window is minimized", o.Genie, v => { o.Genie = v; Shell.Dock.Refresh(); }), o.Genie ? On("Minimized windows beside the trash", o.Tiles, v => { o.Tiles = v; Shell.Dock.Refresh(); }, "Off: they go into the icon of their app") : default); Head("Icons"); Card(On("Bounce when an app opens", o.Jump, v => o.Jump = v), On("Dots under open apps", o.Dots, v => o.Dots = v), On("Names when you point at an icon", o.Labels, v => o.Labels = v), On("Show Apps", o.ShowApps, v => { o.ShowApps = v; Shell.Dock.Refresh(); }), On("Show Trash", o.ShowTrash, v => { o.ShowTrash = v; Shell.Dock.Refresh(); }), On("Numbers on icons", o.Badges, v => o.Badges = v, "New messages and the like, for apps that tell them"));
        G.Text("Drag icons in the dock to move them, or out of it to remove them.", X0 + 6, cy, 11.5f, Look.Soft); cy += 24;
    }
    void BarPage()
    {
        var o = Set.I; Card(Choice("Background", ["None", "Soft", "Glass"], o.BarBack, v => o.BarBack = v), Slide("Height", o.BarSize, 24, 40, v => o.BarSize = MathF.Round(v), "Low", "High", true), On("Automatically hide the menu bar", o.BarHide, v => o.BarHide = v, place: true), On("Menus of the app in front", o.Titles, v => { o.Titles = v; foreach (var b in Shell.Bars) b.Front(); }));
        Head("Picture in the corner"); Card(Picture("Menu Bar", face, .5f, () => { Faces(); foreach (var b in Shell.Bars) b.Reload(); }));
        Head("Right side"); var l = new List<Row> { On("Always show every app", o.AllTray, v => o.AllTray = v, "Off: the arrows « open and close them"), On("Search", o.Search, v => o.Search = v), On("Control Center", o.Center, v => o.Center = v), On("Microphone and camera", o.Privacy, v => o.Privacy = v, "Shows when an app uses them") }; if (N.GetKeyboardLayoutList(0, null) > 1) l.Add(On("Keyboard language", o.Lang, v => o.Lang = v)); Card(l.ToArray());
        Head("Clock"); Card(On("Day of the week", o.Weekday, v => o.Weekday = v), On("Date", o.Date, v => o.Date = v), On("24-hour time", o.H24, v => o.H24 = v), On("Seconds", o.Seconds, v => o.Seconds = v));
    }
    Row Picture(string name, Art pic, float round, Action then) => new(66, y =>
    {
        G.Icon(pic, X0 + 14, y + 11, 44, round, new(0), 0, 1, false); bool own = File.Exists(Dock.OwnIcon(name)); if (Push("pick", X0 + CW - 146, y + 33, 132, "Choose Picture…")) Files.PickIcon(name, then); if (own && Push("orig", X0 + CW - 262, y + 33, 108, "Use Original")) { File.Delete(Dock.OwnIcon(name)); Art.Forget(name); then(); }
    });
    void Icons()
    {
        var o = Set.I; var apps = Dock.Apps.Where(a => !a.Leaving).ToList(); var cur = apps.FirstOrDefault(a => a.Name == app) ?? apps[0]; const int cols = 9; float c = (CW - 20) / (float)cols; Head("Choose an app"); Card(new Row((apps.Count + cols - 1) / cols * c + 16, y =>
        {
            for (int i = 0; i < apps.Count; i++) { float x = X0 + 10 + i % cols * c, t = y + 8 + i / cols * c, a = Ease("ap" + apps[i].Name, apps[i] == cur, .16f); if (a > .01f) G.Box(x + 2, t + 2, c - 4, c - 4, 13, Look.Accent.At(.85f * a)); G.Icon(apps[i].Art, x + (c - 38) / 2, t + (c - 38) / 2, 38, o.IconRound, Set.Of(apps[i].Name), 0, 1, false); if (Click("app" + i, x, t, c, c)) { app = apps[i].Name; edit = ""; Dirty = true; } }
        })); string n = cur.Name; Head(n); Styles("one", Set.Of(n), l => o.Own[n] = l, [n], true, !o.Own.ContainsKey(n), () => o.Own.Remove(n)); Card(Picture(n, cur.Art, o.IconRound, Dock.Reload)); Head("All icons"); Card(Slide("Round corners", o.IconRound, 0, .5f, v => o.IconRound = v, "Square", "Circle"));
    }
    void WidgetPage()
    {
        var o = Set.I; void Again() => App.After("board", 250, Board.Build); Card(On("Widgets on the desktop", o.Widgets, v => { o.Widgets = v; Again(); }), new Row(50, y => { Say(y, "Edit widgets", "Add new ones, move them, take them away"); if (Push("edit", X0 + CW - 112, y + 25, 98, "Edit…", true)) App.Post(Board.Edit); })); if (!o.Widgets) return;
        Head("Look"); Card(Choice("Style", ["Clear", "Frosted", "Solid"], o.WidgetStyle, v => o.WidgetStyle = v), Slide("Size", o.WidgetSize, .7f, 1.4f, v => { o.WidgetSize = MathF.Round(v * 20) / 20; Again(); }, "Small", "Large"), On("Fade while you use an app", o.WidgetDim, v => o.WidgetDim = v)); Head("More"); Card(On("Lock their places", o.WidgetLock, v => o.WidgetLock = v), Choice("Temperature", ["°C", "°F"], Weather.F ? 1 : 0, v => o.Fahrenheit = v == 1));
        G.Text("Right-click a widget for its size, its city and more.", X0 + 6, cy, 11.5f, Look.Soft); cy += 24;
    }
    void MissionPage()
    {
        var o = Set.I; Card(new Row(50, y => { Say(y, "Mission Control", "Shows all open windows side by side"); if (Push("try", X0 + CW - 96, y + 25, 82, "Try It", true)) App.Post(() => Mission.Toggle()); })); Head("Shortcuts");
        Card(Keys(1, "Mission Control", "All open windows", o.KeyMission, v => o.KeyMission = v, o.MissionKeys, k => o.MissionKeys = k), Keys(2, "App windows", "Only those of the app in front", o.KeyApp, v => o.KeyApp = v, o.AppKeys, k => o.AppKeys = k), Keys(3, "Search", "Apps, files, settings and actions", o.KeySearch, v => o.KeySearch = v, o.SearchKeys, k => o.SearchKeys = k)); G.Text("Click the keys to choose others. Nothing happens? Then another app uses them.", X0 + 6, cy - 6, 11.5f, Look.Soft); cy += 14;
        Head("Hot corners"); var names = Corners.Acts.Select(a => a.name).ToArray(); string[] where = ["Top left", "Top right", "Bottom left", "Bottom right"]; Card(where.Select((n, i) => Drop(n, names, o.Corners[i], v => { o.Corners[i] = v; Corners.Update(); })).ToArray()); G.Text("Move the mouse into a corner of the screen and it happens.", X0 + 6, cy, 11.5f, Look.Soft); cy += 24;
    }
    void IslandPage()
    {
        var o = Set.I; Card(Choice("At the top of the main screen", ["Island", "Notch", "Off"], o.Isle, v => { o.Isle = v; App.Post(Shell.Build); })); if (o.Isle > 1) return; Head("Comes for"); void Again() => App.Post(() => { Arrivals.Start(); Island.Check(); });
        Card(On("Music and videos", o.IsleMusic, v => { o.IsleMusic = v; Again(); }, "What is playing, with its buttons"), On("Timers", o.IsleTimer, v => { o.IsleTimer = v; Again(); }, "Those of the Timer widgets"), On("Downloads", o.IsleFiles, v => { o.IsleFiles = v; Again(); }, "Files that arrive in the Downloads folder"), On("Messages", o.IsleNotes, v => { o.IsleNotes = v; Notes.Listen(); }, "New notifications of your apps"), On("Screen recording", o.IsleFilm, v => { o.IsleFilm = v; Again(); }), Skin.I.Buddy.Count > 0 ? On(Skin.I.Who, o.Buddy, v => { o.Buddy = v; Again(); }, "Dances, rings, brings things, falls asleep at night") : default);
        G.Text("Point at it and it opens.", X0 + 6, cy, 11.5f, Look.Soft); cy += 24;
    }
    void StagePage()
    {
        var o = Set.I; Card(On("Stage Manager", o.Stage, v => App.Post(() => Stage.Switch(v)), "One app in the middle, the others wait at the side")); if (o.Stage) { Head("Waiting apps"); Card(On("Always show them", !o.StageHide, v => o.StageHide = !v, "Off: they come out when the mouse stays at the edge", true)); }
        foreach (var s in new[] { "Click a waiting app to switch to it.", "Drag it into the middle to use it together with the app you have open.", "Drag a window onto the waiting apps to put it away.", "Click the desktop to move everything aside." }) { G.Text(s, X0 + 6, cy, 11.5f, Look.Soft); cy += 18; } cy += 6;
    }
    void CenterPage()
    {
        var o = Set.I; Card(can.focus ? On("Focus", o.Focus, v => o.Focus = v, "Silences notifications") : default, On("Dark Mode", o.DarkMode, v => o.DarkMode = v), On("Stage Manager", o.StageTile, v => o.StageTile = v), can.mic ? On("Microphone", o.Mic, v => o.Mic = v, "Mutes it for every app") : default, On("Screenshot", o.Screenshot, v => o.Screenshot = v, "Saved in Pictures, Screenshots"), On("Screen recording", o.Recording, v => o.Recording = v, "With sound. Saved in Videos, Screen Recordings"), On("Now Playing", o.Media, v => o.Media = v), On("Display", o.Display, v => o.Display = v, "Brightness, for monitors that allow it"), On("Sound", o.Sound, v => o.Sound = v), o.Sound && can.pick ? On("Choose between speakers", o.Speakers, v => o.Speakers = v) : default);
    }
    void General()
    {
        var o = Set.I; var l = new List<Row> { new(40, y => { Say(y, "Start with Windows"); bool v = App.Startup; if (Switch("start", X0 + CW - 52, y + 20, v)) { App.Startup = !v; Set.I.Startup = !v; Set.Changed(); } }) }; if (N.Monitors().Count > 1) l.Add(On("Menu bar on every screen", o.SecondBar, v => { o.SecondBar = v; App.Post(Shell.Build); })); Card(l.ToArray());
        Card(new Row(50, y => { Say(y, "Reset all settings", "Your dock icons stay where they are"); if (Push("reset", X0 + CW - 112, y + 25, 98, reset ? "Really reset" : "Reset…", reset)) { if (!reset) reset = true; else { reset = false; Stage.Switch(false); Set.I = new Set(); Set.Changed(); App.Post(Shell.Build); App.Post(Board.Build); } } }), new Row(50, y => { Say(y, "Turn off " + App.Name, "Brings the Windows taskbar back. Start it again from the Start menu."); if (Push("off", X0 + CW - 96, y + 25, 82, "Turn Off")) App.TurnOff(); }));
    }
}
