using System.Text.Json;
namespace MacLook;

/// One widget as it is saved. X, Y = how far its top right corner is from the top right corner of its screen. Arg = the city, the pictures...
sealed class Placed { public string Kind = "", Arg = "", On = ""; public int Size, Screen, Style = -1; public float X, Y; [System.Text.Json.Serialization.JsonIgnore] public float L, T; [System.Text.Json.Serialization.JsonIgnore] public Mon M; } // Style = its own look, or -1: like the others. On = its monitor. L, T = where it is now: at X, Y, unless the screen has become too small for that
/// Done = when it was ticked off; a moment later it goes.
sealed class Todo { static int count; public readonly int Id = ++count; public string Text = ""; [System.Text.Json.Serialization.JsonIgnore] public long Done; }

/// The pictures of one photo widget, one after the other.
sealed class Album
{
    readonly string[] files; int at = -1, tries; bool busy, gone; public Tex Pic, Old; public int Turn; public bool Lost; public long Due; readonly Action then;
    public Album(string arg, Action then) { files = arg.Split('|', StringSplitOptions.RemoveEmptyEntries); at = files.Length > 1 ? Random.Shared.Next(files.Length) : -1; this.then = then; if (files.Length > 0) Load(); }
    public void Next() { if (files.Length > 1) Load(); }
    public int Count => files.Length; public int Now => Math.Max(at, 0); public void Go(int i) { at = ((i - 1) % files.Length + files.Length) % files.Length; Load(); }
    readonly Dictionary<int, Tex> small = new(); readonly HashSet<int> coming = new();
    /// A smaller copy of one of the pictures, for the stack; null until it has been loaded.
    public Tex Card(int i) { i = (i % files.Length + files.Length) % files.Length; if (small.TryGetValue(i, out var t) || !coming.Add(i)) return t; Task.Run(async () => { try { var (px, w, h) = await Photo.Read(files[i], 480); App.Post(() => { if (gone) return; small[i] = G.Picture(px, w, h); then(); if (Pop.Cur is Fan f) f.Dirty = true; }); } catch (Exception e) { App.Log("photo: " + e.Message); } }); return null; }
    async void Load()
    {
        if (busy) return; busy = true; at = (at + 1) % files.Length; Due = Environment.TickCount64 + 10 * 60_000;
        try { var f = files[at]; var (px, w, h) = await Task.Run(() => Photo.Read(f, 1200)); if (gone) return; Old?.Dispose(); Old = Pic; Pic = G.Picture(px, w, h); Turn++; Lost = false; tries = 0; }
        catch (Exception e) { App.Log("photo: " + e.Message); if (++tries < files.Length) App.Post(Load); else Lost = Pic == null; }
        busy = false; then();
    }
    public void Free() { gone = true; Pic?.Dispose(); Old?.Dispose(); Pic = Old = null; foreach (var t in small.Values) t.Dispose(); small.Clear(); }
}

/// The widgets on the desktop.
static class Board
{
    public sealed record Kind(string Id, string Name, string Icon, string Say, int[] Sizes, Func<bool> Here = null);
    public static readonly Kind[] Kinds = [
        new("weather", "Weather", "cloud_sun_fill", "The weather now and in the days to come.", [0, 1, 2]), new("clock", "Clock", "clock_fill", "The time here or in another city.", [0, 1]), new("world", "World Clock", "globe", "The time in four cities.", [1]), new("calendar", "Calendar", "calendar", "Today, and the month around it.", [0, 1]),
        new("reminders", "Reminders", "list_bullet", "Things to do. Click a circle when something is done.", [0, 1, 2]), new("notes", "Notes", "square_pencil", "Click it and write.", [0, 1, 2]), new("timer", "Timer", "timer", "Rings when the time is up.", [0]), new("photos", "Photos", "photo_fill", "Your own pictures. Several take turns.", [0, 1, 2]), new("music", "Now Playing", "music_note", "What is playing, in any app.", [0, 1, 2]), new("record", "Record Player", "music_albums_fill", "Plays whatever you play. Put the arm on the record, or take it off.", [2, 0]), new("glassclock", "Glass Clock", "clock", "The time in large numbers, without a card.", [1]), new("countdown", "Countdown", "calendar_badge_plus", "Days until something you look forward to.", [0, 1]), new("year", "Year", "circle_grid_3x3_fill", "Every day of this year as a dot.", [1, 0]), new("memory", "Memory", "drop_fill", "How full the memory is. Shake it!", [0, 1]), new("system", "System", "speedometer", "How busy your PC is.", [0, 1]), new("network", "Network", "wifi", "What you download and upload right now.", [0, 1]), new("storage", "Storage", "tray_full_fill", "How full your drives are.", [0, 1]), new("screentime", "Screen Time", "hourglass", "Which apps you used today. Only this PC knows.", [0, 1]), new("battery", "Battery", "battery_100", "How full the battery is.", [0], () => Battery.Here)];
    sealed class Saved { public List<Placed> Widgets; public List<Todo> Todos = new(); } static Saved it = new(); static string File0 => Path.Combine(App.Home, "widgets.json"); static readonly JsonSerializerOptions how = new() { IncludeFields = true, WriteIndented = true };
    public static readonly List<Widget> Shown = new(); public static List<Todo> Todos => it.Todos; static List<Placed> All => it.Widgets; const float Step = 90, EdgeX = 16, EdgeY = 14; static bool up; static int minute = -1, tick;
    public static bool Editing => Pop.Cur is Gallery;
    /// Whether the hand for the seconds runs. Not on battery and not during a game.
    public static bool Sweeping => !Shell.Gaming && !Shell.Playing && (!Battery.Here || Battery.Plugged);

