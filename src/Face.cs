using System.Globalization;
using System.Numerics;
using Vortice.Mathematics;
namespace MacLook;

/// The colours of a widget: V = 1 is white on dark, 0 is black on light, in between while it changes.
readonly record struct Pen(float V)
{
    public bool Dark => V > .5f; public Color4 Ink => Look.Gray(V, Dark ? .96f : .88f); public Color4 Soft => Look.Gray(V, Dark ? .68f : .56f); public Color4 Line => Look.Gray(V, .16f); public Color4 Fill(float a = 1) => Look.Gray(V, (Dark ? .17f : .085f) * a);
}

/// Draws the widgets. s = the window it is drawn in; live = false: a preview, which shows examples and does not react.
static class Face
{
    public const float R = 25; public static readonly (float w, float h)[] Sizes = [(164, 164), (344, 164), (344, 344)]; public static readonly string[] Names = ["Small", "Medium", "Large"];
    static readonly CultureInfo en = CultureInfo.InvariantCulture; static readonly Color4 red = Look.C(0xFF453A), orange = Look.C(0xFF9F0A), green = Look.C(0x30D158), blue = Look.C(0x0A84FF), cyan = Look.C(0x64D2FF), yellow = Look.C(0xFFD60A), purple = Look.C(0xBF5AF2);

    /// The card under it. Style: 0 clear glass, 1 frosted glass, 2 solid in the colours of the app.
    public static (Glass glass, (Color4 top, Color4 low)? fill, float ink) Plate(Placed p, int style, bool live)
    {
        bool dark = Look.Dark; if (style == 0) return (Look.Dock with { Tint = new(.06f), TintA = Look.Mix(.10f, .50f, Set.I.Glass), Bezel = 15, Bend = 30, Sharp = 0, Shadow = .30f }, null, -1); if (style == 1) return (Look.Panel with { Bezel = 13, Shadow = .32f }, null, dark ? 1 : 0);
        var solid = new Glass(new(dark ? .13f : .985f), 1, 6, 0, 0, 1, dark ? .26f : .4f, .32f); if (p.Kind != "weather") return (solid, null, dark ? 1 : 0); var r = !live ? Weather.Sample : City.From(p.Arg) is { } c ? Weather.Of(c) : null; bool day = r?.Day ?? true, grey = r?.Code is 3 or >= 45;
        return (solid, day ? grey ? (Look.C(0x6D8299), Look.C(0x94A6B5)) : (Look.C(0x2C7BD6), Look.C(0x78BDF2)) : grey ? (Look.C(0x1D2632), Look.C(0x3A4757)) : (Look.C(0x070E2B), Look.C(0x2E3E78)), 1);
    }

    public static void Draw(Surface s, Placed p, Pen k, float x, float y, bool live, Album pics = null)
    {
        var (w, h) = Sizes[p.Size];
        switch (p.Kind)
        {
            case "clock": Clock(p, k, x, y, live); break; case "world": World(p, k, x, y); break; case "calendar": Calendar(p, k, x, y); break; case "weather": Sky(s, p, k, x, y, w, live); break; case "music": Music(s, p, k, x, y, live); break;
            case "reminders": Todos(s, p, k, x, y, w, h, live); break; case "system": Load(s, p, k, x, y, live); break; case "photos": Photos(s, p, k, x, y, w, h, live, pics); break; case "battery": Power(k, x, y); break;
        }
    }
    /// What a widget says that first needs something from him.
    static bool Empty(Surface s, Pen k, float x, float y, float w, float h, string icon, string text, string button, bool live)
    {
        G.Sym(icon, x + w / 2, y + h / 2 - 34, 30, k.Soft); G.Text(text, x + w / 2, y + h / 2 - 2, 13, k.Ink, 600, 0, w - 20); float bw = G.Wide(button, 12.5f, 600) + 26, bx = x + (w - bw) / 2, by = y + h / 2 + 18; bool over = live && s.Over(bx, by, bw, 27); G.Box(bx, by, bw, 27, 13.5f, k.Fill(over ? 1.8f : 1.2f)); G.Text(button, x + w / 2, by + 13, 12.5f, k.Ink, 600, 0); return live && s.Click("fill", bx, by, bw, 27);
    }

