using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace MacLook;

static unsafe partial class N
{
    [StructLayout(LayoutKind.Sequential)] public struct COPYDATA { public IntPtr kind; public int size; public IntPtr data; }
    [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public int icon, x, y; public IntPtr mask, color; }
    [DllImport(U, EntryPoint = "SendMessageTimeoutW")] public static extern IntPtr SendRaw(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls, string title);
    [DllImport(U)] public static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint m, uint a, IntPtr p);
    [DllImport(U)] public static extern bool SendNotifyMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport(U)] public static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr p);
    [DllImport(U)] public static extern bool IsWindow(IntPtr h);
    [DllImport(U)] public static extern int GetKeyboardLayoutList(int n, IntPtr[] l);
    [DllImport(U)] public static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("shlwapi.dll")] public static extern IntPtr SHAllocShared(void* data, uint size, uint pid);
    [DllImport("shlwapi.dll")] public static extern void* SHLockShared(IntPtr h, uint pid);
    [DllImport("shlwapi.dll")] public static extern bool SHUnlockShared(void* p);
    [DllImport("shlwapi.dll")] public static extern bool SHFreeShared(IntPtr h, uint pid);
    [StructLayout(LayoutKind.Sequential)] public struct MEMORY { public long at, whole; public uint first, pad; public long size; public uint state, prot, type, pad2; }
    [DllImport("kernel32.dll")] public static extern IntPtr VirtualQueryEx(IntPtr p, long at, out MEMORY m, IntPtr n);
    [DllImport("kernel32.dll")] public static extern bool ReadProcessMemory(IntPtr p, long at, void* to, IntPtr n, out IntPtr got);
    [StructLayout(LayoutKind.Sequential)] struct ICONID { public int cb; public IntPtr h; public uint id; public Guid g; }
    [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref ICONID i, out RECT r);
    /// Does Windows have this icon next to its clock?
    public static bool HasIcon(IntPtr h, uint id, Guid g) { var i = new ICONID { cb = sizeof(ICONID), h = g == default ? h : 0, id = g == default ? id : 0, g = g }; return Shell_NotifyIconGetRect(ref i, out _) == 0; }
    [DllImport(U)] static extern bool GetIconInfo(IntPtr i, out ICONINFO o);
    /// The pixels of a small icon (premultiplied), or null.
    public static uint[] IconPixels(IntPtr icon, out int w, out int h)
    {
        w = h = 0; if (icon == 0 || !GetIconInfo(icon, out var i)) return null;
        try
        {
            if (i.color == 0) return null; var b = new BITMAP(); GetObjectW(i.color, sizeof(BITMAP), ref b); w = b.w; h = b.h; if (w is < 1 or > 1024 || h is < 1 or > 1024) return null; var px = new uint[w * h]; var f = Info(w, h); var dc = GetDC(0); GetDIBits(dc, i.color, 0, (uint)h, px, ref f, 0);
            if (px.All(p => p >> 24 == 0)) { var mask = new uint[w * h]; f = Info(w, h); GetDIBits(dc, i.mask, 0, (uint)h, mask, ref f, 0); for (int n = 0; n < px.Length; n++) px[n] = (mask[n] & 0xFFFFFF) == 0 ? px[n] | 0xFF000000 : 0; } // old icons have no transparency of their own
            else for (int n = 0; n < px.Length; n++) { uint p = px[n], a = p >> 24; px[n] = a << 24 | (p >> 16 & 255) * a / 255 << 16 | (p >> 8 & 255) * a / 255 << 8 | (p & 255) * a / 255; }
            ReleaseDC(0, dc); return px;
        }
        finally { if (i.color != 0) DeleteObject(i.color); if (i.mask != 0) DeleteObject(i.mask); }
    }
}

