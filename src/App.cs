using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;
namespace MacLook;

/// Style: 0 as made, 1 dark, 2 clear glass, 3 one colour.
record struct IconLook(int Style, uint Tint = 0x0A84FF, bool Dark = false);

/// Everything that can be changed in the settings window; kept in settings.json.
sealed class Set
{
    public static Set I = new(); static string File0 => Path.Combine(App.Home, "settings.json"); static readonly JsonSerializerOptions how = new() { IncludeFields = true, WriteIndented = true };
    // look
    public bool AutoDark; public float Glass = .28f; public uint Accent = 0x007AFF; public IconLook Icons = new(0); public float IconRound = .225f; public Dictionary<string, IconLook> Own = new();
    // dock
    public float DockSize = 48, DockGap = .28f, DockMag = 78, DockEdge = 5, DockRound = .36f; public bool Magnify = true, DockHide, Genie = true, Jump = true, Dots = true, Labels = true, ShowTrash = true, ShowApps = true; public int Side; public uint DockTint; public HashSet<string> Alone = new(); // programs that never have more than one window
    // bar
    public float BarSize = 30; public int BarBack = 1; public bool BarHide, Titles = true, AllTray, Lang = true, Search = true, Center = true, Weekday = true, Date = true, H24, Seconds;
    // control center
    public bool Media = true, Focus = true, DarkMode = true, Display = true, Sound = true, Speakers = true, Mic = true, Screenshot = true, Recording = true;
    // general
    public bool SecondBar = true; public float Zoom = 1;
    // widgets
    public bool Widgets = true, WidgetDim, WidgetLock; public int WidgetStyle; public float WidgetSize = 1; public bool? Fahrenheit;
    // windows; StageHide: the waiting apps only come out when the mouse touches the edge
    public bool Stage, StageHide, StageTile = true;
    public bool KeyMission = true, KeyApp = true, KeySearch; public int MissionKeys = 0x226, AppKeys = 0x228, SearchKeys = 0x120; public int[] Corners = new int[4];

    public static void Load() { try { if (File.Exists(File0)) I = JsonSerializer.Deserialize<Set>(File.ReadAllText(File0), how) ?? new(); } catch (Exception e) { App.Log(e); } }
    /// Shows a change at once and saves it a moment later. place = the dock or bar takes another part of the screen.
    public static void Changed(bool place = false)
    {
        foreach (var s in Surface.All) s.Dirty = true; if (App.Shots) return; if (place) App.After("place", 350, Shell.Claim);
        App.After("save", 500, () => { var t = File0 + ".new"; File.WriteAllText(t, JsonSerializer.Serialize(I, how)); File.Move(t, File0, true); });
    }
    public static IconLook Of(string app) => I.Own.TryGetValue(app, out var l) ? l : I.Icons;
}

static unsafe class App
{
    public static readonly string Home = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
    /// Trial = only draw it: the Windows taskbar, the window area and the startup list stay untouched. Shots = draw to files, nothing on screen.
    public static bool Trial, Shots;
    /// The graphics card was lost while windows were copied live, so this time it goes without.
    public static bool Calm;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    [DllImport("kernel32.dll")] static extern bool SetEvent(IntPtr h);
    [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int v);

    public static void Log(object e) { try { var f = Path.Combine(Home, "log.txt"); if (File.Exists(f) && new FileInfo(f).Length > 200_000) File.Delete(f); File.AppendAllText(f, $"{DateTime.Now:s} {e}\n"); } catch { } }