    public static void Load()
    {
        try { if (File.Exists(File0)) it = JsonSerializer.Deserialize<Saved>(File.ReadAllText(File0), how) ?? new(); } catch (Exception e) { App.Log(e); }
        if (it.Widgets != null) return; it.Widgets = new(); foreach (var (kind, size) in new[] { ("clock", 0), ("calendar", 0), ("weather", 1), ("system", 1) }) Add(kind, size, false); // the first start
    }
    public static List<Placed> Of(string kind) => (All ?? []).Where(p => p.Kind == kind).ToList();
    /// Keeps what a widget has to remember.
    public static void Note(Placed p, string arg) { p.Arg = arg; Save(); foreach (var w in Shown) if (w.P == p) w.Dirty = true; }
    static void Save() { if (!App.Shots) App.After("board-save", 400, () => { var t = File0 + ".new"; File.WriteAllText(t, JsonSerializer.Serialize(it, how)); File.Move(t, File0, true); }); }
    public static void Pretend(List<Placed> l, List<Todo> t = null) => it = new Saved { Widgets = l, Todos = t ?? new() };

    // ---- places ----
    static List<Mon> Mons => N.Monitors().OrderByDescending(m => m.Primary).ThenBy(m => m.R.L).ThenBy(m => m.R.T).ToList();
    static float Zoom(Mon m) => m.Z * Set.I.WidgetSize;
    /// Gives a widget a screen. It remembers the monitor, because the number changes when Windows counts the screens in another order. While two show the same, nobody knows which one is meant.
    static void Put(Placed p, List<Mon> l, int s) { var i = N.Ids(l[s].H); p.M = l[s]; if (i.Contains(p.On)) return; p.Screen = s; p.On = i.Count == 1 ? i[0] : ""; }
    static bool Free(Placed p, float x, float y) { var (w, h) = Face.Sizes[p.Size]; return !All.Any(o => { if (o == p || o.M?.H != p.M.H) return false; var (ow, oh) = Face.Sizes[o.Size]; return x < o.L + ow + 12 && o.L < x + w + 12 && y < o.T + oh + 12 && o.T < y + h + 12; }); }
    /// Finds the screen and the place of every widget. If a screen has become too small for some of them, they move only for as long as that lasts.
    static void Spread()
    {
        var l = Mons; var ids = l.Select(m => N.Ids(m.H)).ToList(); foreach (var p in All) { int s = p.On == "" ? -1 : ids.FindIndex(i => i.Contains(p.On)); p.M = s >= 0 ? l[s] : l.ElementAtOrDefault(p.Screen); p.L = float.NaN; if (p.On == "" && p.M != null && ids[p.Screen].Count == 1) { p.On = ids[p.Screen][0]; Save(); } }
        var here = All.Where(p => p.M != null).ToList(); foreach (var p in here) { var (w, h) = Face.Sizes[p.Size]; var a = Shell.Area(p.M); float z = Zoom(p.M); if (p.X + w <= a.W / z && p.Y + h <= a.H / z && Free(p, p.X, p.Y)) (p.L, p.T) = (p.X, p.Y); } foreach (var p in here) if (float.IsNaN(p.L)) Fit(p);
    }
    /// The free place nearest to X, Y; fresh = the first free one, from the top right corner on.
    static void Fit(Placed p, bool fresh = false)
    {
        var (w, h) = Face.Sizes[p.Size]; var a = Shell.Area(p.M); float z = Zoom(p.M), W = a.W / z, H = a.H / z, best = float.MaxValue, bx = Math.Clamp(p.X, 0, Math.Max(0, W - w)), by = Math.Clamp(p.Y, 0, Math.Max(0, H - h));
        for (int i = 0; EdgeX + i * Step + w <= W - 4; i++) for (int j = 0; EdgeY + j * Step + h <= H - 4; j++) { float x = EdgeX + i * Step, y = EdgeY + j * Step, d = fresh ? i / 4 * 1e6f + j * 1e3f + i : (x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y); if (d < best && Free(p, x, y)) { best = d; bx = x; by = y; } } p.L = bx; p.T = by;
    }
    /// Where the window of a widget goes, from the corner of its screen.
    public static (float x, float y) At(Mon m, Placed p) { var a = Shell.Area(m); float z = Zoom(m); return ((a.R - m.R.L) / z - p.L - Face.Sizes[p.Size].w - Widget.Pad, (a.T - m.R.T) / z + p.T - Widget.Pad); }

