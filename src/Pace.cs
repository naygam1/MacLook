using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace MacLook;

/// Keeps movements smooth, and can prove it: while a file called pace.on lies in the folder of the app, pace.txt says how long every picture of a movement took, and what held up the slow ones.
static class Pace
{
    public static readonly bool On = File.Exists(Path.Combine(App.Home, "pace.on")); static long mark, last, wrote; static double most; static string who = ""; static bool was; static readonly List<double> gaps = new(); static readonly Dictionary<string, (int n, double worst)> slow = new();
    public static void Begin() { if (!On) return; mark = Stopwatch.GetTimestamp(); most = 0; who = ""; }
    /// What was done since the last call took this long.
    public static void Lap(string what) { if (!On) return; double ms = Stopwatch.GetElapsedTime(mark).TotalMilliseconds; if (ms > most) { most = ms; who = what; } mark = Stopwatch.GetTimestamp(); }
    public static void End(bool busy)
    {
        if (!On) return; if (was && busy) { double gap = Stopwatch.GetElapsedTime(last).TotalMilliseconds; gaps.Add(gap); if (gap > 12) { var (n, w) = slow.GetValueOrDefault(who); slow[who] = (n + 1, Math.Max(w, gap)); } } was = busy; last = Stopwatch.GetTimestamp();
        if (busy || gaps.Count < 30 || Environment.TickCount64 - wrote < 5000) return; wrote = Environment.TickCount64; gaps.Sort(); File.AppendAllText(Path.Combine(App.Home, "pace.txt"), $"{DateTime.Now:T} {gaps.Count} pictures, middle {gaps[gaps.Count / 2]:0.0} ms, 95 % under {gaps[gaps.Count * 95 / 100]:0.0}, 99 % under {gaps[gaps.Count * 99 / 100]:0.0}, longest {gaps[^1]:0.0}; slow: {string.Join(", ", slow.OrderByDescending(s => s.Value.worst).Select(s => $"{s.Value.n}x {s.Key} up to {s.Value.worst:0}"))}\n"); gaps.Clear(); slow.Clear();
    }

    /// Translates the whole program into machine code while nobody waits for it. Otherwise every panel would jerk the first time it opens.
    public static Thread Warm()
    {
        var w = new Thread(() =>
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            foreach (var t in typeof(App).Assembly.GetTypes()) if (t != typeof(Shoot) && t.DeclaringType != typeof(Shoot) && !t.ContainsGenericParameters) foreach (var m in t.GetMethods(all).Cast<MethodBase>().Concat(t.GetConstructors(all))) { if (m.IsAbstract || m.ContainsGenericParameters) continue; try { if ((m.Attributes & MethodAttributes.PinvokeImpl) != 0) Marshal.Prelink((MethodInfo)m); else RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch (Exception) { } } // what cannot be prepared is translated when it is used, as always
        }) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "warm" }; w.Start(); return w;
    }
}
