using System.Globalization;
using System.Numerics;
using Vortice.Mathematics;
namespace MacLook;

/// What was changed about one clock. Type = its letters, or its face if it has hands; -1 = as usual. Ink, Hand = its colour and that of the hand for the seconds: 0 = by itself, 1 = the colour of the app. Mix = the colours of its bubbles. Thick = from -1, its letters are as thin as they can be, to 1. Day = the date stands 1 above, 2 below, 3 nowhere. Solid = one colour instead of glass. Ring = a round piece of glass instead of a card.
sealed class Watch { public int Type = -1, Hands, Day, Mix; public uint Ink, Hand; public float Thick; public bool Solid, Ring; public bool? Long, Seconds; }

static partial class Face
{
    public static readonly string[] Dials = ["Numbers", "Quarters", "Lines", "Roman", "Dots", "Soft"], Pointers = ["Round", "Slim", "Leaf"]; static readonly string[] roman = ["XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI"];
    static readonly Watch usual = new(); static Watch Look0(Placed p) => p.Clock ?? usual; static Color4 Paint(uint c, Color4 self) => c == 0 ? self : c == 1 ? Look.Accent : Look.C(c);
    /// Whether a clock shows the seconds.
    public static bool Ticks(Placed p) => Look0(p).Seconds ?? p.Size == 0;
    /// The round corners of a widget; those of a round clock meet.
    public static float Round(Placed p) => p is { Kind: "clock", Size: 0 } && Look0(p).Ring ? 82 : R;

    /// A clock of numbers: in one line, one above the other, or small with the date beside them. Everything together stands in the middle of the widget. firm = how close the desktop comes to the colour of the text, rough = its size changes right now, busy = how much there is to see behind it: the glass gets less clear then, and the letters stand out.
    static void Numbers(Surface s, Placed p, Pen k, float x, float y, float w, float h, bool live, float firm, bool rough, float busy)
    {
        var o = Look0(p); var c = City.From(p.Arg); var t = live ? c?.Time ?? DateTime.Now : DateTime.Today.AddHours(9).AddMinutes(41).AddSeconds(36); bool bare = p.Kind == "glassclock", tall = p.Size == 2, flat = p.Size == 3, sec = Ticks(p); int type = o.Type >= 0 && o.Type < G.Types.Length ? o.Type : bare ? 0 : G.Thin, day = o.Day > 0 ? o.Day : bare ? 1 : 2; bool mix = type == G.Bubbles;
        string hour = t.ToString(o.Long ?? Set.I.H24 ? "HH" : tall ? "hh" : "%h", en), min = t.ToString("mm", en), sc = t.ToString("ss", en), date = day == 3 ? "" : t.ToString(flat ? "ddd, MMM d" : "dddd, MMMM d", en) + (c != null ? "  ·  " + c.Name : ""); string[] rows = tall ? sec ? [hour, min, sc] : [hour, min] : [hour + ":" + min + (sec ? ":" + sc : "")];
        const float Line = .18f; int n = rows.Length; float small = bare ? 17 : 15; if (date != "") small *= Math.Min(1, (w - 16) / G.Wide(date, small, 600)); float cap = date == "" ? 0 : small * .727f, gap = date == "" ? 0 : bare ? 19 : 17, most = tall ? 128 : bare ? 88 : 66, side = bare ? 5 : 20; // the letters are as large as they can be for any time of the day
        float span = G.Span(tall ? "00" : sec ? "00:00:00" : "00:00", type, sec, o.Thick), size = Math.Min(most, Math.Min((h - 2 * (bare ? 10 : 24) - cap - gap) / (n + Line * (n - 1)), (w - 2 * side) / span)), all = cap + gap + size * (n + Line * (n - 1)), top = y + (h - all) / 2, mid = x + w / 2;
        void All(Color4 big, Color4 little, int mix)
        {
            if (flat) { const float Em = 1 / .727f; float own = G.Span(rows[0], type, sec, o.Thick), far = date == "" ? 0 : .95f, text = date == "" ? 0 : G.Wide(date, 100 * Em, 600) / 100, one = Math.Min(20, (w - 20) / (own + far + text)), left = mid - (own + far + text) * one / 2; G.Letters(rows[0], type, left + own * one / 2, y + h / 2, one, big, sec, 0, o.Thick, mix); if (date != "") G.Middle(date, left + (own + far + text / 2) * one, y + h / 2, one * Em, little, 600); return; }
            for (int i = 0; i < n; i++) G.Letters(rows[i], type, mid, top + (day == 1 ? cap + gap : 0) + size * (.5f + i * (1 + Line)), size, big, sec, 0, o.Thick, mix, i * 2); if (date != "") G.Middle(date, mid, day == 1 ? top + cap / 2 : top + all - cap / 2, small, little, 600);
        }
        var ink = Paint(o.Ink, k.Ink); int set = mix ? Math.Max(o.Mix, 0) : -1; if (!bare) { All(ink, o.Ink == 0 || mix ? k.Soft : ink.At(.72f), set); return; }
        bool self = o.Ink == 0 || mix, solid = o.Solid || flat; if (self) ink = k.Ink; var (glass, cover, light) = mix ? (ink, -1f, 0f) : solid ? (ink.At(1), 1f, 0f) : self ? (Look.Gray(Look.Mix(.02f, 1, k.V)), Look.Mix(.34f, .27f, k.V) + .10f * busy, k.V * (1 - busy)) : o.Ink == 0xFFFFFF ? (ink, .30f + .12f * busy, 1 - busy) : (ink, .50f + .12f * busy, 0f);
        G.Molten($"{string.Join(' ', rows)}|{date}|{type} {p.Size} {day} {sec} {o.Thick}", x - 24, y - 24, w + 48, h + 48, glass, ink, cover, light, new(.24f + firm * .6f + busy * .45f, (1 - k.V) * busy, 7 + 4 * busy), live, rough, () => All(new(1, 0, 0, 1), new(0, 1, 0, 1), -1)); if (mix) All(ink, default, set);
    }

