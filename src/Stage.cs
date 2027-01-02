using System.Numerics;
using System.Runtime.InteropServices;
namespace MacLook;

/// Stage Manager: the app in use stands alone in the middle, the others wait as small live pictures at the side. One strip for each screen.
/// Nothing is hidden for it: on each screen a window that shows the desktop, the cover, lies above the windows that wait and below those in use. If this program ends, the covers are gone and every window is where it was.
/// Only while the desktop itself is in use the windows that wait are minimized and the cover is gone, because nobody but Windows can bring the real desktop to the front.
sealed class Stage : Surface
{
    /// Windows that come and go together, front to back. Away = on their way, so the strip does not draw them.
    sealed class Group { public readonly int Id = ++ids; public readonly List<IntPtr> Wins = new(); public bool Away; }
    /// At = where the window is seen. Again = it was maximized when it was put aside, and becomes so again on the stage.
    sealed class Shot { public Tex Pic; public int Count; public RECT At; public bool Full, Again; }
    const float Step = 136, Wide = 180, Turn = 25 * MathF.PI / 180, Eye = 700; // measured in units on a screen 1920 wide; Eye = how far away the one who looks at the turned cards is
    static int ids; static readonly List<Stage> all = new(); static readonly Dictionary<IntPtr, Shot> shots = new(); static readonly Dictionary<IntPtr, long> fresh = new(); static readonly Dictionary<IntPtr, RECT> put = new(); static readonly List<IntPtr> side = new(); static IntPtr skip, grip; static RECT from; static bool bare, big, begin; static long calm; static N.WndProc proc;
    readonly Mon mon; readonly float f; readonly List<Group> line = new(); Group now, back; IntPtr cover, shell, thumb; readonly List<IntPtr> asleep = new(); long slept, woken; bool hide, peek, takes; long edge; (Group g, List<Genie.Trip> l)? held;

    public static bool On => all.Count > 0;
    /// The covers, the highest first; nothing lies between them. Another thread reads them too, so they are always replaced as a whole.
    static volatile IntPtr[] covers = []; public static bool Covers(IntPtr h) => Array.IndexOf(covers, h) >= 0;
    /// The window after which something has to be put to lie right above the covers.
    public static IntPtr Floor => covers.Length == 0 ? 1 : N.GetWindow(covers[0], 3);
    static bool Right => Set.I.Side == 1; // the dock is on the left then
    int Room => (int)MathF.Ceiling(Wide * f * Z); int Most => Math.Clamp((int)(Shell.Area(mon).H / Z / (Step * f)), 1, 6);
    RECT Strip => new() { L = Right ? mon.R.R - Room : mon.R.L, T = mon.R.T, R = Right ? mon.R.R : mon.R.L + Room, B = mon.R.B };
    IEnumerable<Group> Groups => now == null ? line : line.Prepend(now);
    static float Fit(Mon m) => Math.Clamp(m.Wd / 1920, .62f, 1.25f);
    Stage(Mon m) : base(m, 0, 0, 260 * Fit(m), m.Hg, false) { mon = m; f = Fit(m); Zone(0, 0, 0, 0); }

