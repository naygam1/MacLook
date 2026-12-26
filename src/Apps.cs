using System.Globalization;
using Vortice.Mathematics;
namespace MacLook;

/// Kind: 0 app, 1 game, 2 utility of Windows. Group, for the search: 0 app, 1 page of the settings, 2 file, 3 action, 4 web; all but the apps bring their own Act.
sealed class Entry
{
    public string Name, Path = "", Exe, Link, Sym, Say, Do = "Open"; public int Kind, Group; public Action Act; Art pic;
    public Art Pic => pic ??= Name == "Finder" ? Dock.Picture(new Item { Name = Name }) : Path == Dock.SettingsApp ? Dock.Picture(new Item { Name = Name, Launch = Path }) : Art.Get(128, Dock.OwnIcon(Name), System.IO.Path.Combine(AppContext.BaseDirectory, "icons", Name + ".png"), Path.Contains("://") ? Link : null, @"shell:AppsFolder\" + Path, Link, Exe); // Steam games: the shortcut has the picture, the list entry does not
    public string Launch => Path.Contains("://") || Path == Dock.SettingsApp ? Path : @"shell:AppsFolder\" + Path;
    public void Forget() => pic = null;
}

/// Every app on this PC, as the Start menu knows them, without uninstallers, web links and manuals.
static class Catalog
{
    public static List<Entry> All = new(); static bool busy; static readonly string[] games = ["VALORANT", "osu!(lazer)", "Roblox Player", "Minecraft Launcher"];
    public static void Load()
    {
        if (busy) return; busy = true;
        var t = new Thread(() =>
        {
            var l = new List<Entry> { new() { Name = "System Settings", Path = Dock.SettingsApp } };
            try
            {
                var links = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var d in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs }) foreach (var f in Directory.EnumerateFiles(Environment.GetFolderPath(d), "*.*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })) links[System.IO.Path.GetFileNameWithoutExtension(f)] = f;
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items())
                {
                    string name = i.Name, path = i.Path, exe = i.ExtendedProperty("System.Link.TargetParsingPath") as string ?? "", end = System.IO.Path.GetExtension(exe).ToLowerInvariant();
                    if (path.StartsWith("http") || end is ".html" or ".htm" or ".txt" or ".url" or ".chm" or ".pdf" || name.Contains("ninstall") || name == "Mac Look" || exe.IndexOf(":\\") == 1 && !System.IO.Path.Exists(exe)) continue; // the last one: its program was deleted
                    if (path == "Microsoft.Windows.Explorer") { l.Add(new() { Name = "Finder", Path = path }); continue; }
                    bool game = path.StartsWith("steam://rungameid/") && path != "steam://rungameid/431960" || games.Contains(name), tool = path.StartsWith("{1AC14E77") || path.StartsWith("{D65231B0") || path.StartsWith("{F38BF404") || path.StartsWith("Microsoft.Windows.") || path.StartsWith("MicrosoftWindows.") || end is ".msc" || exe.StartsWith(Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase);
                    l.Add(new() { Name = name.Replace("(R)", "").Replace("®", "").Trim(), Path = path, Exe = exe, Link = links.GetValueOrDefault(name), Kind = game ? 1 : tool ? 2 : 0 });
                }
            }
            catch (Exception e) { App.Log(e); }
            l = l.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); App.Post(() => { busy = false; if (l.Select(e => e.Path).SequenceEqual(All.Select(e => e.Path))) return; All = l; if (Pop.Cur != null) Pop.Cur.Dirty = true; });
        }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    /// 0 = the name starts with it, 1 = a word in it does, 2 = anywhere, 3 = first letters of the words, 9 = not at all. Accents do not matter.
    public static int Rank(string name, string q)
    {
        var c = CultureInfo.InvariantCulture.CompareInfo; const CompareOptions how = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace; int at = c.IndexOf(name, q, how); if (at == 0) return 0; if (at > 0) return char.IsLetterOrDigit(name[at - 1]) ? 2 : 1;
        var first = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0])); return q.Length > 1 && c.IsPrefix(first, q, how) ? 3 : 9;
    }
    public static List<Entry> Find(string q) => Best(All, q).OrderBy(p => p.r).ThenBy(p => p.e.Kind == 2).ThenBy(p => p.e.Name.Length).Select(p => p.e).ToList();
    public static IEnumerable<(Entry e, int r)> Best(List<Entry> l, string q) => l.Select(e => (e, r: Rank(e.Name, q))).Where(p => p.r < 9);
}