    // ---- time ----
    static void Hands(float x, float y, float r, DateTime t, Color4 ink, float size, bool seconds)
    {
        void Hand(double turn, float len, float thick) { float a = (float)(turn * Math.Tau), sx = MathF.Sin(a), sy = -MathF.Cos(a), neck = r * .17f; G.Line(x, y, x + sx * neck, y + sy * neck, ink, thick * .42f); G.Line(x + sx * neck, y + sy * neck, x + sx * len, y + sy * len, ink, thick, true); }
        double sec = t.Second + (seconds ? t.Millisecond / 1000.0 : 0), min = t.Minute + sec / 60; Hand((t.Hour % 12 + min / 60) / 12, r * .50f, size); Hand(min / 60, r * .82f, size); G.Dot(x, y, size * .62f, ink); if (!seconds) return;
        float b = (float)(sec / 60 * Math.Tau), bx = MathF.Sin(b), by = -MathF.Cos(b); G.Line(x - bx * r * .17f, y - by * r * .17f, x + bx * r * .92f, y + by * r * .92f, orange, size * .30f, true); G.Dot(x, y, size * .52f, orange); G.Dot(x, y, size * .20f, Look.Gray(ink.R > .5f ? .1f : 1));
    }
    static void Clock(Placed p, Pen k, float x, float y, bool live)
    {
        var c = City.From(p.Arg); float cx = x + 82, cy = y + 82, r = 69; G.Dot(cx, cy, r, k.Fill(.75f)); for (int i = 0; i < 60; i++) { float a = i * MathF.Tau / 60, sx = MathF.Sin(a), sy = -MathF.Cos(a); bool five = i % 5 == 0; G.Line(cx + sx * (r - 3), cy + sy * (r - 3), cx + sx * (r - (five ? 8.5f : 6.5f)), cy + sy * (r - (five ? 8.5f : 6.5f)), five ? k.Ink : k.Soft.At(k.Soft.A * .55f), five ? 1.9f : 1, true); }
        for (int i = 1; i <= 12; i++) { float a = i * MathF.Tau / 12; G.Text(i.ToString(), cx + MathF.Sin(a) * (r - 19), cy - MathF.Cos(a) * (r - 19), 14, k.Ink, 600, 0); } if (c != null) G.Text(c.Name, cx, cy + 25, 9.5f, k.Soft, 600, 0, 70); Hands(cx, cy, r, live ? c?.Time ?? DateTime.Now : DateTime.Today.AddHours(10).AddMinutes(9).AddSeconds(32), k.Ink, 5.2f, !live || Board.Sweeping);
    }
    public static readonly string Cities = "New York|40.71|-74.01|America/New_York;London|51.51|-0.13|Europe/London;Tokyo|35.69|139.69|Asia/Tokyo;Sydney|-33.87|151.21|Australia/Sydney";
    static void World(Placed p, Pen k, float x, float y)
    {
        var l = City.List(p.Arg == "" ? Cities : p.Arg).Take(4).ToList(); var here = DateTime.Now; float cw = (344 - 20) / 4f; x += 10 + (4 - l.Count) * cw / 2;
        for (int i = 0; i < l.Count; i++)
        {
            var t = l[i].Time; float cx = x + cw * (i + .5f), cy = y + 54, r = 32; bool day = t.Hour is >= 6 and < 18; var ink = Look.Gray(day ? .08f : 1); G.Dot(cx, cy, r, day ? k.Dark ? Look.Gray(1, .94f) : Look.Gray(0, .085f) : Look.Gray(.06f, .82f)); for (int j = 0; j < 12; j++) { float a = j * MathF.Tau / 12, sx = MathF.Sin(a), sy = -MathF.Cos(a); G.Line(cx + sx * (r - 3), cy + sy * (r - 3), cx + sx * (r - 6.5f), cy + sy * (r - 6.5f), ink.At(j % 3 == 0 ? .95f : .45f), 1.3f, true); } Hands(cx, cy, r, t, ink, 3, false);
            double off = Math.Round((t - here).TotalHours * 4) / 4; int d = (t.Date - here.Date).Days; G.Text(l[i].Name, cx, y + 102, 12, k.Ink, 600, 0, cw - 4); G.Text(d == 0 ? "Today" : d > 0 ? "Tomorrow" : "Yesterday", cx, y + 119, 10.5f, k.Soft, 500, 0); G.Text((off < 0 ? "−" : "+") + Math.Abs(off).ToString("0.##", en) + (Math.Abs(off) == 1 ? "HR" : "HRS"), cx, y + 134, 10.5f, k.Soft, 500, 0);
        }
    }
    static void Calendar(Placed p, Pen k, float x, float y)
    {
        var t = DateTime.Today; if (p.Size > 0) { G.Text(t.ToString("dddd", en).ToUpperInvariant(), x + 18, y + 27, 11.5f, red, 700); G.Text(t.Day.ToString(), x + 17, y + 60, 47, k.Ink, 400); G.Text(t.ToString("MMMM", en), x + 18, y + 122, 14, k.Ink, 600); G.Text(t.Year.ToString(), x + 18, y + 140, 12.5f, k.Soft, 500); x += 172; }
        G.Text(t.ToString("MMMM", en).ToUpperInvariant(), x + 18, y + 22, 11, red, 700); var first = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek; int off = ((int)new DateTime(t.Year, t.Month, 1).DayOfWeek - (int)first + 7) % 7, days = DateTime.DaysInMonth(t.Year, t.Month), weeks = (off + days + 6) / 7; float cw = (164 - 24) / 7f, top = y + 56, step = weeks > 5 ? 17.4f : 20.5f;
        for (int i = 0; i < 7; i++) { var d = (DayOfWeek)(((int)first + i) % 7); G.Text(d.ToString()[..1], x + 12 + cw * (i + .5f), y + 39, 9.5f, d is DayOfWeek.Saturday or DayOfWeek.Sunday ? k.Soft : k.Ink, 600, 0); }
        for (int d = 1; d <= days; d++) { int c = (off + d - 1) % 7; float dx = x + 12 + cw * (c + .5f), dy = top + (off + d - 1) / 7 * step; bool now = d == t.Day; if (now) G.Dot(dx, dy, 9, red); G.Text(d.ToString(), dx, dy - .2f, 10.5f, now ? Look.Gray(1) : (DayOfWeek)(((int)first + c) % 7) is DayOfWeek.Saturday or DayOfWeek.Sunday ? k.Soft : k.Ink, now ? 700 : 600, 0); }
    }