    // ---- on and off ----
    public static void Switch(bool on) { Set.I.Stage = on; Set.Changed(); if (on == On) return; if (on) Start(); else Stop(); Set.I.Stage = On; Shell.Claim(); Desk.Search(); Shell.Dock.Refresh(); }
    public static void Start()
    {
        if (On) return;
        if (proc == null) { proc = Route; var c = new N.WNDCLASSEX { cb = Marshal.SizeOf<N.WNDCLASSEX>(), proc = proc, name = "MacLookStage", cursor = N.LoadCursorW(0, 32512) }; N.RegisterClassExW(ref c); }
        foreach (var m in N.Monitors()) { var s = new Stage(m); all.Add(s); s.cover = N.CreateWindowExW(0x8000080, "MacLookStage", "MacLook", 0x80000000, m.R.L, m.R.T, m.R.W, m.R.H, 0, 0, 0, 0); if (!s.Picture()) { App.Log("Stage Manager: no picture of the desktop"); Stop(); return; } N.SetWindowPos(s.cover, 1, 0, 0, 0, 0, 0x53); }
        covers = all.Select(s => s.cover).ToArray(); foreach (var s in all) { s.Kick("off", 1); s.Put(true); } Claim(); Low(); Mission.Peek(true); begin = true;
        Listen(true); App.Every("strip", 40, () => { foreach (var s in all) s.Edge(); });
    }
    public static void Stop()
    {
        if (!On) return; Genie.Land(); App.Stop("strip"); Listen(false); foreach (var s in all.ToArray()) { s.Wake0(); if (s.thumb != 0) N.DwmUnregisterThumbnail(s.thumb); N.DestroyWindow(s.cover); s.Destroy(); } all.Clear(); covers = []; foreach (var s in shots.Values) s.Pic?.Dispose(); shots.Clear(); fresh.Clear(); put.Clear(); side.Clear(); grip = 0; Tell(); Low(); Mission.Peek(false);
    }
    static void Low() { foreach (var s in All) if (s.Low && s.Visible) s.Layer(1); }
    /// The desktop as Windows draws it, live and at no cost. Has to be asked for again when Explorer has started anew.
    bool Picture()
    {
        var d = N.GetShellWindow(); if (d == shell && d != 0) return true; if (thumb != 0) N.DwmUnregisterThumbnail(thumb); shell = thumb = 0; if (d == 0 || N.DwmRegisterThumbnail(cover, d, out thumb) != 0) { thumb = 0; return false; } shell = d; N.GetWindowRect(d, out var r);
        var t = new N.THUMB { f = 31, to = new() { R = mon.R.W, B = mon.R.H }, from = new() { L = mon.R.L - r.L, T = mon.R.T - r.T, R = mon.R.R - r.L, B = mon.R.B - r.T }, see = 255, on = 1 }; return N.DwmUpdateThumbnailProperties(thumb, ref t) == 0;
    }
    /// Maximized windows leave room for the strip.
    public static void Take(Mon m, ref RECT r) { if (Set.I.StageHide || all.Find(s => s.mon.R.Equals(m.R)) is not { } s) return; if (Right) r.R -= s.Room; else r.L += s.Room; }
    public static void Claim() { foreach (var s in all) s.Claim0(); zones = all.Select(s => s.Strip).ToArray(); }
    void Claim0() { int x = Right ? mon.R.R - PW : mon.R.L; if (x != X) Move(x, mon.R.T); if (Set.I.StageHide) Release(); else Reserve(Right ? 2u : 0u, Strip); Aim(); }
    public static void Hide(Func<RECT, bool> full) { foreach (var s in all) s.Put(!full(s.mon.R)); }
    /// What is shown goes to the very top, but this belongs under the dock.
    void Put(bool on) { if (on == Visible) return; Show(on); if (on) foreach (var h in new[] { In, Out }) N.SetWindowPos(h, Shell.Dock.In, 0, 0, 0, 0, 0x213); }

    // ---- which windows ----
    /// Those of which pictures are needed: they wait, or may have to fly at any moment.
    public static IEnumerable<IntPtr> Wins => On ? all.SelectMany(s => s.Groups).SelectMany(g => g.Wins).Concat(fresh.Keys) : [];
    /// The windows in the strips. Another thread reads it too, so it is always replaced as a whole.
    static volatile HashSet<IntPtr> waiting = []; public static bool Waits(IntPtr h) => waiting.Contains(h);
    static void Tell() { var was = waiting; waiting = all.SelectMany(s => s.line).SelectMany(g => g.Wins).ToHashSet(); foreach (var h in was.Concat(waiting)) if (was.Contains(h) != waiting.Contains(h)) Lids.Follow(h); }
    public static void Wake() { foreach (var s in all) s.Dirty = true; }
    static bool Fills(RECT r) => all.Any(s => r.L <= s.mon.R.L && r.T <= s.mon.R.T && r.R >= s.mon.R.R && r.B >= s.mon.R.B);
    /// Left alone: minimized windows, those that always stay on top, those of programs that run as administrator, and what fills a screen without a title bar, such as a game.
    static bool Fits(IntPtr h, bool known) => !N.IsIconic(h) && !Games.Is(h) && (N.GetWindowLongPtrW(h, -20) & 8) == 0 && (known || N.Obeys(h) && ((N.GetWindowLongPtrW(h, -16) & 0xC00000) == 0xC00000 || !Fills(N.Frame(h))));
    /// A window that is new here is moved off the strip, as far as there is room.
    void Aside(IntPtr h)
    {
        if (Set.I.StageHide || N.IsZoomed(h)) return; var r = N.Frame(h); var a = Shell.Area(mon); int by = Right ? -Math.Min(r.R - a.R, Math.Max(r.L - a.L, 0)) : Math.Min(a.L - r.L, Math.Max(a.R - r.R, 0)); if (Right ? by >= 0 : by <= 0) return;
        N.GetWindowRect(h, out var w); N.SetWindowPos(h, 0, w.L + by, w.T, 0, 0, 0x4015); put[h] = new() { L = r.L + by, T = r.T, R = r.R + by, B = r.B };
    }
    static RECT At(IntPtr h) { if (put.TryGetValue(h, out var r)) return r; r = N.Frame(h); return (N.IsIconic(h) || r.L <= -30000) && shots.TryGetValue(h, out var s) ? s.At : r; }
    static Stage Home(IntPtr h) { var r = At(h); return all.MaxBy(s => N.Share(s.mon.R, r)); }