sealed class TrayIcon
{
    public IntPtr Wnd; public uint Id, Msg, Ver; public Guid Own; public string Tip = ""; public bool Hidden, Plain; public Tex Pic; public int X = -9999, Y; long clicked;
    /// White or black symbols (perhaps with a coloured dot) follow the colour of the text in the bar, like on a Mac.
    public static bool IsPlain(uint[] px)
    {
        int white = 0, black = 0, between = 0, color = 0; foreach (var p in px) { int a = (int)(p >> 24); if (a < 100) continue; int r = (int)(p >> 16 & 255) * 255 / a, g = (int)(p >> 8 & 255) * 255 / a, b = (int)(p & 255) * 255 / a, top = Math.Max(r, Math.Max(g, b)), low = Math.Min(r, Math.Min(g, b)); if (top - low > 50) color++; else if (low > 170) white++; else if (top < 85) black++; else between++; }
        int all = white + black + between; return all > 0 && Math.Max(white, black) > all * .8f && color < (all + color) * .3f;
    }
    public void Look(uint[] px, int w, int h) { Pic?.Dispose(); Pic = G.Picture(px, w, h); Plain = IsPlain(px); }
    void Send(uint ev, int x, int y) { if (Ver >= 4) N.PostMessageW(Wnd, Msg, (x & 0xFFFF) | y << 16, (IntPtr)(ev | Id << 16)); else N.PostMessageW(Wnd, Msg, (IntPtr)Id, (IntPtr)ev); }
    /// Does what a click on the icon in the Windows taskbar does.
    public void Click(bool right, int x, int y)
    {
        N.GetWindowThreadProcessId(Wnd, out uint pid); N.AllowSetForegroundWindow(pid); long now = Environment.TickCount64; bool twice = !right && now - clicked < 450; clicked = now; Send(0x200, x, y);
        if (right) { Send(0x204, x, y); Send(0x205, x, y); if (Ver >= 3) Send(0x7B, x, y); } else { Send(twice ? 0x203u : 0x201u, x, y); Send(0x202, x, y); if (Ver >= 3) Send(0x400, x, y); }
    }
}

/// Knows every app that keeps an icon next to the Windows clock. Apps report those to a window called "Shell_TrayWnd"; this makes a
/// second one in front of the real one, reads along, and passes everything on, so the Windows taskbar stays up to date as well.
static unsafe class Tray
{
    public static readonly List<TrayIcon> Items = new(); static IntPtr me; static N.WndProc proc, plain; static volatile bool stop; public static volatile bool Asking; static readonly uint made = N.RegisterWindowMessageW("TaskbarCreated"); static Thread thread;
    // Windows' own icons for sound, network, power and its message center: this app has those itself.
    static readonly HashSet<Guid> own = [new("7820ae73-23e3-4229-82c1-e41cb67d5b9c"), new("7820ae74-23e3-4229-82c1-e41cb67d5b9c"), new("7820ae75-23e3-4229-82c1-e41cb67d5b9c"), new("7820ae76-23e3-4229-82c1-e41cb67d5b9c"), new("7820ae77-23e3-4229-82c1-e41cb67d5b9c")];
    public static IEnumerable<TrayIcon> Shown => Items.Where(i => !i.Hidden && i.Pic != null && !own.Contains(i.Own));

    public static void Start() { thread = new Thread(Loop) { IsBackground = true, Name = "tray" }; thread.Start(); App.Every("trayclean", 3000, () => { if (Items.RemoveAll(i => !N.IsWindow(i.Wnd)) > 0) Redraw(); }); }
    public static void Stop() { if (thread == null) return; stop = true; N.PostMessageW(me, 0, 0, 0); thread.Join(1500); thread = null; } // Windows was told everything all along
    /// Asks every app to show its icon again, as Windows does after Explorer has restarted.
    public static void Refresh() => N.SendNotifyMessageW(0xFFFF, made, 0, 0);
    static TrayIcon Known(IntPtr wnd, uint id, Guid g) => Items.FirstOrDefault(i => g != default ? i.Own == g : i.Wnd == wnd && i.Id == id);
    static void Redraw() { foreach (var b in Shell.Bars) b.Dirty = true; }

    // In its own thread: every app waits for the answer, so it must never be held up by drawing.
    static void Loop()
    {
        try
        {
            proc = Proc; plain = N.DefWindowProcW; foreach (var (n, p) in new[] { ("Shell_TrayWnd", proc), ("TrayNotifyWnd", plain) }) { var c = new N.WNDCLASSEX { cb = Marshal.SizeOf<N.WNDCLASSEX>(), proc = p, name = n }; N.RegisterClassExW(ref c); }
            me = N.CreateWindowExW(0x88, "Shell_TrayWnd", "", 0x86000000, 0, 0, 1, 1, 0, 0, 0, 0); N.CreateWindowExW(0, "TrayNotifyWnd", "", 0x46000000, 0, 0, 1, 1, me, 0, 0, 0); N.ChangeWindowMessageFilterEx(me, 0x4A, 1, 0);
            Front(); N.SetTimer(me, 1, 250, 0); Asking = true; Refresh(); App.Post(() => { App.After("asked", 4000, () => Asking = false); App.After("look", 6000, Look); });
            while (!stop && N.GetMessageW(out var m, 0, 0, 0) > 0) { N.TranslateMessage(ref m); N.DispatchMessageW(ref m); }
        }
        catch (Exception e) { App.Log(e); }
        if (me != 0) N.DestroyWindow(me); me = 0;
    }
    static void Front() { if (N.FindWindowW("Shell_TrayWnd", null) != me) N.SetWindowPos(me, -1, 0, 0, 0, 0, 0x13); }