    static void Make(Placed p, bool pop) { if (!Set.I.Widgets || p.M is not { } m) return; var w = new Widget(m, m with { Z = Zoom(m) }, p, pop); Shown.Add(w); if (Shell.Full(m.R)) return; w.Show(true); if (up) Raise(w); }
    /// Makes all widgets again; after a change that concerns all of them.
    public static void Build() { foreach (var w in Shown.ToArray()) w.Destroy(); Spread(); foreach (var p in All) Make(p, false); Wake(); }
    /// Starts what some widgets need all the time, and stops it once they are gone.
    static void Wake()
    {
        static bool Round(Widget w) => w.P is { Kind: "clock", Size: 0 }; if (Shown.Any(Round)) App.Every("sweep", 33, () => { if (Sweeping) foreach (var w in Shown) if (Round(w)) w.Dirty = true; }); else App.Stop("sweep");
        if (Set.I.Widgets && !App.Shots && Of("screentime").Count > 0) App.Every("spent", Spent.Step * 1000, Spent.Count); else App.Stop("spent"); Egg.Wind();
    }
    /// The dock or the bar takes another part of the screen.
    public static void Place() { if (Shown.Count > 0) Spread(); foreach (var w in Shown) w.Place(); }
    public static void Touch(string kind) { foreach (var w in Shown) if (w.P.Kind == kind) w.Dirty = true; if (Pop.Cur is Gallery g) g.Dirty = true; }

    // ---- changes ----
    public static Placed Add(string kind, int size, bool show = true)
    {
        var p = new Placed { Kind = kind, Size = size, Arg = kind == "world" ? Face.Cities : kind == "weather" ? All.FirstOrDefault(o => o.Kind == "weather" && o.Arg != "")?.Arg ?? "" : "" }; var l = Mons; Put(p, l, show && Pop.Cur is Gallery g ? Math.Max(0, l.FindIndex(q => q.R.Equals(g.On.R))) : 0);
        Fit(p, true); (p.X, p.Y) = (p.L, p.T); All.Add(p); Save(); if (show) { Make(p, true); Wake(); } return p;
    }
    public static void Remove(Widget w) { All.Remove(w.P); Save(); w.Leave(); Wake(); }
    public static void Change(Placed p, Action<Placed> how, bool place = false) { var was = Face.Sizes[p.Size]; how(p); var now = Face.Sizes[p.Size]; if (place && p.M != null) { bool own = p.L == p.X && p.T == p.Y; Fit(p); if (own) (p.X, p.Y) = (p.L, p.T); } Save(); foreach (var w in Shown.Where(w => w.P == p).ToArray()) { w.Destroy(); Make(p, false); if (was != now && Shown.Count > 0) Shown[^1].Grow(MathF.Sqrt(was.w * was.h / (now.w * now.h))); } Wake(); }
    /// Let go somewhere: it takes the nearest free place there, on whichever screen that is.
    public static void Drop(Widget w, int x, int y)
    {
        var p = w.P; var (ww, wh) = Face.Sizes[p.Size]; int cx = x + (int)(w.Z * (Widget.Pad + ww / 2)), cy = y + (int)(w.Z * (Widget.Pad + wh / 2)); var l = Mons; int s = l.FindIndex(m => cx >= m.R.L && cx < m.R.R && cy >= m.R.T && cy < m.R.B); if (s < 0) s = Math.Max(0, l.FindIndex(m => m.H == p.M.H)); bool other = l[s].H != p.M.H; Put(p, l, s); var a = Shell.Area(p.M); float z = Zoom(p.M);
        p.X = (a.R - x) / z - Widget.Pad - ww; p.Y = (y - a.T) / z + Widget.Pad; Fit(p); (p.X, p.Y) = (p.L, p.T); Save(); if (other) Change(p, _ => { }); else w.Place(true);
    }