/// The Apps window of the dock, or (all = false) the search, which also knows the settings, the user's files and what Mac Look can do.
sealed class AppsPanel : Pop
{
    const int Pad = 48, Wd = 700, Hg = 560, Cols = 7, CellW = 95, CellH = 102, RowH = 48, Rows = 8; readonly bool all; readonly Mon mon; readonly Field f; string q => f.Text; int sel = -1, tab, kind = -1; float scroll; float lastX, lastY; List<Entry> seen; int seenTab = -1; string seenQ = null;
    static readonly string[] kinds = ["Apps", "Settings", "Files", "Actions", "Web"]; List<Entry> hits = new(), files = new(); readonly List<Entry> acts, pages; List<int> has = new();
    static int Wide0(bool all) => all ? Wd : 620;
    public AppsPanel(Mon m, bool all) : base(all ? "apps" : "search", m, (m.Wd - Wide0(all)) / 2 - Pad, (all ? (m.Hg - Hg) / 2 - 20 : m.Hg / 5) - Pad, Wide0(all) + 2 * Pad, Hg + 2 * Pad) { this.all = all; mon = m; f = new Field(this); Catalog.Load(); if (all) return; Names.Load(); acts = Acts(m); pages = SettingsWindow.Pages(m); }
    public override void Destroy() { f.Stop(); if (!all && Cur is not AppsPanel { all: false }) Names.Leave(); base.Destroy(); }
    protected override float OpenTime => .36f;
    bool Typing => q.Trim() != "";
    void Look0()
    {
        if (seen == Catalog.All && seenQ == q && seenTab == tab) return; seen = Catalog.All; seenQ = q; seenTab = tab; scroll = 0; sel = Typing ? 0 : -1;
        if (!Typing) { kind = -1; files = []; hits = Catalog.All.Where(e => tab == 0 || e.Kind == tab - 1).ToList(); } else if (all) hits = [.. Catalog.Find(q.Trim()).Take(40), Web()]; else { Again(); Mix(); }
    }
    /// Looks through the files again; the answer comes a moment later.
    /// Pictures of the app never show what somebody has on their PC.
    public void Again() { if (Typing && !App.Shots) Names.Ask(q, l => { if (!Typing) return; files = l; Mix(); Dirty = true; }); }
    Entry Web() => new() { Name = $"Search the web for “{q.Trim()}”", Sym = "globe", Say = "Web", Do = "Search", Group = 4, Act = () => N.Open("https://www.google.com/search?q=" + Uri.EscapeDataString(q.Trim())) };
    /// The kind with the best match first and a few of each; or everything of the kind that was chosen.
    void Mix()
    {
        var t = q.Trim(); List<Entry> Named(List<Entry> l) => Catalog.Best(l, t).OrderBy(p => p.r).Select(p => p.e).ToList(); List<Entry>[] g = [Catalog.Find(t), Named(pages), files, Named(acts), [Web()]]; int[] few = [5, 3, 5, 3, 1];
        has = Enumerable.Range(0, 5).Where(i => g[i].Count > 0).ToList(); if (!has.Contains(kind)) kind = -1; int First(int i) => i == 4 ? 99 : 5 * Catalog.Rank(g[i][0].Name, t) + (i switch { 0 => 0, 3 => 1, 1 => 2, _ => 8 }); // equally good: app, action, settings page; files a step behind
        hits = kind >= 0 ? g[kind].Take(60).ToList() : has.OrderBy(First).SelectMany(i => g[i].DistinctBy(e => e.Name).Take(few[i])).ToList(); sel = Math.Clamp(sel, 0, hits.Count - 1);
    }
    /// What the menus and the control center can do, by name.
    static List<Entry> Acts(Mon m)
    {
        var l = new List<Entry>(); void Add(string name, string sym, Action act, string say = "Action") => l.Add(new() { Name = name, Sym = sym, Say = say, Do = "Run", Group = 3, Act = act }); static string Turn(bool on) => on ? "Action · Turn off" : "Action · Turn on";
        bool dark = Hw.Dark; Add("Dark Mode", "circle_lefthalf_fill", () => Hw.Dark = !dark, Turn(dark)); if (Hw.Quiet is { } quiet) Add("Focus", "moon_fill", () => Hw.Quiet = !quiet, Turn(quiet)); if (Hw.HasMic) { bool off = Hw.MicOff; Add(off ? "Unmute Microphone" : "Mute Microphone", off ? "mic_fill" : "mic_slash_fill", () => Hw.MicOff = !off); }
        Add("Take Screenshot", "camera_viewfinder", Shot.Start); Add(Film.On ? "Stop Recording" : "Record Screen", Film.On ? "stop_fill" : "smallcircle_fill_circle", () => Film.Toggle(m)); Add("Mission Control", "rectangle_3_offgrid", () => Mission.Toggle()); Add("Stage Manager", "sidebar_left", () => Stage.Switch(!Stage.On), Turn(Stage.On)); Add("Edit Widgets", "square_grid_2x2_fill", Board.Edit); if (N.TrashFull()) Add("Empty Trash", "trash_fill", () => N.SHEmptyRecycleBinW(0, null, 0));
        foreach (var (name, sym) in new[] { ("Sleep", "moon_zzz_fill"), ("Restart", "arrow_clockwise"), ("Shut Down", "power"), ("Lock Screen", "lock_fill"), ("Log Out", "square_arrow_right") }) Add(name, sym, Bar.Logo().First(i => i?.Text.TrimEnd('…') == name).Act); return l;
    }

