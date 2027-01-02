using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace MacLook;

/// The red numbers on app icons. Apps tell them to the Windows taskbar, and that one still knows them while it is hidden; it says them to everyone who asks the way a screen reader does.
static class Badges
{
    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")] class Automation { }
    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAutomation { void a(); void b(); void c(); [PreserveSig] int FromHandle(IntPtr h, out IElement e); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void k(); void l(); void m(); void n(); void o(); void p(); void q(); void r(); void s(); [PreserveSig] int Condition(int property, [MarshalAs(UnmanagedType.Struct)] object value, out IntPtr c); }
    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IElement { void a(); void b(); void c(); [PreserveSig] int FindAll(int scope, IntPtr c, out IElements l); void d(); void e(); void f(); [PreserveSig] int Get(int property, [MarshalAs(UnmanagedType.Struct)] out object v); }
    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IElements { [PreserveSig] int Count(out int n); [PreserveSig] int At(int i, out IElement e); }
    sealed record Button(IElement E, string Id, string Name); static readonly AutoResetEvent go = new(false); static Thread ear; static volatile bool again; static volatile List<(string id, string name, int n)> known = [];

    public static void Start() { if (ear != null || App.Shots) return; ear = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "badges" }; ear.Start(); }
    /// Windows were opened or closed, so there may be other buttons.
    public static void Again() { again = true; go.Set(); }
    public static Func<Item, int> Pretend; // only for pictures
    /// 0 = nothing, -1 = something new, but not how much.
    public static int Of(Item i)
    {
        if (Pretend != null) return Pretend(i); if (!Set.I.Badges || i.Name == "Finder" || i.Launch == Dock.SettingsApp) return 0; foreach (var (id, name, n) in known) if (i.Id != "" && id.Equals(i.Id, StringComparison.OrdinalIgnoreCase) || i.Exe != "" && id.EndsWith(Path.GetFileName(i.Exe), StringComparison.OrdinalIgnoreCase) && id.Contains('\\') || name.StartsWith(i.Name + " ", StringComparison.OrdinalIgnoreCase)) return n; return 0;
    }
    static string Text(IElement e, int property) => e.Get(property, out var v) == 0 ? v as string ?? "" : "";
    /// "3 unread messages" is 3, "0 notifications" is nothing, "Unread messages" is something.
    public static int Number(string s) { if (s == "" || s == "Attention requested") return 0; var m = Regex.Match(s, @"\d+"); return !m.Success ? -1 : int.TryParse(m.Value, out int n) ? n : -1; }
    static void Loop()
    {
        IAutomation a = null; IntPtr want = 0; List<Button> l = []; long looked = -99999; bool told = false; while (true)
        {
            go.WaitOne(2500); if (!Set.I.Badges || Shell.Gaming || Shell.Playing) continue; try
            {
                if (a == null) { a = (IAutomation)new Automation(); if (a.Condition(30012, "Taskbar.TaskListButtonAutomationPeer", out want) != 0) return; }
                if (again || Environment.TickCount64 - looked > 60_000) { if (again) Thread.Sleep(700); again = false; looked = Environment.TickCount64; l = Find(a, want); }
                var now = l.Select(b => (b.Id, b.Name, Number(Text(b.E, 30013)))).Where(b => b.Item3 != 0).ToList(); if (now.SequenceEqual(known)) continue; known = now; App.Post(() => { if (Shell.Dock != null) Shell.Dock.Dirty = true; });
            }
            catch (Exception e) { l = []; looked = -99999; if (!told) App.Log("badges: " + e.Message); told = true; }
        }
    }
    static List<Button> Find(IAutomation a, IntPtr want)
    {
        var r = new List<Button>(); var h = N.FindWindowEx(Taskbar.Real, 0, "Windows.UI.Composition.DesktopWindowContentBridge", null); if (h == 0 || a.FromHandle(h, out var root) != 0 || root == null || root.FindAll(4, want, out var all) != 0 || all == null) return r;
        all.Count(out int n); for (int i = 0; i < n; i++) if (all.At(i, out var e) == 0) { var id = Text(e, 30011); r.Add(new(e, id.StartsWith("Appid: ") ? id[7..] : id, Text(e, 30005))); } return r;
    }
}

/// Which apps listen to the microphone or look through the camera right now. Windows writes that down itself, for its own settings.
static class Ears
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\"; static bool busy; public static List<string> Mic = [], Camera = []; public static bool Any => Set.I.Privacy && Mic.Count + Camera.Count > 0;
    public static void Look()
    {
        if (busy || !Set.I.Privacy || App.Shots) return; busy = true; var apps = Dock.Apps.Where(i => i.Exe != "").Select(i => (i.Name, i.Exe)).ToList();
        Task.Run(() => { List<string> m = [], c = []; try { m = Using("microphone", apps); c = Using("webcam", apps); } catch (Exception e) { App.Log("microphone: " + e.Message); } App.Post(() => { busy = false; if (m.SequenceEqual(Mic) && c.SequenceEqual(Camera)) return; (Mic, Camera) = (m, c); foreach (var b in Shell.Bars) b.Dirty = true; if (Pop.Cur is Center) Pop.Cur.Dirty = true; }); });
    }
    static List<string> Using(string what, List<(string name, string exe)> apps)
    {
        var l = new List<string>(); using var k = Registry.CurrentUser.OpenSubKey(Key + what); if (k == null) return l; static bool Now(RegistryKey a) => a?.GetValue("LastUsedTimeStart") is long s && s != 0 && a.GetValue("LastUsedTimeStop") is long e && e == 0;
        foreach (var n in k.GetSubKeyNames()) { if (n == "NonPackaged") continue; using var a = k.OpenSubKey(n); if (Now(a)) l.Add(apps.FirstOrDefault(i => i.exe.Contains(n.Split('_')[0], StringComparison.OrdinalIgnoreCase)).name ?? n.Split('_')[0].Split('.')[^1]); }
        using var o = k.OpenSubKey("NonPackaged"); foreach (var n in o?.GetSubKeyNames() ?? []) { using var a = o.OpenSubKey(n); if (!Now(a)) continue; var exe = n.Replace('#', '\\'); if (System.Diagnostics.Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Length == 0) continue; l.Add(apps.FirstOrDefault(i => string.Equals(i.exe, exe, StringComparison.OrdinalIgnoreCase)).name ?? N.Friendly(exe)); } // one that crashed is never written off
        return l.Distinct().ToList();
    }
}