    /// The marks around a clock with hands. r = from its middle to its edge.
    public static void Dial(int type, float x, float y, float r, Color4 ink, Color4 soft)
    {
        float u = r / 69; Vector2 At(int i, float far) { float a = i * MathF.Tau / 60; return new(x + MathF.Sin(a) * far, y - MathF.Cos(a) * far); } void Bar(int i, float from, float to, Color4 c, float thick) { var a = At(i, r - from * u); var b = At(i, r - to * u); G.Line(a.X, a.Y, b.X, b.Y, c, thick * u, true); }
        for (int i = 0; i < 60; i++)
        {
            bool five = i % 5 == 0, quarter = i % 15 == 0; var faint = soft.At(soft.A * .55f);
            switch (type) { case 0: if (five) Bar(i, 3, 8.5f, ink, 1.9f); else Bar(i, 3, 6.5f, faint, 1); break; case 1: if (five && !quarter) Bar(i, 5, 13, ink, 2.6f); break; case 2: if (five) Bar(i, 4, quarter ? 19 : 12, ink, quarter ? 4 : 3); else Bar(i, 3, 6, faint, 1); break; case 3: if (five) Bar(i, 2, 4.5f, ink, 1.4f); break; case 4: if (five) { var d = At(i, r - 9 * u); G.Dot(d.X, d.Y, (quarter ? 3.9f : 2.3f) * u, ink); } break; }
            if (!five || type is 2 or 4 || type == 1 && !quarter) continue; int n = i / 5; string s = n == 0 ? "12" : n.ToString();
            if (type == 0) { var a = At(i, r - 19 * u); G.Middle(s, a.X, a.Y, 14 * u, ink, 600); } else if (type == 1) { var a = At(i, r - 15 * u); G.Middle(s, a.X, a.Y, 25 * u, ink, 600); } else if (type == 3) { var a = At(i, r - 13.5f * u); G.Letters(roman[n], G.Classic, a.X, a.Y, 11 * u, ink, false, n * MathF.Tau / 12); } else { var a = At(i, r - 13 * u); G.Letters(s, G.Soft, a.X, a.Y, 12.5f * u, ink); }
        }
    }
    static void Analog(Placed p, Pen k, float x, float y, bool live)
    {
        var o = Look0(p); var c = City.From(p.Arg); var t = live ? c?.Time ?? DateTime.Now : DateTime.Today.AddHours(10).AddMinutes(9).AddSeconds(32); float cx = x + 82, cy = y + 82, r = o.Ring ? 76 : 69; var ink = Paint(o.Ink, k.Ink); if (!o.Ring) G.Dot(cx, cy, r, k.Fill(.75f));
        Dial(Math.Clamp(o.Type, 0, Dials.Length - 1), cx, cy, r, ink, o.Ink == 0 ? k.Soft : ink.At(.68f)); if (c != null) G.Middle(c.Name.Length > 14 ? c.Name[..13] + "…" : c.Name, cx, cy + 25, 9.5f, k.Soft, 600); Hands(cx, cy, r, t, ink, 5.2f * r / 69, Ticks(p) && (!live || Board.Sweeping), o.Hands, Paint(o.Hand, orange));
    }
    /// The hands of a clock. style: 0 round, 1 slim, 2 like a leaf.
    public static void Hands(float x, float y, float r, DateTime t, Color4 ink, float size, bool seconds, int style, Color4 third)
    {
        void Hand(double turn, float len, float thick)
        {
            float a = (float)(turn * Math.Tau), sx = MathF.Sin(a), sy = -MathF.Cos(a), neck = r * .17f; Vector2 P(float along, float beside) => new(x + sx * along - sy * beside, y + sy * along + sx * beside);
            if (style == 1) { G.Line(x - sx * r * .10f, y - sy * r * .10f, x + sx * len, y + sy * len, ink, thick * .52f, true); return; } if (style == 2) { G.Shape([P(-r * .07f, 0), P(len * .30f, thick * .80f), P(len * 1.05f, 0), P(len * .30f, -thick * .80f)], ink); return; }
            G.Line(x, y, x + sx * neck, y + sy * neck, ink, thick * .42f); G.Line(x + sx * neck, y + sy * neck, x + sx * len, y + sy * len, ink, thick, true);
        }
        double sec = t.Second + (seconds ? t.Millisecond / 1000.0 : 0), min = t.Minute + sec / 60; Hand((t.Hour % 12 + min / 60) / 12, r * .50f, size); Hand(min / 60, r * .82f, size); G.Dot(x, y, size * .62f, ink); if (!seconds) return;
        float b = (float)(sec / 60 * Math.Tau), bx = MathF.Sin(b), by = -MathF.Cos(b); G.Line(x - bx * r * .17f, y - by * r * .17f, x + bx * r * .92f, y + by * r * .92f, third, size * .30f, true); G.Dot(x, y, size * .52f, third); G.Dot(x, y, size * .20f, Look.Gray(ink.R > .5f ? .1f : 1));
    }
}

