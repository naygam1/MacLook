// A window that behaves like a game: it fills the screen without a border, lies in a normal window, and gives the screen another resolution.
using System; using System.Drawing; using System.IO; using System.Runtime.InteropServices; using System.Windows.Forms;
class Game : Form
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DM { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string n; public ushort a, b, size, c; public uint f; public int x, y; public uint o, fo; public short p1, p2, p3, p4, p5; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string fn; public ushort lp; public uint bpp, w, h, df, hz, r1, r2, r3, r4, r5, r6, r7, r8; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string d, int m, ref DM dm); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsW(ref DM dm, uint f); [DllImport("user32.dll", EntryPoint = "ChangeDisplaySettingsW")] static extern int Back(IntPtr dm, uint f); [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
    readonly string dir = AppDomain.CurrentDomain.BaseDirectory; readonly Timer t = new Timer { Interval = 30 };
    Game() { Text = "Test Game"; BackColor = Color.DarkSlateBlue; StartPosition = FormStartPosition.Manual; Full(); t.Tick += (s, e) => Look(); t.Start(); Shown += (s, e) => Front(); }
    void Front() { keybd_event(0x12, 0, 0, IntPtr.Zero); keybd_event(0x12, 0, 2, IntPtr.Zero); SetForegroundWindow(Handle); }
    void Full() { FormBorderStyle = FormBorderStyle.None; Bounds = Screen.PrimaryScreen.Bounds; }
    void Say(string s) { File.WriteAllText(Path.Combine(dir, "said.txt"), s); }
    void Look()
    {
        var f = Path.Combine(dir, "do.txt"); if (!File.Exists(f)) return; string c; try { c = File.ReadAllText(f).Trim(); File.Delete(f); } catch (IOException) { return; }
        if (c == "full") Full(); if (c == "window") { FormBorderStyle = FormBorderStyle.Sizable; ClientSize = new Size(640, 400); Location = new Point(150, 120); } if (c == "large window") { FormBorderStyle = FormBorderStyle.Sizable; ClientSize = Screen.PrimaryScreen.Bounds.Size; Location = new Point(-8, 0); }
        if (c == "resolution") { var now = Screen.PrimaryScreen.Bounds.Size; for (int i = 0; ; i++) { var d = new DM { size = 220 }; if (!EnumDisplaySettingsW(null, i, ref d)) { Say("no other resolution"); return; } if (d.w < now.Width && d.w >= 800 && d.h >= 600) { d.f = 0x180000; Say(ChangeDisplaySettingsW(ref d, 4) + " " + d.w + "x" + d.h); break; } } Application.DoEvents(); Full(); }
        if (c == "resolution back") { Say("" + Back(IntPtr.Zero, 0)); Application.DoEvents(); Full(); } if (c == "front") Front(); if (c == "quit") Close(); else if (c != "") Front();
    }
    [STAThread] static void Main() { Application.EnableVisualStyles(); Application.Run(new Game()); }
}