    // ---- weather ----
    static void Sky(Surface s, Placed p, Pen k, float x, float y, float w, bool live)
    {
        var c = City.From(p.Arg); if (live && c == null) { if (Empty(s, k, x, y, w, Sizes[p.Size].h, "cloud_sun_fill", "Weather", "Choose City", live)) Board.PickCity(p); return; } var r = live ? Weather.Of(c) : Weather.Sample; string city = c?.Name ?? "Cupertino"; bool small = p.Size == 0; G.Text(city, x + 16, y + 26, small ? 14 : 15, k.Ink, 600, -1, small ? 132 : 190); if (r == null) { G.Text("--°", x + 14, y + 60, 42, k.Soft, 300); G.Text(Weather.Problem, x + 16, y + 142, 12, k.Soft, 500); return; }
        G.Text(Weather.Deg(r.Now), x + 14, y + 60, 42, k.Ink, 300); string say = Weather.Say(r.Code, r.Day), range = $"H:{Weather.Deg(r.High)}  L:{Weather.Deg(r.Low)}"; if (small) { Icon(r.Code, r.Day, x + 28, y + 103, 25, k); G.Text(say, x + 16, y + 126, 12.5f, k.Ink, 600, -1, 136); G.Text(range, x + 16, y + 143, 12.5f, k.Ink, 500); return; }
        Icon(r.Code, r.Day, x + w - 29, y + 28, 26, k); G.Text(say, x + w - 16, y + 52, 12.5f, k.Ink, 600, 1, 150); G.Text(range, x + w - 16, y + 69, 12.5f, k.Ink, 500, 1); float cw = (w - 20) / 6; string Hour(DateTime t) => Set.I.H24 ? t.ToString("HH", en) : t.ToString("htt", en);
        for (int i = 0; i < Math.Min(6, r.Hours.Count); i++) { var o = r.Hours[i]; float cx = x + 10 + cw * (i + .5f); G.Text(i == 0 ? "Now" : Hour(o.at), cx, y + 98, 11, k.Soft, 600, 0); Icon(o.code, o.day, cx, y + 119, 22, k); G.Text(Weather.Deg(o.t), cx + 1.5f, y + 142, 13, k.Ink, 600, 0); } if (p.Size == 1) return;
        float lo = r.Days.Min(d => d.low), hi = r.Days.Max(d => d.high), span = Math.Max(1, hi - lo); G.Box(x + 16, y + 163, w - 32, 1, 0, k.Line); for (int i = 0; i < Math.Min(5, r.Days.Count - 1); i++)
        {
            var d = r.Days[i + 1]; float ry = y + 182 + i * 33, bx = x + 172, bw = 104; G.Text(d.on.ToString("ddd", en), x + 16, ry, 14, k.Ink, 600); Icon(d.code, true, x + 94, ry, 21, k); G.Text(Weather.Deg(d.low), x + 158, ry, 13.5f, k.Soft, 600, 1); G.Box(bx, ry - 2.5f, bw, 5, 2.5f, k.Fill(1.1f)); float a = (d.low - lo) / span, b = (d.high - lo) / span; G.Fall(bx + bw * a, ry - 2.5f, Math.Max(5, bw * (b - a)), 5, 2.5f, Heat(d.low), Heat(d.high), true); G.Text(Weather.Deg(d.high), x + w - 16, ry, 13.5f, k.Ink, 600, 1);
        }
    }
    static Color4 Heat(float c) { (float t, uint c)[] l = [(-5, 0x5AC8FA), (10, 0x64D2FF), (18, 0x8FD66A), (25, 0xFFD60A), (32, 0xFF9F0A), (39, 0xFF453A)]; if (c <= l[0].t) return Look.C(l[0].c); for (int i = 1; i < l.Length; i++) if (c <= l[i].t) { var v = Vector3.Lerp(Look.Rgb(l[i - 1].c), Look.Rgb(l[i].c), (c - l[i - 1].t) / (l[i].t - l[i - 1].t)); return new(v.X, v.Y, v.Z, 1); } return Look.C(l[^1].c); }

