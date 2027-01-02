using System.Numerics;
using SharpGen.Runtime;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using RectangleF = System.Drawing.RectangleF;
namespace MacLook;

/// Numbers as shapes. That way they can be of glass or have round ends, and they stand in the middle by what one sees of them, not by the room the letters claim.
static unsafe partial class G
{
    /// The letters a clock can have. Fat = a round line this thick around them (they are 100 high) makes their ends round. No font = the numbers of an old alarm clock.
    public static readonly (string Name, string Font, int Weight, bool Narrow, float Fat)[] Types = [("Elegant", "Sitka Display|Sitka Banner|Cambria|Georgia", 600, false, 0), ("Modern", "", 600, false, 0), ("Rounded", "", 300, false, 9), ("Thin", "", 200, false, 0), ("Heavy", "", 900, false, 0), ("Tall", "Bahnschrift|Impact", 600, true, 0), ("Classic", "Times New Roman", 700, false, 0), ("Typed", "Courier New", 700, false, 0), ("Script", "Segoe Print|Comic Sans MS", 700, false, 0), ("Digital", null, 0, false, 0)];
    public const int Soft = 2, Thin = 3, Classic = 6, Script = 8;
    /// One letter, 1 high and with its middle at height 0: where one begins and ceases to see it, and how far it is to the next one.
    sealed record Sign(ID2D1Geometry Shape, float L, float R, float T, float B, float Wide); static readonly Dictionary<(int, char), Sign> signs = new(); static readonly (float size, float mid)[] heights = new (float, float)[Types.Length];

