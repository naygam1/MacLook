using System.Runtime.InteropServices;
namespace MacLook;

sealed class Item
{
    public string Name = "", Id = "", Exe = "", Launch = ""; public bool Pin, Line, Leaving; public List<Win> Wins = new(); public Art Art; public Action Click; public Func<List<MI>> Menu;
    /// A minimized window that lies beside the trash. Say = the number on the icon.
    public IntPtr Tile; public int Say; public Spring Grow, Shift, Press, Lit, Badge; public float Rest, Mid, Size; public float Jump; public int Jumps; public long Waiting, Asked;
}

/// The dock.
sealed class Dock : Surface
{
    const int Deep = 340, Side = 470; static string File0 => Path.Combine(App.Home, "pins.txt"); public const string SettingsApp = "maclook:settings";
    static readonly List<Item> apps = new(); static readonly Item pad = new() { Name = "Apps" }, line = new() { Line = true }, line2 = new() { Line = true }, bin = new() { Name = "Trash" };
    [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr c);
    readonly Mon mon; readonly int side = Set.I.Side; bool Upright => side != 0; readonly uint shellMsg = N.RegisterWindowMessageW("SHELLHOOK"), barMsg = N.RegisterWindowMessageW("TaskbarCreated");
    List<Item> row = new(); float at, tile, thick, edge, x0, total, amp, k, reach; Item over, shown, grab; bool dragging; float grabSize; bool trash; float ink = 1, low; long inkAt; RECT plate;
    public Item Hover => over; public Mon Screen => mon; public static IReadOnlyList<Item> Apps => apps;

    static int S => Set.I.Side;
    public Dock(Mon m) : base(m, S == 2 ? m.Wd - Side : 0, S == 0 ? m.Hg - Deep : 0, S == 0 ? m.Wd : Side, S == 0 ? Deep : m.Hg, true)
    {
        mon = m; Kick("gone", App.Shots ? 0 : 1); if (apps.Count == 0) Load(); foreach (var i in apps) if (i.Grow.X == 0) i.Grow.X = 1; pad.Grow.X = line2.Grow.X = bin.Grow.X = 1;
        pad.Art = Art.Get(256, Asset("Apps")); pad.Click = () => Pop.Toggle("apps", () => new AppsPanel(mon, true)); pad.Menu = () => [new("Remove from Dock", () => { Set.I.ShowApps = false; Set.Changed(); })];
        bin.Click = () => N.Open("shell:RecycleBinFolder"); bin.Menu = () => [new("Open", bin.Click), null, new("Empty Trash…", () => { N.SHEmptyRecycleBinW(0, null, 0); Refresh(); }, "", trash)];
        if (In != 0) N.RegisterShellHookWindow(In); Refresh();
    }
    public static string Asset(string n) => Path.Combine(AppContext.BaseDirectory, "assets", n + ".png");

