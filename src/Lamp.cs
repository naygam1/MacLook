using System.Runtime.InteropServices;
namespace MacLook;

/// A monitor that lets us set its brightness, over its own cable (DDC/CI). V: 0 to 1. Everything here belongs to the main thread; only the talking to the monitors, which takes a while, happens beside it.
sealed class Lamp
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)] struct PM { public IntPtr H; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name; }
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n); [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PM[] a); [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitor(IntPtr h);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint lo, out uint now, out uint hi); [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);

    public static readonly List<Lamp> All = new(); static readonly object cable = new(); static bool looking;
    public IntPtr H; public RECT R; public float V; uint lo, hi; bool busy; long moved;

    /// Asks all monitors how bright they are. Without dxva2.dll (Windows N) the task ends at once and nobody asks again.
    public static void Find()
    {
        if (looking) return; looking = true; var known = All.Select(l => l.H).ToHashSet(); var ms = N.Monitors(); long t = Environment.TickCount64;
        Task.Run(() =>
        {
            var l = new List<Lamp>(); foreach (var m in ms) { var n = new Lamp { H = m.H, R = m.R }; if (Talk(m.H, h => n.Read(h, known.Contains(m.H)))) l.Add(n); }
            App.Post(() =>
            {
                looking = false; All.RemoveAll(o => l.All(n => n.H != o.H)); foreach (var n in l) { var o = All.Find(o => o.H == n.H); if (o == null) All.Add(n); else { o.R = n.R; if (!o.busy && o.moved < t) o.V = n.V; } }
                if (Pop.Cur != null) Pop.Cur.Dirty = true;
            });
        });
    }
    static bool Talk(IntPtr m, Func<IntPtr, bool> f)
    {
        lock (cable) { if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out uint n) || n == 0) return false; var a = new PM[n]; if (!GetPhysicalMonitorsFromHMONITOR(m, n, a)) return false; bool ok = false; foreach (var p in a) { ok = ok || f(p.H); DestroyPhysicalMonitor(p.H); } return ok; }
    }
    static bool Ask(IntPtr h, out uint lo, out uint now, out uint hi) { for (int i = 0; ; i++) { if (GetMonitorBrightness(h, out lo, out now, out hi) && hi > lo) return true; if (i == 3) return false; Thread.Sleep(60); } }
    /// Some monitors say yes and do nothing. So a new one first has to follow a step that is too small to see.
    bool Read(IntPtr h, bool known)
    {
        if (!Ask(h, out lo, out uint now, out hi)) return false; V = (now - lo) / (float)(hi - lo); if (known) return true;
        uint v = now; SetMonitorBrightness(h, now > lo ? now - 1 : now + 1); for (int i = 0; i < 6 && v == now; i++) { Thread.Sleep(40); if (GetMonitorBrightness(h, out _, out uint r, out _)) v = r; } SetMonitorBrightness(h, now); return v != now;
    }
    public void Turn(float v) { V = v; moved = Environment.TickCount64; if (!busy) Send(); }
    /// One step takes a monitor about 60 ms, so it always gets the newest one and never a queue.
    void Send() { busy = true; float v = V; Task.Run(() => { Talk(H, h => { SetMonitorBrightness(h, lo + (uint)MathF.Round(v * (hi - lo))); return false; }); App.Post(() => { busy = false; if (V != v) Send(); }); }); }
}