    public static void Open(Placed p) { if (Shown.FirstOrDefault(w => w.P == p) is { } w) App.Post(() => new Paper(w.On, p, w.X + w.PW / 2, w.Y + w.PH / 2).Open()); }
    /// Turns a widget around: on its back it can be changed.
    public static void Flip(Placed p) { if (Shown.FirstOrDefault(w => w.P == p) is { } w) App.Post(() => new Back0(w).Open()); }
    public static void Write(Placed p) { if (Shown.FirstOrDefault(w => w.P == p) is { } w) App.Post(() => new Jot(w.On, w.X + w.PW / 2, w.Y + (int)(w.Z * Widget.Pad)).Open()); }
    public static void AddTodo(string s) { Todos.Insert(0, new Todo { Text = s }); Save(); Touch("reminders"); }
    public static void Check(Todo t) { t.Done = t.Done > 0 ? 0 : Environment.TickCount64; Touch("reminders"); if (t.Done > 0) App.After("todo" + t.Id, 1400, () => { if (t.Done == 0) return; Todos.Remove(t); Save(); Touch("reminders"); }); }
    public static void PickCity(Placed p, bool more = false) { var m = Shown.FirstOrDefault(w => w.P == p)?.On ?? Mons[0]; App.Post(() => new CityPick(m, c => Change(p, p => p.Arg = more ? string.Join(";", City.List(p.Arg).Append(c).Select(c => c.Key)) : c.Key)).Open()); }
    public static void PickPhotos(Placed p) => Files.PickMany(l => Change(p, p => p.Arg = string.Join("|", l)));

    public static List<MI> Options(Widget w)
    {
        var p = w.P; var l = new List<MI>(); var k = Kinds.First(k => k.Id == p.Kind);
        switch (p.Kind)
        {
            case "weather": l.Add(new("Choose City…", () => PickCity(p))); break; case "clock": l.Add(new("Choose City…", () => PickCity(p))); l.Add(new("Time on This PC", () => Change(p, p => p.Arg = ""), Tick: p.Arg == "")); break;
            case "world": { var c = City.List(p.Arg); l.Add(new("Add City…", () => PickCity(p, true), On: c.Count < 4)); if (c.Count > 1) foreach (var o in c) l.Add(new("Remove " + o.Name, () => Change(p, p => p.Arg = string.Join(";", c.Where(q => q != o).Select(q => q.Key))))); break; }
            case "photos": l.Add(new("Choose Photos…", () => PickPhotos(p))); if (p.Arg.Contains('|')) l.Add(new("Next Photo", () => w.Pics?.Next())); break; case "reminders": l.Add(new("New Reminder…", () => Write(p))); break; case "calendar": l.Clear(); break;
            case "glassclock": l.Add(new("Choose City…", () => PickCity(p))); l.Add(new("Time on This PC", () => Change(p, p => p.Arg = ""), Tick: p.Arg == "")); break; case "countdown": l.Add(new("Edit…", () => Flip(p))); break;
            case "notes": l.Add(new("Edit…", () => Open(p))); break; case "timer": { var e = Egg.Of(p); foreach (int m in (int[])[1, 3, 5, 10, 15, 25, 45, 60, 90]) l.Add(new(Egg.Say(m * 60), () => Egg.Set(p, m * 60), Tick: e.Length == m * 60)); break; }
        }
        if (l.Count > 0) l.Add(null); if (k.Sizes.Length > 1) { foreach (int s in k.Sizes) l.Add(new(Face.Names[s], () => Change(p, p => p.Size = s, true), Tick: s == p.Size)); l.Add(null); } if (p.Kind is not ("glassclock" or "photos")) { string[] n = ["Clear", "Frosted", "Solid"]; l.Add(new(p.Kind == "music" ? "Automatic" : "Like the Others", () => Style(-1), Tick: p.Style < 0)); for (int i = 0; i < 3; i++) { int j = i; l.Add(new(n[i], () => Style(j), Tick: p.Style == i)); } l.Add(null); void Style(int v) { p.Style = v; Save(); foreach (var o in Shown) if (o.P == p) o.Dirty = true; } } l.Add(new("Remove Widget", () => Remove(w))); l.Add(null); l.Add(new("Edit Widgets…", Edit)); return l;
    }
    public static void Edit() { var m = Shell.Here; if (!Set.I.Widgets) { Set.I.Widgets = true; Set.Changed(); Build(); } Pop.Toggle("gallery", () => new Gallery(m)); }