    static Sign Of(int type, char c)
    {
        if (signs.TryGetValue((type, c), out var s)) return s;
        if (Types[type].Font == null) { var d = Segments(c); var b = d.GetBounds(); return signs[(type, c)] = new(d, b.Left, b.Right, b.Top, b.Bottom, c == ':' ? .30f : .74f); }
        if (heights[type].size == 0) { float t = 0, o = 0; for (char n = '0'; n <= '9'; n++) { var b = Outline(type, n).g.GetBounds(); t += b.Top / 10; o += b.Bottom / 10; } heights[type] = (o - t, (t + o) / 2); } // an average number is 1 high
        var (size, mid) = heights[type]; var (shape, wide) = Outline(type, c); var box = shape.GetBounds(); if (c == ':') mid = (box.Top + box.Bottom) / 2; // fonts put its dots low, for small letters
        return signs[(type, c)] = new(f2.CreateTransformedGeometry(shape, Matrix3x2.CreateTranslation(0, -mid) * Matrix3x2.CreateScale(1 / size)), box.Left / size, box.Right / size, (box.Top - mid) / size, (box.Bottom - mid) / size, wide / size);
    }
    static IDWriteTextLayout Lay(int type, char c)
    {
        var (_, font, weight, narrow, _) = Types[type]; var from = fonts; var name = "Inter"; if (font != "") { from = dw.GetSystemFontCollection(false); name = font.Split('|').FirstOrDefault(n => from.FindFamilyName(n, out _)) ?? "Times New Roman"; }
        using var f = dw.CreateTextFormat(name, from, (FontWeight)weight, FontStyle.Normal, narrow ? FontStretch.Condensed : FontStretch.Normal, 100, "en-us"); var l = dw.CreateTextLayout(c.ToString(), f, 4000, 400); using (var even = dw.CreateTypography()) { even.AddFontFeature(new FontFeature { NameTag = FontFeatureTag.LiningFigures, Parameter = 1 }); l.SetTypography(even, new TextRange(0, 1)); } return l; // all numbers of the same height
    }
    /// Gets the letters of the clocks ready in quiet moments: Windows needs a while the first time it opens a font, and the panel would come late.
    public static void Prepare() => Task.Run(() => { try { for (int i = 0; i < Types.Length; i++) if (Types[i].Font != null) { using var l = Lay(i, '0'); _ = l.Metrics; _ = l.OverhangMetrics; } } catch (Exception e) { App.Log(e); } App.Post(() => Next(0)); });
    static void Next(int i) { const string all = "0123456789:"; if (i >= Types.Length * all.Length) return; if (!App.Moving) { if (Types[i / all.Length].Font != null) Outline(i / all.Length, all[i % all.Length]); i++; } App.After("letters", 15, () => Next(i)); }
    static readonly Dictionary<(int, char), (ID2D1Geometry g, float wide)> outlines = new();
    static (ID2D1Geometry g, float wide) Outline(int type, char c)
    {
        if (outlines.TryGetValue((type, c), out var was)) return was; float fat = Types[type].Fat; using var l = Lay(type, c);
        var g = f2.CreatePathGeometry(); using (var to = g.Open()) { using var pen = new Tracer(to); l.Draw(0, pen, 0, 0); to.Close(); } float wide = l.Metrics.WidthIncludingTrailingWhitespace + fat; if (fat == 0) return outlines[(type, c)] = (g, wide);
        using var line = f2.CreatePathGeometry(); using (var to = line.Open()) { g.Widen(fat, soft, null, .02f, to); to.Close(); } var all = f2.CreatePathGeometry(); using (var to = all.Open()) { g.CombineWithGeometry(line, CombineMode.Union, null, .02f, to); to.Close(); } g.Dispose(); return outlines[(type, c)] = (all, wide);
    }
    /// Takes the outlines of letters instead of painting them.
    sealed class Tracer(ID2D1SimplifiedGeometrySink to) : TextRendererBase
    {
        public override void DrawGlyphRun(IntPtr c, float x, float y, MeasuringMode m, GlyphRun run, GlyphRunDescription d, IUnknown effect) => run.FontFace.GetGlyphRunOutline(run.FontEmSize, run.Indices, run.Advances, run.Offsets, run.IsSideways, false, to);
    }
    /// A number made of seven bars, a little slanted.
    static ID2D1Geometry Segments(char c)
    {
        const float w = .56f, t = .135f, e = .016f; var g = f2.CreatePathGeometry(); using var k = g.Open(); Vector2 P(float x, float y) => new(x + (.5f - y) * .09f, y - .5f); void Poly(params Vector2[] p) { k.BeginFigure(p[0], FigureBegin.Filled); foreach (var q in p[1..]) k.AddLine(q); k.EndFigure(FigureEnd.Closed); }
        void Flat0(float y) { float l = t / 2 + e, r = w - t / 2 - e, h = t / 2; Poly(P(l, y), P(l + h, y - h), P(r - h, y - h), P(r, y), P(r - h, y + h), P(l + h, y + h)); } void Up(float x, float a, float b) { float h = t / 2; a += e; b -= e; Poly(P(x, a), P(x + h, a + h), P(x + h, b - h), P(x, b), P(x - h, b - h), P(x - h, a + h)); }
        if (c == ':') foreach (float y in (float[])[.30f, .70f]) Poly(P(.08f, y - t / 2), P(.08f + t, y - t / 2), P(.08f + t, y + t / 2), P(.08f, y + t / 2));
        else { int on = c is >= '0' and <= '9' ? "\x3F\x06\x5B\x4F\x66\x6D\x7D\x07\x7F\x6F"[c - '0'] : 0x40; float u = t / 2; if ((on & 1) != 0) Flat0(u); if ((on & 2) != 0) Up(w - u, u, .5f); if ((on & 4) != 0) Up(w - u, .5f, 1 - u); if ((on & 8) != 0) Flat0(1 - u); if ((on & 16) != 0) Up(u, .5f, 1 - u); if ((on & 32) != 0) Up(u, u, .5f); if ((on & 64) != 0) Flat0(.5f); }
        k.Close(); return g;
    }

    /// Where every letter of a line goes, and where one begins and ceases to see the line, for letters 1 high. still = all numbers take the same room, so that nothing moves while they change.
    static (float l, float r) Line(string s, int type, bool still, List<(Sign s, float at)> to = null)
    {
        float pen = 0, l = 0, r = 0, cell = 0; if (still) for (char n = '0'; n <= '9'; n++) cell = Math.Max(cell, Of(type, n).Wide); var o = Of(type, '0');
        for (int i = 0; i < s.Length; i++)
        {
            var g = Of(type, s[i]); float at = pen; if (s[i] == ':' && Types[type].Font != null) { at = pen + .07f - g.L; pen += g.R - g.L + .14f; } else if (still && char.IsDigit(s[i])) { at = pen + (cell - g.L - g.R) / 2; pen += cell; } else pen += g.Wide;
            if (i == 0) l = at + g.L; r = still && char.IsDigit(s[i]) ? pen - (cell - o.R + o.L) / 2 : at + g.R; to?.Add((g, at));
        }
        return (l, r);
    }
    public static float Span(string s, int type, bool still = false) { var (l, r) = Line(s, type, still); return r - l; }
    /// Numbers h high; the middle of what one sees of them is at x, y. turn = they are turned around it.
    public static void Letters(string s, int type, float x, float y, float h, Color4 c, bool still = false, float turn = 0)
    {
        var l = new List<(Sign s, float at)>(); var (a, b) = Line(s, type, still, l); float up = type == Script && !still ? (l.Min(o => o.s.T) + l.Max(o => o.s.B)) / 2 : 0; /* numbers as if by hand do not all stand on one line */ var d = Flat(); var ink = Br(c); foreach (var (g, at) in l) { d.Transform = Matrix3x2.CreateTranslation(at - (a + b) / 2, -up) * Matrix3x2.CreateScale(h) * Matrix3x2.CreateRotation(turn) * Matrix3x2.CreateTranslation(x, y) * How; d.FillGeometry(g.Shape, ink); } d.Transform = How;
    }
    /// Text with the middle of what one sees of it at x.
    public static void Middle(string s, float x, float y, float size, Color4 c, int weight) { var (l, _, h) = Lay(s, size, weight, 0); var o = l.OverhangMetrics; Flat().DrawTextLayout(new Vector2(x - (4000 + o.Right - o.Left) / 2, y - h / 2), l, Br(c), DrawTextOptions.None); }