    /// Compares what is open with what is known, and puts everything in order. Called whenever a window comes, goes or gets the keyboard, and every two seconds.
    static long fell;
    public static void Sync()
    {
        if (!On || Shell.Gaming || Genie.Cards || Mission.On || Environment.TickCount64 < calm || grip != 0 && N.GetAsyncKeyState(1) < 0 || all.Any(s => s.held != null)) return; var open = N.Handles(out int under); if (N.Bare) return; if (!open.Contains(grip)) grip = 0; long t = Environment.TickCount64;
        bool down = all.SelectMany(s => s.Groups).SelectMany(g => g.Wins).Any(h => N.IsIconic(h) && !Sleeps(h)); if (down && fell == 0) fell = t; if (down && t - fell < 300) { App.After("stage", 310, Sync); return; } fell = 0; // "show desktop" minimizes the windows first and brings the desktop a moment later, and until then none may lose its place
        var front = N.GetForegroundWindow(); if (!open.Contains(front)) front = N.GetAncestor(front, 3); if (front == skip) front = 0; else skip = 0; put.Clear(); var fly = new List<Genie.Trip>(); var gone = new List<Group>();
        foreach (var s in all) { s.Picture(); if (s.asleep.Count > 0 && open.Contains(front) && Home(front) == s && Fits(front, false)) s.Wake0(); foreach (var g in s.Groups) g.Wins.RemoveAll(h => !open.Contains(h) || !Sleeps(h) && !Fits(h, true)); s.line.RemoveAll(g => g.Wins.Count == 0); if (s.now?.Wins.Count == 0) s.now = null; }
        foreach (var h in shots.Keys.Where(h => !open.Contains(h)).ToList()) { shots[h].Pic?.Dispose(); shots.Remove(h); } foreach (var h in fresh.Keys.Where(h => !open.Contains(h) || N.IsIconic(h)).ToList()) fresh.Remove(h);
        foreach (var s in all) if (s.now != null) foreach (var h in s.now.Wins.ToList()) if (Home(h) is var to && to != s) { s.now.Wins.Remove(h); if (s.now.Wins.Count == 0) s.now = null; (to.now ??= new()).Wins.Insert(0, h); if (s.now == null) break; } // moved to another screen
        void Leave(Stage s, Group g) { if (g == null) return; s.line.Insert(0, g); gone.Add(g); }
        foreach (var h in Enumerable.Reverse(open)) if (!all.Any(s => s.Groups.Any(g => g.Wins.Contains(h))) && Fits(h, false))
            {
                if (!fresh.TryGetValue(h, out long since)) fresh[h] = since = t; if (h != front && t - since < 700) { App.After("stage", 720, Sync); continue; } fresh.Remove(h); // a new window gets the keyboard a moment after it has come
                var s = Home(h); var app = Dock.Apps.FirstOrDefault(a => a.Wins.Any(w => w.H == h)); bool Same(Group g) => app != null && g.Wins.Any(q => app.Wins.Any(w => w.H == q)); if (s.now != null && Same(s.now)) { s.Aside(h); s.now.Wins.Insert(0, h); continue; } if (h == front) s.Aside(h); else side.Add(h);
                var g = s.line.Find(Same); if (g == null) { g = new(); if (h == front) { Leave(s, s.now); s.now = g; } else Leave(s, g); } else if (h != front && !gone.Contains(g)) gone.Add(g); g.Wins.Insert(0, h); // the one in front is looked at below
            }
        foreach (var s in all) if (s.line.Find(g => g.Wins.Contains(front)) is { } g) { var old = s.now; s.line.Remove(g); gone.Remove(g); s.now = g; Leave(s, old); g.Wins.Remove(front); g.Wins.Insert(0, front); if (old != null) fly.AddRange(s.Trips(g, 0, true, true)); } // Windows itself has brought it to the front
        if (begin && fresh.Count == 0 && all.Any(s => s.Groups.Any())) { begin = false; foreach (var s in all) if (s.now == null && s.line.Count > 0) { s.now = s.line[0]; s.line.RemoveAt(0); gone.Remove(s.now); } } // it has just been turned on, and the window in front stays there on every screen
        foreach (var s in all) if (s.now is { } g) { var o = g.Wins.OrderBy(h => open.IndexOf(h)).ToList(); g.Wins.Clear(); g.Wins.AddRange(o); foreach (var h in o) s.Mark(h); }
        if (gone.Count > 0) { var l = new List<Genie.Trip>(); foreach (var g in Enumerable.Reverse(gone)) { var s = all.Find(s => s.line.Contains(g)); if (g.Wins.Any(h => open.IndexOf(h) < under)) { l.AddRange(s.Trips(g, s.line.IndexOf(g), false)); g.Away = true; } } fly.InsertRange(0, l); }
        foreach (var s in all) s.Aim(); if (gone.Count > 0 || fly.Count > 0) Go(fly); else Order(); Wake();
    }
    /// Puts a window and its dialogs right behind another window. Left to Windows, one that owns a window that always stays on top, like the hints of the Explorer, would come to lie in front of the other one.
    static void Under(IntPtr h, IntPtr after) { N.SetWindowPos(h, after, 0, 0, 0, 0, 0x4213); foreach (var d in N.Dialogs(h)) N.SetWindowPos(d, after, 0, 0, 0, 0, 0x4213); }
    /// What waits lies under the cover, what is in use above it.
    static void Lower() { var open = N.Handles(out int under); foreach (var g in all.SelectMany(s => s.line)) foreach (var h in Enumerable.Reverse(g.Wins)) if (open.IndexOf(h) is var i && i >= 0 && i < under) Under(h, covers[^1]); }
    static void Order()
    {
        if (!On) return; var open = N.Handles(out int under); Tell(); Lower();
        foreach (var s in all) if (s.now != null) { var last = N.Top(); foreach (var h in s.now.Wins) { if (open.IndexOf(h) >= under) { Under(h, last); Lids.Follow(h); } last = h; if (shots.TryGetValue(h, out var q) && q.Again) { q.Again = false; N.ShowWindowAsync(h, 3); } } }
        foreach (var h in side) Home(h)?.Aside(h); side.Clear();
    }
    /// The pictures fly, and the real windows change places under them.
    static void Go(List<Genie.Trip> l, IntPtr then = 0, Action end = null, Action first = null)
    {
        Tell(); Genie.Send(l, () => { Lower(); first?.Invoke(); }, () => { Order(); if (then != 0 && Idle(N.GetForegroundWindow())) N.Front(then); foreach (var g in all.SelectMany(s => s.line)) g.Away = false; Wake(); end?.Invoke(); App.After("stage", 60, Sync); });
    }