    // ---- while it runs ----
    /// "Show desktop" lifts the desktop above all windows; the widgets have to go with it.
    public static void Lift(bool on) { if (on == up) return; up = on; foreach (var w in Shown) if (w.Visible) { if (on) Raise(w); else w.Layer(1); } }
    static void Raise(Widget w) { w.Layer(-1); Pop.Cur?.Layer(-1); } // above everything, or the next click on the desktop would cover it; an open panel stays above it
    public static void Hide(Func<RECT, bool> full) { foreach (var w in Shown.ToArray()) w.Show(!full(w.On.R)); }
    public static void Tick()
    {
        if (Shown.Count == 0) return; tick++; bool Need(string k) => Shown.Any(w => w.P.Kind == k && w.Visible && !w.Covered); if (tick % 4 == 0 && (Need("music") || Need("record"))) Player.Look(); if (tick % 5 == 0 && (Need("system") || Need("memory"))) Stats.Read(); if (tick % 3 == 0 && Need("network")) { Stats.Traffic(); Touch("network"); } if ((tick % 25 == 0 || Stats.Drives.Count == 0) && Need("storage")) Stats.Room(); long now = Environment.TickCount64; foreach (var w in Shown) { if (w.Stale) w.Dirty = true; if (w.Pics is { } a && now > a.Due) a.Next(); }
        int m = DateTime.Now.Minute; if (m != minute) { minute = m; foreach (var w in Shown) w.Dirty = true; }
    }
}

sealed class Widget : Surface
{
    public const int Pad = 34; public readonly Placed P; public readonly Mon On; public Album Pics; readonly float w, h; bool leaving, moving, held; POINT grab, home; long inkAt; int looks; float ink = -1, dim;
    public Widget(Mon on, Mon m, Placed p, bool pop) : base(m, Board.At(on, p).x, Board.At(on, p).y, Face.Sizes[p.Size].w + 2 * Pad, Face.Sizes[p.Size].h + 2 * Pad, true, title: "Widget", low: true)
    {
        P = p; On = on; (w, h) = Face.Sizes[p.Size]; home = new() { X = X, Y = Y }; if (pop) Kick("seen", 0); if (p.Kind == "photos" && p.Arg != "") Pics = new Album(p.Arg, () => Dirty = true); if (p.Kind == "countdown" && Face.Aim(p).pic is { Length: > 0 } pic) Pics = new Album(pic, () => Dirty = true);
    }
    public override float Sigma => Set.I.WidgetStyle == 0 ? Look.Mix(4, 15, Set.I.Glass) : 14; public override RECT GlassZone => new() { L = SX(Pad), T = SY(Pad), R = SX(Pad + w), B = SY(Pad + h) };
    public override void Destroy() { Board.Shown.Remove(this); Pics?.Free(); base.Destroy(); }
    (long, int, int) judged;
    /// The wallpaper or the place has changed since the colour of the text was chosen.
    public bool Stale => judged != (Desk.Ground, X, Y) && Environment.TickCount64 > inkAt + Pause; int Pause => moving || looks < 3 ? 1500 : 5000;
    public void Leave() { leaving = true; Dirty = true; }
    /// It had another size before, and goes from that to its own.
    public void Grow(float from) { Kick("size", from); Dirty = true; }
    /// Goes to its place; glide = from where it is now.
    public void Place(bool glide = false) { var (x, y) = Board.At(On, P); home = new() { X = On.R.L + (int)MathF.Round(x * Z), Y = On.R.T + (int)MathF.Round(y * Z) }; if (glide) { Kick("gx", X - home.X); Kick("gy", Y - home.Y); Dirty = true; } else if (X != home.X || Y != home.Y) Move(home.X, home.Y); }