    static readonly Vector2[] cloud = Cloud(); static Vector2[] Cloud()
    {
        (float x, float y, float r)[] c = [(-.25f, .075f, .165f), (-.03f, -.06f, .235f), (.245f, .06f, .18f)]; var l = new List<Vector2>(); const int n = 48; float x0 = -.415f, x1 = .425f;
        for (int i = 0; i <= n; i++) { float x = x0 + (x1 - x0) * (.5f - .5f * MathF.Cos(MathF.PI * i / n)); l.Add(new(x, c.Min(q => Math.Abs(x - q.x) <= q.r ? q.y - MathF.Sqrt(q.r * q.r - (x - q.x) * (x - q.x)) : 9))); }
        for (int i = n; i >= 0; i--) { float x = x0 + (x1 - x0) * (.5f - .5f * MathF.Cos(MathF.PI * i / n)); float y = .24f; if (x < c[0].x) y = c[0].y + MathF.Sqrt(Math.Max(0, c[0].r * c[0].r - (x - c[0].x) * (x - c[0].x))); if (x > c[2].x) y = c[2].y + MathF.Sqrt(Math.Max(0, c[2].r * c[2].r - (x - c[2].x) * (x - c[2].x))); l.Add(new(x, y)); }
        for (int i = 0; i < l.Count; i++) if (l[i].Y > 8) l[i] = new(l[i].X, .075f); return l.ToArray();
    }
    static void Put(Vector2[] shape, float x, float y, float s, Color4 c) { Span<Vector2> p = stackalloc Vector2[shape.Length]; for (int i = 0; i < p.Length; i++) p[i] = new(x + shape[i].X * s, y + shape[i].Y * s); G.Shape(p, c); }
    static void Sun(float x, float y, float s) { G.Dot(x, y, s * .22f, yellow); for (int i = 0; i < 8; i++) { float a = i * MathF.Tau / 8, sx = MathF.Sin(a), sy = MathF.Cos(a); G.Line(x + sx * s * .33f, y + sy * s * .33f, x + sx * s * .43f, y + sy * s * .43f, yellow, s * .075f, true); } }
    static void Moon(float x, float y, float s, Color4 c)
    {
        Span<Vector2> p = stackalloc Vector2[50]; float r = s * .34f, q = s * .29f, dx = s * .17f, dy = -s * .12f, d = MathF.Sqrt(dx * dx + dy * dy), way = MathF.Atan2(dy, dx), a = MathF.Acos((r * r + d * d - q * q) / (2 * r * d)), b = MathF.Acos((q * q + d * d - r * r) / (2 * q * d)); // the outer edge once around, then back along the bite that is missing
        for (int i = 0; i < 25; i++) { float t = way + a + (MathF.Tau - 2 * a) * i / 24, u = way + MathF.PI + b - 2 * b * i / 24; p[i] = new(x + MathF.Cos(t) * r, y + MathF.Sin(t) * r); p[25 + i] = new(x + dx + MathF.Cos(u) * q, y + dy + MathF.Sin(u) * q); } G.Shape(p, c);
    }
    /// The weather as a little picture, s units large.
    public static void Icon(int code, bool day, float x, float y, float s, Pen k)
    {
        var white = k.Dark ? Look.Gray(1) : Look.C(0x8E9BAA); var night = k.Dark ? Look.C(0xE8ECF5) : Look.C(0x6E7BA8); if (code == 0) { if (day) Sun(x, y, s * 1.12f); else Moon(x, y, s, night); return; } if (code is 1 or 2) { if (day) Sun(x + s * .17f, y - s * .15f, s * .82f); else Moon(x + s * .20f, y - s * .16f, s * .74f, night); Put(cloud, x - s * .06f, y + s * .13f, s * .92f, white); return; }
        if (code == 3) { Put(cloud, x + s * .13f, y - s * .10f, s * .70f, white.At(.55f)); Put(cloud, x - s * .03f, y + s * .08f, s * .98f, white); return; } float cy = y - s * .13f; Put(cloud, x, cy, s, white); float b = y + s * .21f, th = s * .075f;
        if (code is 45 or 48) { G.Line(x - s * .32f, b + s * .02f, x + s * .30f, b + s * .02f, white.At(.8f), th, true); G.Line(x - s * .22f, b + s * .16f, x + s * .36f, b + s * .16f, white.At(.55f), th, true); }
        else if (code is 71 or 73 or 75 or 77 or 85 or 86) { G.Dot(x - s * .22f, b + s * .05f, s * .055f, cyan); G.Dot(x, b + s * .14f, s * .055f, cyan); G.Dot(x + s * .22f, b + s * .05f, s * .055f, cyan); G.Dot(x - s * .12f, b + s * .24f, s * .045f, cyan); G.Dot(x + s * .13f, b + s * .24f, s * .045f, cyan); }
        else if (code >= 95) { Put([new(.07f, -.16f), new(-.13f, .13f), new(-.005f, .13f), new(-.05f, .34f), new(.16f, .04f), new(.03f, .04f)], x, b, s, yellow); G.Line(x - s * .25f, b, x - s * .31f, b + s * .17f, cyan, th, true); G.Line(x + s * .29f, b, x + s * .23f, b + s * .17f, cyan, th, true); }
        else { bool light = code is 51 or 53 or 55 or 56 or 80; int n = code is 65 or 82 ? 4 : 3; for (int i = 0; i < n; i++) { float dx = x + s * (.05f + (i - (n - 1) / 2f) * (n == 4 ? .17f : .21f)), l = light ? .10f : .19f; G.Line(dx, b + s * (i % 2 * .04f), dx - s * l * .35f, b + s * (l + i % 2 * .04f), cyan, th, true); } }
    }