    /// The keyboard is with one of our strips or with a window that cannot be seen.
    static bool Idle(IntPtr h) => all.Any(s => s.In == h) || Waits(h) || Waits(N.GetAncestor(h, 3));
    // ---- changing places ----
    /// Brings a waiting group to the stage; what was there gets its place in the strip.
    void Pick(Group g)
    {
        Genie.Land(); skip = 0; int i = line.IndexOf(g); if (i < 0) return; if (N.Bare) foreach (var s in all) s.Rest(); var l = Trips(g, i, true); Rouse(g); line.RemoveAt(i); var old = now; now = g; if (old != null) { line.Insert(i, old); old.Away = true; l.InsertRange(0, Trips(old, i, false)); }
        N.Front(In); Aim(); Go(l, g.Wins[0]); // our own window keeps the keyboard until it has landed: only who has it may hand it on
    }
    /// A window that waits is wanted, from the dock for example. False = it does not wait.
    public static bool Call(IntPtr h) { if (Mission.On) { Swap(h); return false; } foreach (var s in all) if (s.line.Find(g => g.Wins.Contains(h)) is { } g) { g.Wins.Remove(h); g.Wins.Insert(0, h); s.Pick(g); return true; } return false; }
    /// The last window of the stage is about to be minimized: the keyboard goes to the desktop, or Windows would give it to one that waits.
    public static void Last(IntPtr h) { if (all.Any(s => s.now is { } g && g.Wins.Count == 1 && g.Wins[0] == h) && N.GetForegroundWindow() is var has && (has == h || N.GetAncestor(has, 3) == h)) N.Front(N.GetShellWindow()); }
    /// A click on the desktop: everything on this screen moves to the side, and then the real desktop is there, so its icons can be used.
    void Clear()
    {
        Pop.Down(); Genie.Land(); if (asleep.Count > 0) return; var l = new List<Genie.Trip>(); N.Front(N.GetShellWindow()); if (now is { } g) { line.Insert(0, g); now = null; g.Away = true; l = Trips(g, 0, false); Aim(); } Go(l, end: () => { if (On && now == null) { Rest(); if (asleep.Count == 0) return; App.After("rest" + mon.R.L + "," + mon.R.T, 300, () => { if (asleep.Count > 0) See(false); }); } });
    }
    /// Minimizes everything that would be seen here without the cover. Done like this a window keeps its place among the others.
    void Rest() { foreach (var h in all.SelectMany(s => s.line).SelectMany(g => g.Wins)) if (!asleep.Contains(h) && N.Share(mon.R, At(h)) > 20000) { asleep.Add(h); N.Still(h, true); N.ShowWindowAsync(h, 7); } slept = Environment.TickCount64; }
    /// Shows or hides the cover without moving it among the other windows.
    void See(bool on) => N.SetWindowPos(cover, 0, 0, 0, 0, 0, on ? 0x57u : 0x97u);
    /// Minimized only because the desktop is or was in use, not by the person.
    static bool Sleeps(IntPtr h) => N.IsIconic(h) && all.Any(s => s.asleep.Contains(h) || Environment.TickCount64 < s.woken);
    /// Brings it back under the cover.
    void Wake0() { if (asleep.Count == 0) return; See(true); bool soon = Environment.TickCount64 - slept < 1000; foreach (var h in asleep) if (soon || N.IsIconic(h)) N.ShowWindowAsync(h, 4); asleep.Clear(); woken = Environment.TickCount64 + 1500; }
    /// What the group needs to come to the stage of this screen.
    void Rouse(Group g) { foreach (var s in all) if (s == this || N.Bare || s.asleep.Intersect(g.Wins).Any()) s.Wake0(); }
    /// The same for all screens. False = there was nothing to do.
    public static bool Up() { bool any = false; foreach (var s in all) if (s.asleep.Count > 0) { any = true; s.Wake0(); } return any; }
    static IntPtr Route(IntPtr h, uint m, IntPtr w, IntPtr l) { if (m == 0x21) return 3; if (m is 0x201 or 0x204) App.Post(() => { if (!Genie.Cards) all.Find(s => s.cover == h)?.Clear(); }); return N.DefWindowProcW(h, m, w, l); }
    /// "Show desktop" was switched on or off. Windows minimizes everything for it; what it does not bring back itself, because a new window has ended it, comes back here.
    public static void Lift(bool on)
    {
        if (on == bare) return; bare = on; if (!On) return;
        if (on) { foreach (var s in all) { s.back = s.now; if (s.now is { } g) { s.line.Insert(0, g); s.now = null; } } Tell(); Follow(); Wake(); return; }
        long t = Environment.TickCount64; calm = t + 500; foreach (var s in all) { s.woken = t + 2000; if (s.now == null && s.back is { } g && s.line.Contains(g) && !g.Wins.All(N.IsIconic)) { s.line.Remove(g); s.now = g; } } // Windows shows everything again, so what was in use stays, and the others go under the cover
        Follow(); Wake(); if (!Genie.Cards) Order();
        App.After("lift", 500, () => { calm = 0; if (N.Bare) return; foreach (var h in all.SelectMany(s => s.Groups).SelectMany(g => g.Wins)) if (N.IsIconic(h)) N.ShowWindowAsync(h, 4); if (Idle(N.GetForegroundWindow()) && all.Find(s => s.now != null && s.now == s.back) is { } b) N.Front(b.now.Wins[0]); Sync(); }); // Windows may give the keyboard to any of them
    }