    static IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        try
        {
            if (m == 0x113) { Front(); return 0; }
            if (m == 0x4A)
            {
                var d = (N.COPYDATA*)l; if (d->kind == 3 && d->size >= 40 && Where((byte*)d->data) is { } at) return at;
                if (d->kind == 0 && d->size == 64) return Space(m, w, l, (byte*)d->data); var done = Pass(m, w, l); if (d->kind == 1 && d->size >= 24) { Read((byte*)d->data, d->size); return 1; } return done;
            }
            if (m == 0x111 || m >= 0x400) return Pass(m, w, l);
        }
        catch (Exception e) { App.Log(e); }
        return N.DefWindowProcW(h, m, w, l);
    }
    static IntPtr Pass(uint m, IntPtr w, IntPtr l) { var real = Taskbar.Real; if (real == 0) return 0; N.SendRaw(real, m, w, l, 2, 3000, out var r); return r; }

    /// Requests for a strip of the screen carry a piece of memory that was shared with this program; Explorer needs one shared with itself.
    static IntPtr Space(uint m, IntPtr w, IntPtr l, byte* p)
    {
        IntPtr old = *(IntPtr*)(p + 48); uint mine = (uint)Environment.ProcessId; if (old == 0) return Pass(m, w, l); var from = (byte*)N.SHLockShared(old, mine); if (from == null) return 0; N.GetWindowThreadProcessId(Taskbar.Real, out uint pid); var copy = N.SHAllocShared(from, 40, pid);
        try { *(IntPtr*)(p + 48) = copy; var r = Pass(m, w, l); var back = (byte*)N.SHLockShared(copy, pid); if (back != null) { Buffer.MemoryCopy(back, from, 40, 40); N.SHUnlockShared(back); } return r; }
        finally { *(IntPtr*)(p + 48) = old; N.SHFreeShared(copy, pid); N.SHUnlockShared(from); }
    }

    /// Some apps ask where their icon is, to open a window next to it.
    static IntPtr? Where(byte* p)
    {
        int ask = *(int*)(p + 4); IntPtr wnd = (IntPtr)(*(uint*)(p + 16)); uint id = *(uint*)(p + 20); var g = *(Guid*)(p + 24); TrayIcon i; lock (Items) i = Known(wnd, id, g); if (i == null || i.X < -9000) return null;
        int x = i.X + (ask == 2 ? 20 : 0), y = i.Y + (ask == 2 ? 24 : 0); return (IntPtr)((x & 0xFFFF) | y << 16);
    }

    static void Read(byte* p, int size)
    {
        uint what = *(uint*)(p + 4); var n = p + 8; int have = size - 8; uint flags = *(uint*)(n + 12); IntPtr wnd = (IntPtr)(*(uint*)(n + 4)); uint id = *(uint*)(n + 8), msg = *(uint*)(n + 16); var g = have >= 952 && (flags & 0x20) != 0 ? *(Guid*)(n + 936) : default; uint ver = have >= 804 ? *(uint*)(n + 800) : 0;
        string tip = (flags & 4) != 0 ? new string((char*)(n + 24)).Split('\n')[0].Trim() : null; uint state = have >= 288 ? *(uint*)(n + 280) : 0, mask = have >= 288 ? *(uint*)(n + 284) : 0; int w = 0, hh = 0; var px = what < 2 && (flags & 2) != 0 ? N.IconPixels((IntPtr)(*(uint*)(n + 20)), out w, out hh) : null; // now, while the app is waiting: it may throw the icon away afterwards
        App.Post(() =>
        {
            lock (Items)
            {
                var i = Known(wnd, id, g); if (what == 2) { if (i != null) { Items.Remove(i); i.Pic?.Dispose(); Redraw(); } return; }
                if (what > 1 && what != 4) return; if (i == null) { if (what == 4) return; Items.Add(i = new TrayIcon { Wnd = wnd, Id = id, Own = g }); } if (what == 4) { i.Ver = ver; return; }
                i.Wnd = wnd; i.Id = id; if ((flags & 1) != 0) i.Msg = msg; if (tip != null) i.Tip = tip; if ((flags & 8) != 0 && (mask & 1) != 0) i.Hidden = (state & 1) != 0; if (px != null) i.Look(px, w, hh); Redraw();
            }
        });
    }

    static int looking;
    /// Some programs (Riot Client, Vanguard) never answer Refresh. Windows has known them since they started, so they are looked up in Explorer's own list.
    public static void Look()
    {
        if (App.Trial || Interlocked.Exchange(ref looking, 1) == 1) return; new Thread(() => { try { Rest(); } catch (Exception e) { App.Log(e); } looking = 0; }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
    }
    /// Only reads. A Windows update can move things in that list, so it counts only while it is right for the icons that did answer.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void Rest()
    {
        const int Step = 1 << 20, Size = 232; N.GetWindowThreadProcessId(Taskbar.Real, out uint pid); var p = N.OpenProcess(0x410, false, pid); if (p == 0) return; var found = new List<(TrayIcon i, uint[] px, int w, int h, uint by)>(); var buf = new byte[Step + Size];
        try
        {
            fixed (byte* b = buf)
                for (long at = 0; N.VirtualQueryEx(p, at, out var m, sizeof(N.MEMORY)) != 0; at = m.at + m.size)
                {
                    if (m.state != 0x1000 || m.type != 0x20000 || m.prot != 4) continue;
                    for (long from = m.at; from < m.at + m.size; from += Step)
                    {
                        if (!N.ReadProcessMemory(p, from, b, (IntPtr)Math.Min(buf.Length, m.at + m.size - from), out var got)) continue;
                        for (int o = 0; o < Step && o + Size <= got; o += 8)
                        {
                            byte* e = b + o; ulong wnd = *(ulong*)e, len = *(ulong*)(e + 48); uint msg = *(uint*)(e + 72); if (wnd - 1 >= uint.MaxValue || msg is < 0x400 or > 0xFFFF || len is < 8 or > 400 || *(uint*)(e + 68) > 4 || *(uint*)(e + 224) == 0 || !N.IsWindow((IntPtr)wnd)) continue;
                            var path = new char[len]; fixed (char* c = path) if (!N.ReadProcessMemory(p, *(long*)(e + 32), c, (IntPtr)(len * 2), out _)) continue; var exe = new string(path); if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                            var i = new TrayIcon { Wnd = (IntPtr)wnd, Id = *(uint*)(e + 8), Own = *(Guid*)(e + 12), Msg = msg, Ver = *(uint*)(e + 68) }; N.GetWindowThreadProcessId(i.Wnd, out uint by); if (by == pid || !N.HasIcon(i.Wnd, i.Id, i.Own)) continue;
                            if (N.IconPixels((IntPtr)(*(uint*)(e + 224)), out int w, out int h) is { } px) found.Add((i, px, w, h, by));
                        }
                    }
                }
        }
        finally { N.CloseHandle(p); }
        App.Post(() =>
        {
            lock (Items)
            {
                int right = 0, wrong = 0; foreach (var f in found) if (Known(f.i.Wnd, f.i.Id, f.i.Own) is { Msg: not 0 } k) { if (k.Msg == f.i.Msg) right++; else wrong++; } if (right < 3 || wrong > 0) { App.Log($"icon list not used: {right} right, {wrong} wrong"); return; }
                var answered = Items.Select(i => i.Wnd).ToHashSet(); // what such a program did not name itself is a leftover: Intel's leaves one behind each time it is asked
                foreach (var (i, px, w, h, by) in found) { var k = Known(i.Wnd, i.Id, i.Own); if (k == null) { if (answered.Contains(i.Wnd)) continue; Items.Add(k = i); i.Tip = N.Friendly(N.Proc(by).exe); } k.Msg = i.Msg; k.Ver = i.Ver; if (k.Pic == null) k.Look(px, w, h); } Redraw();
            }
        });
    }
}