    // ---- which apps ----
    static void Load()
    {
        foreach (var l in File.Exists(File0) ? File.ReadAllLines(File0) : []) { var p = l.Split('|'); if (p.Length == 4) apps.Add(new Item { Name = p[0], Id = p[1], Exe = p[2], Launch = p[3], Pin = true }); }
        var files = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"); if (!apps.Any(a => a.Name == "Finder")) apps.Insert(0, new Item { Name = "Finder", Id = "Microsoft.Windows.Explorer", Exe = files, Launch = files, Pin = true }); // it is always the first
        if (!File.Exists(Path.Combine(App.Home, "settings.json"))) { if (!apps.Any(a => a.Launch == SettingsApp)) apps.Add(new Item { Name = "System Settings", Launch = SettingsApp, Pin = true }); if (!App.Shots) Save(); Set.Changed(); }
    }
    static bool pretend; /// Only for pictures: these icons, whatever is open.
    public static void Pretend(IEnumerable<Item> l) { pretend = true; apps.Clear(); apps.AddRange(l); }
    static void Save() => File.WriteAllLines(File0, apps.Where(a => a.Pin).Select(a => $"{a.Name}|{a.Id}|{a.Exe}|{a.Launch}"));
    static Item Same(Entry e) => apps.FirstOrDefault(a => a.Name == e.Name || a.Id != "" && a.Id == e.Path || a.Exe != "" && string.Equals(a.Exe, e.Exe, StringComparison.OrdinalIgnoreCase) && !e.Path.Contains("_crx_") && !(e.Exe ?? "").Contains("python"));
    public static bool Has(Entry e) => Same(e)?.Pin == true;
    public static void Keep(Entry e, bool on) { var i = Same(e); if (i == null) { if (!on) return; apps.Add(i = new Item { Name = e.Name, Id = e.Path.Contains('{') || e.Path.Contains(':') ? "" : e.Path, Exe = e.Exe ?? "", Launch = e.Launch }); } i.Pin = on; Save(); Shell.Dock.Refresh(); }
    public static string OwnIcon(string name) => Path.Combine(App.Home, "myicons", name + ".png");
    /// Where the picture of an app comes from: his own choice, the sharp ones that came with this app, then what Windows has.
    public static Art Picture(Item i) => i.Name == "Finder" ? Art.Get(256, OwnIcon("Finder"), Asset("Finder")) : i.Launch == SettingsApp ? Art.Get(256, OwnIcon(i.Name), Asset("Settings")) : Art.Get(256, OwnIcon(i.Name), Path.Combine(AppContext.BaseDirectory, "icons", i.Name + ".png"), i.Launch, i.Exe);
    public static void Reload() { foreach (var a in apps) a.Art = Picture(a); Shell.Dock.Dirty = true; }