    // ---- moving windows by hand ----
    /// Windows does not let the mouse into the strip while it moves a window, it stops at its border.
    static bool Here(POINT c, RECT z) => c.X >= z.L - 3 && c.X < z.R + 3 && c.Y >= z.T && c.Y < z.B;
    /// It is being made larger by its edge, not moved: then the opposite edge stays where it was.
    static bool Sized() { N.GetWindowRect(grip, out var r); return (r.W != from.W || r.H != from.H) && (r.L == from.L || r.R == from.R) && (r.T == from.T || r.B == from.B); }
    public static void Hold(IntPtr h) { if (!On) return; grip = h; N.GetWindowRect(h, out from); big = shots.TryGetValue(h, out var q) ? q.Full : N.IsZoomed(h); }

    static Thread ear; static uint earId; static N.EventProc moved; static N.HookProc heard; static IntPtr mouse; static volatile IntPtr leaves; static volatile RECT[] zones = []; static readonly ManualResetEventSlim free = new();
    /// Hears when a window is moved, and while it is, when the button is let go. On a thread of its own, so that the mouse never has to wait for the drawing.
    static void Listen(bool on)
    {
        if (ear != null) { N.PostThreadMessageW(earId, 0x12, 0, 0); ear.Join(2000); ear = null; } if (!on) return; moved ??= (_, what, h, _, _, _, _) => Moved(what, h); heard ??= Heard;
        using var ready = new ManualResetEventSlim(); ear = new Thread(() => { earId = N.GetCurrentThreadId(); N.SetWinEventHook(0xA, 0xB, 0, moved, 0, 0, 2); ready.Set(); while (N.GetMessageW(out var m, 0, 0, 0) > 0) N.DispatchMessageW(ref m); Deaf(); }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "stage" }; ear.Start(); ready.Wait();
    }
    static void Deaf() { if (mouse != 0) N.UnhookWindowsHookEx(mouse); mouse = 0; }
    static void Moved(uint what, IntPtr h)
    {
        Deaf(); if (what == 0xA) { mouse = N.SetWindowsHookExW(14, heard, NativeLibrary.GetMainProgramHandle(), 0); App.Post(() => Hold(h)); } else App.Post(() => { if (grip != h) return; grip = 0; Spot(h); Follow(); Sync(); });
    }
    /// The button is let go at a strip. Windows hears of it only after this, so there is time to call the move off. Otherwise it would snap the window to the edge, half as wide as the screen, and ask what goes into the other half.
    static IntPtr Heard(int code, IntPtr w, IntPtr l)
    {
        if (code == 0 && w == 0x202 && Marshal.PtrToStructure<POINT>(l) is var c && zones.Any(z => Here(c, z))) { free.Reset(); leaves = 0; App.Post(Let); free.Wait(200); if (leaves != 0) N.SendMessageTimeoutW(leaves, 0x1F, 0, null, 2, 60, out _); } return N.CallNextHookEx(0, code, w, l);
    }
    static void Let() { leaves = grip; if (leaves == 0 || Sized() || !Leave(leaves, free.Set)) { leaves = 0; free.Set(); } }
    /// The same for a window that was moved by its round buttons.
    public static void Dropped(IntPtr h, RECT was) { if (On && !Leave(h, () => N.SetWindowPos(h, 0, was.L, was.T, was.W, was.H, 0x4014))) { grip = 0; Spot(h); Follow(); Sync(); } }
    /// A window that is let go at the strip gets a card of its own. then = as soon as its picture can be seen. False = the mouse is not at the strip.
    static bool Leave(IntPtr h, Action then)
    {
        N.GetCursorPos(out var c); if (all.Find(s => s.now?.Wins.Contains(h) == true) is not { Visible: true, hide: false } s || !Here(c, s.Strip)) return false; Genie.Land(); N.GetWindowRect(h, out var r); bool max = big; grip = 0;
        var g = new Group(); g.Wins.Add(h); s.now.Wins.Remove(h); if (s.now.Wins.Count == 0) s.now = null; s.line.Insert(0, g); g.Away = true; skip = h; var l = s.Trips(g, 0, false); s.Aim();
        Go(l, s.now?.Wins[0] ?? N.GetShellWindow(), () => { if (!max || N.IsZoomed(h)) return; var a = Shell.Area(s.mon); N.SetWindowPos(h, 0, (a.L + a.R - r.W) / 2, (a.T + a.B - r.H) / 2, r.W, r.H, 0x4014); Spot(h).Again = true; }, then); return true;
    }
    /// The card that is being dragged: flat, under the mouse. Let go in the middle of the screen, its windows join those on the stage.
    void Carry()
    {
        var (g, l) = held.Value; N.GetCursorPos(out var c); float k = 1.5f; for (int i = 0; i < l.Count; i++) { var t = l[i]; var d = t.S0 * k / 2; var m = new Vector2(c.X, c.Y) + new Vector2(14, -10) * (l.Count - 1 - i) * f * Z; t.To = [m - d, m + new Vector2(d.X, -d.Y), m + d, m + new Vector2(-d.X, d.Y)]; t.S1 = t.S0 * k; } Genie.Carry(l); if (Held) return;
        held = null; bool join = Right ? c.X < Strip.L : c.X >= Strip.R; join &= c.X >= mon.R.L && c.X < mon.R.R && c.Y >= mon.R.T && c.Y < mon.R.B && line.Contains(g); int at = Math.Max(line.IndexOf(g), 0); var next = Trips(g, at, join); for (int i = 0; i < Math.Min(l.Count, next.Count); i++) { next[^(i + 1)].From = l[^(i + 1)].To; next[^(i + 1)].S0 = l[^(i + 1)].S1; } Genie.Drop();
        if (join) { Rouse(g); line.Remove(g); (now ??= new()).Wins.InsertRange(0, g.Wins); g.Away = false; Aim(); Go(next, g.Wins[0]); } else if (line.Contains(g)) Go(next, now?.Wins[0] ?? N.GetShellWindow()); else { Genie.Land(); N.Front(now?.Wins[0] ?? N.GetShellWindow()); }
    }