    // ---- main loop ----
    static readonly ConcurrentQueue<Action> posts = new(); static readonly AutoResetEvent wake = new(false); static readonly IntPtr wakeH = wake.SafeWaitHandle.DangerousGetHandle(); static readonly Dictionary<string, (long due, int every, Action act)> timers = new(); static bool quit;
    /// Runs something on the main thread, after what is going on now.
    public static void Post(Action a) { posts.Enqueue(a); Wake(); }
    public static void Wake() => SetEvent(wakeH);
    public static void After(string id, int ms, Action a) => timers[id] = (Environment.TickCount64 + ms, 0, a);
    public static void Every(string id, int ms, Action a) => timers[id] = (Environment.TickCount64 + ms, ms, a);
    public static void Stop(string id) => timers.Remove(id);
    public static void Quit() { quit = true; Wake(); }
    static void Try(Action a) { try { a(); } catch (Exception e) { Log(e); } }
    sealed class Main1 : SynchronizationContext { public override void Post(SendOrPostCallback d, object s) => App.Post(() => d(s)); }

    static readonly Dictionary<string, (int n, double sum, double max)> cost = new(); static long reported = Environment.TickCount64; static TimeSpan cpu0;
    static void Cost(string id, Action a) { long t0 = Stopwatch.GetTimestamp(); a(); double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency; var c = cost.GetValueOrDefault(id); cost[id] = (c.n + 1, c.sum + ms, Math.Max(c.max, ms)); }
    static void Report() { if (Environment.TickCount64 - reported < 10000) return; reported = Environment.TickCount64; var cpu = Process.GetCurrentProcess().TotalProcessorTime; Log($"COST {(cpu - cpu0).TotalSeconds:n1} s of work in 10 s: " + string.Join("; ", cost.OrderByDescending(c => c.Value.sum).Take(9).Select(c => $"{c.Key} {c.Value.n}x {c.Value.sum:n0} ms worst {c.Value.max:n0}"))); cost.Clear(); cpu0 = cpu; }
    /// One turn: messages, timers, new pictures, drawing. Returns true while something moves.
    public static bool Turn()
    {
        while (N.PeekMessageW(out var m, 0, 0, 0, 1)) { if (m.m == 0x312 && m.h == 0) { Try(() => HotKeys.Hit((int)m.w)); continue; } N.TranslateMessage(ref m); N.DispatchMessageW(ref m); }
        for (int n = posts.Count; n > 0 && posts.TryDequeue(out var a); n--) Try(() => Cost("post " + a.Method.DeclaringType?.Name + a.Method.Name, a));
        long now = Environment.TickCount64; foreach (var (id, t) in timers.Where(t => t.Value.due <= now).ToList()) { if (t.every > 0) timers[id] = (now + t.every, t.every, t.act); else timers.Remove(id); Try(() => Cost("timer " + id, t.act)); }
        Try(() => Cost("poll", Desk.Poll)); Report(); bool busy = false; foreach (var s in Surface.All.ToArray()) if (s.Visible && !s.Covered && (s.Dirty || s.Busy)) { Cost("draw " + (s is Widget q ? "widget " + q.P.Kind : s.GetType().Name), s.Render); busy |= s.Busy; } return busy;
    }
    static void Run()
    {
        while (!quit)
        {
            if (Turn()) { N.DCompositionWaitForCompositorClock(0, 0, 50); continue; }
            long next = timers.Count == 0 ? 1000 : Math.Clamp(timers.Values.Min(t => t.due) - Environment.TickCount64, 0, 1000); if (Desk.Following) next = Math.Min(next, 16);
            if (posts.IsEmpty) { var h = wakeH; N.MsgWaitForMultipleObjectsEx(1, &h, (uint)next, 0x4FF, 4); }
        }
    }