    // ---- music ----
    static void Music(Surface s, Placed p, Pen k, float x, float y, bool live)
    {
        bool any = live ? Player.Any : true, on = live && Player.On; string title = live ? any ? Player.Title : "Not Playing" : "Song Title", by = live ? Player.By : "Artist"; var pic = live ? Player.Cover : null; float a = p.Size == 0 ? 74 : 132, ax = x + 16, ay = y + 16;
        if (pic?.Pic != null) G.Icon(pic, ax, ay, a, p.Size == 0 ? .16f : .11f, new(0), 0, 1); else if (any) { G.Fall(ax, ay, a, a, a * .14f, Look.C(0xFF5E7E), Look.C(0xB03BE8)); G.Sym("music_note_2", ax + a / 2, ay + a / 2, a * .5f, Look.Gray(1)); } else { G.Box(ax, ay, a, a, a * .14f, k.Fill()); G.Sym("music_note", ax + a / 2, ay + a / 2, a * .42f, k.Soft); }
        void Key(string id, string icon, float cx, float cy, float size, float r, Action act, bool plate, bool can) { can = can || !live; bool over = live && can && s.Over(cx - r, cy - r, 2 * r, 2 * r); if (live && s.Click(id, cx - r, cy - r, 2 * r, 2 * r) && can) act(); if (plate || over) G.Dot(cx, cy, r, k.Fill(over ? 1.6f : 1)); G.Sym(icon, cx, cy, size, can ? k.Ink : k.Soft.At(.35f)); } string play = on ? "pause_fill" : "play_fill";
        if (p.Size == 0) { if (any) Key("play", play, x + 130, y + 34, 16, 18, Player.Toggle, true, Player.Can); G.Text(title, x + 16, y + 112, 13.5f, any ? k.Ink : k.Soft, 600, -1, 134); G.Text(by, x + 16, y + 131, 12.5f, k.Soft, 500, -1, 134); return; }
        float mx = x + 166, mw = 344 - 166 - 16; G.Text(title, mx, y + 40, 15, any ? k.Ink : k.Soft, 600, -1, mw); G.Text(by, mx, y + 61, 13, k.Soft, 500, -1, mw); float c = mx + mw / 2 - 2, by0 = y + 116; Key("back", live && Player.Left == 2 ? "gobackward_10" : "backward_fill", c - 52, by0, 20, 21, Player.Previous, false, Player.Left > 0); Key("play", play, c, by0, 27, 24, Player.Toggle, false, Player.Can); Key("next", live && Player.Right == 2 ? "goforward_10" : "forward_fill", c + 52, by0, 20, 21, Player.Next, false, Player.Right > 0);
    }