    // ---- the strip ----
    public static void Follow() { foreach (var s in all) s.Aim(); }
    /// A window that lies on the strip makes it slide out of the screen, but not while it is being moved.
    void Aim()
    {
        if (N.GetAsyncKeyState(1) < 0 && !Set.I.StageHide && !peek) return; bool on = Set.I.StageHide || !N.Bare && now != null && now.Wins.Any(h => N.Share(Strip, At(h)) > 0); if (!on) peek = false; if (hide == (on && !peek)) return; hide = !hide; Dirty = true;
    }
    /// At the edge of the screen the mouse brings it back.
    void Edge()
    {
        if (!Visible || held != null) return; if (now != null) foreach (var h in now.Wins) Mark(h); N.GetCursorPos(out var c); var z = Strip; bool mine = grip != 0 && now?.Wins.Contains(grip) == true && Here(c, z), t = mine && !hide && !Sized(); if (t != takes) { takes = t; Dirty = true; }
        if (!hide && !peek) { Aim(); return; } bool near = mine || c.Y >= z.T && c.Y < z.B && (hide ? Right ? c.X >= z.R - 6 && c.X < z.R : c.X >= z.L && c.X < z.L + 6 : c.X >= z.L && c.X < z.R), change = hide == near; long ms = Environment.TickCount64;
        if (!change) edge = 0; else if (edge == 0) edge = ms; else if (ms - edge > 200) { edge = 0; peek = near; Aim(); }
    }
    /// The middle of a card, counted from the top of the screen in units.
    float Slot(int i) { int n = Math.Min(line.Count, Most); var a = Shell.Area(mon); return ((a.T + a.B) / 2f - Y) / Z + (Math.Min(i, n - 1) - (n - 1) / 2f) * Step * f; }
    /// Where the k-th of n windows of a card stands, as four corners on the screen, and how large it is without being turned. It is turned away from the edge like a door that is half open.
    (Vector2[] at, Vector2 size) Corners(RECT r, int k, int n, float y)
    {
        float bw = (168 - 13 * (n - 1)) * f, bh = (108 - 9 * (n - 1)) * f, m = Math.Min(bw / Math.Max(r.W, 1), bh / Math.Max(r.H, 1)), w = r.W * m, h = r.H * m, u = (19 + 13 * k) * f, v = y - h / 2 + (4.5f * (n - 1) - 9 * k) * f, far = Eye * f;
        Vector2 P(float a, float b) { float q = far / (far + a * MathF.Sin(Turn)), x = a * MathF.Cos(Turn) * q; return new(X + (Right ? W - x : x) * Z, Y + (y + (b - y) * q) * Z); }
        return (Right ? [P(u + w, v), P(u, v), P(u, v + h), P(u + w, v + h)] : [P(u, v), P(u + w, v), P(u + w, v + h), P(u, v + h)], new Vector2(w, h) * Z);
    }
    /// The pictures of a group on their way between their real places and the strip. come = out of the strip; seen = they are in their places already and only have to lie on top of the others.
    List<Genie.Trip> Trips(Group g, int slot, bool come, bool seen = false)
    {
        var l = new List<Genie.Trip>(); int n = Math.Min(g.Wins.Count, 3); float y = Slot(slot); var aside = new Vector2(hide ? (Right ? Room : -Room) : 0, 0);
        for (int k = g.Wins.Count - 1; k >= 0; k--)
        {
            var h = g.Wins[k]; var r = At(h); if (r.W < 2 || r.H < 2) continue; var pic = Desk.Grab(h) is { } c ? G.Keep(c.pic, c.at.W, c.at.H) : shots.TryGetValue(h, out var s) && s.Pic != null ? G.Keep(s.Pic.S, s.Pic.W, s.Pic.H) : null; if (pic == null) continue;
            Vector2[] real = [new(r.L, r.T), new(r.R, r.T), new(r.R, r.B), new(r.L, r.B)]; var (card, size) = Corners(r, Math.Min(k, 2), n, y); for (int i = 0; i < 4; i++) card[i] += aside; float round = N.IsZoomed(h) ? 0 : 8 * N.GetDpiForWindow(h) / 96f; var full = new Vector2(r.W, r.H);
            l.Add(come ? new() { Pic = pic, From = seen ? real : card, To = real, S0 = seen ? full : size, S1 = full, R0 = seen ? round : 6 * f * Z, R1 = round } : new() { Pic = pic, From = real, To = card, S0 = full, S1 = size, R0 = round, R1 = 6 * f * Z });
        }
        return l;
    }
    /// The card a window waits in, for Mission Control. Null = it does not wait.
    public static RECT? Card(IntPtr h)
    {
        foreach (var s in all) for (int i = 0; i < s.line.Count; i++) { int k = s.line[i].Wins.IndexOf(h); if (k < 0) continue; var p = s.Corners(At(h), Math.Min(k, 2), Math.Min(s.line[i].Wins.Count, 3), s.Slot(i)).at; return new() { L = (int)p.Min(q => q.X), T = (int)p.Min(q => q.Y), R = (int)p.Max(q => q.X), B = (int)p.Max(q => q.Y) }; } return null;
    }
    /// The same change as Pick, but at once: Mission Control covers everything and does the flying.
    public static void Swap(IntPtr h) { foreach (var s in all) if (s.line.Find(g => g.Wins.Contains(h)) is { } g) { int i = s.line.IndexOf(g); s.line.RemoveAt(i); if (s.now != null) s.line.Insert(i, s.now); s.now = g; g.Wins.Remove(h); g.Wins.Insert(0, h); Order(); s.Aim(); } }

