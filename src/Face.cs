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
        bool dark = Look.Dark; if (style == 0) return (Look.Dock with { Tint = Look.Base(.06f), TintA = Look.Mix(.10f, .50f, Set.I.Glass), Bezel = 15, Bend = 30, Sharp = 0, Shadow = .30f }, null, -1); if (style == 1) return (Look.Panel with { Bezel = 13, Shadow = .32f }, null, dark ? 1 : 0);
        var solid = new Glass(Look.Base(dark ? .13f : .985f), 1, 6, 0, 0, 1, dark ? .26f : .4f, .32f); if (p.Kind != "weather") return (solid, null, dark ? 1 : 0); var r = !live ? Weather.Sample : City.From(p.Arg) is { } c ? Weather.Of(c) : null; bool day = r?.Day ?? true, grey = r?.Code is 3 or >= 45;
        return (solid, day ? grey ? (Look.C(0x6D8299), Look.C(0x94A6B5)) : (Look.C(0x2C7BD6), Look.C(0x78BDF2)) : grey ? (Look.C(0x1D2632), Look.C(0x3A4757)) : (Look.C(0x070E2B), Look.C(0x2E3E78)), 1);
    }

    public static void Draw(Surface s, Placed p, Pen k, float x, float y, bool live, Album pics = null)
    {
        var (w, h) = Sizes[p.Size];
        switch (p.Kind)
        {
            case "clock": Clock(p, k, x, y, live); break; case "world": World(p, k, x, y); break; case "calendar": Calendar(p, k, x, y); break; case "weather": Sky(s, p, k, x, y, w, live); break; case "music": Music(s, p, k, x, y, live); break;
            case "reminders": Todos(s, p, k, x, y, w, h, live); break; case "system": Load(s, p, k, x, y, live); break; case "photos": Photos(s, p, k, x, y, w, h, live, pics); break; case "battery": Power(k, x, y); break;
            case "notes": Note(s, p, k, x, y, w, h, live); break; case "timer": Timer(s, p, k, x, y, live); break; case "screentime": Spend(p, k, x, y, live); break; case "network": Traffic(s, p, k, x, y, w, live); break; case "storage": Drives(p, k, x, y, live); break;
        }
    }
    /// What a widget says that first needs something from him.
    static bool Empty(Surface s, Pen k, float x, float y, float w, float h, string icon, string text, string button, bool live)
    {
        G.Sym(icon, x + w / 2, y + h / 2 - 34, 30, k.Soft); G.Text(text, x + w / 2, y + h / 2 - 2, 13, k.Ink, 600, 0, w - 20); float bw = G.Wide(button, 12.5f, 600) + 26, bx = x + (w - bw) / 2, by = y + h / 2 + 18; bool over = live && s.Over(bx, by, bw, 27); G.Box(bx, by, bw, 27, 13.5f, k.Fill(over ? 1.8f : 1.2f)); G.Text(button, x + w / 2, by + 13, 12.5f, k.Ink, 600, 0); return live && s.Click("fill", bx, by, bw, 27);
    }

    public static Color4 Gold(bool dark) => dark ? yellow : Look.C(0x8F6900);

    // ---- time ----
    /// Numbers that stay where they are while they change.
    static void Digits(string t, float x, float y, float size, Color4 c, int weight) { float d = G.Wide("0", size, weight), n = G.Wide(":", size, weight) + size * .06f; x -= t.Sum(ch => ch == ':' ? n : d) / 2; foreach (var ch in t) { float w = ch == ':' ? n : d; G.Text(ch.ToString(), x + w / 2, ch == ':' ? y - size * .05f : y, size, c, weight, 0); x += w; } }
    static void Hands(float x, float y, float r, DateTime t, Color4 ink, float size, bool seconds)
    {
        void Hand(double turn, float len, float thick) { float a = (float)(turn * Math.Tau), sx = MathF.Sin(a), sy = -MathF.Cos(a), neck = r * .17f; G.Line(x, y, x + sx * neck, y + sy * neck, ink, thick * .42f); G.Line(x + sx * neck, y + sy * neck, x + sx * len, y + sy * len, ink, thick, true); }
        double sec = t.Second + (seconds ? t.Millisecond / 1000.0 : 0), min = t.Minute + sec / 60; Hand((t.Hour % 12 + min / 60) / 12, r * .50f, size); Hand(min / 60, r * .82f, size); G.Dot(x, y, size * .62f, ink); if (!seconds) return;
        float b = (float)(sec / 60 * Math.Tau), bx = MathF.Sin(b), by = -MathF.Cos(b); G.Line(x - bx * r * .17f, y - by * r * .17f, x + bx * r * .92f, y + by * r * .92f, orange, size * .30f, true); G.Dot(x, y, size * .52f, orange); G.Dot(x, y, size * .20f, Look.Gray(ink.R > .5f ? .1f : 1));
    }
    static void Clock(Placed p, Pen k, float x, float y, bool live)
    {
        var c = City.From(p.Arg); if (p.Size > 0) { var t = live ? c?.Time ?? DateTime.Now : DateTime.Today.AddHours(10).AddMinutes(9); G.Text(t.ToString(Set.I.H24 ? "HH:mm" : "h:mm", en), x + 172, y + 71, 88, k.Ink, 300, 0); G.Text(t.ToString("dddd, MMMM d", en) + (c != null ? "  ·  " + c.Name : ""), x + 172, y + 133, 15, k.Soft, 600, 0, 312); return; }
        float cx = x + 82, cy = y + 82, r = 69; G.Dot(cx, cy, r, k.Fill(.75f)); for (int i = 0; i < 60; i++) { float a = i * MathF.Tau / 60, sx = MathF.Sin(a), sy = -MathF.Cos(a); bool five = i % 5 == 0; G.Line(cx + sx * (r - 3), cy + sy * (r - 3), cx + sx * (r - (five ? 8.5f : 6.5f)), cy + sy * (r - (five ? 8.5f : 6.5f)), five ? k.Ink : k.Soft.At(k.Soft.A * .55f), five ? 1.9f : 1, true); }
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
        bool any = live ? Player.Any : true, on = live && Player.On; string title = live ? any ? Player.Title : "Not Playing" : "Song Title", by = live ? Player.By : "Artist"; float a = p.Size == 0 ? 74 : 132, ax = x + 16, ay = y + 16;
        void Bare() { if (any) { G.Fall(ax, ay, a, a, a * .14f, Look.C(0xFF5E7E), Look.C(0xB03BE8)); G.Sym("music_note_2", ax + a / 2, ay + a / 2, a * .5f, Look.Gray(1)); } else { G.Box(ax, ay, a, a, a * .14f, k.Fill()); G.Sym("music_note", ax + a / 2, ay + a / 2, a * .42f, k.Soft); } } if (live) s.Cover(ax, ay, a, p.Size == 0 ? .16f : .11f, true, Bare); else Bare();
        void Key(string id, string icon, float cx, float cy, float size, float r, Action act, bool plate, bool can) { can = can || !live; bool over = live && can && s.Over(cx - r, cy - r, 2 * r, 2 * r); if (live && s.Click(id, cx - r, cy - r, 2 * r, 2 * r) && can) act(); if (plate || over) G.Dot(cx, cy, r, k.Fill(over ? 1.6f : 1)); s.Sym(id + "s", icon, cx, cy, size, can ? k.Ink : k.Soft.At(.35f)); } string play = on ? "pause_fill" : "play_fill";
        if (p.Size == 0) { if (any) Key("play", play, x + 130, y + 34, 16, 18, Player.Toggle, true, Player.Can); s.Text("title", title, x + 16, y + 112, 13.5f, any ? k.Ink : k.Soft, 600, -1, 134); s.Text("by", by, x + 16, y + 131, 12.5f, k.Soft, 500, -1, 134); return; }
        float mx = x + 166, mw = 344 - 166 - 16; s.Text("title", title, mx, y + 40, 15, any ? k.Ink : k.Soft, 600, -1, mw); s.Text("by", by, mx, y + 61, 13, k.Soft, 500, -1, mw); float c = mx + mw / 2 - 2, by0 = y + 116; Key("back", live && Player.Left == 2 ? "gobackward_10" : "backward_fill", c - 52, by0, 20, 21, Player.Previous, false, Player.Left > 0); Key("play", play, c, by0, 27, 24, Player.Toggle, false, Player.Can); Key("next", live && Player.Right == 2 ? "goforward_10" : "forward_fill", c + 52, by0, 20, 21, Player.Next, false, Player.Right > 0);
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
            var (name, icon, v, c) = l[i]; float n = live ? s.Ease("load" + i, MathF.Round(v * 100) / 100, .4f) : v; if (p.Size == 0) { float cx = x + 45 + i % 2 * 74, cy = y + 43 + i / 2 * 72; G.Circle(cx, cy, 23, c.At(.24f), 6); G.Arc(cx, cy, 23, 0, n, c, 6); G.Text(MathF.Round(v * 100).ToString("0", en), cx, cy, 13, k.Ink, 700, 0); G.Text(name, cx, cy + 35.5f, 10, k.Soft, 600, 0); }
            else { float cw = (344 - 20) / 4f, cx = x + 10 + cw * (i + .5f), cy = y + 58; G.Circle(cx, cy, 29, c.At(.24f), 7); G.Arc(cx, cy, 29, 0, n, c, 7); G.Sym(icon, cx, cy, 20, k.Ink); G.Text(MathF.Round(v * 100).ToString("0", en) + "%", cx, y + 114, 16, k.Ink, 600, 0); G.Text(name, cx, y + 134, 11.5f, k.Soft, 600, 0); }
        }
    }
    static void Power(Pen k, float x, float y)
    {
        float v = Battery.Full, cx = x + 82, cy = y + 70; var c = Battery.Charging || v > .2f ? green : red; G.Circle(cx, cy, 44, c.At(.24f), 9); G.Arc(cx, cy, 44, 0, v, c, 9); G.Text(MathF.Round(v * 100).ToString("0", en) + "%", cx + 1, cy + (Battery.Charging ? 5 : 0), 20, k.Ink, 700, 0); if (Battery.Charging) G.Sym("bolt_fill", cx, cy - 15, 13, k.Ink); int m = Battery.Left; G.Text(Battery.Charging ? "Charging" : Battery.Plugged ? "Plugged in" : m > 0 ? $"{m / 60}:{m % 60:00} left" : "Battery", cx, y + 138, 12, k.Soft, 600, 0);
    }

    // ---- notes ----
    /// A text that needs more lines than there are ends with three dots.
    public static string Cut(string t, float size, float w, int rows)
    {
        t = t.TrimEnd(); bool Fits(string s) { using var l = G.Page(s, size, w); return l.Metrics.LineCount <= rows; } if (Fits(t)) return t;
        int a = 0, b = t.Length; while (b - a > 1) { int m = (a + b) / 2; if (Fits(t[..m].TrimEnd() + "…")) a = m; else b = m; }
        if (a > 0 && char.IsHighSurrogate(t[a - 1])) a--; return t[..a].TrimEnd() + "…";
    }
    static void Note(Surface s, Placed p, Pen k, float x, float y, float w, float h, bool live)
    {
        string t = live ? p.Arg : "Weekend\nFilm the sunset at the beach\nTry the new ramen place\nCall grandma"; var gold = Gold(k.Dark); G.Sym("square_pencil", x + 24, y + 25, 15, gold); G.Text("Notes", x + 37, y + 25.5f, 13, gold, 700);
        if (t.Trim() == "") G.Text("Click to write", x + 17, y + 54, 13, k.Soft, 500); else { float size = h > 200 ? 14.5f : 13; using var l = G.Page(Cut(t, size, w - 34, (int)((h - 54) / size / G.Spread)), size, w - 34); G.Page(l, x + 17, y + 44, k.Ink); } if (live && !Board.Editing && s.Click("note", x, y, w, h)) Board.Open(p);
    }

    // ---- timer ----
    static void Timer(Surface s, Placed p, Pen k, float x, float y, bool live)
    {
        var e = live ? Egg.Of(p) : new Egg.State(300, 0, 192_000); long left = e.Now; float cx = x + 82, cy = y + 61, r = 45, part = Math.Clamp(left / (e.Length * 1000f), 0, 1); if (live) { part = s.Ease("part", part, .22f); if (e.Runs) App.After("face" + s.In, (int)(left % 1000) + 10, () => s.Dirty = true); } G.Circle(cx, cy, r, orange.At(.24f), 7); if (part > .002f) G.Arc(cx, cy, r, 1 - part, 1, orange, 7);
        if (e.Done) { if (live && Bell.Rings) { G.Dot(cx, cy, r - 3.5f, orange.At(.30f + .22f * MathF.Sin(Environment.TickCount64 % 100_000 / 150f))); s.Busy = true; } G.Text("Done", cx, cy, 20, k.Ink, 700, 0); G.Text("Click to reset", cx, y + 136, 12.5f, k.Soft, 600, 0); if (live && s.Click("done", x, y, 164, 164)) App.Post(Egg.Hush); return; }
        int n = (int)((left + 999) / 1000); Digits(n >= 3600 ? $"{n / 3600}:{n / 60 % 60:00}:{n % 60:00}" : $"{n / 60}:{n % 60:00}", cx, cy, n >= 3600 ? 18 : 24, k.Ink, 600);
        void Key(string id, string icon, float dx, float size, float kr, bool main, Action act) { float bx = cx + dx, by = y + 137; bool over = live && s.Over(bx - kr, by - kr, 2 * kr, 2 * kr); G.Dot(bx, by, kr, main ? orange.At(over ? .85f : 1) : k.Fill(over ? 1.8f : 1.1f)); s.Sym(id + "s", icon, bx, by, size, main ? Look.Gray(1) : k.Ink); if (live && s.Click(id, bx - kr, by - kr, 2 * kr, 2 * kr)) act(); }
        Key("less", e.Fresh ? "minus" : "arrow_counterclockwise", -46, 14, 14, false, () => { if (e.Fresh) Egg.More(p, -1); else Egg.Set(p, e.Length); }); Key("go", e.Runs ? "pause_fill" : "play_fill", 0, 17, 17, true, () => Egg.Go(p)); Key("more", "plus", 46, 14, 14, false, () => Egg.More(p, 1));
    }

    // ---- screen time ----
    static readonly Spent.Day day = new() { Hours = [0, 0, 0, 0, 0, 0, 0, 300, 1500, 2700, 3300, 2400, 900, 1800, 3400, 3000, 2100, 1200, 600, 0, 0, 0, 0, 0], Apps = new() { ["Finder"] = new() { S = 9300 }, ["Calendar"] = new() { S = 7200 }, ["Notes"] = new() { S = 3900 } } };
    static void Spend(Placed p, Pen k, float x, float y, bool live)
    {
        var d = live ? Spent.Today : day; string Say(int t) => t < 3600 ? $"{t / 60}m" : $"{t / 3600}h {t / 60 % 60}m"; G.Sym("hourglass", x + 23, y + 25, 14, k.Dark ? cyan : blue); G.Text("Screen Time", x + 34, y + 25.5f, 13, k.Soft, 600); G.Text(Say(d.Hours.Sum()), x + 16, y + 57, 30, k.Ink, 600); float cw = 132 / 24f, low = y + 133;
        for (int i = 0; i < 24; i++) { float h = Math.Clamp(46 * d.Hours[i] / 3600f, 3.6f, 46); if (d.Hours[i] > 0) G.Fall(x + 16 + i * cw, low - h, 3.8f, h, 1.9f, cyan, blue); else G.Box(x + 16 + i * cw, low - h, 3.8f, h, 1.9f, k.Fill(1.2f)); } foreach (int i in (int[])[0, 6, 12, 18]) G.Text(Set.I.H24 ? i.ToString() : DateTime.Today.AddHours(i).ToString("h tt", en), x + 16 + i * cw, y + 145, 9.5f, k.Soft, 600); if (p.Size == 0) return;
        var l = d.Apps.OrderByDescending(a => a.Value.S).Take(3).ToList(); float ax = x + 176; if (l.Count == 0) G.Text("Counts from now on", ax, y + 82, 12.5f, k.Soft, 500, -1, 152);
        for (int i = 0; i < l.Count; i++)
        {
            var (name, u) = l[i]; float ry = y + 34 + i * 48; u.Pic ??= Dock.Picture(new Item { Name = name, Launch = u.From, Exe = u.From }); if (u.Pic?.Pic != null) G.Icon(u.Pic, ax, ry - 16, 32, .225f, new(0), 0, 1); else G.Box(ax + 2, ry - 14, 28, 28, 7, k.Fill());
            G.Text(name, ax + 41, ry - 8, 12.5f, k.Ink, 600, -1, 111); float bw = Math.Max(4, 62f * u.S / l[0].Value.S); G.Box(ax + 41, ry + 5.5f, bw, 5, 2.5f, blue); G.Text(Say(u.S), ax + 41 + bw + 6, ry + 8, 11, k.Soft, 600);
        }
    }

    // ---- network ----
    static readonly List<(float down, float up)> flow = Enumerable.Range(0, 40).Select(i => (6.2e6f + 5e6f * MathF.Sin(i / 4f) + 1.6e6f * MathF.Sin(i * 1.7f), 1.6e6f + .9e6f * MathF.Sin(i / 3f + 1))).ToList();
    static void Traffic(Surface s, Placed p, Pen k, float x, float y, float w, bool live)
    {
        var l = live ? Stats.Net : flow; bool on = !live || Stats.Online, small = p.Size == 0; var now = on && l.Count > 0 ? l[^1] : default; float top = 100_000, low = y + 148, high = y + (small ? 84 : 62), gx = x + 16, gw = w - 32; foreach (var (a, b) in l) top = Math.Max(top, Math.Max(a, b)); float ten = MathF.Pow(10, MathF.Floor(MathF.Log10(top))); top = ten * (top <= ten ? 1 : top <= 2 * ten ? 2 : top <= 5 * ten ? 5 : 10); if (live) top = MathF.Exp(s.Ease("top", MathF.Log(top), .4f));
        void Row(string icon, Color4 c, float v, float rx, float ry) { var (n, u) = v < 1e6f ? ((v / 1e3f).ToString("0", en), "KB/s") : ((v / 1e6f).ToString(v < 1e8f ? "0.0" : "0", en), "MB/s"); if (!on) (n, u) = ("–", ""); G.Dot(rx + 10, ry, 10, c); G.Sym(icon, rx + 10, ry, 12, Look.Gray(1)); G.Text(n, rx + 27, ry, 20, k.Ink, 700); G.Text(u, rx + 32 + G.Wide(n, 20, 700), ry + 2.5f, 11, k.Soft, 600); }
        Row("arrow_down", blue, now.down, gx, y + 28); Row("arrow_up", purple, now.up, small ? gx : x + 172, y + (small ? 57 : 28)); G.Box(gx, low, gw, 1, 0, k.Line); if (!on) { G.Text("No internet", x + w / 2, (low + high) / 2, 12.5f, k.Soft, 600, 0); return; } if (l.Count < 3) return;
        Span<Vector2> d = stackalloc Vector2[l.Count], u = stackalloc Vector2[l.Count]; for (int i = 0; i < l.Count; i++) { var (a, b, c) = (l[Math.Max(0, i - 1)], l[i], l[Math.Min(l.Count - 1, i + 1)]); float px = gx + gw * (i + 40 - l.Count) / 39f; d[i] = new(px, low - (low - high) * Math.Min(1, (a.down + 2 * b.down + c.down) / 4 / top)); u[i] = new(px, low - (low - high) * Math.Min(1, (a.up + 2 * b.up + c.up) / 4 / top)); }
        G.Curve(d, blue.At(.26f), 0, low); G.Curve(d, blue, 2); G.Curve(u, purple, 2);
    }

    // ---- drives ----
    static readonly List<(string name, long free, long all)> drives = [("Windows (C:)", 212L << 30, 476L << 30), ("Games (D:)", 1200L << 30, 1863L << 30), ("Backup (E:)", 60L << 30, 931L << 30)];
    static void Drives(Placed p, Pen k, float x, float y, bool live)
    {
        var l = live ? Stats.Drives : drives; if (l.Count == 0) return; string Say(long b) => b >= 1000L << 30 ? (b / (double)(1L << 40)).ToString("0.0#", en) + " TB" : (b >> 30) + " GB"; Color4 Full(float v) => v > .9f ? red : blue;
        if (p.Size == 0) { var (_, free, all) = l[0]; float v = 1 - free / (float)all, cx = x + 82, cy = y + 58; var c = Full(v); G.Circle(cx, cy, 38, c.At(.24f), 8); G.Arc(cx, cy, 38, 0, v, c, 8); G.Text(MathF.Round(v * 100).ToString("0", en) + "%", cx + 1, cy, 18, k.Ink, 700, 0); G.Text(Say(free) + " free", cx, y + 121, 14, k.Ink, 600, 0); G.Text("of " + Say(all), cx, y + 140, 11.5f, k.Soft, 500, 0); return; }
        int n = Math.Min(l.Count, 4); float step = n > 3 ? 35 : 45, ry = y + 82 - (n - 1) * step / 2; for (int i = 0; i < n; i++, ry += step) { var (name, free, all) = l[i]; float v = 1 - free / (float)all; string say = Say(free) + " free"; G.Text(name, x + 17, ry - 8, 13.5f, k.Ink, 600, -1, 300 - G.Wide(say, 12.5f, 600)); G.Text(say, x + 327, ry - 8, 12.5f, k.Soft, 600, 1); G.Box(x + 17, ry + 4, 310, 7, 3.5f, k.Fill(1.2f)); G.Box(x + 17, ry + 4, Math.Max(7, 310 * v), 7, 3.5f, Full(v)); }
    }

    // ---- pictures ----
    static Album example;
    static void Photos(Surface s, Placed p, Pen k, float x, float y, float w, float h, bool live, Album a)
    {
        if (!live) { example ??= new Album(Path.Combine(AppContext.BaseDirectory, "assets", "Sample.jpg"), () => Board.Touch("photos")); if (example.Pic != null) G.Photo(example.Pic, x, y, w, h, R); return; } if (p.Arg == "") { if (Empty(s, k, x, y, w, h, "photo_fill", "Photos", "Choose Photos", live)) Board.PickPhotos(p); return; }
        if (a?.Pic == null) { G.Text(a?.Lost == true ? "The picture is gone" : "", x + w / 2, y + h / 2, 12.5f, k.Soft, 500, 0, w - 20); return; } float t = s.Ease("pic" + a.Turn, 1, .7f, from: a.Old == null ? 1 : 0); if (a.Old != null && t < 1) G.Photo(a.Old, x, y, w, h, R); G.Photo(a.Pic, x, y, w, h, R, t); G.Ring(x, y, w, h, R, Look.Gray(1, .22f), 1); if (live && s.Click("photo", x, y, w, h)) a.Next();
    }
}