    // ---- start and stop ----
    [STAThread]
    static int Main(string[] a)
    {
        string cmd = a.FirstOrDefault() ?? "";
        if (cmd == "--guard") return Guard(int.Parse(a[1]));
        if (cmd == "--quit") { if (EventWaitHandle.TryOpenExisting("MacLook.quit", out var q)) q.Set(); return 0; }
        SetProcessDpiAwareness(2); if (cmd == "--film") return Task.Run(() => Film.Work(IntPtr.Parse(a[1]), int.Parse(a[2]), a[3])).Result; 
        if (Environment.OSVersion.Version.Build < 26100) { System.Windows.Forms.MessageBox.Show("Mac Look needs Windows 11, version 24H2 or newer.\nYou can get it in the Windows settings, under Windows Update.", "Mac Look"); return 1; }
        SynchronizationContext.SetSynchronizationContext(new Main1()); Trial = cmd is "--trial" or "--shot"; Shots = cmd == "--shot"; Calm = cmd == "--calm"; Set.Load(); Look.Dark = Hw.Dark;
        if (Shots) { try { G.Start(); Desk.Start(); Shoot.Run(a[1], a.Skip(2).ToArray()); return 0; } catch (Exception e) { File.WriteAllText(Path.Combine(a[1], "error.txt"), e.ToString()); return 1; } }
        Log("started " + cmd); using var one = new Mutex(false, "MacLook.main"); try { if (!one.WaitOne(5000)) return 1; } catch (AbandonedMutexException) { }
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log(e.ExceptionObject);
        using var quitEv = new EventWaitHandle(false, EventResetMode.AutoReset, "MacLook.quit"); ThreadPool.RegisterWaitForSingleObject(quitEv, (_, _) => Quit(), null, -1, true);
        if (!Trial) { Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--guard " + Environment.ProcessId) { UseShellExecute = false }); Taskbar.Hide(); } // if this program ever crashes, the guard copy brings the Windows taskbar back
        string bad = null; try { G.Start(); Log($"version {FileVersionInfo.GetVersionInfo(Environment.ProcessPath).ProductVersion}, Windows {Environment.OSVersion.Version.Build}.{Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", 0)}, {G.Card}, screens: {Shell.Screens(N.Monitors())}"); Desk.Start(); Shell.Start(); if (!Trial) Links(); Run(); } catch (Exception e) { Log(e); bad = e.Message; }
        Film.Quit(); Stage.Stop();
        foreach (var s in Surface.All.ToArray()) s.Destroy(); Tray.Stop(); Lids.Stop(); Desk.Stop(); if (!Trial && !again) Taskbar.Restore(); one.ReleaseMutex(); if (again) Next(); if (bad != null) System.Windows.Forms.MessageBox.Show("Mac Look had to stop:\n" + bad + "\n\nMore is in " + Path.Combine(Home, "log.txt"), "Mac Look"); return 0;
    }
    static bool again;
    /// Starts the next copy and waits until it is there: the guard would take a gap for a crash and bring the Windows taskbar back.
    static void Next() { try { using var p = Process.Start(Environment.ProcessPath, Calm ? "--calm" : ""); p.WaitForInputIdle(10000); } catch (Exception e) { Log(e); } }
    static int Guard(int pid)
    {
        try { Process.GetProcessById(pid).WaitForExit(); } catch (ArgumentException) { }
        Thread.Sleep(1200); if (Mutex.TryOpenExisting("MacLook.main", out _)) return 0; // a restart takes over the taskbar itself
        if (Taskbar.Left) { Taskbar.Restore(); Tray.Refresh(); foreach (var h in N.Handles()) N.Still(h, false); } return 0;
    }
    public static void Restart(string why, bool lost = false) { if (again) return; Log("starts again: " + why); again = true; Calm |= lost; Quit(); }
    public static void TurnOff() { Startup = false; Quit(); }

    public static bool Startup
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("MacLook") != null; }
        set { using var k = Registry.CurrentUser.CreateSubKey(RunKey); if (value) k.SetValue("MacLook", $"\"{Environment.ProcessPath}\""); else k.DeleteValue("MacLook", false); }
    }
    /// The first start puts it in the startup list and in the Start menu; after that the switch in the settings decides.
    static void Links()
    {
        var link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Mac Look.lnk"); if (File.Exists(link)) return; Startup = true;
        dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var l = s.CreateShortcut(link); l.TargetPath = Environment.ProcessPath; l.Description = "Turns the Mac look on"; l.Save();
    }
}

