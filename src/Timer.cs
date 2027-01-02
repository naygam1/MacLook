using System.Runtime.InteropServices;
namespace MacLook;

/// The timers on the desktop. All about one is in its Arg, "length end left", so it goes on after a restart: its length in seconds,
/// when it is over while it runs, and what was left when it was paused, or -1 once it is over, both in milliseconds.
static class Egg
{
    public readonly record struct State(int Length, long End, long Left) { public bool Runs => End > 0; public bool Done => End == 0 && Left < 0; public bool Fresh => End == 0 && Left == 0; public long Now => Runs ? Math.Max(0, End - Clock) : Done ? 0 : Fresh ? Length * 1000L : Left; }
    static long Clock => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public static State Of(Placed p) { var a = p.Arg.Split(' '); long N(int i) => i < a.Length && long.TryParse(a[i], out var v) ? v : 0; return new(N(0) is >= 60 and <= 86400 and var n ? (int)n : 300, N(1), N(2)); }
    static void Put(Placed p, int length, long end = 0, long left = 0) { Board.Note(p, $"{length} {end} {left}"); Wind(); Island.Check(); }
    /// Starts it, pauses it or lets it go on.
    public static void Go(Placed p) { var e = Of(p); if (e.Runs) Put(p, e.Length, 0, Math.Max(1, e.Now)); else Put(p, e.Length, Clock + e.Now); }
    public static void Set(Placed p, int length) { bool over = Of(p).Done; Put(p, length); if (over) Bell.Stop(); }
    /// Longer or shorter; one that has been started gets another minute.
    public static void More(Placed p, int way)
    {
        var e = Of(p); int n = e.Length, step = n < 600 || n == 600 && way < 0 ? 60 : n < 3600 || n == 3600 && way < 0 ? 300 : 900; if (e.Fresh) Put(p, Math.Clamp(n + way * step, 60, 18000)); else if (e.Runs) Put(p, n, e.End + 60_000); else Put(p, n, 0, e.Left + 60_000);
    }
    /// Waits for the one that is over first, and rings for those that are.
    public static void Wind()
    {
        long now = Clock, next = long.MaxValue; foreach (var p in Board.Of("timer")) { var e = Of(p); if (!e.Runs) continue; if (e.End > now) { next = Math.Min(next, e.End - now); continue; } Board.Note(p, $"{e.Length} 0 -1"); if (now - e.End < 300_000) Bell.Ring(Say(e.Length)); }
        if (next < long.MaxValue) App.After("egg", (int)Math.Min(next + 5, 3_600_000), Wind); else App.Stop("egg");
    }
    public static void Hush() { foreach (var p in Board.Of("timer")) if (Of(p) is { Done: true } e) Board.Note(p, $"{e.Length} 0 0"); Bell.Stop(); }
    public static string Say(int s) { int h = s / 3600, m = s / 60 % 60; string H = h == 1 ? "1 hour" : h + " hours", M = m == 1 ? "1 minute" : m + " minutes"; return h == 0 ? M : m == 0 ? H : H + " " + M; }
}

/// Rings when a timer is over, until someone stops it or a minute has passed. During a game there is only the sound, and only for a moment.
sealed class Bell : Surface
{
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern bool PlaySoundW(string file, IntPtr m, uint how);
    const int Edge = 40, Wd = 312, Hg = 64, Off = 12; static Bell cur; public static bool Rings { get; private set; } public static string What { get; private set; } = ""; readonly string what; bool away;
    Bell(Mon m, string what, float x, float y) : base(m, x - Edge, y - Edge, Wd + 2 * Edge, Hg + 2 * Edge, true) => this.what = what;
    public static void Ring(string what)
    {
        Rings = true; if (!App.Shots) PlaySoundW(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Alarm01.wav"), 0, 0x20009); App.After("bell", Shell.Gaming ? 8_000 : 60_000, Stop); What = what + (what.StartsWith("1 ") && what.IndexOf(' ', 2) < 0 ? " is over" : " are over"); if (Shell.Gaming || Island.Rings()) return;
        cur?.Destroy(); var m = App.Shots ? N.Monitors().First(m => m.Primary) : Shell.Here; var a = Shell.Area(m); cur = new Bell(m, what, (a.R - m.R.L) / m.Z - Wd - Off, (a.T - m.R.T) / m.Z + 10); cur.Show(true); Desk.Search();
    }
    public static void Stop() { if (!Rings) return; Rings = false; App.Stop("bell"); if (!App.Shots) PlaySoundW(null, 0, 0); if (cur != null) { cur.away = true; cur.Dirty = true; } Board.Touch("timer"); Island.Check(); }
    public override void Destroy() { base.Destroy(); if (cur == this) cur = null; }
    protected override void Draw()
    {
        float t = Ease("t", away ? 0 : 1, away ? .28f : .46f, away ? 1 : .80f, 0), x = Edge + (1 - t) * (Wd + Edge + Off), y = Edge, mid = y + Hg / 2f; if (away && t < .01f) { App.Post(Destroy); return; }
        G.Clip(new(0, 0, W - Edge + Off, H)); G.Glass(x, y, Wd, Hg, 20, Look.Panel); G.Box(x + 13, mid - 19, 38, 38, 10, Look.C(0xFF9F0A)); G.Sym("timer", x + 32, mid, 23, Look.Gray(1)); G.Text("Timer", x + 63, mid - 9, 13.5f, Look.Ink, 700); G.Text(what + (what.StartsWith("1 ") && what.IndexOf(' ', 2) < 0 ? " is over" : " are over"), x + 63, mid + 10, 12.5f, Look.Soft, 500, -1, Wd - 150);
        Zone(x, y, x + Wd, y + Hg); if (Push("stop", x + Wd - 74, mid, 60, "Stop", true)) App.Post(Egg.Hush); G.Clip(null);
    }
}