    protected override void Draw()
    {
        var o = Set.I; Calm = false; if (Down || RUp) { if (!Board.Editing) Pop.Down(); held = Down && Over(Pad, Pad, w, h); } if (held && Held && !moving && !o.WidgetLock && Active != "minus" && Active?.StartsWith('!') != true && MathF.Max(MathF.Abs(DragX), MathF.Abs(DragY)) > 5) { moving = true; Active = "move"; N.GetCursorPos(out grab); grab.X -= X; grab.Y -= Y; }
        if (moving) { if (Held) { N.GetCursorPos(out var c); if (c.X - grab.X != X || c.Y - grab.Y != Y) Move(c.X - grab.X, c.Y - grab.Y); } else { moving = held = false; looks = 0; Active = null; App.Post(() => Board.Drop(this, X, Y)); } } else if (!Held) { float gx = Ease("gx", 0, .34f, .85f), gy = Ease("gy", 0, .34f, .85f); int x = home.X + (int)MathF.Round(gx), y = home.Y + (int)MathF.Round(gy); if (Busy && (x != X || y != Y) || X != home.X && gx == 0 || Y != home.Y && gy == 0) Move(x, y); }

        float s = Ease("seen", leaving ? 0 : 1, leaving ? .24f : .42f, leaving ? 1 : .78f), lift = Ease("lift", moving, .2f); if (leaving && s < .02f) { App.Post(Destroy); return; } G.Alpha = Math.Clamp(s * 1.4f, 0, 1) * (1 - .45f * Ease("dim", o.WidgetDim && Shell.Front != null && !Board.Editing && MX < -9000, .4f)); float size = Ease("size", 1, .48f, .80f), press = Ease("press", Held && Active != null && Active[0] != '!' && !moving, .16f); if (size != 1) G.Zoom(size, Pad + w, Pad); else G.Zoom(.7f + .3f * s + .03f * lift - .03f * press, Pad + w / 2, Pad + h / 2);
        var (glass, fill, fix) = Face.Plate(P, P.Style >= 0 ? P.Style : o.WidgetStyle, true); bool bare = P.Kind == "glassclock", mist = Face.Coloured(P); if (mist) fix = 1; long now = Environment.TickCount64;
        var spot = (Desk.Ground, X, Y); if (fix >= 0) (ink, judged) = (fix, spot); else if (ink < 0 || judged != spot && now > inkAt + Pause && (moving || !App.Moving)) { judged = spot; inkAt = now; looks++; float l = Desk.Luma(SX(Pad), SY(Pad), w * Z, h * Z, true); ink = ink < 0 ? l > .66f ? 0 : 1 : ink > .5f ? l > .72f ? 0 : 1 : l < .58f ? 1 : 0; float d = Math.Clamp(ink > .5f ? (l - .22f) * .95f : (.92f - l) * 1.1f, 0, .42f); if (Math.Abs(d - dim) > .06f) dim = d; } float v = Ease("ink", ink, .5f); if (fix < 0) glass = glass with { Tint = new(v > .5f ? .04f : 1), TintA = Math.Min(.9f, glass.TintA + Ease("dim2", dim, .5f)) }; // the closer the desktop comes to the colour of the text, the more the glass holds against it
        if (mist) { G.Box(Pad + 3, Pad + 5, w - 6, h, Face.R, Look.Gray(0, .22f)); Face.Mist(this, Pad, Pad, w, h); } else if (bare) { } else if (P.Kind != "photos" || Pics?.Pic == null) G.Glass(Pad, Pad, w, h, Face.R, glass); else G.Box(Pad + 3, Pad + 5, w - 6, h, Face.R, Look.Gray(0, .22f)); if (fill is { } f && !mist) G.Fall(Pad, Pad, w, h, Face.R, f.top, f.low); Face.Draw(this, P, new Pen(v), Pad, Pad, true, Pics);
        float e = Ease("edit", Board.Editing && !leaving, .22f); if (e > .01f) { float cx = Pad + 7, cy = Pad + 7; G.Dot(cx, cy + 1, 12.5f * e, Look.Gray(0, .22f)); G.Dot(cx, cy, 12 * e, Look.Gray(.93f)); G.Line(cx - 5 * e, cy, cx + 5 * e, cy, Look.Gray(.15f), 2, true); if (Click("minus", cx - 13, cy - 13, 26, 26)) App.Post(() => Board.Remove(this)); }
        if (RUp) { int x = SX(MX), y = SY(MY); App.Post(() => Menu.Open(this, "widget", Board.Options(this), x, y, 2)); } float z = e > .5f ? 6 : 0; if (!Held) Zone(Pad - z, Pad - z, Pad + w, Pad + h);
    }
}