/// A line through the middle of the screen, as long as a widget that is being moved stands there.
sealed class Guide : Surface
{
    static readonly Guide[] two = new Guide[2]; static (IntPtr, int) last; readonly Mon m; readonly bool tall; bool on, done;
    Guide(Mon m, bool tall) : base(m, tall ? m.Wd / 2 - 4 : 0, tall ? 0 : m.Hg / 2 - 4, tall ? 8 : m.Wd, tall ? m.Hg : 8, false, low: true) { this.m = m; this.tall = tall; }
    /// lines: 1 = the one from top to bottom, 2 = the one from side to side. No screen = the widget was let go.
    public static void Set(Mon m, int lines) { var now = (m?.H ?? 0, lines); if (now == last) return; last = now; App.Post(() => Set0(m, lines)); } // later, because the widget that asks is just being drawn, and only one window can be drawn at a time
    static void Set0(Mon m, int lines)
    {
        for (int i = 0; i < 2; i++) { var g = two[i]; if (g != null && (m == null || g.m.H != m.H)) { g.done = g.Dirty = true; two[i] = g = null; } if (m == null) continue; if (g == null) { two[i] = g = new Guide(m, i == 0); g.Show(true); } bool want = (lines >> i & 1) != 0; if (g.on != want) { g.on = want; g.Dirty = true; } }
    }
    protected override void Draw() { Zone(0, 0, 0, 0); G.Alpha = Ease("on", on && !done, .18f); if (done && G.Alpha < .02f) { App.Post(Destroy); return; } Paint(4, 4, tall, W, H); }
    public static void Paint(float x, float y, bool tall, float w, float h) { if (G.Alpha < .01f) return; if (tall) { G.Box(x - 2, 0, 4, h, 0, Look.Gray(1, .30f)); G.Box(x - 1, 0, 2, h, 0, Look.Accent); } else { G.Box(0, y - 2, w, 4, 0, Look.Gray(1, .30f)); G.Box(0, y - 1, w, 2, 0, Look.Accent); } }
}

