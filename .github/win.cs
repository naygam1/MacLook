using System; using System.Drawing; using System.Windows.Forms; using System.Runtime.InteropServices;
/// A test window: name, colour, place, and a counter that shows whether its picture is live. "two" = a second window of the same app.
class W : Form {
  int n; string name;
  W(string t, Color c, Rectangle r) { name = t; Text = t; BackColor = c; StartPosition = FormStartPosition.Manual; Bounds = r; DoubleBuffered = true; var k = new Timer { Interval = 100 }; k.Tick += (s, e) => { n++; Invalidate(); }; k.Start(); }
  protected override void OnPaint(PaintEventArgs e) { using (var f = new Font("Segoe UI", 44)) using (var g = new Font("Segoe UI", 22)) { e.Graphics.DrawString(name, f, Brushes.White, 30, 30); e.Graphics.DrawString("count " + n, g, Brushes.White, 40, 120); } for (int i = 0; i < 12; i++) e.Graphics.FillRectangle(i % 2 == 0 ? Brushes.White : Brushes.Black, 40 + i * 30, 180, 30, 30); }
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [STAThread] static void Main(string[] a) { SetProcessDPIAware(); int x = int.Parse(a[2]), y = int.Parse(a[3]), w = int.Parse(a[4]), h = int.Parse(a[5]); var c = ColorTranslator.FromHtml(a[1]); var one = new W(a[0], c, new Rectangle(x, y, w, h)); if (a.Length > 6 && a[6] == "two") new W(a[0] + " 2", ControlPaint.Dark(c), new Rectangle(x + 120, y + 90, w, h)).Show(); if (a.Length > 6 && a[6] == "box") { var b = new W(a[0] + " box", ControlPaint.Light(c), new Rectangle(x + 260, y + 240, 420, 260)) { ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false }; b.Show(one); } if (a.Length > 6 && a[6] == "max") one.WindowState = FormWindowState.Maximized; Application.Run(one); }
}
