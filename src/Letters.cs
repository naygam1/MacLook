using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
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
    /// The letters a clock can have. Fat = a round line this thick around them (they are 100 high) makes their ends round. Less, More = how much thinner and thicker they can become all around. No font = they are drawn here, from lines as thick as Fat.
    public static readonly (string Name, string Font, int Weight, bool Narrow, float Fat, float Less, float More)[] Types = [("Elegant", "Sitka Display|Sitka Banner|Cambria|Georgia", 600, false, 0, 1, 4), ("Modern", "", 600, false, 0, 4, 4.5f), ("Rounded", "", 300, false, 9, 3, 4.5f), ("Thin", "", 200, false, 0, 1, 5), ("Heavy", "", 900, false, 0, 5, 1.5f), ("Tall", "Bahnschrift|Impact", 600, true, 0, 3, 3), ("Classic", "Times New Roman", 700, false, 0, 1, 4), ("Typed", "Courier New", 700, false, 0, 2, 4), ("Script", "Segoe Print|Comic Sans MS", 700, false, 0, 2, 4), ("Digital", null, 0, false, 0, .05f, .045f), ("Stencil", "", 800, false, 0, 5, 2), ("Outline", "", 700, false, 3.2f, .8f, 1.6f), ("Rails", null, 0, false, 17, 4, 4), ("Bubbles", null, 0, false, 30, 6, 4)];
    /// The colours of the bubbles; the numbers take turns. Where two of them overlap, they shine through each other.
    public static readonly (string Name, uint[] Ink)[] Mixes = [("Coral", [0xEC6A56, 0xF08D82]), ("Ocean", [0x5B9AE6, 0xF0A66B, 0x2D5EB8, 0xD9752E]), ("Mint", [0x2F9E83, 0x7FD0B4]), ("Grape", [0x7C60D0, 0xE590B5])];
    public const int Soft = 2, Thin = 3, Classic = 6, Script = 8, Digital = 9, Stencil = 10, Contour = 11, Rails = 12, Bubbles = 13; const int Steps = 20; const float Fine = .02f; static int Step(float thick) => (int)MathF.Round(Math.Clamp(thick, -1, 1) * Steps);
    /// One letter, 1 high and with its middle at height 0: where one begins and ceases to see it, and how far it is to the next one.
    sealed record Sign(ID2D1Geometry Shape, float L, float R, float T, float B, float Wide); static readonly Dictionary<(int, char, int), Sign> signs = new(); static readonly (float size, float mid)[] heights = new (float, float)[Types.Length];

    static Sign Of(int type, char c, int step)
    {
        if (signs.TryGetValue((type, c, step), out var s)) return s; float by = step * (step < 0 ? Types[type].Less : Types[type].More) / Steps;
        if (type == Digital) { var d = Segments(c, .135f + by); var b = d.GetBounds(); return signs[(type, c, step)] = new(d, b.Left, b.Right, b.Top, b.Bottom, c == ':' ? .30f : .74f); }
        if (heights[type].size == 0) { float t = 0, o = 0; for (char n = '0'; n <= '9'; n++) { var b = Outline(type, n).g.GetBounds(); t += b.Top / 10; o += b.Bottom / 10; } heights[type] = (o - t, (t + o) / 2); } // an average number is 1 high
        var (size, mid) = heights[type]; size += 2 * by; var (shape, wide) = Outline(type, c, by); var box = shape.GetBounds(); if (c == ':') mid = (box.Top + box.Bottom) / 2; // fonts put its dots low, for small letters
        return signs[(type, c, step)] = new(f2.CreateTransformedGeometry(shape, Matrix3x2.CreateTranslation(0, -mid) * Matrix3x2.CreateScale(1 / size)), box.Left / size, box.Right / size, (box.Top - mid) / size, (box.Bottom - mid) / size, wide / size);
    }
    static IDWriteTextLayout Lay(int type, char c)
    {
        var (_, font, weight, narrow, _, _, _) = Types[type]; var from = fonts; var name = "Inter"; if (font != "") { from = dw.GetSystemFontCollection(false); name = font.Split('|').FirstOrDefault(n => from.FindFamilyName(n, out _)) ?? "Times New Roman"; }
        using var f = dw.CreateTextFormat(name, from, (FontWeight)weight, FontStyle.Normal, narrow ? FontStretch.Condensed : FontStretch.Normal, 100, "en-us"); var l = dw.CreateTextLayout(c.ToString(), f, 4000, 400); using (var even = dw.CreateTypography()) { even.AddFontFeature(new FontFeature { NameTag = FontFeatureTag.LiningFigures, Parameter = 1 }); l.SetTypography(even, new TextRange(0, 1)); } return l; // all numbers of the same height
    }
    /// Gets the letters of the clocks ready in quiet moments: Windows needs a while the first time it opens a font, and the panel would come late.
    public static void Prepare() => Task.Run(() => { try { for (int i = 0; i < Types.Length; i++) if (Types[i].Font != null) { using var l = Lay(i, '0'); _ = l.Metrics; _ = l.OverhangMetrics; } } catch (Exception e) { App.Log(e); } App.Post(() => Next(0)); });
    static void Next(int i) { const string all = "0123456789:"; if (i >= Types.Length * all.Length) return; if (!App.Moving) { if (i / all.Length != Digital) Outline(i / all.Length, all[i % all.Length]); i++; } App.After("letters", 15, () => Next(i)); }
    static readonly Dictionary<(int, char, float), (ID2D1Geometry g, float wide)> outlines = new(); static readonly Dictionary<(int, char), (ID2D1Geometry g, float wide)> traces = new(); static ID2D1StrokeStyle1 sharp, cut, open;
    /// The middle of the lines of 0 to 9, from 0 to 100 high, and of the two dots: full ones and rings.
    static readonly string[] ways = ["M0 31C0 11 12 0 29 0C46 0 58 11 58 31L58 69C58 89 46 100 29 100C12 100 0 89 0 69Z", "M0 27L29 0L29 100", "M1 27C3 10 14 0 29 0C44 0 55 11 55 27C55 39 48 48 38 58L0 100L57 100", "M3 21C6 8 16 0 28 0C43 0 53 9 53 23C53 37 43 46 28 46L21 46M28 46C45 46 57 57 57 73C57 89 45 100 28 100C14 100 4 93 0 80", "M41.5 100L41.5 0L0 67L60 67", "M51 0L12 0L7 44C13 39 20 37 28 37C45 37 57 50 57 68C57 87 45 100 27 100C14 100 4 93 0 81", "M53 18C49 6 41 0 30 0C10 0 0 17 0 51L0 69C0 88 12 100 29 100C46 100 57 88 57 70C57 52 46 41 30 41C14 41 0 52 0 69", "M0 0L55 0L17 100", "M29 46C15 46 4 37 4 23C4 9 15 0 29 0C43 0 54 9 54 23C54 37 43 46 29 46C46 46 58 57 58 73C58 89 46 100 29 100C12 100 0 89 0 73C0 57 12 46 29 46Z", "M4 82C8 94 16 100 27 100C47 100 57 83 57 49L57 31C57 12 45 0 28 0C11 0 0 12 0 30C0 48 11 59 27 59C43 59 57 48 57 31", "M2 24C2 25.1 1.1 26 0 26C-1.1 26 -2 25.1 -2 24C-2 22.9 -1.1 22 0 22C1.1 22 2 22.9 2 24ZM2 76C2 77.1 1.1 78 0 78C-1.1 78 -2 77.1 -2 76C-2 74.9 -1.1 74 0 74C1.1 74 2 74.9 2 76Z", "M7 27C7 30.9 3.9 34 0 34C-3.9 34 -7 30.9 -7 27C-7 23.1 -3.9 20 0 20C3.9 20 7 23.1 7 27ZM7 73C7 76.9 3.9 80 0 80C-3.9 80 -7 76.9 -7 73C-7 69.1 -3.9 66 0 66C3.9 66 7 69.1 7 73Z"];
    static ID2D1Geometry Way(string s)
    {
        var g = f2.CreatePathGeometry(); using var k = g.Open(); bool on = false; foreach (Match m in Regex.Matches(s, "([MLCZ])([^MLCZ]*)"))
        {
            var v = m.Groups[2].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray(); char w = m.Value[0];
            if (w == 'M') { if (on) k.EndFigure(FigureEnd.Open); k.BeginFigure(new Vector2(v[0], v[1]), FigureBegin.Filled); on = true; } else if (w == 'L') k.AddLine(new Vector2(v[0], v[1])); else if (w == 'C') k.AddBezier(new BezierSegment { Point1 = new(v[0], v[1]), Point2 = new(v[2], v[3]), Point3 = new(v[4], v[5]) }); else { k.EndFigure(FigureEnd.Closed); on = false; }
        }
        if (on) k.EndFigure(FigureEnd.Open); k.Close(); return g;
    }
    static ID2D1StrokeStyle1 Pen0(CapStyle cap, LineJoin join) => f2.CreateStrokeStyle(new StrokeStyleProperties1 { StartCap = cap, EndCap = cap, LineJoin = join, MiterLimit = 3 });
    static ID2D1Geometry Widened(ID2D1Geometry g, float w, ID2D1StrokeStyle1 how) { var r = f2.CreatePathGeometry(); using (var k = r.Open()) { g.Widen(w, how, null, Fine, k); k.Close(); } return r; }
    static ID2D1Geometry Both(ID2D1Geometry a, ID2D1Geometry b, CombineMode how, float at = 0) { var r = f2.CreatePathGeometry(); using (var k = r.Open()) { a.CombineWithGeometry(b, how, Matrix3x2.CreateTranslation(at, 0), Fine, k); k.Close(); } return r; }
    /// A letter of a font as it is.
    static (ID2D1Geometry g, float wide) Trace(int type, char c)
    {
        if (traces.TryGetValue((type, c), out var was)) return was; using var l = Lay(type, c); using var g = f2.CreatePathGeometry(); using (var to = g.Open()) { using var pen = new Tracer(to); l.Draw(0, pen, 0, 0); to.Close(); }
        var one = f2.CreatePathGeometry(); using (var to = one.Open()) { g.Outline(null, Fine, to); to.Close(); } return traces[(type, c)] = (one, l.Metrics.WidthIncludingTrailingWhitespace); // some fonts put a letter together from parts that overlap
    }
    /// by = how much thicker it is all around than usual
    static (ID2D1Geometry g, float wide) Outline(int type, char c, float by = 0)
    {
        if (outlines.TryGetValue((type, c, by), out var was)) return was; sharp ??= Pen0(CapStyle.Flat, LineJoin.MiterOrBevel); cut ??= Pen0(CapStyle.Flat, LineJoin.Round); open ??= Pen0(CapStyle.Square, LineJoin.Round); float fat = Types[type].Fat + 2 * by, wide; ID2D1Geometry g;
        if (Types[type].Font == null)
        {
            using var way = Way(ways[c != ':' ? c - '0' : type == Rails ? 11 : 10]); var b = way.GetBounds(); wide = b.Right - b.Left + fat; if (type == Bubbles) return outlines[(type, c, by)] = (Widened(way, fat, soft), wide - 19); wide += 9;
            if (c == ':') g = Widened(way, fat * .2f, soft); else { using var all = Widened(way, fat, cut); using var gap = Widened(way, fat * .6f, open); g = Both(all, gap, CombineMode.Exclude); } return outlines[(type, c, by)] = (g, wide);
        }
        (g, wide) = Trace(type, c); wide += fat; if (fat != 0) { using var line = Widened(g, MathF.Abs(fat), type == Soft || fat < 0 ? soft : sharp); g = type == Contour ? Widened(g, fat, sharp) : Both(g, line, fat > 0 ? CombineMode.Union : CombineMode.Exclude); }
        if (type == Stencil && c != ':') { var b = g.GetBounds(); float x = b.Left + (b.Right - b.Left) * slits[c - '0']; using var slit = f2.CreateRectangleGeometry(new RectangleF(x - 2.2f, -200, 4.4f, 400)); var whole = g; g = Both(whole, slit, CombineMode.Exclude); if (fat != 0) whole.Dispose(); } return outlines[(type, c, by)] = (g, wide);
    }
    static readonly float[] slits = [.5f, .52f, .46f, .42f, .58f, .46f, .5f, .5f, .5f, .5f];
    /// Takes the outlines of letters instead of painting them.
    sealed class Tracer(ID2D1SimplifiedGeometrySink to) : TextRendererBase
    {
        public override void DrawGlyphRun(IntPtr c, float x, float y, MeasuringMode m, GlyphRun run, GlyphRunDescription d, IUnknown effect) => run.FontFace.GetGlyphRunOutline(run.FontEmSize, run.Indices, run.Advances, run.Offsets, run.IsSideways, false, to);
    }
    /// A number made of seven bars, a little slanted.
    static ID2D1Geometry Segments(char c, float t)
    {
        const float w = .56f, e = .016f; var g = f2.CreatePathGeometry(); using var k = g.Open(); Vector2 P(float x, float y) => new(x + (.5f - y) * .09f, y - .5f); void Poly(params Vector2[] p) { k.BeginFigure(p[0], FigureBegin.Filled); foreach (var q in p[1..]) k.AddLine(q); k.EndFigure(FigureEnd.Closed); }
        void Flat0(float y) { float l = t / 2 + e, r = w - t / 2 - e, h = t / 2; Poly(P(l, y), P(l + h, y - h), P(r - h, y - h), P(r, y), P(r - h, y + h), P(l + h, y + h)); } void Up(float x, float a, float b) { float h = t / 2; a += e; b -= e; Poly(P(x, a), P(x + h, a + h), P(x + h, b - h), P(x, b), P(x - h, b - h), P(x - h, a + h)); }
        if (c == ':') foreach (float y in (float[])[.30f, .70f]) Poly(P(.08f, y - t / 2), P(.08f + t, y - t / 2), P(.08f + t, y + t / 2), P(.08f, y + t / 2));
        else { int on = c is >= '0' and <= '9' ? "\x3F\x06\x5B\x4F\x66\x6D\x7D\x07\x7F\x6F"[c - '0'] : 0x40; float u = t / 2; if ((on & 1) != 0) Flat0(u); if ((on & 2) != 0) Up(w - u, u, .5f); if ((on & 4) != 0) Up(w - u, .5f, 1 - u); if ((on & 8) != 0) Flat0(1 - u); if ((on & 16) != 0) Up(u, .5f, 1 - u); if ((on & 32) != 0) Up(u, u, .5f); if ((on & 64) != 0) Flat0(.5f); }
        k.Close(); return g;
    }

    /// Where every letter of a line goes, and where one begins and ceases to see the line, for letters 1 high. still = all numbers take the same room, so that nothing moves while they change.
    static (float l, float r) Line(string s, int type, bool still, int step, List<(Sign s, float at)> to = null)
    {
        float pen = 0, l = 0, r = 0, cell = 0, free = type == Bubbles ? -.02f : .07f; if (still) for (char n = '0'; n <= '9'; n++) cell = Math.Max(cell, Of(type, n, step).Wide); var o = Of(type, '0', step);
        for (int i = 0; i < s.Length; i++)
        {
            var g = Of(type, s[i], step); float at = pen; if (s[i] == ':' && type != Digital) { at = pen + free - g.L; pen += g.R - g.L + 2 * free; } else if (still && char.IsDigit(s[i])) { at = pen + (cell - g.L - g.R) / 2; pen += cell; } else pen += g.Wide;
            if (i == 0) l = at + g.L; r = still && char.IsDigit(s[i]) ? pen - (cell - o.R + o.L) / 2 : at + g.R; to?.Add((g, at));
        }
        return (l, r);
    }
    public static float Span(string s, int type, bool still = false, float thick = 0) { var (l, r) = Line(s, type, still, Step(thick)); return r - l; }
    /// Numbers h high; the middle of what one sees of them is at x, y. turn = they are turned around it. thick = from -1, as thin as they can be, over 0, as usual, to 1. mix = the colours of the bubbles, -1 = all of them c; from = how many numbers stand before these.
    public static void Letters(string s, int type, float x, float y, float h, Color4 c, bool still = false, float turn = 0, float thick = 0, int mix = -1, int from = 0)
    {
        var l = new List<(Sign s, float at)>(); var (a, b) = Line(s, type, still, Step(thick), l); float up = type == Script && !still ? (l.Min(o => o.s.T) + l.Max(o => o.s.B)) / 2 : 0; /* numbers as if by hand do not all stand on one line */ var d = Flat(); void Put(ID2D1Geometry g, float at, Color4 c) { d.Transform = Matrix3x2.CreateTranslation(at - (a + b) / 2, -up) * Matrix3x2.CreateScale(h) * Matrix3x2.CreateRotation(turn) * Matrix3x2.CreateTranslation(x, y) * How; d.FillGeometry(g, Br(c)); }
        if (type != Bubbles || mix < 0) foreach (var (g, at) in l) Put(g.Shape, at, c);
        else
        {
            var ink = Mixes[Math.Min(mix, Mixes.Length - 1)].Ink; int n = from; (Sign s, float at, Color4 c) was = default; foreach (var ((g, at), i) in l.Select((o, i) => (o, i))) if (s[i] != ':') { var own = Look.C(ink[n++ % ink.Length]).At(c.A); Put(g.Shape, at, own); if (was.s != null && was.at + was.s.R > at + g.L) Put(Meet(was.s, g, at - was.at), was.at, new(1 - (1 - own.R) * (1 - was.c.R), 1 - (1 - own.G) * (1 - was.c.G), 1 - (1 - own.B) * (1 - was.c.B), c.A)); was = (g, at, own); }
            foreach (var ((g, at), i) in l.Select((o, i) => (o, i))) if (s[i] == ':') Put(g.Shape, at, Look.Gray(.91f).At(c.A));
        }
        d.Transform = How;
    }
    /// What two letters have in common when the second stands this far beside the first.
    static ID2D1Geometry Meet(Sign a, Sign b, float at) { var k = (a, b, at); if (meets.TryGetValue(k, out var g)) return g; if (meets.Count > 60) { foreach (var o in meets.Values) o.Dispose(); meets.Clear(); } return meets[k] = Both(a.Shape, b.Shape, CombineMode.Intersect, at); } static readonly Dictionary<(Sign, Sign, float), ID2D1Geometry> meets = new();
    /// Text with the middle of what one sees of it at x.
    public static void Middle(string s, float x, float y, float size, Color4 c, int weight) { var (l, _, h) = Lay(s, size, weight, 0); var o = l.OverhangMetrics; Flat().DrawTextLayout(new Vector2(x - (4000 + o.Right - o.Left) / 2, y - h / 2), l, Br(c), DrawTextOptions.None); }

    // ---- letters of glass ----
    sealed class Sheet { public string Key; public Tex Full, Half, Blurred; public long Used; } static readonly List<Sheet> sheets = new(); static Vortice.Direct3D11.ID3D11PixelShader psInk;
    /// Letters that are of glass or of one colour and cast a soft shadow. paint = paints their shape, the large ones red and the small ones green; it is only asked when key changes. cover = how far their colour hides the desktop, 1 = all of it, less than 0 = only their shadow is painted. light = from 0, the colour lies over the desktop, to 1, it only makes it brighter. shade = the shadow: how strong it is, how bright, and how far it reaches. rough = its size changes right now, so a picture of nearly that size will do.
    public static void Molten(string key, float x, float y, float w, float h, Color4 c, Color4 little, float cover, float light, Vector3 shade, bool behind, bool rough, Action paint)
    {
        if (Alpha < .004f) return; Solid(); float fx = x * zoom + zx, fy = y * zoom + zy; int l = (int)MathF.Floor(fx), t = (int)MathF.Floor(fy), pw = (int)MathF.Ceiling(w * zoom) + 1, ph = (int)MathF.Ceiling(h * zoom) + 1; long now = Environment.TickCount64; var exact = $"{key} {(int)((fx - l) * 4)} {(int)((fy - t) * 4)} {zoom:0.000}";
        var s = sheets.Find(s => s.Key == exact) ?? (rough ? sheets.Where(s => s.Key.StartsWith(key + " ") && pw / (float)s.Full.W is > .6f and < 1.5f).MaxBy(s => s.Used) : null);
        if (s == null)
        {
            s = sheets.Find(o => o.Full.W == pw && o.Full.H == ph && now - o.Used > 300); if (s == null) { if (sheets.Count > 7) { s = sheets.MinBy(o => o.Used); sheets.Remove(s); s.Full.Dispose(); s.Half.Dispose(); s.Blurred.Dispose(); } sheets.Add(s = new Sheet { Full = Target(pw, ph), Half = Target((pw + 1) / 2, (ph + 1) / 2), Blurred = Target((pw + 1) / 2, (ph + 1) / 2) }); }
            var (ox, oy, op, oa, oc) = (zx, zy, pivot, Alpha, clip); Ctx.ClearRenderTargetView(s.Full.R, new Color4(0, 0, 0, 0)); Ctx.OMSetRenderTargets((Vortice.Direct3D11.ID3D11RenderTargetView)null); using (var sheet = Paper(s.Full.T)) { clip = null; Alpha = 1; zx -= l; zy -= t; pivot = new(zx, zy); D.Target = sheet; D.BeginDraw(); flat = true; D.Transform = How; paint(); D.EndDraw(); flat = false; D.Target = cur.Bmp; } (zx, zy, pivot, Alpha, clip) = (ox, oy, op, oa, oc);
            Blur(s.Full, s.Half, s.Blurred, 2.6f * zoom, new(0, 0, 1, 1)); s.Key = exact; Common(cur.Rtv, cur.PW, cur.PH); Scissor();
        }
        s.Used = now; bool glass = cover is >= 0 and < 1;
        Shade(psInk, new Con { R = new(l, t, pw, ph), S = new(cur.PW, cur.PH, cur.Mg, 0), E = new(zoom, 0, 0, 0), T = new(c.R, c.G, c.B, cover), F = new(little.R, little.G, little.B, little.A), A = new(glass ? 9 * zoom : 0, glass ? 1 : 0, shade.X, shade.Z), D = new(shade.Y, 0, 0, 0), B = new(Alpha, 3.26f, behind && cur.Scene?.Full != null ? 1 : 0, light), U = cur.Scene?.Edge ?? default }, cur.Scene?.Full?.S, cur.Scene?.Soft?.S, s.Full.S, s.Blurred.S);
    }
}