/// A clock while it is being changed. It stays where it is, can be moved and made larger, and shows at once what is chosen on the panel.
sealed class Tailor : Pop
{
    const int Wd = 640; static readonly uint[] inks = [0, 0xFFFFFF, 0x0C0C0E, 1, 0xFF453A, 0xFF9F0A, 0xFFD60A, 0x30D158, 0x64D2FF, 0x0A84FF, 0xBF5AF2, 0xFF7EB0], thirds = [0, 0xFFFFFF, 0x0C0C0E, 1, 0xFF453A, 0xFFD60A, 0x30D158, 0x64D2FF, 0x0A84FF, 0xBF5AF2, 0xFF7EB0]; static readonly string[] glass = ["Glass", "Solid"], shapes = ["Card", "Circle"], days = ["Above", "Below", "Off"], beside = ["On", "Off"];
    readonly Widget w; readonly Placed p; readonly Watch o; (float at, float seen) px = (float.NaN, 0), py = (float.NaN, 0); float tx, ty, gx, gy, top = -1, high = 280; bool done, drag; readonly bool bare; string edit = "";
    public Tailor(Widget w) : base("clock", w.On, 0, 0, w.On.Wd, w.On.Hg) { this.w = w; p = w.P; o = p.Clock ??= new(); tx = px.seen = (w.X + w.PW / 2f - X) / Z; ty = py.seen = (w.Y + w.PH / 2f - Y) / Z; if (App.Shots || !N.Handles().Any(h => !N.IsIconic(h) && N.Share(On.R, N.Frame(h)) > 0)) return; bare = true; Shell.Bare(true); App.After("tailor", 700, () => { if (Cur == this) N.SetForegroundWindow(In); }); } // the clock is judged on the desktop, not on a window that lies over it
    protected override void Focus(bool on) { if (!bare) base.Focus(on); }
    public override float Sigma => w.Mist * Set.I.WidgetSize; // the glass of the clock looks as it will on the desktop
    protected override float CloseTime => .34f;
    public override void Close() { if (done) return; done = true; if (!w.Gone) { Board.Settle(p, X + tx * Z, Y + ty * Z); var (x, y) = Board.At(On, p); float z = Set.I.WidgetSize * p.S; var (fw, fh) = Face.Sizes[p.Size]; tx = (x + Widget.Pad + fw / 2) * z; ty = (y + Widget.Pad + fh / 2) * z; } base.Close(); if (bare) Shell.Bare(false); }
    public override void Destroy() { if (!w.Gone) Board.Renew(p); base.Destroy(); }
    Mon On => w.On;