    public static Item Match(Win w)
    {
        bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase); string f = Path.GetFileName(w.Exe);
        var i = w.Id == null ? null : apps.FirstOrDefault(a => a.Id != "" && w.Id.StartsWith(a.Id, StringComparison.OrdinalIgnoreCase)); if (i != null || w.Id?.Contains("_crx_") == true) return i;
        if (f.StartsWith("python", StringComparison.OrdinalIgnoreCase)) return apps.FirstOrDefault(a => a.Pin && Path.GetFileName(a.Exe).StartsWith("python", StringComparison.OrdinalIgnoreCase) && w.Title.Contains(a.Name)) ?? apps.FirstOrDefault(a => !a.Pin && Same(a.Exe, w.Exe));
        return apps.FirstOrDefault(a => a.Exe != "" && Same(a.Exe, w.Exe)) ?? apps.FirstOrDefault(a => a.Pin && a.Name.Length > 2 && f.StartsWith(a.Name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
    }
    public void Refresh()
    {
        foreach (var a in apps) a.Wins.Clear();
        foreach (var w in pretend ? [] : N.Windows())
        {
            var i = Match(w); if (i == null) apps.Add(i = new Item { Name = N.Friendly(w.Exe), Id = w.Id ?? "", Exe = w.Exe, Launch = w.Id != null && w.Id.Contains('!') ? @"shell:AppsFolder\" + w.Id : w.Exe }); i.Wins.Add(w); i.Leaving = false;
        }
        foreach (var a in apps)
        {
            if (a.Launch == SettingsApp && SettingsWindow.Open is { } s) a.Wins.Add(new Win(s.In, null, "", "System Settings")); a.Art ??= Picture(a); a.Leaving = !a.Pin && a.Wins.Count == 0; if (a.Wins.Count > 0) a.Waiting = 0; var it = a; a.Click ??= () => Clicked(it); a.Menu ??= () => Options(it);
        }
        MacLook.Badges.Again(); Tidy(); trash = N.TrashFull(); bin.Art = Art.Get(256, Asset(trash ? "TrashFull" : "Trash")); Order(); Dirty = true; Stage.Sync();
    }
    static readonly List<Item> tiles = new();
    /// A minimized window gets a place of its own, if he wants that and there is a picture of it.
    static void Tidy()
    {
        foreach (var t in tiles) t.Leaving = !Set.I.Tiles || !Genie.Lies(t.Tile); if (!Set.I.Tiles) return; foreach (var w in apps.SelectMany(a => a.Wins)) if (N.IsIconic(w.H) && !Games.Is(w.H)) Genie.Remember(w.H); foreach (var h in Genie.Lying.ToList()) if (!tiles.Any(t => t.Tile == h)) Add(h);
    }
    static void Add(IntPtr h) { var i = new Item { Tile = h, Name = N.Text(h) }; i.Click = () => Raise(h); i.Menu = () => [new("Open", i.Click), null, new("Close", () => N.PostMessageW(h, 0x10, 0, 0))]; tiles.Add(i); }
    /// Makes room for a window that is about to fly into the dock.
    public void Expect(IntPtr h) { if (!Set.I.Tiles || h == SettingsWindow.Open?.In || h == -1) return; if (tiles.Find(t => t.Tile == h) is { } old) old.Leaving = false; else Add(h); Order(); Dirty = true; }
    void Order()
    {
        var pins = apps.Where(a => a.Pin).ToList(); var more = apps.Where(a => !a.Pin).ToList(); row = pins.Take(1).ToList(); if (Set.I.ShowApps) row.Add(pad); row.AddRange(pins.Skip(1)); row.Add(line); row.AddRange(more); if (Set.I.ShowTrash || tiles.Count > 0) row.Add(line2); row.AddRange(tiles); if (Set.I.ShowTrash) row.Add(bin);
    }

    // ---- place on the screen ----
    public int Room => (int)MathF.Ceiling((Set.I.DockEdge + Set.I.DockSize * 1.62f + 3) * Z);
    public void Claim()
    {
        if (Set.I.DockHide) { Release(); return; } var r = mon.R; if (side == 0) r.T = r.B - Room; else if (side == 1) r.R = r.L + Room; else r.L = r.R - Room; Reserve(side == 0 ? 3u : side == 1 ? 0u : 2u, r);
    }
    public void Take(ref RECT want) { if (Set.I.DockHide) return; if (side == 0) want.B -= Room; else if (side == 1) want.L += Room; else want.R -= Room; }
    public override RECT GlassZone => plate;
    /// Where the icon of a window is on the screen.
    public RECT? Slot(IntPtr h)
    {
        var i = row.FirstOrDefault(i => i.Tile == h && h != 0) ?? row.FirstOrDefault(i => i.Wins.Any(w => w.H == h)); if (i == null) return null; var (x, y) = Spot(i.Mid, low, i.Size, i.Size); return new RECT { L = SX(x), T = SY(y), R = SX(x + i.Size), B = SY(y + i.Size) };
    }

    protected override IntPtr? Message(uint m, IntPtr w, IntPtr l)
    {
        if (m == barMsg && !App.Trial && !Tray.Asking) { App.Log("Explorer started again"); Taskbar.Hide(); } // Explorer has restarted with a new taskbar
        if (m == shellMsg && (int)w == 5 && Genie.Ask(l)) return 1;
        if (m == shellMsg && m != 0) { if ((int)w is 1 or 2 or 4 or 0x8004) App.Post(Refresh); if ((int)w == 0x8006 && apps.FirstOrDefault(a => a.Wins.Any(q => q.H == l)) is { } i) { long t = Environment.TickCount64; if (t - i.Asked > 5000 && Set.I.Jump) { i.Jumps = 2; Dirty = true; } i.Asked = t; } } // an app that wants something calls again every second; it jumps for the first call only
        if (m == 0x20 && (over?.Line == true || grab?.Line == true)) { SetCursor(N.LoadCursorW(0, Upright ? 32644 : 32645)); return 1; }
        return base.Message(m, w, l);
    }

    // ---- drawing ----
    // Along = how far along the dock, cross = how far from the edge of the screen; so one piece of code serves all three sides.
    (float x, float y) Spot(float along, float cross, float w, float h) => side == 0 ? (along - w / 2, H - cross - h) : side == 1 ? (cross, along - h / 2) : (W - cross - w, along - h / 2);
    /// Where a point of the resting dock goes while the icons near the mouse are larger. One smooth curve, so nothing jitters.
    float Bend(float u) { float v = Math.Clamp(u - at, -reach, reach); return u + k * (v / 2 + reach / (2 * MathF.PI) * MathF.Sin(MathF.PI * v / reach)); }
    float Big(float u) { float d = Math.Abs(u - at); if (d >= reach) return 1; float c = MathF.Cos(MathF.PI * d / (2 * reach)); return 1 + k * c * c; }

    void Rests(float gap)
    {
        float x = x0 + edge; foreach (var i in row) { float c = (i.Line ? gap * 1.7f : tile + gap) * i.Grow.X; i.Rest = x + c / 2 - gap / 2; x += c; }
    }
    protected override void Draw()
    {
        var o = Set.I; bool inside = MX > -9000 || dragging || Menu.Owner == this; if (MX > -9000) at = Upright ? MY : MX; float cross = side == 0 ? H - MY : side == 1 ? MX : W - MX; float len = Upright ? H : W;
        line.Leaving = !apps.Any(a => !a.Pin && !a.Leaving); foreach (var i in row) if (i.Grow.To(i.Leaving ? 0 : 1, Dt, .42f, .82f)) Busy = true; if (apps.RemoveAll(a => a.Leaving && a.Grow.X < .01f) + tiles.RemoveAll(a => a.Leaving && a.Grow.X < .01f) > 0) Order();

        // sizes; a dock that would be too long for the screen is made smaller as a whole
        tile = o.DockSize; float cells = row.Sum(i => (i.Line ? o.DockGap * 1.7f : 1 + o.DockGap) * i.Grow.X) - o.DockGap + .62f, fit = Math.Min(1, (len - 24) / (cells * tile)); tile *= fit; float gap = tile * o.DockGap, off = o.DockEdge; edge = tile * .31f; thick = tile + 2 * edge; total = cells * tile; x0 = (len - total) / 2; Rests(gap);
        amp = Ease("amp", inside && o.Magnify && !dragging && grab?.Line != true ? 1 : 0, .30f); k = amp * Math.Max(0, o.DockMag / tile - 1); reach = 2.7f * (tile + gap); float gone = Ease("gone", o.DockHide && !inside ? 1 : 0, .42f, .92f); float down = -(off + thick + 16) * gone, bottom = low = off + edge + down;
        foreach (var i in row) { if (i.Shift.To(0, Dt, .34f, .85f)) Busy = true; i.Mid = Bend(i.Rest) + i.Shift.X; i.Size = tile * Big(i.Rest); }

        // mouse
        var was = over; over = !inside || MX < -9000 ? null : row.FirstOrDefault(i => i.Grow.X > .5f && Math.Abs(at - i.Mid) <= (i.Line ? Math.Max(5, gap * .85f) : (i.Size + gap * Big(i.Rest)) / 2)); if (over != null && !over.Line) shown = over;
        if (Down) { Pop.Down(); grab = over; grabSize = o.DockSize; dragging = false; }
        if (grab != null && Held)
        {
            if (grab.Line) { float move = side == 0 ? -DragY : side == 1 ? DragX : -DragX; float s = Math.Clamp(grabSize + move * .7f, 28, 80); if (s != o.DockSize) { o.DockSize = s; o.DockMag = Math.Max(o.DockMag, s * 1.15f); Set.Changed(true); } }
            else if (!dragging && grab != pad && grab != bin && grab.Tile == 0 && Math.Max(Math.Abs(DragX), Math.Abs(DragY)) > 7) dragging = true;
        }
        bool outside = dragging && cross > off + thick * 2.1f; if (dragging) Reorder(gap, outside);
        if (Up && grab != null) { var g = grab; grab = null; Mission.Leave(); if (dragging) Drop(g, outside); else if (over == g && !g.Line) App.Post(g.Click); }
        if (RUp && over != null) { Pop.Down(); var i = over; var (mx, my) = Spot(i.Mid, off + thick + 8, 0, 0); App.Post(() => Menu.Open(this, "dock" + i.Name, i.Line ? Choices() : i.Menu(), SX(mx), SY(my), side == 0 ? 0 : side == 1 ? 2 : 3)); }

        // glass
        float a0 = Bend(x0), a1 = Bend(x0 + total); var (gx, gy) = Spot((a0 + a1) / 2, off + down, Upright ? thick : a1 - a0, Upright ? a1 - a0 : thick); float gw = Upright ? thick : a1 - a0, gh = Upright ? a1 - a0 : thick;
        plate = new RECT { L = SX(gx), T = SY(gy), R = SX(gx + gw), B = SY(gy + gh) }; long now = Environment.TickCount64;
        if (now > inkAt && (inkAt == 0 || !App.Moving)) { inkAt = now + 1500; float l = Desk.Luma(plate.L, plate.T, Math.Max(1, plate.W), Math.Max(1, plate.H)); var t = Look.Dock; l = l * (1 - t.TintA) + (t.Tint.X * .3f + t.Tint.Y * .59f + t.Tint.Z * .11f) * t.TintA; ink = ink > .5f ? l > .62f ? 0 : 1 : l < .48f ? 1 : 0; }
        G.Glass(gx, gy, gw, gh, thick * o.DockRound, Look.Dock); var pen = Look.Gray(Ease("ink", ink, .5f), .80f);
        foreach (var i in row)
        {
            if (i.Line) { if (i.Grow.X < .05f) continue; float h = thick * .66f; var (lx, ly) = Spot(i.Mid, off + (thick - h) / 2 + down, Upright ? h : 1, Upright ? 1 : h); G.Box(lx, ly, Upright ? h : 1, Upright ? 1 : h, 0, pen.At(.30f * i.Grow.X)); continue; }
            if (i.Tile == 0 && i.Lit.To(i.Wins.Count > 0 && o.Dots && !i.Leaving ? 1 : 0, Dt, .3f)) Busy = true; if (i.Lit.X > .01f) { var (dx, dy) = Spot(i.Mid, off + edge * .47f + down, 0, 0); G.Dot(dx, dy, Math.Clamp(tile * .045f, 1.6f, 2.6f), pen.At(pen.A * i.Lit.X)); }
        }

        G.Clip(new(gx, gy, gw, gh)); Genie.Paint(true); G.Clip(null);

        // icons
        foreach (var i in row)
        {
            if (i.Line || (dragging && i == grab)) continue; if (i.Press.To(grab == i && over == i ? 1 : 0, Dt, .14f)) Busy = true; float s = i.Size * (.25f + .75f * i.Grow.X), up = 0;
            if (i.Jumps > 0 || i.Waiting > now) { Busy = true; i.Jump += Dt / .60f; if (i.Jump >= 1) { i.Jump = 0; if (i.Jumps > 0) i.Jumps--; } up = 4 * i.Jump * (1 - i.Jump) * tile * .62f; }
            var (px, py) = Spot(i.Mid, bottom + up, s, s); float rest = 1 - Math.Clamp(amp * 6, 0, 1); if (rest > 0 && up == 0) { float w = MathF.Round(s * Z) / Z, d = (s - w) / 2; (px, py, s) = (px + (MathF.Round((px + d) * Z) / Z - px) * rest, py + (MathF.Round((py + d) * Z) / Z - py) * rest, s + (w - s) * rest); } // at rest every icon lies exactly on the pixels
            float see = Math.Clamp(i.Grow.X * 1.4f - .3f, 0, 1); if (i.Tile != 0) { Small(i, px, py, s, see); continue; }
            G.Icon(i.Art, px, py, s, o.IconRound, Set.Of(i.Name), i.Press.X, see, free: true); int say = MacLook.Badges.Of(i); if (say != 0) i.Say = say; if (i.Badge.To(say != 0 ? 1 : 0, Dt, .36f, .62f)) Busy = true; if (i.Badge.X < .02f || i.Say == 0) continue;
            string num = i.Say < 0 ? "" : i.Say > 99 ? "99+" : i.Say.ToString(); float br = i.Say < 0 ? Math.Max(5, s * .13f) : Math.Max(7.5f, s * .195f), fs = br * 1.28f, bw = Math.Max(2 * br, num == "" ? 0 : G.Wide(num, fs, 700) + br * .95f), bx = px + s - br * .62f, by = py + br * .62f, bz = i.Badge.X; // like a seal on the corner
            G.Box(bx - bw / 2 * bz - .5f, by - br * bz + .5f, bw * bz + 1, 2 * br * bz + 1, br * bz + .5f, Look.Gray(0, .22f * see)); G.Box(bx - bw / 2 * bz, by - br * bz, bw * bz, 2 * br * bz, br * bz, Look.C(0xFF3B30, see)); if (num != "" && bz > .5f) G.Text(num, bx, by - .3f, fs * bz, Look.Gray(1, see), 700, 0);
        }
        if (dragging) { float s = Ease("lift", tile * 1.12f, .2f, from: tile); G.Icon(grab.Art, Math.Clamp(MX - s / 2, 0, W - s), Math.Clamp(MY - s / 2, 0, H - s), s, o.IconRound, Set.Of(grab.Name), 0, outside ? .55f : 1, free: true); if (outside) Label("Remove", MX, Math.Max(20, MY - s / 2 - 22), 1); }

        // name of the icon under the mouse
        float tell = Ease("name", over is { Line: false } && o.Labels && !dragging && grab == null && Menu.Owner == null ? 1 : 0, .16f); if (tell > .01f && shown != null) { var (nx, ny) = Spot(shown.Mid, bottom + shown.Size + 21, 0, 0); Label(shown.Name, nx, ny, tell); }

        // the part that takes the mouse: only the dock, plus the larger icons while they are larger
        float near = 0, far = off + thick + down; if (amp > .01f || dragging) far = Math.Max(far, bottom + tile * (1 + k) + 4); if (o.DockHide && gone > .5f) { a0 = 0; a1 = len; far = 2; }
        var (zx, zy) = Spot((a0 + a1) / 2, near, Upright ? far : a1 - a0, Upright ? a1 - a0 : far); if (!Held) Zone(zx, zy, zx + (Upright ? far : a1 - a0), zy + (Upright ? a1 - a0 : far));
    }
    /// A minimized window as a small picture, with the icon of its app in the corner.
    void Small(Item i, float x, float y, float s, float see)
    {
        if (Genie.Picture(i.Tile) is not { } t || Genie.Flies(i.Tile)) return; float k = Math.Min(s / t.W, s / t.H), w = t.W * k, h = t.H * k, l = x + (s - w) / 2, o = y + s - h - (s - h) * .35f; G.Pane(t.S, [new(l, o), new(l + w, o), new(l + w, o + h), new(l, o + h)], w, h, Math.Min(5, s * .09f), see, .34f, 1 - .35f * i.Press.X, null, null, 0, 12, 3);
        var app = apps.FirstOrDefault(a => a.Wins.Any(q => q.H == i.Tile)); if (app?.Art != null) G.Icon(app.Art, x + s * .60f, y + s * .60f, s * .42f, Set.I.IconRound, Set.Of(app.Name), i.Press.X, see, free: true);
    }
    void Label(string s, float x, float y, float alpha)
    {
        float w = G.Wide(s, 13, 500) + 24, h = 27; float lx = side == 1 ? x : side == 2 ? x - w : x - w / 2; lx = Math.Clamp(lx, 6, W - w - 6); G.Glass(lx, y - h / 2, w, h, 9, Look.Label, alpha); G.Text(s, lx + w / 2, y, 13, Look.Ink.At(Look.Ink.A * alpha), 500, 0);
    }

    // ---- moving icons ----
    void Reorder(float gap, bool outside)
    {
        if (outside || grab.Name == "Finder") return; Busy = true; var pins = apps.Where(a => a.Pin && a != grab && a.Name != "Finder").ToList(); int want = pins.Count(a => a.Rest < at); var after = want == 0 ? apps[0] : pins[want - 1];
        int from = apps.IndexOf(grab), to = apps.IndexOf(after) + 1; if (from < to) to--; if (grab.Pin && from == to) return; if (!grab.Pin && at > line.Rest) return;
        var old = row.ToDictionary(i => i, i => i.Rest); apps.RemoveAt(from); apps.Insert(to, grab); grab.Pin = true; Order(); Rests(gap); foreach (var i in row) if (old.TryGetValue(i, out var r)) i.Shift.X += r - i.Rest;
    }
    void Drop(Item i, bool outside)
    {
        dragging = false; if (outside && i.Name != "Finder") { i.Pin = false; if (i.Wins.Count == 0) { i.Leaving = true; i.Grow = new Spring { X = .4f }; } } else i.Shift.X = (Upright ? MY : MX) - i.Rest; Order(); Save();
    }

    // ---- clicks ----
    public static void Raise(IntPtr h) { if (Stage.Call(h)) return; if (N.IsIconic(h)) { if (Genie.Up(h)) return; N.ShowWindowAsync(h, 9); } N.SetForegroundWindow(h); }
    public static void Launch(string what) { if (what.StartsWith("shell:")) N.Open("explorer.exe", what); else N.Open(what); }
    /// One more window for an app that is open. Many apps only have one; "New Window" would do nothing there, so it is not offered again.
    public static void Another(string what, string exe)
    {
        List<IntPtr> Now() => N.Windows().Where(w => w.Exe == exe).Select(w => w.H).ToList(); var had = Now(); Launch(what); App.After("another", 8000, () => { var l = Now(); if (l.Count > 0 && l.All(had.Contains) && Set.I.Alone.Add(exe)) Set.Changed(); });
    }
    void Run(Item i) { if (i.Launch == SettingsApp) { SettingsWindow.Toggle(mon); return; } if (i.Wins.Count > 0) Another(i.Launch, i.Wins[0].Exe); else Launch(i.Launch); if (Set.I.Jump) { i.Jump = 0; i.Jumps = 1; if (i.Wins.Count == 0) i.Waiting = Environment.TickCount64 + 9000; } Dirty = true; }
    void Clicked(Item i)
    {
        Refresh(); if (i.Launch == SettingsApp || i.Wins.Count == 0) { Run(i); return; } var front = N.GetForegroundWindow(); bool mine = i.Wins.Any(w => w.H == front);
        if (!mine) Raise(i.Wins[0].H); else if (i.Wins.Count == 1) Lids.Down(front); else Raise(i.Wins[^1].H);
    }
    List<MI> Options(Item i)
    {
        Refresh(); if (i.Launch == SettingsApp) return [new("Open", () => Run(i)), new(i.Pin ? "Remove from Dock" : "Keep in Dock", () => { i.Pin = !i.Pin; Save(); Refresh(); })];
        var l = new List<MI>(); foreach (var w in i.Wins.Take(10)) l.Add(new(w.Title, () => Raise(w.H), Tick: w.H == N.GetForegroundWindow())); if (i.Wins.Count(w => !N.IsIconic(w.H)) > 1) { l.Add(null); l.Add(new("Show All Windows", () => Mission.Toggle(i))); } if (l.Count > 0) l.Add(null);
        if (i.Wins.Count == 0 || i.Name == "Finder" || !Set.I.Alone.Contains(i.Wins[0].Exe)) { l.Add(new(i.Wins.Count > 0 ? "New Window" : "Open", () => Run(i))); l.Add(null); } if (i.Name != "Finder") l.Add(new(i.Pin ? "Remove from Dock" : "Keep in Dock", () => { i.Pin = !i.Pin; Save(); Refresh(); })); if (File.Exists(i.Exe)) l.Add(new("Show in Finder", () => N.Open("explorer.exe", $"/select,\"{i.Exe}\"")));
        if (i.Wins.Count > 0 && i.Name != "Finder" && i.Wins[0] is var one && !one.Exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) { bool game = Games.Is(one.H); l.Add(new("This Is a Game", () => Games.Say(one.Exe, !game), Tick: game)); }
        l.Add(new("Change Icon…", () => Files.PickIcon(i.Name, Reload))); if (File.Exists(OwnIcon(i.Name))) l.Add(new("Use Original Icon", () => { File.Delete(OwnIcon(i.Name)); Art.Forget(i.Name); Reload(); }));
        if (i.Wins.Count > 0) { l.Add(null); l.Add(new("Hide", () => i.Wins.ForEach(w => Lids.Down(w.H)))); l.Add(new("Quit", () => i.Wins.ForEach(w => N.PostMessageW(w.H, 0x10, 0, 0)))); }
        return l;
    }
    List<MI> Choices()
    {
        var o = Set.I; void To(int s) { o.Side = s; Set.Changed(); Shell.Build(); }
        return [new(o.DockHide ? "Turn Hiding Off" : "Turn Hiding On", () => { o.DockHide = !o.DockHide; Set.Changed(true); }), new(o.Magnify ? "Turn Magnification Off" : "Turn Magnification On", () => { o.Magnify = !o.Magnify; Set.Changed(); }), null, new("Position on Left", () => To(1), Tick: o.Side == 1), new("Position on Bottom", () => To(0), Tick: o.Side == 0), new("Position on Right", () => To(2), Tick: o.Side == 2), null, new("Dock Settings…", () => SettingsWindow.Toggle(mon, "Dock"))];
    }
}

static class Files
{
    /// Lets him choose a picture. In its own thread, so the dock keeps moving meanwhile.
    public static void Pick(Action<string> then, Action after = null)
    {
        var t = new Thread(() => { using var d = new System.Windows.Forms.OpenFileDialog { Title = "Choose a picture", Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.ico;*.gif" }; if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) App.Post(() => then(d.FileName)); if (after != null) App.Post(after); }); t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    /// The same for several pictures at once.
    public static void PickMany(Action<string[]> then)
    {
        var t = new Thread(() => { using var d = new System.Windows.Forms.OpenFileDialog { Title = "Choose photos", Multiselect = true, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Filter = "Pictures|*.jpg;*.jpeg;*.png;*.heic;*.webp;*.bmp;*.gif;*.tif;*.tiff" }; if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) App.Post(() => then(d.FileNames)); }); t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    /// Photos are cut to a square; pictures with see-through corners keep their shape.
    public static void Copy(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)); using var b = from.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ? new System.Drawing.Icon(from, 256, 256).ToBitmap() : new System.Drawing.Bitmap(from); int w = b.Width, h = b.Height, n = Math.Min(w, h); bool photo = b.GetPixel(0, 0).A == 255 && b.GetPixel(w - 1, 0).A == 255 && b.GetPixel(0, h - 1).A == 255 && b.GetPixel(w - 1, h - 1).A == 255;
        var cut = photo ? new System.Drawing.Rectangle((w - n) / 2, (h - n) / 2, n, n) : new System.Drawing.Rectangle(0, 0, w, h); float s = Math.Min(1, 512f / Math.Max(cut.Width, cut.Height)); using var c = new System.Drawing.Bitmap(Math.Max(1, (int)(cut.Width * s)), Math.Max(1, (int)(cut.Height * s)));
        using (var g = System.Drawing.Graphics.FromImage(c)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(b, new System.Drawing.Rectangle(0, 0, c.Width, c.Height), cut, System.Drawing.GraphicsUnit.Pixel); } c.Save(to, System.Drawing.Imaging.ImageFormat.Png);
    }
    public static void PickIcon(string app, Action then) => Pick(f => { Copy(f, Dock.OwnIcon(app)); Art.Forget(app); then(); });
}