    // ---- reminders ----
    static readonly Todo[] examples = [new() { Text = "Water the plants" }, new() { Text = "Call grandma" }, new() { Text = "Finish the video" }];
    static void Todos(Surface s, Placed p, Pen k, float x, float y, float w, float h, bool live)
    {
        IReadOnlyList<Todo> l = live ? Board.Todos : examples; int open = l.Count(t => t.Done == 0); void Plus(float cx, float cy) { bool over = live && s.Over(cx - 13, cy - 13, 26, 26); G.Dot(cx, cy, 12, k.Fill(over ? 1.8f : 1.1f)); G.Sym("plus", cx, cy, 13, k.Ink); if (live && s.Click("plus", cx - 13, cy - 13, 26, 26)) Board.Write(p); }
        float lx = x + 16, ly, lw; int fit; if (p.Size == 1) { G.Dot(x + 30, y + 31, 14, orange); G.Sym("list_bullet", x + 30, y + 31, 15, Look.Gray(1)); G.Text(open.ToString(), x + 16, y + 112, 27, k.Ink, 700); G.Text("Reminders", x + 16, y + 138, 12.5f, orange, 700); Plus(x + w - 27, y + 27); lx = x + 122; ly = y + 28; lw = w - 122 - 16; fit = 5; } else { G.Text(open.ToString(), x + 16, y + 31, 27, k.Ink, 700); Plus(x + w - 27, y + 29); G.Text("Reminders", x + 16, y + 57, 13, orange, 700); ly = y + 84; lw = w - 32; fit = p.Size == 0 ? 3 : 9; }
        float step = p.Size == 0 ? 25 : 27.5f, size = p.Size == 0 ? 12 : 13; if (l.Count == 0) G.Text(p.Size == 0 ? "All done" : "Nothing to do. Add something with +", lx, ly, size, k.Soft, 500, -1, lw - (p.Size == 1 ? 24 : 0));
        for (int i = 0; i < Math.Min(l.Count, fit); i++)
        {
            var t = l[i]; float ty = live ? s.Ease("todo" + t.Id, i * step, .34f, .9f) + ly : ly + i * step, d = live ? s.Ease("done" + t.Id, t.Done > 0 ? 1 : 0, .22f) : 0, tw = lw - 22 - (p.Size == 1 && i == 0 ? 26 : 0); G.Circle(lx + 7, ty, 7, d > .5f ? orange : k.Soft, 1.4f); if (d > .01f) G.Dot(lx + 7, ty, 4.6f * d, orange); G.Text(t.Text, lx + 22, ty - .3f, size, d > .5f ? k.Soft : k.Ink, 500, -1, tw); if (d > .02f) { float tl = Math.Min(G.Wide(t.Text, size, 500), tw); G.Line(lx + 22, ty + .5f, lx + 22 + tl * d, ty + .5f, k.Soft, 1); }
            if (live && s.Click("t" + t.Id, lx - 5, ty - 12, lw + 5 - (p.Size == 1 && i == 0 ? 26 : 0), 24)) Board.Check(t);
        }
        if (l.Count > fit && p.Size == 2) G.Text($"+{l.Count - fit} more", lx + 22, ly + fit * step - 4, 11.5f, k.Soft, 500);
    }

