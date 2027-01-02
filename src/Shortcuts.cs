using System.Runtime.InteropServices;
namespace MacLook;

/// Shortcuts that work in every app. Windows reports them to us; nothing here listens to the keyboard. During games they are given back.
/// One shortcut is one number: 256 * (1 Alt + 2 Ctrl + 4 Shift + 8 Windows) + the key.
static class HotKeys
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key); [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id); [DllImport("user32.dll")] static extern short GetKeyState(int k); [DllImport("user32.dll")] static extern uint MapVirtualKeyW(uint k, uint how);
    static readonly Dictionary<int, Action> acts = new(); static (int, int, int) was;
    /// Shortcuts that another app has taken.
    public static readonly HashSet<int> Taken = new();
    public static void Put(int id, bool on, uint mod, uint key, Action act) { UnregisterHotKey(0, id); acts.Remove(id); Taken.Remove(id); if (!on) return; if (RegisterHotKey(0, id, mod | 0x4000, key)) acts[id] = act; else Taken.Add(id); }
    public static bool Down(int k) => GetKeyState(k) < 0;
    public static void Hit(int id) { if (acts.TryGetValue(id, out var a)) a(); }
    /// This key and the ones held down with it, or 0 if that is needed for typing.
    public static int With(int k)
    {
        bool D(int v) => GetKeyState(v) < 0; int mod = (D(18) ? 1 : 0) | (D(17) ? 2 : 0) | (D(16) ? 4 : 0) | (D(0x5B) || D(0x5C) ? 8 : 0);
        return k is 16 or 17 or 18 or 20 or 0x5B or 0x5C or 0x90 or 0x91 or 0xE5 || (mod & 11) == 0 && (k is < 0x70 or > 0x87) ? 0 : mod << 8 | k;
    }
    public static string Name(int s)
    {
        int k = s & 255; var c = (char)(MapVirtualKeyW((uint)k, 2) & 0x7FFF); var l = new[] { (0x800, "Win"), (0x200, "Ctrl"), (0x100, "Alt"), (0x400, "Shift") }.Where(m => (s & m.Item1) != 0).Select(m => m.Item2);
        return string.Join(" + ", l.Append(k is >= 0x25 and <= 0x28 ? "←↑→↓"[k - 0x25].ToString() : c > ' ' ? c.ToString() : ((ConsoleKey)k).ToString()));
    }
    public static void Update()
    {
        var o = Set.I; bool free = !Shell.Gaming && !Shell.Playing && SettingsWindow.Open?.Asking != true, excel = Shell.Front?.Exe.EndsWith(@"\EXCEL.EXE", StringComparison.OrdinalIgnoreCase) == true;
        int K(bool on, int k) => free && on && !(excel && (k & 255) is >= 0x25 and <= 0x28) ? k : 0; // Excel needs the arrows itself
        var now = (K(o.KeyMission, o.MissionKeys), K(o.KeyApp, o.AppKeys), K(o.KeySearch, o.SearchKeys)); if (now == was) return; was = now; for (int i = 1; i < 4; i++) Put(i, false, 0, 0, null); // all go first, two may have changed places
        void New(int id, int k, Action act) => Put(id, k != 0, (uint)k >> 8, (uint)k & 255, act); New(1, now.Item1, () => Mission.Toggle()); New(2, now.Item2, Mission.Front); New(3, now.Item3, () => Pop.Toggle("search", () => new AppsPanel(Shell.Here, false)));
    }
}

/// Something happens when the mouse goes into a corner of a screen.
static class Corners
{
    static int at = -1, seen;
    public static readonly (string name, Action act)[] Acts = [("–", null), ("Mission Control", () => Mission.Toggle()), ("App Windows", Mission.Front), ("Desktop", Shell.Desktop), ("Notification Center", () => Pop.Toggle("clock", () => new ClockPanel(Shell.Here))), ("Apps", () => Pop.Toggle("apps", () => new AppsPanel(Shell.Here, true))), ("Lock Screen", () => N.LockWorkStation())];
    public static void Update() { if (Set.I.Corners.Any(c => c > 0)) App.Every("corners", 40, Look); else App.Stop("corners"); }
    static void Look()
    {
        if (Shell.Gaming || Shell.Playing || N.GetAsyncKeyState(1) < 0 || N.GetAsyncKeyState(2) < 0) return; N.GetCursorPos(out var c); var r = Shell.Here.R; int x = c.X <= r.L + 1 ? 0 : c.X >= r.R - 2 ? 1 : -9, y = c.Y <= r.T + 1 ? 0 : c.Y >= r.B - 2 ? 2 : -9, now = Math.Max(-1, x + y);
        if (now != at) { at = now; seen = 0; return; } if (now < 0 || ++seen != 2) return; Acts[Math.Clamp(Set.I.Corners[now], 0, Acts.Length - 1)].act?.Invoke(); // it has to stay there for a moment, so passing by does nothing
    }
}