    // ---- letters of glass ----
    sealed class Sheet { public string Key; public Tex Full, Half, Blurred; public long Used; } static readonly List<Sheet> sheets = new(); static Vortice.Direct3D11.ID3D11PixelShader psInk;
    /// Letters that are of glass or of one colour and cast a soft shadow. paint = paints their shape, the large ones red and the small ones green; it is only asked when key changes. cover = how far their colour hides the desktop, 1 = all of it. rough = its size changes right now, so a picture of nearly that size will do.
    public static void Molten(string key, float x, float y, float w, float h, Color4 c, Color4 little, float cover, bool behind, bool rough, Action paint)
    {
        if (Alpha < .004f) return; Solid(); float fx = x * zoom + zx, fy = y * zoom + zy; int l = (int)MathF.Floor(fx), t = (int)MathF.Floor(fy), pw = (int)MathF.Ceiling(w * zoom) + 1, ph = (int)MathF.Ceiling(h * zoom) + 1; long now = Environment.TickCount64; var exact = $"{key} {(int)((fx - l) * 4)} {(int)((fy - t) * 4)} {zoom:0.000}";
        var s = sheets.Find(s => s.Key == exact) ?? (rough ? sheets.Where(s => s.Key.StartsWith(key + " ") && pw / (float)s.Full.W is > .6f and < 1.5f).MaxBy(s => s.Used) : null);
        if (s == null)
        {
            s = sheets.Find(o => o.Full.W == pw && o.Full.H == ph && now - o.Used > 300); if (s == null) { if (sheets.Count > 7) { s = sheets.MinBy(o => o.Used); sheets.Remove(s); s.Full.Dispose(); s.Half.Dispose(); s.Blurred.Dispose(); } sheets.Add(s = new Sheet { Full = Target(pw, ph), Half = Target((pw + 1) / 2, (ph + 1) / 2), Blurred = Target((pw + 1) / 2, (ph + 1) / 2) }); }
            var (ox, oy, op, oa, oc) = (zx, zy, pivot, Alpha, clip); Ctx.ClearRenderTargetView(s.Full.R, new Color4(0, 0, 0, 0)); Ctx.OMSetRenderTargets((Vortice.Direct3D11.ID3D11RenderTargetView)null); using (var sheet = Paper(s.Full.T)) { clip = null; Alpha = 1; zx -= l; zy -= t; pivot = new(zx, zy); D.Target = sheet; D.BeginDraw(); flat = true; D.Transform = How; paint(); D.EndDraw(); flat = false; D.Target = cur.Bmp; } (zx, zy, pivot, Alpha, clip) = (ox, oy, op, oa, oc);
            Blur(s.Full, s.Half, s.Blurred, 2.6f * zoom, new(0, 0, 1, 1)); s.Key = exact; Common(cur.Rtv, cur.PW, cur.PH); Scissor();
        }
        s.Used = now; bool glass = cover < 1;
        Shade(psInk, new Con { R = new(l, t, pw, ph), S = new(cur.PW, cur.PH, cur.Mg, 0), E = new(zoom, 0, 0, 0), T = new(c.R, c.G, c.B, cover), F = new(little.R, little.G, little.B, little.A), A = new(glass ? 11 * zoom : 0, glass ? 1 : 0, .30f, 7), B = new(Alpha, 3.26f, behind && cur.Scene?.Full != null ? 1 : 0, 0), U = cur.Scene?.Edge ?? default }, cur.Scene?.Full?.S, cur.Scene?.Soft?.S, s.Full.S, s.Blurred.S);
    }
}