static class Taskbar
{
    static string Saved => Path.Combine(App.Home, "taskbar-state.txt"); public static bool Left => File.Exists(Saved);
    /// The real one; our own stand-in (see Tray) has the same name.
    public static IntPtr Real { get { for (IntPtr h = 0; (h = N.FindWindowEx(0, h, "Shell_TrayWnd", null)) != 0;) { N.GetWindowThreadProcessId(h, out uint p); if (p != Environment.ProcessId) return h; } return 0; } }
    static IEnumerable<IntPtr> All() { var r = Real; if (r != 0) yield return r; for (IntPtr h = 0; (h = N.FindWindowEx(0, h, "Shell_SecondaryTrayWnd", null)) != 0;) yield return h; }
    static int State(int? set = null) { var d = new N.APPBARDATA { cb = 48, hWnd = Real, lParam = set ?? 0 }; return (int)N.SHAppBarMessage(set == null ? 4u : 10u, ref d); }
    public static void Hide() { if (!Left) File.WriteAllText(Saved, State().ToString()); Watch(true); State(1); Keep(); }
    static Thread watcher; static uint watch; static N.EventProc back;
    /// Windows shows it again whenever a strip of the screen is claimed. This has its own thread, so it is gone before anyone sees it, however busy the rest is.
    static void Watch(bool on)
    {
        if (watcher != null) { N.PostThreadMessageW(watch, 0x12, 0, 0); watcher.Join(2000); watcher = null; } if (!on) return; back ??= (_, _, h, what, _, _, _) => { if (what == 0 && N.Class(h) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") N.ShowWindowAsync(h, 0); };
        using var ready = new ManualResetEventSlim(); watcher = new Thread(() => { watch = N.GetCurrentThreadId(); uint t = N.GetWindowThreadProcessId(Real, out uint p); N.SetWinEventHook(0x8002, 0x8002, 0, back, p, t, 0); ready.Set(); while (N.GetMessageW(out var m, 0, 0, 0) > 0) N.DispatchMessageW(ref m); }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "taskbar" }; watcher.Start(); ready.Wait();
    }
    /// Windows brings its taskbar back now and then (Start menu, Explorer restart); put it away again.
    public static void Keep() { if (!App.Trial) foreach (var h in All()) if (N.IsWindowVisible(h)) N.ShowWindowAsync(h, 0); }
    public static void Restore() { Watch(false); foreach (var h in All()) N.ShowWindowAsync(h, 5); State(Left && int.TryParse(File.ReadAllText(Saved), out int s) ? s : 0); try { File.Delete(Saved); } catch { } }
}

/// Keeps track of the app in front, full-screen games and the parts on screen.
static class Shell
{
    public static Win Front; public static Dock Dock; public static readonly List<Bar> Bars = new(); static List<(RECT, float)> screens = new(); static List<Mon> mons = new(); static N.EventProc hook; static bool gaming; static int tick, tries; static long wait, covered; static string other; static readonly List<RECT> hidden = new();
    public static bool Finder(Win w) => w == null || w.Exe.EndsWith(@"\explorer.exe", StringComparison.OrdinalIgnoreCase);
    public static void Aim(Win w) => Front = w; public static void Aim(Dock d) => Dock = d;
    /// Our settings window counts as an app of its own.
    public static void Own(Surface s) { if (s != null) Front = new Win(s.In, null, "", "System Settings"); else if (Front?.Exe == "") Front = null; foreach (var b in Bars) b.Front(); Lights.Aim(); }
    public static bool Gaming => gaming;
    public static bool Night => DateTime.Now.Hour is < 6 or >= 18;
    public static string NameOf(Win w) => Finder(w) ? "Finder" : w.Exe == "" ? w.Title : Dock.Match(w)?.Name ?? N.Friendly(w.Exe);

    public static void Start()
    {
        mons = N.Monitors(); _ = new Genie(new RECT { L = mons.Min(m => m.R.L), T = mons.Min(m => m.R.T), R = mons.Max(m => m.R.R), B = mons.Max(m => m.R.B) }); // before the dock, so it is drawn before it
        Build(); foreach (var m in mons) _ = new Lights(m); Lids.Start(); Board.Load(); Board.Build(); if (Set.I.Stage) Stage.Start(); hook = (_, _, h, _, _, _, _) => { try { Focus(h); } catch (Exception e) { App.Log(e); } }; // Windows calls this directly, so an error in here would end the program
        N.SetWinEventHook(3, 3, 0, hook, 0, 0, 2); Focus(N.GetForegroundWindow()); if (!App.Trial) Tray.Start();
        HotKeys.Update(); MacLook.Corners.Update(); App.Every("tick", 400, Tick); App.Every("search", 100, () => { if (!gaming) Desk.Search(); }); App.After("genie", 2500, Genie.Practice); App.After("apps", 8000, Catalog.Load); if (Set.I.Display) App.After("lamps", 5000, Lamp.Find);
    }
    /// Makes the dock and the bars; also after the settings moved them to another place.
    public static void Build()
    {
        foreach (var s in Surface.All.Where(s => s is MacLook.Dock or Bar).ToArray()) s.Destroy(); Bars.Clear();
        mons = N.Monitors(); screens = mons.Select(m => (m.R, m.Z)).ToList(); var main = mons.First(m => m.Primary); Dock = new Dock(main); foreach (var m in mons) if (m.Primary || Set.I.SecondBar) Bars.Add(new Bar(m)); Dock.Show(true); foreach (var b in Bars) { b.Show(true); b.Front(); } Claim();
    }
    public static void Claim() { Dock.Claim(); foreach (var b in Bars) b.Claim(); Stage.Claim(); Board.Place(); }

    static IntPtr seen;
    static void Focus(IntPtr h)
    {
        if (h == 0) return; seen = h; N.GetWindowThreadProcessId(h, out uint pid); if (pid == Environment.ProcessId) return; if (Mission.Shown) Mission.Leave(h);
        if (Pop.Cur is { } open) { N.GetWindowThreadProcessId(N.GetForegroundWindow(), out uint now); if (now != Environment.ProcessId && !(open is Gallery && N.Class(h) is "Progman" or "WorkerW")) open.Close(); } // normally it closes itself when it loses the keyboard
        var c = N.Class(h); if (c is "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "TopLevelWindowForOverflowXamlIsland" or "ForegroundStaging") return;
        Front = c is "Progman" or "WorkerW" ? null : N.Describe(h); foreach (var b in Bars) b.Front(); Fullscreen(); Lights.Aim(); HotKeys.Update(); if (!gaming) Desk.Search();
    }
    static bool Covers(Mon m)
    {
        var h = N.GetForegroundWindow(); if (h == 0) return false; N.GetWindowThreadProcessId(h, out uint pid); if (pid == Environment.ProcessId) return false;
        if (N.Class(h) is "Progman" or "WorkerW" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "SnipOverlayRootWindow" or "ForegroundStaging" or "Shell_TrayWnd") return false;
        if (N.IsZoomed(h) && (N.GetWindowLongPtrW(h, -16) & 0xC00000) == 0xC00000) return false; // just maximized, not full screen
        if ((N.GetWindowLongPtrW(h, -20) & 0x8000020) != 0 || N.GetPropW(h, "NonRudeHWND") != 0) return false; // an overlay of another program: the mouse goes through it, or it tells Windows itself that it is no full screen
        N.GetWindowRect(h, out var r); return r.L <= m.R.L && r.T <= m.R.T && r.R >= m.R.R && r.B >= m.R.B;
    }
    /// The screen the mouse is on.
    public static Mon Here { get { N.GetCursorPos(out var c); return mons.FirstOrDefault(m => c.X >= m.R.L && c.X < m.R.R && c.Y >= m.R.T && c.Y < m.R.B) ?? mons.First(m => m.Primary); } }
    /// The part of a screen between the bar and the dock.
    public static RECT Area(Mon m) { var r = m.R; var b = Bars.FirstOrDefault(b => b.Mon.R.Equals(m.R)); if (b != null) r.T += b.Room; if (m.Primary) Dock?.Take(ref r); Stage.Take(m, ref r); return r; }
    /// Shows the desktop, or brings the windows back.
    public static void Desktop() { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); s.ToggleDesktop(); }
    static bool bare;
    /// Moves all windows out of the way, or brings them back.
    public static void Bare(bool on)
    {
        bool now = N.Handles().All(N.IsIconic) || N.Bare; if (on ? now : !bare) return; bare = on; Desktop();
    }
    /// Full-screen games and videos get the whole screen, and the glass stops working until they are done.
    static void Fullscreen()
    {
        if (!mons.Any(m => Covers(m) && !hidden.Contains(m.R))) covered = 0; else if (covered == 0) { covered = Environment.TickCount64; App.After("full", 150, Fullscreen); return; } else if (Environment.TickCount64 - covered < 140) return; // some windows fill the screen only for a moment, and everything would vanish and come back
        bool full = false; foreach (var m in mons) { bool c = Covers(m); if (m.Primary) full = c; foreach (var b in Bars) if (b.Mon.R.Equals(m.R)) b.Show(!c); if (c != hidden.Contains(m.R)) { if (c) hidden.Add(m.R); else hidden.Remove(m.R); Board.Hide(hidden.Contains); Stage.Hide(hidden.Contains); } }
        Dock.Show(!full); if (full == gaming) return; gaming = full; if (full) { var h = N.GetForegroundWindow(); App.Log($"makes room for a full screen: {Path.GetFileName(N.Describe(h).Exe)}, {N.Class(h)}"); } Lights.Aim(); HotKeys.Update(); if (full) { Mission.End(); Desk.Stop(); } else Desk.Start(); Mission.Peek(!full && Stage.On); Dock.Refresh();
    }
    public static string Screens(List<Mon> l) => string.Join(", ", l.Select(m => $"{m.R.W}x{m.R.H} at {m.R.L},{m.R.T} {m.Z * 100:0} %"));
    static void Tick()
    {
        Taskbar.Keep(); if (N.GetForegroundWindow() is var h && h != seen) Focus(h); Fullscreen(); if (gaming) return; foreach (var b in Bars) b.Tick(); Lights.Aim(); Board.Tick(); if (++tick % 5 != 0) return;
        Dock.Refresh(); Genie.Tidy(); bool dark = Hw.Dark; if (Set.I.AutoDark) { if (dark != Night) Hw.Dark = dark = Night; } if (dark != Look.Dark) { Look.Dark = dark; Set.Changed(); }
        var now = N.Monitors(); if (!now.Select(m => (m.R, m.Z)).SequenceEqual(screens)) { if (Screens(now) is var seen && seen == other) App.Restart("other screens: " + seen); other = seen; return; } // a screen was added, removed or resized, and not just for a moment, as when a game starts
        other = null;
        if (App.Trial) return; var off = now.Where(m => !m.Work.Equals(Area(m))).ToList(); if (off.Count == 0) { tries = 0; wait = 0; return; }
        // Another program may keep a strip for itself, so the space never becomes what we want. Asking for it again every two seconds would make everything jump for ever, so each time it waits twice as long.
        long t = Environment.TickCount64; if (t < wait) return; wait = t + (2000L << Math.Min(tries, 8)); if (++tries == 4) App.Log("the free space stays different: " + string.Join(", ", off.Select(m => { var a = Area(m); return $"{m.Work.L},{m.Work.T} {m.Work.W}x{m.Work.H} instead of {a.L},{a.T} {a.W}x{a.H}"; })));
        foreach (var m in off) { Bars.FirstOrDefault(b => b.Mon.R.Equals(m.R))?.Claim(); if (m.Primary) Dock.Claim(); } Stage.Claim();
    }
}