    // ---- the PC ----
    static void Load(Surface s, Placed p, Pen k, float x, float y, bool live)
    {
        (string name, string icon, float v, Color4 c)[] l = [("CPU", "speedometer", live ? Stats.Cpu : .34f, green), ("GPU", "gamecontroller_fill", live ? Stats.Gpu : .58f, purple), ("Memory", "rectangle_stack_fill", live ? Stats.Mem : .46f, orange), ("Disk", "tray_full_fill", live ? Stats.Disk : .71f, blue)];
        for (int i = 0; i < 4; i++)
        {
            var (name, icon, v, c) = l[i]; float n = live ? s.Ease("load" + i, v, .7f) : v; if (p.Size == 0) { float cx = x + 45 + i % 2 * 74, cy = y + 43 + i / 2 * 72; G.Circle(cx, cy, 23, c.At(.24f), 6); G.Arc(cx, cy, 23, 0, n, c, 6); G.Text(MathF.Round(v * 100).ToString("0", en), cx, cy, 13, k.Ink, 700, 0); G.Text(name, cx, cy + 35.5f, 10, k.Soft, 600, 0); }
            else { float cw = (344 - 20) / 4f, cx = x + 10 + cw * (i + .5f), cy = y + 58; G.Circle(cx, cy, 29, c.At(.24f), 7); G.Arc(cx, cy, 29, 0, n, c, 7); G.Sym(icon, cx, cy, 20, k.Ink); G.Text(MathF.Round(v * 100).ToString("0", en) + "%", cx, y + 114, 16, k.Ink, 600, 0); G.Text(name, cx, y + 134, 11.5f, k.Soft, 600, 0); }
        }
    }
    static void Power(Pen k, float x, float y)
    {
        float v = Battery.Full, cx = x + 82, cy = y + 70; var c = Battery.Charging || v > .2f ? green : red; G.Circle(cx, cy, 44, c.At(.24f), 9); G.Arc(cx, cy, 44, 0, v, c, 9); G.Text(MathF.Round(v * 100).ToString("0", en) + "%", cx + 1, cy + (Battery.Charging ? 5 : 0), 20, k.Ink, 700, 0); if (Battery.Charging) G.Sym("bolt_fill", cx, cy - 15, 13, k.Ink); int m = Battery.Left; G.Text(Battery.Charging ? "Charging" : Battery.Plugged ? "Plugged in" : m > 0 ? $"{m / 60}:{m % 60:00} left" : "Battery", cx, y + 138, 12, k.Soft, 600, 0);
    }

    // ---- pictures ----
    static Album example;
    static void Photos(Surface s, Placed p, Pen k, float x, float y, float w, float h, bool live, Album a)
    {
        if (!live) { example ??= new Album(Path.Combine(AppContext.BaseDirectory, "assets", "Sample.jpg"), () => Board.Touch("photos")); if (example.Pic != null) G.Photo(example.Pic, x, y, w, h, R); return; } if (p.Arg == "") { if (Empty(s, k, x, y, w, h, "photo_fill", "Photos", "Choose Photos", live)) Board.PickPhotos(p); return; }
        if (a?.Pic == null) { G.Text(a?.Lost == true ? "The picture is gone" : "", x + w / 2, y + h / 2, 12.5f, k.Soft, 500, 0, w - 20); return; } float t = s.Ease("pic" + a.Turn, 1, .7f, from: a.Old == null ? 1 : 0); if (a.Old != null && t < 1) G.Photo(a.Old, x, y, w, h, R); G.Photo(a.Pic, x, y, w, h, R, t); G.Ring(x, y, w, h, R, Look.Gray(1, .22f), 1); if (live && s.Click("photo", x, y, w, h)) a.Next();
    }
}
