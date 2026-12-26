using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace MacLook;

/// Screenshots: every screen stands still while you drag over a part of it, or click for all of it.
sealed class Shot : Surface
{
    static readonly List<Shot> all = new(); readonly Mon mon; readonly System.Drawing.Bitmap still; readonly Tex pic; float x0, y0; bool drag;
    Shot(Mon m) : base(m, 0, 0, m.Wd, m.Hg, false) { mon = m; still = Grab(m); pic = Picture(still); }
    public override void Destroy() { base.Destroy(); pic.Dispose(); still.Dispose(); }

    /// What is on a screen right now.
    public static System.Drawing.Bitmap Grab(Mon m) { var b = new System.Drawing.Bitmap(m.R.W, m.R.H, PixelFormat.Format32bppRgb); using var g = System.Drawing.Graphics.FromImage(b); g.CopyFromScreen(m.R.L, m.R.T, 0, 0, b.Size); return b; }
    public static Tex Picture(System.Drawing.Bitmap b)
    {
        var d = b.LockBits(new(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); var px = new uint[b.Width * b.Height]; Marshal.Copy(d.Scan0, (int[])(object)px, 0, px.Length); b.UnlockBits(d); for (int i = 0; i < px.Length; i++) px[i] |= 0xFF000000; return G.Picture(px, b.Width, b.Height);
    }
    /// "Screenshot 2026-12-26 at 15.04.05.png" in a folder of its own.
    public static string Name(Environment.SpecialFolder where, string what, string end) { var d = Path.Combine(Environment.GetFolderPath(where), what + "s"); Directory.CreateDirectory(d); return Path.Combine(d, $"{what} {DateTime.Now:yyyy-MM-dd} at {DateTime.Now:HH.mm.ss}{end}"); }
    public static void Failed(string what, Exception e) { App.Log(e); App.Post(() => Ask.Show($"The {what} could not be saved", e.Message, "OK", () => { })); }
    /// Does something once the panel it was started from has gone, so that it is not in the picture.
    public static void Clear(Action then) { Pop.Cur?.Close(); int n = 0; App.Every("shot", 30, () => { n = All.Any(s => s is Pop) ? 0 : n + 1; if (n < 2) return; App.Stop("shot"); then(); }); }

    public static void Start() { if (all.Count == 0 && !Mission.On) Clear(() => { foreach (var m in N.Monitors()) all.Add(new Shot(m)); foreach (var s in all) s.Show(true); HotKeys.Put(10, true, 0, 27, End); }); }
    static void End() { HotKeys.Put(10, false, 0, 27, null); foreach (var s in all) s.Destroy(); all.Clear(); App.After("tidy", 2000, Names.Sweep); }

    protected override IntPtr? Message(uint m, IntPtr w, IntPtr l) { if (m != 0x20) return base.Message(m, w, l); Dock.SetCursor(N.LoadCursorW(0, 32515)); return 1; }
    protected override void Draw()
    {
        if (Down) { x0 = MX; y0 = MY; drag = true; } float mx = Math.Clamp(MX, 0, W), my = Math.Clamp(MY, 0, H), x = Math.Min(x0, mx), y = Math.Min(y0, my), w = Math.Abs(mx - x0), h = Math.Abs(my - y0); bool part = drag && w > 4 && h > 4; var dim = Look.Gray(0, .3f * Ease("t", 1, .2f, 1, 0)); G.Image(pic, 0, 0, W, H);
        if (part) { G.Box(0, 0, W, y, 0, dim); G.Box(0, y + h, W, H - y - h, 0, dim); G.Box(0, y, x, h, 0, dim); G.Box(x + w, y, W - x - w, h, 0, dim); G.Ring(x - 1, y - 1, w + 2, h + 2, 0, Look.Gray(1)); Say($"{MathF.Round(w * Z)} × {MathF.Round(h * Z)}", x + w / 2, y + h + (y + h + 44 < H ? 26 : -26)); }
        else { G.Box(0, 0, W, H, 0, dim); Say("Drag over an area, or click for the whole screen", W / 2, H - 130); }
        if (Up && drag) { drag = false; int l = part ? (int)MathF.Round(x * Z) : 0, t = part ? (int)MathF.Round(y * Z) : 0, r = part ? Math.Min(PW, (int)MathF.Round((x + w) * Z)) : PW, b = part ? Math.Min(PH, (int)MathF.Round((y + h) * Z)) : PH; App.Post(() => Take(new(l, t, r - l, b - t))); }
    }
    static void Say(string s, float x, float y) { float n = G.Wide(s, 13, 600) + 30; G.Box(x - n / 2, y - 16, n, 32, 16, Look.Gray(.08f, .78f)); G.Text(s, x, y, 13, Look.Gray(1), 600, 0); }
    /// Saves it, puts it on the clipboard and shows it small in the corner.
    void Take(System.Drawing.Rectangle r)
    {
        var m = mon; var part = still.Clone(r, PixelFormat.Format24bppRgb); End();
        Task.Run(() => { try { var to = Name(Environment.SpecialFolder.MyPictures, "Screenshot", ".png"); part.Save(to, ImageFormat.Png); App.Post(() => { Thumb.Show(m, Picture(part), to); System.Windows.Forms.Clipboard.SetImage(part); part.Dispose(); }); } catch (Exception e) { Failed("screenshot", e); } });
    }
}

/// The small picture in the corner after a screenshot or a recording. A click opens the file; it goes away by itself.
sealed class Thumb : Surface
{
    const int Edge = 40, Off = 18; static Thumb cur; readonly Tex pic; readonly string path; readonly float w, h; bool away;
    Thumb(Mon m, Tex pic, string path, float x, float y, float w, float h) : base(m, x - Edge, y - Edge, w + 2 * Edge, h + 2 * Edge, false) { this.pic = pic; this.path = path; this.w = w; this.h = h; }
    public static void Show(Mon m, Tex pic, string path)
    {
        cur?.Destroy(); var a = Shell.Area(m); float k = Math.Min(1, Math.Min(210f / pic.W, 150f / pic.H)), w = Math.Max(72, pic.W * k), h = Math.Max(48, pic.H * k); cur = new Thumb(m, pic, path, (a.R - m.R.L) / m.Z - w - Off, (a.B - m.R.T) / m.Z - h - Off, w, h); cur.Show(true); App.After("thumb", 5000, () => cur?.Leave());
    }
    void Leave() { away = true; Dirty = true; }
    public override void Destroy() { base.Destroy(); pic.Dispose(); if (cur == this) cur = null; }
    protected override void Draw()
    {
        float t = Ease("t", away ? 0 : 1, away ? .28f : .42f, away ? 1 : .86f, 0), x = Edge + (1 - t) * (w + Edge + Off), y = Edge; if (away && t < .01f) { App.Post(Destroy); return; }
        G.Clip(new(0, 0, W - Edge + Off, H)); G.Photo(pic, x, y, w, h, 10, 1, .35f); G.Ring(x, y, w, h, 10, Look.Gray(1, .9f), 1.5f); G.Clip(null); Zone(x, y, x + w, y + h); if (Click("open", x, y, w, h)) { Leave(); App.Post(() => N.Open(path)); }
    }
}