/// Where widgets are chosen, at the bottom of the screen.
sealed class Gallery : Pop
{
    public const int Row = 30; const int Pad = 40, Side = 190; static List<Board.Kind> Kinds => Board.Kinds.Where(k => k.Here == null || k.Here()).ToList(); static readonly int Hg = Math.Max(372, 28 + Kinds.Count * Row); public readonly Mon On; readonly float wd; int at; static int last;
    static float Width(Mon m) => Math.Min(980, m.Wd - 60);
    public Gallery(Mon m) : base("gallery", m, (m.Wd - Width(m)) / 2 - Pad, m.Hg - Hg - 14 - Pad - (Shell.Dock?.Screen.R.Equals(m.R) == true && Set.I.Side == 0 && !Set.I.DockHide ? Shell.Dock.Room / m.Z : 0), Width(m) + 2 * Pad, Hg + 2 * Pad) { On = m; wd = Width(m); at = last; Zone(Pad, Pad, Pad + wd, Pad + Hg); foreach (var w in Board.Shown) w.Dirty = true; if (App.Shots) return; Shell.Bare(true); App.After("gallery", 700, () => { if (Cur == this) N.SetForegroundWindow(In); }); }
    public override void Destroy() { base.Destroy(); foreach (var w in Board.Shown) w.Dirty = true; }
    protected override void Focus(bool on) { } // stays while widgets are moved on the desktop; an app that comes to the front closes it (see Shell.Focus)
    public override void Close() { base.Close(); if (!App.Shots) Shell.Bare(false); foreach (var w in Board.Shown) w.Dirty = true; }
    protected override float OpenTime => .46f;
    protected override void Body()
    {
        var l = Kinds; at = last = Math.Clamp(at, 0, l.Count - 1); float x = Pad, y = Pad + (1 - Seen) * 60, a = G.Alpha; var panel = Look.Panel; G.Glass(x, y, wd, Hg, 28, panel with { TintA = Math.Max(.78f, panel.TintA) });
        for (int i = 0; i < l.Count; i++) { float ry = y + 14 + i * Row; float on = Ease("k" + i, at == i, .16f); if (on > .01f) G.Box(x + 12, ry + 1, Side - 12, Row - 2, 9, Look.Accent.At(on)); else if (Over(x + 12, ry, Side - 12, Row)) G.Box(x + 12, ry + 1, Side - 12, Row - 2, 9, Look.Fill(.8f)); var c = at == i ? Look.Gray(1) : Look.Ink; G.Sym(l[i].Icon, x + 31, ry + 15, 15, c); G.Text(l[i].Name, x + 50, ry + 14.5f, 13, c, 500); if (Click("kind" + i, x + 12, ry, Side - 12, Row)) { at = i; Dirty = true; } }
        G.Box(x + Side + 12, y + 18, 1, Hg - 36, 0, Look.Line); var k = l[at]; float left = x + Side + 24, w = wd - Side - 36; G.Text(k.Name, left + w / 2, y + 28, 16, Look.Ink, 700, 0); G.Text(k.Say, left + w / 2, y + 49, 12.5f, Look.Soft, 400, 0, w);
        float inn = Ease("in" + k.Id, 1, .34f, .85f, App.Shots ? 1 : 0), room = Hg - 154, sum = k.Sizes.Sum(s => Face.Sizes[s].w) , gap = 26, z = Math.Min(1, (w - gap * (k.Sizes.Length - 1)) / sum); if (k.Sizes.Contains(2)) z = Math.Min(z, room / 344); float px = left + (w - sum * z - gap * (k.Sizes.Length - 1)) / 2, low = y + 66 + room; int style = Set.I.WidgetStyle;
        foreach (int s in k.Sizes)
        {
            var (fw, fh) = Face.Sizes[s]; var p = new Placed { Kind = k.Id, Size = s, }; float pw = fw * z, ph = fh * z, py = y + 66 + (room - ph) / 2; bool over = Over(px, py, pw, ph); float o = Ease("o" + k.Id + s, over, .18f), press = Ease("p" + k.Id + s, Active == "add" + s, .12f), q = z * (.92f + .08f * inn) * (1 + .035f * o - .05f * press); G.Alpha = a * Math.Clamp(inn * 1.3f, 0, 1);
            G.Zoom(q, px + pw / 2, py + ph / 2); float dx = px + pw / 2 - fw / 2, dy = py + ph / 2 - fh / 2; var (glass, fill, ink) = Face.Plate(p, style == 0 ? 1 : style, false); if (k.Id == "glassclock") { G.Fall(dx, dy, fw, fh, Face.R, Look.C(0x3E7BC8), Look.C(0x8FB6E8)); ink = 1; } else G.Glass(dx, dy, fw, fh, Face.R, glass with { TintA = style == 2 ? 1 : .86f, Tint = new(Look.Dark ? .20f : 1) }); if (fill is { } f) G.Fall(dx, dy, fw, fh, Face.R, f.top, f.low); Face.Draw(this, p, new Pen(ink), dx, dy, false); G.Zoom(1, 0, 0);
            if (o > .01f) { G.Dot(px + 3, py + 3, 11 * o, Look.C(0x30D158)); G.Sym("plus", px + 3, py + 3, 12 * o, Look.Gray(1)); } G.Text(Face.Names[s], px + pw / 2, low + 14, 12, Look.Soft, 600, 0); if (Click("add" + s, px, py, pw, ph)) { var id = k.Id; App.Post(() => Board.Add(id, s)); } px += pw + gap;
        }
        G.Alpha = a; G.Text("Click one to put it on the desktop. Drag widgets to move them.", left, y + Hg - 29, 11.5f, Look.Soft, 400, -1, w - 100); if (Push("done", x + wd - 90, y + Hg - 29, 72, "Done", true)) Back();
    }
}