    protected override void Body()
    {
        if (w.Visible && Seen > .01f) w.Show(false); float a = G.Alpha; var (fw, fh) = Face.Sizes[p.Size]; float z = Ease("z", Set.I.WidgetSize * p.S, .16f), cw = fw * z, ch = fh * z; bool mine = !done && Over(px.seen - cw / 2, py.seen - ch / 2, cw, ch) && !Over((W - Wd) / 2, top, Wd, high); int lines = 0; var area = Shell.Area(On);
        if (Click("away", 0, 0, W, H)) App.Post(Back); if (Wheel != 0 && mine) Size(p.S * MathF.Pow(1.07f, Wheel)); bool move = Drag("move", px.seen - cw / 2, py.seen - ch / 2, mine ? cw : 0, ch) && Held; if (move && !drag) { gx = MX - tx; gy = MY - ty; } drag = move; if (move) { float rx = MX - gx, ry = MY - gy; var (sx, sy, l) = Board.Snap(p, On, X + rx * Z, Y + ry * Z); lines = l; (tx, ty) = ((sx - X) / Z, (sy - Y) / Z); Pull("mx", tx, MathF.Abs(tx - rx) < .01f ? float.NaN : tx, ref px); Pull("my", ty, MathF.Abs(ty - ry) < .01f ? float.NaN : ty, ref py); }
        else { float l = (area.L - X) / Z + cw / 2, r = (area.R - X) / Z - cw / 2, t = (area.T - Y) / Z + ch / 2, b = (area.B - Y) / Z - ch / 2; if (!done) { tx = l < r ? Math.Clamp(tx, l, r) : (l + r) / 2; ty = t < b ? Math.Clamp(ty, t, b) : (t + b) / 2; } Pull("mx", tx, tx, ref px); Pull("my", ty, ty, ref py); }
        for (int i = 0; i < 2; i++) { G.Alpha = Ease("line" + i, (lines >> i & 1) != 0, .18f); Guide.Paint(W / 2, H / 2, i == 0, W, H); }
        float cx = px.seen, cy = py.seen, pop = Ease("pop", 1, .42f, .72f); G.Alpha = 1; G.Zoom(z * pop, cx, cy); w.Card(this, cx - fw / 2, cy - fh / 2, new RECT { L = SX(cx - cw / 2), T = SY(cy - ch / 2), R = SX(cx + cw / 2), B = SY(cy + ch / 2) }, move, Busy); G.Zoom(1, 0, 0);

        bool hands = p is { Kind: "clock", Size: 0 }, small = p.Size == 3; int type = hands ? -1 : o.Type < 0 ? p.Kind == "clock" ? G.Thin : 0 : o.Type; bool mix = type == G.Bubbles; G.Alpha = a; high = Ease("high", (hands ? 312 : 392) + (edit != "" ? 58 : 0), .30f, .9f); top = Ease("top", ty < H * .56f ? (area.B - Y) / Z - 12 - high : (area.T - Y) / Z + 12, .5f, .84f); float x = (W - Wd) / 2, y = top + (1 - Seen) * (ty < H * .56f ? 46 : -46); G.Glass(x, y, Wd, high, 26, Look.Panel with { TintA = Math.Max(.80f, Look.Panel.TintA) }); Drag("panel", x, y, Wd, high); if (done) MX = MY = -9999;
        float ix = x + 22, at = x + 112, ry0 = y + 20; void Say(string s) => G.Text(s, x + 24, ry0, 13, Look.Ink, 500);
        if (hands) { for (int i = 0; i < Face.Dials.Length; i++) Tile("dial" + i, Face.Dials[i], 62, 2.5f, Math.Max(o.Type, 0) == i, (q, r, k) => Face.Dial(k, q, r, 24, Look.Ink, Look.Soft), i, n => o.Type = n); ix += 10; for (int i = 0; i < Face.Pointers.Length; i++) Tile("hand" + i, Face.Pointers[i], 62, 2.5f, o.Hands == i, (q, r, k) => Face.Hands(q, r, 25, DateTime.Today.AddHours(10).AddMinutes(9), Look.Ink, 3.2f, false, k, default), i, n => o.Hands = n); }
        else for (int i = 0; i < G.Types.Length; i++) { if (i == 7) { ix = x + 22; ry0 += 80; } Tile("type" + i, G.Types[i].Name, 80, 6, type == i, (q, r, k) => G.Letters("12", k, q, r, 22, Look.Ink, mix: o.Mix), i, n => o.Type = n); }
        ry0 = y + (hands ? 126 : 206); Say("Color"); if (mix) { edit = ""; Mixes(); } else { if (p.Kind == "glassclock" && !small) { int v = o.Solid ? 1 : 0; if (Pick("solid", x + Wd - 22 - Wide(glass), ry0, Wide(glass), glass, ref v)) o.Solid = v == 1; } Inks("ink", at, inks, ref o.Ink); } ry0 += 40;
        if (hands) { Say("Seconds"); if (Switch("sec", x + Wd - 60, ry0, Face.Ticks(p))) { o.Seconds = !Face.Ticks(p); Dirty = true; } Inks("third", at, thirds, ref o.Hand); ry0 += 40; }
        else { Say("Thickness"); float v = (o.Thick + 1) / 2; if (Slider("thick", at, ry0, 300, ref v)) { v = v * 2 - 1; o.Thick = MathF.Abs(v) < .07f ? 0 : v; Dirty = true; } G.Text(o.Thick == 0 ? "Normal" : o.Thick < 0 ? "Thinner" : "Thicker", at + 316, ry0 - .5f, 12.5f, Look.Soft, 500); ry0 += 40; }
        Say("Size"); { float lo = .5f, hi = Math.Min(Board.Most(p), 8), v = MathF.Log(p.S / lo) / MathF.Log(hi / lo); if (Slider("size", at, ry0, 300, ref v)) { float n = lo * MathF.Pow(hi / lo, v); Size(MathF.Abs(n - 1) < .035f ? 1 : n); } G.Text($"{p.S * 100:0} %", at + 316, ry0 - .5f, 12.5f, Look.Soft, 500); if (Round("across", x + Wd - 74, "arrow_left_right", MathF.Abs(tx - W / 2) < .6f)) tx = W / 2; if (Round("down", x + Wd - 38, "arrow_up_down", MathF.Abs(ty - H / 2) < .6f)) ty = H / 2; G.Text("Center", x + Wd - 98, ry0 - .5f, 12.5f, Look.Soft, 500, 1); } ry0 += 40;
        Say("Layout"); { var l = p.Kind == "clock" ? new[] { "Round", "One Line", "Stacked" } : ["One Line", "Stacked", "Compact"]; int from = p.Kind == "clock" ? 0 : 1, v = p.Size - from; if (Pick("layout", at, ry0, Wide(l), l, ref v)) { p.Size = v + from; o.Type = (p.Size == 0) == hands ? o.Type : -1; p.S = Math.Min(p.Scale, Board.Most(p)); Kick("pop", .90f); } if (hands) { int g = o.Ring ? 1 : 0; if (Pick("ring", x + Wd - 22 - Wide(shapes), ry0, Wide(shapes), shapes, ref g)) o.Ring = g == 1; } else { var when = small ? beside : days; int d = (o.Day > 0 ? o.Day : p.Kind == "clock" ? 2 : 1) - 1; if (small) d /= 2; float dw = Wide(when); G.Text("Date", x + Wd - 34 - dw, ry0 - .5f, 13, Look.Ink, 500, 1); if (Pick(small ? "day2" : "day", x + Wd - 22 - dw, ry0, dw, when, ref d)) o.Day = small ? d * 2 + 1 : d + 1; } } ry0 += 40;
        if (!hands) { Say("Show"); if (Switch("sec", at, ry0, Face.Ticks(p))) { o.Seconds = !Face.Ticks(p); Dirty = true; } G.Text("Seconds", at + 48, ry0 - .5f, 13, Look.Ink); bool day = o.Long ?? Set.I.H24; if (Switch("day24", at + 140, ry0, day)) { o.Long = !day; Dirty = true; } G.Text("24-hour time", at + 188, ry0 - .5f, 13, Look.Ink); }
        if (Push("done", x + Wd - 22 - 78, ry0, 78, "Done", true, 28)) App.Post(Back); if (!hands && Face.Ticks(p)) App.After("counts", 1004 - DateTime.Now.Millisecond, () => Dirty = true); else if (hands && Face.Ticks(p)) Calm = true; else Calm = false;

        void Tile(string id, string name, float tw, float gap, bool on, Action<float, float, int> draw, int i, Action<int> pick)
        {
            float ty0 = ry0; bool lit = Over(ix, ty0, tw, 74); float e = Ease(id, on, .18f), press = Ease(id + "p", Active == id, .12f); G.Box(ix, ty0, tw, 54, 13, Look.Fill(lit ? 1.5f : .9f)); if (e > .01f) G.Ring(ix - 2 * e, ty0 - 2 * e, tw + 4 * e, 54 + 4 * e, 15, Look.Accent.At(e), 2.2f); draw(ix + tw / 2, ty0 + 27 + press, i); G.Text(name, ix + tw / 2, ty0 + 66, 10.5f, on ? Look.Ink : Look.Soft, on ? 600 : 500, 0); if (Click(id, ix, ty0, tw, 74) && !on) { pick(i); Kick("pop", .96f); Dirty = true; } ix += tw + gap;
        }
        bool Round(string id, float rx, string icon, bool on) { bool lit = Over(rx - 15, ry0 - 15, 30, 30); G.Dot(rx, ry0, 14, on ? Look.Accent : Look.Fill(lit ? 1.9f : 1.3f)); G.Sym(icon, rx, ry0, 14, on ? Look.Gray(1) : Look.Ink); bool hit = Click(id, rx - 15, ry0 - 15, 30, 30); if (hit) Dirty = true; return hit; }
        void Mixes()
        {
            float left = at; for (int i = 0; i < G.Mixes.Length; i++)
            {
                var (name, two) = G.Mixes[i]; float wide = 40 + G.Wide(name, 12.5f, 500); bool on = o.Mix == i; Color4 a = Look.C(two[0]), b = Look.C(two[1]); G.Dot(left + 9, ry0, 8, a); G.Dot(left + 19, ry0, 8, b); G.Clip(new(left + 11, ry0 - 8, 6, 16)); G.Box(left + 11, ry0 - 6.5f, 6, 13, 3, new(1 - (1 - a.R) * (1 - b.R), 1 - (1 - a.G) * (1 - b.G), 1 - (1 - a.B) * (1 - b.B))); G.Clip(null);
                float e = Ease("mix" + i, on, .18f); if (e > .01f) G.Ring(left - 2, ry0 - 11, 32, 22, 11, Look.Accent.At(e), 2); G.Text(name, left + 36, ry0 - .5f, 12.5f, on ? Look.Ink : Look.Soft, on ? 600 : 500); if (Click("mix" + i, left - 4, ry0 - 14, wide + 8, 28) && !on) { o.Mix = i; Dirty = true; } left += wide + 22;
            }
        }
        void Inks(string id, float left, uint[] list, ref uint v)
        {
            uint was = v; bool own = edit == id; for (int i = 0; i < list.Length; i++)
            {
                float dx = left + 11 + i * 26; uint c = list[i]; if (c == 0 && id == "third") G.Dot(dx, ry0, 9.5f, Look.C(0xFF9F0A)); else if (c == 0) { G.Dot(dx, ry0, 9.5f, Look.Gray(1)); G.Clip(new(dx, ry0 - 10, 10, 20)); G.Dot(dx, ry0, 9.5f, Look.Gray(.08f)); G.Clip(null); } else G.Dot(dx, ry0, 9.5f, c == 1 ? Look.Accent : Look.C(c)); G.Circle(dx, ry0, 9.5f, Look.Line, 1); if (c == 1) G.Sym("paintbrush_fill", dx, ry0, 9, Look.Gray(1)); if (v == c && !own) G.Circle(dx, ry0, 12, Look.Ink, 1.7f); if (Click(id + i, dx - 13, ry0 - 13, 26, 26)) { v = c; edit = ""; }
            }
            float ox = left + 11 + list.Length * 26; for (int i = 0; i < 24; i++) { float q = i * MathF.PI / 12; G.Line(ox, ry0, ox + MathF.Cos(q) * 9, ry0 + MathF.Sin(q) * 9, Hue(i / 24f, .5f), 3.2f); } if (own || !list.Contains(v)) G.Circle(ox, ry0, 12, Look.Ink, 1.7f); if (Click(id + "own", ox - 13, ry0 - 13, 26, 26)) edit = own ? "" : id; if (own)
            {
                var (hu, li) = Hsl(v < 2 ? 0x3478F6 : v); ry0 += 58; bool to = Band(id + "hue", left + 4, ry0 - 26, x + Wd - 30 - left, ref hu, q => Hue(q, .5f)); to |= Band(id + "lum", left + 4, ry0, x + Wd - 30 - left, ref li, q => Hue(hu, q)); if (to) { var q = Hue(hu, li); v = Math.Max(2, (uint)(q.R * 255) << 16 | (uint)(q.G * 255) << 8 | (uint)(q.B * 255)); }
            }
            if (v != was) Dirty = true;
        }
    }
    void Size(float s) { p.Scale = p.S = Math.Clamp(s, .5f, Board.Most(p)); Dirty = true; }
}
