using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.DXGI;
namespace MacLook;

/// One app icon, taken apart so it can be shown in every style.
sealed class Art
{
    public Tex Pic, Mask;
    /// 0 = a logo on a coloured plate, 1 = a picture that fills the icon, 2 = a loose shape that needs a plate, 3 = keeps its own shape (the trash)
    public int Kind; public Vector3 Plate = Vector3.One; public Vector4 OnDark; public float Zoom = 1; uint[] px; byte[] mask; int n;

    static readonly Dictionary<string, Art> all = new();
    static readonly SemaphoreSlim gate = new(4);
    /// The first of these files or shell items that has a picture. It loads in the background; until then nothing is drawn.
    public static Art Get(int size, params string[] from)
    {
        var key = size + string.Join("|", from); if (all.TryGetValue(key, out var a)) return a; all[key] = a = new Art();
        Task.Run(async () =>
        {
            await gate.WaitAsync(); try { foreach (var f in from) { if (string.IsNullOrEmpty(f) || f != from[^1] && N.Blank(f)) continue; try { if (Load(f, size, out int w, out int h) is { } src && a.Take(src, w, h, Path.GetFileName(f).StartsWith("Trash"))) { a.Fit(); break; } } catch (Exception e) { App.Log(f + " " + e.Message); } } } finally { gate.Release(); }
            if (a.px != null) App.Post(a.Upload);
        });
        return a;
    }
    public static void Forget(string name) { foreach (var k in all.Keys.Where(k => k.Contains(@"\" + name + ".png")).ToList()) all.Remove(k); }
    /// The colours of a picture that was read with From.
    public (uint accent, uint tone)? Colours; /* and only its colours, without any shapes */ public Tex Mist; uint[] soft;
    public static Art From(Stream s) { var a = new Art(); using var b = new Bitmap(s); a.Kind = 1; a.px = Middle(b, out a.n); a.Fit(); a.Colours = Themes.Colours(MemoryMarshal.AsBytes(a.px.AsSpan())); a.soft = Blurred(a.px, a.n); return a; }
    const int Few = 40;
    /// 40 x 40 pixels, blurred three times over a third of the picture.
    static uint[] Blurred(uint[] px, int n)
    {
        var v = new Vector3[Few * Few]; var c = new int[Few * Few]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int i = y * Few / n * Few + x * Few / n; uint p = px[y * n + x]; v[i] += new Vector3(p >> 16 & 255, p >> 8 & 255, p & 255); c[i]++; } for (int i = 0; i < v.Length; i++) v[i] /= Math.Max(1, c[i]);
        for (int pass = 0; pass < 6; pass++) { var o = new Vector3[v.Length]; bool across = pass % 2 == 0; for (int y = 0; y < Few; y++) for (int x = 0; x < Few; x++) { var sum = Vector3.Zero; for (int d = -6; d <= 6; d++) sum += across ? v[y * Few + Math.Clamp(x + d, 0, Few - 1)] : v[Math.Clamp(y + d, 0, Few - 1) * Few + x]; o[y * Few + x] = sum / 13; } v = o; }
        return v.Select(q => { float l = q.X * .3f + q.Y * .59f + q.Z * .11f; q = Vector3.Clamp((q - new Vector3(l)) * 1.35f + new Vector3(Math.Min(l, 150)), Vector3.Zero, new(255)); return 0xFF000000 | (uint)q.X << 16 | (uint)q.Y << 8 | (uint)q.Z; }).ToArray(); // a little stronger, and never so bright that white text is lost on it
    }
    /// Halves a picture that is much larger than it is ever shown, which is 150 points in a dock at its largest.
    void Fit()
    {
        const uint M = 0xFF00FF; float most = 300 * N.Monitors().Select(m => m.Z).DefaultIfEmpty(1).Max(); while (n >= most)
        {
            int h = n / 2; var p = new uint[h * h]; var q = mask == null ? null : new byte[h * h];
            for (int y = 0, i = 0; y < h; y++) for (int x = 0; x < h; x++, i++)
            {
                int o = 2 * (y * n + x); uint a = px[o], b = px[o + 1], c = px[o + n], d = px[o + n + 1]; p[i] = ((a & M) + (b & M) + (c & M) + (d & M) + 0x20002 >> 2 & M) | ((a >> 8 & M) + (b >> 8 & M) + (c >> 8 & M) + (d >> 8 & M) + 0x20002 >> 2 & M) << 8; if (q != null) q[i] = (byte)(mask[o] + mask[o + 1] + mask[o + n] + mask[o + n + 1] + 2 >> 2);
            }
            px = p; mask = q; n = h;
        }
    }
    public void Upload() { if (px == null) return; Pic = G.Picture(px, n, n); if (mask != null) Mask = G.Picture(mask, n, n, Format.R8_UNorm); px = null; mask = null; if (soft != null) { Mist = G.Picture(soft, Few, Few); soft = null; } foreach (var s in Surface.All) s.Dirty = true; App.After("tidy", 3000, Names.Sweep); }
    public void Free() { Pic?.Dispose(); Mask?.Dispose(); Mist?.Dispose(); Pic = Mask = Mist = null; }

    static unsafe uint[] Pixels(Bitmap b, Rectangle r)
    {
        var d = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); var p = new uint[r.Width * r.Height]; for (int y = 0; y < r.Height; y++) new Span<uint>((void*)(d.Scan0 + y * d.Stride), r.Width).CopyTo(p.AsSpan(y * r.Width)); b.UnlockBits(d); return p;
    }
    static uint[] Middle(Bitmap b, out int n) { n = Math.Min(b.Width, b.Height); return Pixels(b, new((b.Width - n) / 2, (b.Height - n) / 2, n, n)); }
    static uint[] Whole(Bitmap b, out int w, out int h) { w = b.Width; h = b.Height; return Pixels(b, new(0, 0, w, h)); }
    /// Windows shows a blank page for Steam's shortcuts, though they name their picture; where Steam has not kept it, the game's cover does.
    static string Game(string[] link)
    {
        string Of(string k) => link.FirstOrDefault(l => l.StartsWith(k))?[k.Length..].Trim() ?? ""; string ico = Of("IconFile="), id = Of("URL=").Split("rungameid/")[^1]; if (File.Exists(ico)) return ico; int at = ico.IndexOf(@"\steam\games\", StringComparison.OrdinalIgnoreCase); if (at < 0) return null;
        var dir = Path.Combine(ico[..at], "appcache", "librarycache", id); return Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "library_*.jpg", SearchOption.AllDirectories).FirstOrDefault(f => f.EndsWith("capsule.jpg") || f.EndsWith("600x900.jpg")) : null;
    }
    static uint[] Load(string item, int size, out int w, out int h)
    {
        w = h = 0; if (item.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) item = Game(File.ReadAllLines(item)) ?? item;
        if (item.EndsWith(".jpg")) { using var j = new Bitmap(item); var p = Middle(j, out w); h = w; return p; }
        if (item.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) { if (!File.Exists(item)) return null; using var ico = new Icon(item, 256, 256); using var b = ico.ToBitmap(); return Whole(b, out w, out h); }
        if (item.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) { if (!File.Exists(item)) return null; using var b = new Bitmap(item); return Whole(b, out w, out h); }
        var big = N.Icon(item, size, out w, out h); if (big == null || w != size || h != size) return big; var small = N.Icon(item, 48, out int sw, out int sh); if (small == null || sw != 48 || sh != 48 || size < 96) return big;
        // Windows puts icons that have no large version, unscaled, in the middle of a frame: then the small one is the real one.
        int off = (size - 48) / 2; long diff = 0; for (int y = 0; y < 48; y++) for (int x = 0; x < 48; x++) { uint a = big[(y + off) * size + x + off], c = small[y * 48 + x]; diff += Math.Abs((int)(a >> 8 & 255) - (int)(c >> 8 & 255)) + Math.Abs((int)(a >> 24) - (int)(c >> 24)); }
        if (diff / 2304 > 12) return big; w = h = 48; return small;
    }

    static float Smooth(float a, float b, float v) { v = Math.Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }
    static float Lum(Vector4 p) => p.X * .3f + p.Y * .59f + p.Z * .11f;
    static float Diff(Vector4 p, Vector4 q) => Math.Max(Math.Abs(p.X - q.X), Math.Max(Math.Abs(p.Y - q.Y), Math.Abs(p.Z - q.Z)));
    /// How far inside the plate a pixel is, as a share of its size.
    static float Depth(int x, int y, int n, bool round)
    {
        float X = Math.Abs((x + .5f) / n - .5f), Y = Math.Abs((y + .5f) / n - .5f); if (round) return .5f - MathF.Sqrt(X * X + Y * Y);
        float qx = X - .28f, qy = Y - .28f; return qx > 0 && qy > 0 ? .22f - MathF.Sqrt(qx * qx + qy * qy) : .22f - Math.Max(qx, qy);
    }

    /// Finds the plate and the logo in a picture.
    bool Take(uint[] src, int w, int h, bool loose)
    {
        int l = w, t = h, r = -1, b = -1; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (src[y * w + x] >> 24 > 24) { l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y); }
        if (r < l) return false; int bw = r - l + 1, bh = b - t + 1; n = Math.Max(bw, bh); int dx = l - (n - bw) / 2, dy = t - (n - bh) / 2; px = new uint[n * n]; mask = new byte[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= w || Y >= h) continue; uint c = src[Y * w + X]; if (c >> 24 >= 3) px[y * n + x] = c; }
        if (loose) { Kind = 3; mask = null; return true; } Vector4 At(int i) { uint c = px[i]; float a = c >> 24; return a == 0 ? default : new((c >> 16 & 255) / a, (c >> 8 & 255) / a, (c & 255) / a, a / 255); } // straight colours, W = how solid

        int m = Math.Max(1, (int)(n * .07)), solid = 0, count = 0; var edge = Vector4.Zero;
        for (int i = n / 4; i < n * 3 / 4; i++) foreach (var o in new[] { m * n + i, (n - 1 - m) * n + i, i * n + m, i * n + n - 1 - m }) { count++; if (At(o).W > .9f) { solid++; edge += At(o); } }
        bool plate = Math.Min(bw, bh) > n * .93 && solid > count * .9, round = At((int)(n * .12) * n + (int)(n * .12)).W < .5f, corners = At((int)(n * .035) * n + (int)(n * .035)).W < .5f; float sum = 0, total = 0, vague = 0; var logo = Vector4.Zero;
        if (plate)
        {
            edge /= solid; Plate = new(edge.X, edge.Y, edge.Z); if (corners && !round) Zoom = 1.07f;
            for (int y = 0; y < n; y++)
            {
                var L = At(y * n + m); var R = At(y * n + n - 1 - m); var c = L.W > .9f && R.W > .9f && Diff(L, R) < .25f ? (L + R) / 2 : edge;
                for (int x = 0; x < n; x++) { var q = At(y * n + x); if (q.W == 0) continue; total += q.W; float g = Smooth(.12f, .42f, Diff(q, c)) * q.W * Smooth(.03f, .07f, corners ? Depth(x, y, n, round) : 1); sum += g; mask[y * n + x] = (byte)(255 * g); if (g is > .1f and < .9f) vague++; if (g > .6f) logo += new Vector4(q.X, q.Y, q.Z, 1); }
            }
        }
        bool isLogo = plate && sum / total is > .02f and < .72f && vague < sum * .6f; Kind = isLogo ? 0 : plate ? 1 : 2; // pictures (faces, photos) have too many in-between shades to be a logo
        var shades = new int[1001]; int lit = 0; var mean = Vector4.Zero; for (int i = 0; i < px.Length; i++) { var q = At(i); if (q.W <= .5f) continue; lit++; mean += q; shades[Math.Min(1000, (int)(Lum(q) * 1000))]++; } float Share(int k) { int i = 0; while ((k -= shades[i]) >= 0) i++; return i / 1000f; } // counted, not sorted: sorting the pixels of every icon kept 8 MB for each thread
        float lo = lit > 0 ? Share(lit / 20) : 0, top = lit > 0 ? Share(lit * 19 / 20) : 1, hi = Math.Max(lo + .15f, top); bool even = top - lo < .35f;
        if (!isLogo) for (int i = 0; i < px.Length; i++) { var q = At(i); float k = Math.Clamp((Lum(q) - lo) / (hi - lo), 0, 1); mask[i] = (byte)(255 * q.W * (plate ? .15f + .8f * k : even ? .96f : .45f + .53f * k)); }

        // On a dark plate a white logo takes the colour its plate had, and a black one turns white.
        var avg = isLogo ? logo / Math.Max(1, logo.W) : lit > 0 ? mean / lit : Vector4.One; float light = Lum(avg), spread = Math.Max(Plate.X, Math.Max(Plate.Y, Plate.Z)) - Math.Min(Plate.X, Math.Min(Plate.Y, Plate.Z)), vivid = Math.Max(avg.X, Math.Max(avg.Y, avg.Z)) - Math.Min(avg.X, Math.Min(avg.Y, avg.Z));
        if (isLogo && Math.Min(avg.X, Math.Min(avg.Y, avg.Z)) > .7f && spread > .22f) { var c = Vector3.Lerp(Plate / Math.Max(Plate.X, Math.Max(Plate.Y, Plate.Z)), Vector3.One, .14f); OnDark = new(c, 1); }
        else if (Kind != 1 && light < .33f && vivid < .3f) OnDark = new(.93f, .93f, .95f, 1); if (Kind == 2 && lo > .72f && vivid < .2f) Plate = new(.17f, .17f, .19f); // a white shape needs a dark plate to be seen
        return true;
    }
}