/// Finds a city by its name.
sealed class CityPick : Pop
{
    const int Pad = 40, Wd = 400, RowH = 42; readonly Field f; readonly Action<City> then; List<City> hits = new(); int sel; string say = "", asked = "";
    public CityPick(Mon m, Action<City> then) : base("city", m, (m.Wd - Wd) / 2 - Pad, m.Hg / 4 - Pad, Wd + 2 * Pad, 400 + 2 * Pad) { this.then = then; f = new Field(this, () => App.After("city", 260, Ask)); }
    public override void Destroy() { f.Stop(); App.Stop("city"); base.Destroy(); }
    async void Ask()
    {
        var q = asked = f.Text.Trim(); if (q.Length < 2) { hits = new(); say = ""; Dirty = true; return; } List<City> l = null; string t = ""; try { l = await City.Find(q); if (l.Count == 0) t = "No city with that name"; } catch (Exception e) { App.Log("city: " + e.Message); t = "No connection to the internet"; } if (Gone || asked != q) return; if (l != null) hits = l; say = t; sel = 0; Dirty = true;
    }
    protected override void Body()
    {
        int n = Math.Max(hits.Count, say != "" ? 1 : 0); float x = Pad, y = Pad, h = Ease("h", 56 + (n > 0 ? n * RowH + 12 : 0) + 30, .28f, .9f); G.Zoom(.92f + .08f * Seen, Pad + Wd / 2f, Pad + 28); G.Glass(x, y, Wd, h, 26, Look.Panel); Zone(Pad, Pad, Pad + Wd, Pad + h); G.Sym("search", x + 28, y + 28, 18, Look.Soft); f.Draw("City", x + 48, y + 28, 18, Wd - 70); G.Clip(new(x, y + 54, Wd, Math.Max(0, h - 82))); if (hits.Count == 0 && say != "") G.Text(say, x + 26, y + 56 + 6 + RowH / 2, 13.5f, Look.Soft);
        for (int i = 0; i < hits.Count; i++) { float ry = y + 60 + i * RowH; bool over = Over(x + 8, ry, Wd - 16, RowH); if (over) sel = i; bool lit = sel == i; var c = lit ? Look.Gray(1) : Look.Ink; if (lit) G.Box(x + 8, ry, Wd - 16, RowH - 2, 13, Look.Accent); float nw = Math.Min(G.Wide(hits[i].Name, 14.5f, 600), 200); G.Text(hits[i].Name, x + 26, ry + RowH / 2 - 1.5f, 14.5f, c, 600, -1, 200); G.Text(hits[i].Where, x + 26 + nw + 10, ry + RowH / 2 - 1, 12.5f, lit ? c.At(.8f) : Look.Soft, 400, -1, Wd - nw - 64); if (Up && over) Go(); }
        G.Clip(null); G.Text("Cities and weather from Open-Meteo.com", x + Wd / 2, y + h - 17, 11, Look.Soft, 400, 0);
    }
    void Go() { if (sel < 0 || sel >= hits.Count) return; var c = hits[sel]; Back(); App.Post(() => then(c)); }
    protected override void Char(char c) => f.Char(c);
    protected override void Key(int k) { if (k == 13) Go(); else if (k is 38 or 40) { sel = Math.Clamp(sel + (k == 40 ? 1 : -1), 0, Math.Max(0, hits.Count - 1)); Dirty = true; } else base.Key(k); }
}

/// Takes down new reminders, one after the other.
sealed class Jot : Pop
{
    const int Pad = 40, Wd = 320; readonly Field f;
    static float Lx(Mon m, int x) => Math.Clamp((x - m.R.L) / m.Z - Wd / 2f, 8, m.Wd - Wd - 8);
    public Jot(Mon m, int x, int y) : base("jot", m, Lx(m, x) - Pad, Math.Clamp((y - m.R.T) / m.Z, 40, m.Hg - 200) - Pad, Wd + 2 * Pad, 84 + 2 * Pad) { f = new Field(this); Zone(Pad, Pad, Pad + Wd, Pad + 84); }
    public override void Destroy() { f.Stop(); base.Destroy(); }
    protected override void Body() { G.Zoom(.92f + .08f * Seen, Pad + Wd / 2f, Pad); G.Glass(Pad, Pad, Wd, 84, 24, Look.Panel); G.Circle(Pad + 28, Pad + 29, 8, Look.Soft, 1.5f); f.Draw("New reminder", Pad + 46, Pad + 29, 16, Wd - 66); G.Text(f.Text == "" ? "Esc closes" : "Enter adds it", Pad + 20, Pad + 62, 11.5f, Look.Soft); if (Push("add", Pad + Wd - 74, Pad + 60, 60, f.Text == "" ? "Done" : "Add", true)) Add(); }
    void Add() { var s = f.Text.Trim(); if (s == "") { Back(); return; } Board.AddTodo(s); f.Text = ""; Dirty = true; }
    protected override void Char(char c) => f.Char(c);
    protected override void Key(int k) { if (k == 13) Add(); else base.Key(k); }
}