    protected override void Body()
    {
        Look0(); float w = Wide0(all), x = Pad, y = Pad, under = all ? 58 : 94, h = Ease("h", all ? Hg : Typing ? under + Math.Min(hits.Count, Rows) * RowH + 14 : 56, .30f, .9f); G.Zoom(.92f + .08f * Seen, Pad + w / 2, all ? Pad + Hg : Pad + 28); G.Glass(x, y, w, h, 28, Look.Panel); Zone(Pad, Pad, Pad + (int)w, Pad + (int)h);
        var top = !all && Typing && sel >= 0 && sel < hits.Count ? hits[sel] : null; G.Sym("search", x + 30, y + 28, 20, Look.Soft); f.Draw(all ? "Applications" : "Search", x + 52, y + 28, 20, w - (top == null ? 80 : 120));
        if (top != null) { Face(top, x + w - 46, y + 13, 30); float tx = x + 60 + G.Wide(q, 20); if (tx + G.Wide("— " + top.Do, 20) < x + w - 56) G.Text("— " + top.Do, tx, y + 28, 20, Look.Soft.At(.42f)); }
        if (MX != lastX || MY != lastY) { lastX = MX; lastY = MY; if (MY > y + under) sel = -1; } bool moved = sel == -1; if (!Typing) { if (all) Grid(x, y, w, h, moved); return; }
        G.Clip(new(x, y + 56, w, Math.Max(0, h - 56))); G.Box(x + 18, y + 57, w - 36, 1, 0, Look.Line); if (!all) { float cx = x + 18; foreach (int i in has) if (Chip("kind" + i, ref cx, y + 67, kinds[i], kind == i)) { kind = kind == i ? -1 : i; sel = 0; scroll = 0; moved = false; Mix(); Dirty = true; } } G.Clip(null); List(x, y + under, w, h - under - 8, moved);
    }
    bool Chip(string id, ref float x, float y, string s, bool on) { float w = G.Wide(s, 12.5f, 500) + 24, a = Ease(id, on, .2f), at = x; x += w + 8; G.Box(at, y, w, 26, 13, Look.Fill(.9f)); if (a > .01f) G.Box(at, y, w, 26, 13, Look.Accent.At(a)); G.Text(s, at + w / 2, y + 12.5f, 12.5f, on ? Look.Gray(1) : Look.Ink, 500, 0); return Click(id, at, y, w, 26); }
    static void Face(Entry e, float x, float y, float s)
    {
        if (e.Group == 0) G.Icon(e.Pic, x, y, s, Set.I.IconRound, Set.Of(e.Name), 0, 1, false); else if (e.Group != 2) { G.Box(x, y, s, s, s * .25f, e.Group == 1 ? Look.Gray(.5f) : Look.Accent); G.Sym(e.Sym, x + s / 2, y + s / 2, s * .56f, Look.Gray(1)); }
        else if (Names.Pic(e.Path) is { } t) { float k = s / Math.Max(t.W, t.H); G.Image(t, x + (s - t.W * k) / 2, y + (s - t.H * k) / 2, t.W * k, t.H * k); } else G.Sym("doc_fill", x + s / 2, y + s / 2, s * .8f, Look.Soft);
    }
    void List(float x, float y, float w, float h, bool mouse)
    {
        float most = Math.Max(0, (hits.Count - Rows) * RowH); scroll = Math.Clamp(scroll - Wheel * RowH * 2, 0, most); float s = Ease("ls", scroll, .16f); G.Clip(new(x, y, w, Math.Max(0, h)));
        for (int i = 0; i < hits.Count; i++)
        {
            float ry = y + 6 + i * RowH - s; if (ry > y + h || ry < y - RowH) continue; var e = hits[i]; bool over = Over(x + 8, ry, w - 16, RowH) && MY > y && MY < y + h; if (mouse && over) sel = i; bool lit = sel == i; if (lit) G.Box(x + 8, ry, w - 16, RowH - 2, 14, Look.Fill(1.4f));
            Face(e, x + 18, ry + 7, 32); G.Text(e.Name, x + 62, ry + 15, 14, Look.Ink, 600, -1, w - 90); G.Text(e.Say ?? e.Kind switch { 1 => "Game", 2 => "Utility", _ => "App" }, x + 62, ry + 32, 12, Look.Soft, 400, -1, w - 90);
            if (Up && over && lit) Go(e); if (RUp && over && e.Group is 0 or 2) More(e);
        }
        G.Clip(null); if (sel < 0) sel = 0;
    }
    void Grid(float x, float y, float w, float h, bool mouse)
    {
        float tx = x + 18; string[] tabs = ["All", "Apps", "Games", "Utilities"]; for (int i = 0; i < 4; i++) if (Chip("tab" + i, ref tx, y + 56, tabs[i], tab == i)) { tab = i; Dirty = true; }
        float top = y + 92, gh = h - 100, most = Math.Max(0, (hits.Count + Cols - 1) / Cols * CellH + 8 - gh); scroll = Math.Clamp(scroll - Wheel * CellH, 0, most); float s = Ease("gs", scroll, .20f), left = x + (w - Cols * CellW) / 2; G.Clip(new(x + 4, top, w - 8, gh));
        for (int i = 0; i < hits.Count; i++)
        {
            float cx = left + i % Cols * CellW, cy = top + 4 + i / Cols * CellH - s; if (cy > top + gh || cy < top - CellH) continue; var e = hits[i]; bool over = Over(cx, cy, CellW, CellH) && MY > top && MY < top + gh; if (mouse && over) sel = i; float o = Ease("g" + e.Path, sel == i, .14f), p = Ease("p" + e.Path, Active == "a" + i && over, .12f);
            if (o > .01f) G.Box(cx + 3, cy, CellW - 6, CellH - 4, 16, Look.Fill(.9f * o)); G.Icon(e.Pic, cx + (CellW - 60) / 2f, cy + 9, 60, Set.I.IconRound, Set.Of(e.Name), p, Ease("pic" + e.Path, e.Pic.Pic != null, .24f)); G.Text(e.Name, cx + CellW / 2f, cy + 83, 11.5f, Look.Ink, 500, 0, CellW - 14); if (Click("a" + i, cx, cy, CellW, CellH) && over) Go(e); if (RUp && over) More(e);
        }
        G.Clip(null); if (most > 0) { float bh = Math.Max(30, gh * gh / (gh + most)); G.Box(x + w - 9, top + (gh - bh) * s / most, 4, bh, 2, Look.Soft.At(.35f)); } if (hits.Count == 0) G.Text("Looking for your apps…", x + w / 2, y + h / 2, 14, Look.Soft, 400, 0);
    }
    void Go(Entry e) { Close(); if (e.Act != null) App.Post(e.Act); else if (e.Path == Dock.SettingsApp) App.Post(() => SettingsWindow.Toggle(mon, 0, true)); else if (e.Name == "Finder") N.Open("explorer.exe"); else Dock.Launch(e.Launch); }
    void More(Entry e)
    {
        N.GetCursorPos(out var c); var l = new List<MI> { new(e.Do, () => Go(e)) }; if (e.Group == 0) { bool kept = Dock.Has(e); l.Add(new(kept ? "Remove from Dock" : "Keep in Dock", () => Dock.Keep(e, !kept))); } if (e.Do == "Open" && Path.Exists(e.Exe)) l.Add(new("Show in Finder", () => Names.Show(e.Exe)));
        App.Post(() => Menu.Open(null, "app", l, c.X, c.Y, 1));
    }
    protected override void Char(char c) => f.Char(c);
    protected override void Key(int k)
    {
        Look0(); int step = Typing ? 1 : Cols; if (k == 27 && Typing) { f.Text = ""; Dirty = true; return; } if (k == 13) { if (sel >= 0 && sel < hits.Count) Go(hits[sel]); return; }
        if (k is 40 or 38 || !Typing && k is 37 or 39 && !Typing) { int by = k switch { 40 => step, 38 => -step, 39 => 1, _ => -1 }; sel = sel < 0 ? 0 : Math.Clamp(sel + by, 0, hits.Count - 1); float at = Typing ? sel * RowH : sel / Cols * CellH, size = Typing ? RowH : CellH, view = Typing ? Rows * RowH : Hg - 108; if (at < scroll) scroll = at; else if (at + size > scroll + view) scroll = at + size - view; Dirty = true; return; }
        base.Key(k);
    }
}