    /// Remembers where a window is: when it is minimized Windows no longer tells.
    static Shot Spot(IntPtr h) { if (!shots.TryGetValue(h, out var s)) shots[h] = s = new(); if (N.Frame(h) is { W: > 1, L: > -30000 } r) { s.At = r; s.Full = N.IsZoomed(h); } return s; }
    /// The same for a window in use. One that is no longer maximized must not come to lie on the strip.
    void Mark(IntPtr h) { if (shots.TryGetValue(h, out var s) && s.Full && !N.IsZoomed(h) && !N.IsIconic(h)) { if (N.GetAsyncKeyState(1) < 0) return; Spot(h); Aside(h); } else Spot(h); }
    protected override void Before()
    {
        foreach (var g in line.Take(Most)) foreach (var h in g.Wins.Take(3)) { var s = Spot(h); if (Desk.Newer(h, ref s.Count) is { } n) G.Renew(ref s.Pic, n.pic, n.w, n.h); }
    }
    protected override void Draw()
    {
        if (Down) Pop.Down(); if (held != null) { App.Post(() => { if (held != null) Carry(); }); if (Held) Busy = true; } int n = Math.Min(line.Count, Most); float off = Ease("off", hide ? 1 : 0, .36f), side = Right ? 1 : -1, x = Right ? W - Wide * f : 0, top = H, low = 0; var move = new Vector2(side * off * Room, 0);
        float take = Ease("take", takes ? 1 : 0, .18f); if (take > .01f) { var a = Shell.Area(mon); float tall = Math.Max(n, 1) * Step * f + 12 * f; G.Box(x + 6 * f, ((a.T + a.B) / 2f - Y) / Z - tall / 2, Wide * f - 12 * f, tall, 24 * f, Look.Gray(1, .2f * take)); }
        for (int i = 0; i < n; i++)
        {
            var g = line[i]; float goal = Slot(i), y = Ease("y" + g.Id, goal, .40f), half = Step * f / 2; top = Math.Min(top, goal - half); low = Math.Max(low, goal + half); if (g.Away) continue; int many = Math.Min(g.Wins.Count, 3); string id = "g" + g.Id; bool over = !hide && Over(x, y - half, Wide * f, 2 * half); float lit = Ease("lit" + id, over, .16f), press = Ease("press" + id, over && Held && Active == id, .10f); Vector2 foot = default;
            for (int k = many - 1; k >= 0; k--)
            {
                if (!shots.TryGetValue(g.Wins[k], out var s) || s.At.W == 0) continue; var (p, size) = Corners(s.At, k, many, y); if (k == 0) foot = G.Here((Right ? p[2] : p[3]) + move); var mid = (p[0] + p[2]) / 2; for (int c = 0; c < 4; c++) p[c] = G.Here(mid + (p[c] - mid) * (1 + .05f * lit) + move);
                if (s.Pic != null) G.Pane(s.Pic.S, p, size.X / Z, size.Y / Z, 6 * f, 1, .34f, 1 - .25f * press, null, null, 0, 16 * f, 5 * f); else G.Shape(p, Look.Gray(.2f, .85f));
            }
            float big = 41 * f, ix = Right ? foot.X + 8 * f - big : foot.X - 8 * f, iy = foot.Y + 5 * f - big, seen = Ease("icon" + g.Id, 1, .22f, 1, 0); string name = null;
            foreach (var a in Dock.Apps) if (a.Wins.Any(w => g.Wins.Contains(w.H))) { var look = Set.Of(a.Name); G.Icon(a.Art, ix, iy, big, Set.I.IconRound, look.Style == 2 ? new(0) : look, press, seen); name = name == null ? a.Name : name + ", " + a.Name; ix -= side * 27 * f; }
            if (lit > .01f && name != null) { float w = Math.Min(G.Wide(name, 12, 600), 150 * f) + 18, tx = Right ? ix + 27 * f - w - 5 : ix + big - 27 * f + 5; G.Box(tx, iy + big / 2 - 12, w, 24, 12, Look.Gray(.08f, .74f * lit)); G.Text(name, tx + 9, iy + big / 2 - .5f, 12, Look.Gray(1, lit), 600, -1, w - 18); }
            if (Click(id, x, y - half, Wide * f, 2 * half) && held == null) App.Post(() => Pick(g)); else if (Held && Active == id && held == null && -side * DragX > 24 * f) { var l = Trips(g, i, true); foreach (var t in l) (t.S1, t.R1) = (t.S0, t.R0); if (l.Count > 0) { held = (g, l); g.Away = true; Busy = true; App.Post(() => N.Front(In)); } }
        }
        if (!Held) { if (n == 0 || hide) Zone(0, 0, 0, 0); else Zone(x, top, x + Wide * f, low); }
    }
    public override void Destroy() { base.Destroy(); all.Remove(this); }
}
