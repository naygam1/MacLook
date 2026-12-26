using System.Runtime.InteropServices;
namespace MacLook;

/// Shortcuts that work in every app. Windows reports them to us; nothing here listens to the keyboard. During games they are given back.
static class HotKeys
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key); [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    static readonly Dictionary<int, Action> acts = new(); static string was = "";
    /// Shortcuts that another app has taken.
    public static readonly HashSet<int> Taken = new();
    public static void Put(int id, bool on, uint mod, uint key, Action act) { UnregisterHotKey(0, id); acts.Remove(id); Taken.Remove(id); if (!on) return; if (RegisterHotKey(0, id, mod | 0x4000, key)) acts[id] = act; else Taken.Add(id); }
    public static void Hit(int id) { if (acts.TryGetValue(id, out var a)) a(); }
    public static void Update()
    {
        var o = Set.I; bool free = !Shell.Gaming, arrows = free && Shell.Front?.Exe.EndsWith(@"\EXCEL.EXE", StringComparison.OrdinalIgnoreCase) != true; var now = $"{free}{arrows}{o.KeyMission}{o.KeyApp}{o.KeySearch}"; if (now == was) return; was = now; // Excel needs Ctrl and the arrows itself
        Put(1, arrows && o.KeyMission, 2, 0x26, () => Mission.Toggle()); Put(2, arrows && o.KeyApp, 2, 0x28, Mission.Front); Put(3, free && o.KeySearch, 1, 0x20, () => Pop.Toggle("search", () => new AppsPanel(Shell.Here, false)));
    }
}

/// Something happens when the mouse goes into a corner of a screen.
static class Corners
{
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); static int at = -1, seen;
    public static readonly (string name, Action act)[] Acts = [("–", null), ("Mission Control", () => Mission.Toggle()), ("App Windows", Mission.Front), ("Desktop", Shell.Desktop), ("Notification Center", () => Pop.Toggle("clock", () => new ClockPanel(Shell.Here))), ("Apps", () => Pop.Toggle("apps", () => new AppsPanel(Shell.Here, true))), ("Lock Screen", () => N.LockWorkStation())];
    public static void Update() { if (Set.I.Corners.Any(c => c > 0)) App.Every("corners", 40, Look); else App.Stop("corners"); }
    static void Look()
    {
        if (Shell.Gaming || GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0) return; N.GetCursorPos(out var c); var r = Shell.Here.R; int x = c.X <= r.L + 1 ? 0 : c.X >= r.R - 2 ? 1 : -9, y = c.Y <= r.T + 1 ? 0 : c.Y >= r.B - 2 ? 2 : -9, now = Math.Max(-1, x + y);
        if (now != at) { at = now; seen = 0; return; } if (now < 0 || ++seen != 2) return; Acts[Math.Clamp(Set.I.Corners[now], 0, Acts.Length - 1)].act?.Invoke(); // it has to stay there for a moment, so passing by does nothing
    }
}
