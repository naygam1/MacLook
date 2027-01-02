using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace MacLook;

[StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; public readonly int W => R - L; public readonly int H => B - T; }
[StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
/// Z = how many pixels one unit has on this screen (1.5 = Windows is set to 150%); Wd and Hg = its size in units.
record Mon(IntPtr H, RECT R, RECT Work, bool Primary, float Z) { public float Wd => R.W / Z; public float Hg => R.H / Z; }
record Win(IntPtr H, string Id, string Exe, string Title);

static unsafe partial class N
{
    const string U = "user32.dll";
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    public delegate bool MonProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr l);
    public delegate void EventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string title);
    [DllImport(U)] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport(U)] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport(U)] public static extern bool IsIconic(IntPtr h);
    [DllImport(U)] public static extern bool IsZoomed(IntPtr h);
    [DllImport(U)] public static extern long GetWindowLongPtrW(IntPtr h, int i);
    [DllImport(U)] public static extern long SetWindowLongPtrW(IntPtr h, int i, long v);
    [DllImport(U)] public static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport(U)] public static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport(U)] public static extern short GetAsyncKeyState(int k);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr GetPropW(IntPtr h, string name);
    [DllImport(U)] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport(U, CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport(U, CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport(U)] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport(U)] public static extern IntPtr GetForegroundWindow();
    [DllImport(U)] public static extern bool SetForegroundWindow(IntPtr h);
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [DllImport(U)] public static extern IntPtr SetWindowsHookExW(int kind, HookProc p, IntPtr module, uint thread);
    [DllImport(U)] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
    [DllImport(U)] public static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport(U)] public static extern bool ShowWindowAsync(IntPtr h, int c);
    [DllImport(U)] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport(U)] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport(U)] static extern bool ClientToScreen(IntPtr h, ref POINT p);
    /// Where the inside of a window is on the screen, without its title bar and borders.
    public static RECT Inside(IntPtr h) { var p = new POINT(); if (!GetClientRect(h, out var r) || !ClientToScreen(h, ref p)) return default; return new() { L = p.X, T = p.Y, R = p.X + r.R, B = p.Y + r.B }; }
    [DllImport(U)] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport(U)] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessageW(string s);
    [DllImport(U)] public static extern bool RegisterShellHookWindow(IntPtr h);
    [DllImport(U)] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, EventProc p, uint pid, uint tid, uint f);
    [DllImport(U)] public static extern IntPtr GetKeyboardLayout(uint t);
    [DllImport(U)] public static extern bool LockWorkStation();
    [DllImport(U)] public static extern bool UnhookWinEvent(IntPtr h);
    [DllImport(U)] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr r, MonProc p, IntPtr l);
    [DllImport(U)] static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
    [DllImport(U)] static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport(U)] static extern IntPtr GetDC(IntPtr h);
    [DllImport(U)] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(uint m, ref APPBARDATA d);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid i, out IPropertyStore s);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string n, IntPtr b, ref Guid i, out IShellItemImageFactory f);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBinW(string p, ref SHQUERYRBINFO i);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBinW(IntPtr h, string p, uint f);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint a, bool i, uint p);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint f, StringBuilder s, ref uint n);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h, ref uint n, StringBuilder s);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint op);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER i, uint u, out uint* bits, IntPtr s, uint o);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr b, uint s, uint n, uint[] bits, ref BITMAPINFOHEADER i, uint u);
    [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr o, int n, ref BITMAP b);

    [StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int cb; public IntPtr hWnd; public uint msg, edge; public RECT rc; public IntPtr lParam; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cb; public RECT mon, work; public uint flags; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct SHQUERYRBINFO { public int cb; public long size, items; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public ushort vk; [FieldOffset(12)] public uint flags; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PROPERTYKEY { public Guid g; public uint id; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt, a, b, c; public IntPtr p, q; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER { public int size, w, h; public short planes, bits; public int comp, img, x, y, used, imp; public int c0, c1, c2; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int type, w, h, stride; public short planes, bpp; public IntPtr bits; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int w, h; }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore { void GetCount(out uint c); void GetAt(uint i, out PROPERTYKEY k); [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v); }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr bmp); }

    public static string Class(IntPtr h) { var s = new StringBuilder(128); GetClassNameW(h, s, 128); return s.ToString(); }
    public static string Text(IntPtr h) { var s = new StringBuilder(200); GetWindowTextW(h, s, 200); return s.ToString(); }

    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int kind, out uint x, out uint y);
    struct MONITORINFOEX { public MONITORINFO I; public fixed char Dev[32]; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DEVICE { public int cb; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id, Key; }
    [DllImport(U, CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string dev, uint n, ref DEVICE d, uint flags);
    /// Only for the tests: other screens than there are.
    public static List<(Mon m, List<string> ids)> Pretend;
    /// The monitors that show this screen; two if it is duplicated. Their names stay the same, whatever number or place Windows gives them.
    public static List<string> Ids(IntPtr m)
    {
        if (Pretend != null) return Pretend.First(p => p.m.H == m).ids; var l = new List<string>(); var x = new MONITORINFOEX(); x.I.cb = sizeof(MONITORINFOEX); if (!GetMonitorInfoW(m, ref x.I)) return l;
        var d = new DEVICE { cb = Marshal.SizeOf<DEVICE>() }; for (uint n = 0; EnumDisplayDevicesW(new string(x.Dev), n, ref d, 1); n++) if ((d.Flags & 1) != 0) l.Add(d.Id); return l;
    }
    public static List<Mon> Monitors()
    {
        if (Pretend != null) return Pretend.Select(p => p.m).ToList(); var l = new List<Mon>();
        EnumDisplayMonitors(0, 0, (IntPtr m, IntPtr dc, ref RECT r, IntPtr p) =>
        {
            var i = new MONITORINFO { cb = sizeof(MONITORINFO) }; GetMonitorInfoW(m, ref i); if (GetDpiForMonitor(m, 0, out uint dpi, out _) != 0) dpi = 96; l.Add(new Mon(m, i.mon, i.work, (i.flags & 1) != 0, dpi / 96f * Set.I.Zoom)); return true;
        }, 0);
        return l;
    }

    /// Presses the keys in order, then lets go in reverse.
    public static void Keys(params ushort[] vk)
    {
        INPUT K(ushort v, bool up) => new() { type = 1, vk = v, flags = (up ? 2u : 0) | (v is 0x5B or (>= 0x25 and <= 0x28) ? 1u : 0) };
        var a = vk.Select(v => K(v, false)).Concat(vk.Reverse().Select(v => K(v, true))).ToArray();
        SendInput((uint)a.Length, a, sizeof(INPUT));
    }

    static readonly ConcurrentDictionary<uint, (string id, string exe, long at)> procs = new();
    /// Remembered for a few seconds only: Windows gives the number of a program that has ended to another one.
    public static (string id, string exe) Proc(uint pid)
    {
        long now = Environment.TickCount64; if (procs.TryGetValue(pid, out var v) && now - v.at < 8000) return (v.id, v.exe);
        if (procs.Count > 300) procs.Clear();
        var h = OpenProcess(0x1000, false, pid); string id = null, exe = "";
        if (h != 0)
        {
            var s = new StringBuilder(1024); uint n = 1024; if (QueryFullProcessImageNameW(h, 0, s, ref n)) exe = s.ToString();
            s = new StringBuilder(260); n = 260; if (GetApplicationUserModelId(h, ref n, s) == 0) id = s.ToString();
            CloseHandle(h);
        }
        procs[pid] = (id, exe, now); return (id, exe);
    }

    /// False for the windows of programs that run as administrator: Windows does not let us close or move those.
    public static bool Obeys(IntPtr h) { GetWindowThreadProcessId(h, out uint pid); var p = OpenProcess(0x400, false, pid); if (p == 0) return false; CloseHandle(p); return true; }

    static string WindowId(IntPtr h)
    {
        var g = typeof(IPropertyStore).GUID; if (SHGetPropertyStoreForWindow(h, ref g, out var s) != 0) return null;
        var k = new PROPERTYKEY { g = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), id = 5 }; string r = null;
        if (s.GetValue(ref k, out var v) == 0) { if (v.vt == 31) r = Marshal.PtrToStringUni(v.p); PropVariantClear(ref v); }
        Marshal.ReleaseComObject(s); return string.IsNullOrEmpty(r) ? null : r;
    }

    public static Win Describe(IntPtr h) { GetWindowThreadProcessId(h, out uint pid); var p = Proc(pid); return new Win(h, WindowId(h) ?? p.id, p.exe, Text(h)); }

    /// The windows a taskbar would list, front to back. Bare = "show desktop" is on: the desktop then lies above the windows.
    public static bool Bare; [DllImport(U)] public static extern IntPtr GetShellWindow();
    public static List<IntPtr> Handles() => Handles(out _);
    /// under = from this one on they wait in the strip of Stage Manager and cannot be seen.
    public static List<IntPtr> Handles(out int under)
    {
        var l = new List<IntPtr>(); var desk = GetShellWindow(); int above = 999, wait = 999;
        EnumWindows((h, _) =>
        {
            if (h == desk) above = l.Count; if (wait == 999 && Stage.Covers(h)) wait = l.Count; if (!IsWindowVisible(h)) return true; long ex = GetWindowLongPtrW(h, -20); if ((ex & 0x80020) == 0x80020 || (ex & 0x40000) == 0 && ((ex & 0x8000080) != 0 || GetWindow(h, 4) != 0)) return true; // the first: see-through for the mouse, like the overlay of a graphics card that lies over the whole screen
            if (DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return true; GetWindowThreadProcessId(h, out uint pid); if (pid == Environment.ProcessId || Text(h) == "" || Class(h) is "Progman" or "WorkerW") return true; l.Add(h); return true;
        }, 0);
        Bare = l.Count > above; under = wait; return l;
    }
    /// Gives a window the keyboard. Windows only lets the program do it that was used last; an empty movement of the mouse counts as that.
    public static bool Front(IntPtr h) { if (SetForegroundWindow(h)) return true; SendInput(1, [new INPUT()], sizeof(INPUT)); return SetForegroundWindow(h); }
    /// The open dialogs of a window, back to front, without those that always stay on top.
    public static List<IntPtr> Dialogs(IntPtr of)
    {
        var l = new List<IntPtr>(); EnumWindows((h, _) => { if (IsWindowVisible(h) && (GetWindowLongPtrW(h, -20) & 8) == 0) for (var o = GetWindow(h, 4); o != 0; o = GetWindow(o, 4)) if (o == of) { l.Insert(0, h); break; } return true; }, 0); return l;
    }
    /// An invisible window of our own in front of all normal ones. What is put behind it lies in front, too: a program in the background may do that, but not simply ask for the top. Behind another program's window that always stays on top it would become one of those.
    public static IntPtr Top() { if (mark == 0) mark = CreateWindowExW(0x8000080, "Static", "", 0x80000000, 0, 0, 0, 0, 0, 0, 0, 0); SetWindowPos(mark, -1, 0, 0, 0, 0, 0x13); SetWindowPos(mark, -2, 0, 0, 0, 0, 0x13); return mark; } static IntPtr mark;
    public static List<Win> Windows() => Handles().Select(Describe).ToList();

    public static bool TrashFull() { var i = new SHQUERYRBINFO { cb = sizeof(SHQUERYRBINFO) }; return SHQueryRecycleBinW(null, ref i) == 0 && i.items > 0; }

    static BITMAPINFOHEADER Info(int w, int h) => new() { size = 40, w = w, h = -h, planes = 1, bits = 32 };

    /// Copies what is on screen right now.
    public static void Grab(int x, int y, int w, int h, uint[] into)
    {
        var dc = GetDC(0); var m = CreateCompatibleDC(dc); var i = Info(w, h); var b = CreateDIBSection(dc, ref i, 0, out uint* bits, 0, 0); var old = SelectObject(m, b);
        BitBlt(m, 0, 0, w, h, dc, x, y, 0x00CC0020); new Span<uint>(bits, w * h).CopyTo(into);
        SelectObject(m, old); DeleteObject(b); DeleteDC(m); ReleaseDC(0, dc);
    }

    /// Icon pixels (premultiplied BGRA) of a file or "shell:AppsFolder\..." item; null if there is none.
    public static uint[] Icon(string item, int size, out int w, out int h)
    {
        w = h = 0; var g = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(item, 0, ref g, out var f) != 0) return null;
        int hr = f.GetImage(new SIZE { w = size, h = size }, 4, out var bmp); Marshal.ReleaseComObject(f); if (hr != 0) return null;
        var b = new BITMAP(); GetObjectW(bmp, sizeof(BITMAP), ref b); w = b.w; h = b.h; var px = new uint[w * h]; var i = Info(w, h);
        var dc = GetDC(0); GetDIBits(dc, bmp, 0, (uint)h, px, ref i, 0); ReleaseDC(0, dc); DeleteObject(bmp); return px;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FILEINFO { public IntPtr icon; public int at; public uint what; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string file, uint attr, ref FILEINFO i, int size, uint how); static int blank = -1;
    /// A program without a picture of its own: Windows shows an empty window for it.
    public static bool Blank(string file)
    {
        if (!file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) return false; var i = new FILEINFO(); int n = Marshal.SizeOf<FILEINFO>(); if (blank < 0 && SHGetFileInfoW("x.exe", 0x80, ref i, n, 0x4010) != 0) blank = i.at; return SHGetFileInfoW(file, 0, ref i, n, 0x4000) != 0 && i.at == blank;
    }
    public static string Friendly(string exe)
    {
        try { var d = FileVersionInfo.GetVersionInfo(exe).FileDescription; if (!string.IsNullOrWhiteSpace(d)) return d.Trim(); } catch { }
        return Path.GetFileNameWithoutExtension(exe);
    }
    public static void Open(string what, string args = "") { try { Process.Start(new ProcessStartInfo(what, args) { UseShellExecute = true }); } catch (Exception e) { App.Log(e); } }
}
