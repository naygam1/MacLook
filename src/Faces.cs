using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vortice.Mathematics;
namespace MacLook;

/// More widgets: the record player, the memory as water, the year, the large glass clock, the countdown and the coloured player.
static partial class Face
{
    /// What a widget has to remember from one picture to the next.
    sealed class Mind { public float Spin, Level = -1, Last, Speed; public int X; public readonly float[] U = new float[44], V = new float[44]; public long Seen; public bool Calm = true; } static readonly ConditionalWeakTable<Placed, Mind> minds = new();
    static readonly Dictionary<string, Tex> parts = new(); static readonly HashSet<string> wanted = new();
    /// A picture that came with the app. It is read in the background; until then there is nothing.
    static Tex Part(string name) { if (parts.TryGetValue(name, out var t) || !wanted.Add(name)) return t; Task.Run(async () => { try { var (px, w, h) = await Photo.Read(Path.Combine(AppContext.BaseDirectory, "assets", name), 2000); App.Post(() => { parts[name] = G.Picture(px, w, h); foreach (var s in Surface.All) s.Dirty = true; }); } catch (Exception e) { App.Log(e); } }); return null; }

    // ---- the record player ----
    /// Measured on a card of 344: the middle of the record, its radius, and where the arm is fixed. The needle is 182 below that when the arm hangs down.
    const float DX = 146, DY = 152, DR = 127, AX = 297, AY = 62, AL = 182;
    /// How far the arm is turned when its needle is so far from the middle.
    static float Turned(float r) { float dx = AX - DX, dy = DY - AY, d = MathF.Sqrt(dx * dx + dy * dy); return MathF.Atan2(dx, dy) - MathF.Acos(Math.Clamp((d * d + AL * AL - r * r) / (2 * d * AL), -1, 1)); }
    static readonly float outer = Turned(DR - 9), inner = Turned(56);
    static void Deck(Surface s, Placed p, Pen k, float x, float y, float size, bool live)
    {
        float z = size / 344; var m = minds.GetOrCreateValue(p); bool any = !live || Player.Any, on = live && Player.On; float X(float v) => x + v * z; float Y(float v) => y + v * z; var art = live ? Player.Cover?.Pic : null; float cx = X(DX), cy = Y(DY), r = DR * z;
        float run = live ? s.Ease("spin", on ? 1 : 0, on ? 1.5f : 2.2f) : 0; if (live) { m.Spin = (m.Spin + run * 3.49f * s.Step) % MathF.Tau; if (on || run > .01f) s.Calm = true; } // 33 1/3 turns a minute
        G.Dot(cx, cy + 2.5f * z, r + 4.5f * z, Look.Gray(0, .30f)); G.Dot(cx, cy, r + 3.2f * z, Look.Gray(.74f)); G.Dot(cx, cy, r + 1.6f * z, Look.Gray(.30f)); if (Part(@"record\disc.jpg") is { } disc) G.Photo(disc, cx - r, cy - r, 2 * r, 2 * r, r); else G.Dot(cx, cy, r, Look.Gray(.06f));
        float lr = 45 * z; var tone = Look.C(any && live ? Player.Tone : Set.I.Accent); Span<Vector2> q = stackalloc Vector2[4]; if (art != null) { Corners(q, cx, cy, lr, lr, 2 * lr, 2 * lr, m.Spin); G.Pane(art.S, q, 2 * lr, 2 * lr, lr); G.Circle(cx, cy, lr - 7.5f * z, Look.Gray(0, .30f), 15 * z); } else { G.Dot(cx, cy, lr, tone); G.Circle(cx, cy, lr - 15 * z, Look.Gray(1, .30f), 1.2f * z); }
        if (size > 250) { string t = live ? any ? Player.Title : "Nothing playing" : "Side One", who = live ? any ? Player.By : "" : "The Examples"; G.Arch(t.ToUpperInvariant(), cx, cy, 35.5f * z, m.Spin, 7.6f * z, white, 700, false); G.Arch(who.ToUpperInvariant(), cx, cy, 35.5f * z, m.Spin + MathF.PI, 6.6f * z, white.At(.85f), 600, true); } G.Dot(cx, cy, 4.2f * z, Look.Gray(.86f)); G.Dot(cx, cy, 2.9f * z, Look.Gray(.42f)); G.Dot(cx - .8f * z, cy - .8f * z, 1.2f * z, Look.Gray(1, .8f));

        // the arm: at rest beside the record, otherwise as far in as the piece has gone. It can be put down anywhere, and the piece goes on from there
        float share = live ? Player.Long > TimeSpan.Zero ? (float)(Player.At / Player.Long) : .12f : .3f, goal = on || !live ? outer + (inner - outer) * share : 0, turn = live ? s.Ease("arm", goal, .95f, .92f) : goal; float tx = AX - AL * MathF.Sin(turn), ty = AY + AL * MathF.Cos(turn); if (live && any && s.Drag("!arm", X(tx - 22), Y(ty - 44), 44 * z, 62 * z))
        {
            float a = Math.Clamp(MathF.Atan2(AX - (s.MouseX - x) / z, (s.MouseY - y) / z - AY + 20), -.06f, inner + .03f); s.Put("arm", a); turn = a; if (s.Let) { float at = Math.Clamp((a - outer) / (inner - outer), 0, .995f); if (a > outer - .07f) { if (Player.Seeks && Math.Abs(at - share) > .015f) Player.Seek(at); if (!on) Player.Toggle(); } else if (on) Player.Toggle(); }
        }
        if (Part(@"record\foot.png") is { } foot) { G.Dot(X(AX), Y(AY + 3), 27 * z, Look.Gray(0, .22f)); Corners(q, X(AX), Y(AY), 32 * z, 32 * z, 64 * z, 64 * z, 0); G.Pane(foot.S, q, 64 * z, 64 * z); } G.Box(X(AX - 5), Y(AY + 104), 16 * z, 9 * z, 3 * z, Look.Gray(.62f)); G.Box(X(AX - 1), Y(AY + 101), 8 * z, 12 * z, 2.5f * z, Look.Gray(.16f));
        float lift = live ? s.Ease("lift0", s.Is("!arm") ? 1 : 0, .25f) : 0; if (Part(@"record\arm-shadow.png") is { } shade) { Corners(q, X(AX + 4 + 5 * lift), Y(AY + 6 + 7 * lift), 32 * z, 46 * z, 64 * z, 252 * z, turn); G.Pane(shade.S, q, 64 * z, 252 * z, 0, .42f - .12f * lift); }
        if (Part(@"record\arm.png") is { } arm) { Corners(q, X(AX), Y(AY), 32 * z, 46 * z, 64 * z, 252 * z, turn); G.Pane(arm.S, q, 64 * z, 252 * z); } float cs = MathF.Cos(turn), sn = MathF.Sin(turn); Vector2 On(float u, float v) => new(X(AX + u * cs - v * sn), Y(AY + u * sn + v * cs)); G.Shape([On(-2.8f, 173), On(9.2f, 175.4f), On(7.9f, 181.6f), On(-4.1f, 179.2f)], Look.Accent);

        float bx = X(35), by = Y(309), br = 18.5f * z, press = live ? s.Ease("deckp", s.Is("deck") ? 1 : 0, .12f) : 0; G.Dot(bx, by + 2 * z, br + 1.5f * z, Look.Gray(0, .28f)); if (Part(@"record\button.png") is { } knob) { float bs = 44 * z * (1 - .05f * press); Corners(q, bx, by, bs / 2, bs / 2, bs, bs, 0); G.Pane(knob.S, q, bs, bs); } if (live) s.Sym("decks", on ? "pause_fill" : "play_fill", bx, by, 15 * z, Look.Gray(.12f)); else G.Sym("play_fill", bx, by, 15 * z, Look.Gray(.12f)); if (live && s.Click("deck", bx - 24 * z, by - 24 * z, 48 * z, 48 * z) && Player.Can) Player.Toggle();
    }
    static readonly Color4 white = Look.Gray(1, .95f);
    /// The corners of a picture that is turned around a point of its own (ox, oy), which lies at cx, cy.
    static void Corners(Span<Vector2> q, float cx, float cy, float ox, float oy, float w, float h, float turn) { float c = MathF.Cos(turn), s = MathF.Sin(turn); Vector2 P(float u, float v) => new(cx + (u - ox) * c - (v - oy) * s, cy + (u - ox) * s + (v - oy) * c); q[0] = P(0, 0); q[1] = P(w, 0); q[2] = P(w, h); q[3] = P(0, h); }

    // ---- the memory, as water ----
    static void Water(Surface s, Placed p, Pen k, float x, float y, float w, float h, bool live)
    {
        var m = minds.GetOrCreateValue(p); float v = live ? Stats.Mem : .44f, all = live ? Stats.MemAll : 32, lv = live ? s.Ease("level", v, 1.1f, .8f) : v; int n = m.U.Length; float dt = live ? s.Step : 0, rest = 0;
        if (live)
        {
            if (m.Level >= 0 && MathF.Abs(v - m.Level) > .012f) for (int i = 0; i < n; i++) m.V[i] += (v - m.Level) * 900 * MathF.Sin(i * .35f); m.Level = v; if (m.Seen == 0) m.X = s.X; // a change makes waves
            float speed = (s.X - m.X) / s.Z / Math.Max(dt, .004f); m.X = s.X; float push = Math.Clamp(speed - m.Speed, -2600, 2600); m.Speed = speed; m.Seen = 1; if (MathF.Abs(push) > 1) for (int i = 0; i < n; i++) m.V[i] += push * ((i + .5f) / n - .5f) * .42f; // the card is pulled away under the water
            if (s.MouseX > x && s.MouseX < x + w && MathF.Abs(s.MouseY - (y + h * (1 - lv))) < 26 && MathF.Abs(s.MouseX - m.Last) > .5f) { int c = Math.Clamp((int)((s.MouseX - x) / w * n), 1, n - 2); m.V[c] += 26; m.V[c - 1] += 13; m.V[c + 1] += 13; } m.Last = s.MouseX;
            for (float left = Math.Min(dt, .034f); left > 0; left -= .002f) { for (int i = 0; i < n; i++) { float a = m.U[Math.Max(0, i - 1)], b = m.U[Math.Min(n - 1, i + 1)]; m.V[i] += ((a + b - 2 * m.U[i]) * 2900 - m.U[i] * 52) * .002f; m.V[i] *= .9968f; } for (int i = 0; i < n; i++) m.U[i] = Math.Clamp(m.U[i] + m.V[i] * .002f, -h * .34f, h * .34f); }
            for (int i = 0; i < n; i++) rest = Math.Max(rest, MathF.Abs(m.U[i]) + MathF.Abs(m.V[i]) * .03f); if (rest > .22f) s.Calm = true; else if (rest > 0) { Array.Clear(m.U); Array.Clear(m.V); }
        }
        float top = y + h * (1 - Math.Clamp(lv, .03f, .97f)); var c0 = Hot(v, Look.Accent); Span<Vector2> a1 = stackalloc Vector2[n + 2], a2 = stackalloc Vector2[n + 2]; for (int i = 0; i < n; i++) { float px = x + w * i / (n - 1), idle = live ? 0 : 5 * MathF.Sin(i * .14f + 1); a1[i] = new(px, top - m.U[i] + idle); a2[i] = new(px, top - m.U[Math.Max(0, i - 4)] * .8f - 3.5f + idle * .8f); } a1[n] = a2[n] = new(x + w, y + h); a1[n + 1] = a2[n + 1] = new(x, y + h);
        G.Mask(x, y, w, h, R); G.Shape(a2, Color4.Lerp(c0, Look.Gray(1), .34f).At(.62f)); G.Flood(a1, Color4.Lerp(c0, Look.Gray(1), .12f).At(.90f), Color4.Lerp(c0, Look.Gray(0), .30f).At(.94f), top, y + h); G.Unmask();
        G.Text("Memory", x + 17, y + 26, 13.5f, k.Ink, 600); string num = MathF.Round(v * 100).ToString("0", en); float big = h > 200 ? 62 : 43; G.Text(num, x + 15, y + 26 + big * .86f, big, k.Ink, 300); G.Text("%", x + 19 + G.Wide(num, big, 300), y + 26 + big * 1.0f, big * .52f, k.Ink, 400); G.Text($"{all * v:0.0} GB of {all:0} GB", x + 17, y + h - 20, 12.5f, lv > .17f ? white : k.Soft, 600);
    }
    static Color4 Hot(float v, Color4 cool) => v > .92f ? red : v > .82f ? orange : cool;

    // ---- the year ----
    static void Year(Placed p, Pen k, float x, float y, float w)
    {
        var t = DateTime.Today; int days = DateTime.IsLeapYear(t.Year) ? 366 : 365, now = t.DayOfYear, left = days - now; bool small = p.Size == 0; G.Text(t.Year.ToString(), x + 17, y + 26, 15, k.Ink, 700); G.Text(MathF.Floor((now - 1) * 100f / days).ToString("0", en) + " %", x + w - 17, y + 26, 15, k.Ink, 600, 1); int cols = small ? 21 : 37, rows = (days + cols - 1) / cols; float gw = w - 34, step = gw / cols, high = small ? 84 : 88, sy = Math.Min(step, high / rows), r = MathF.Min(step, sy) * .31f, gy = y + 47;
        for (int i = 0; i < days; i++) { float cx = x + 17 + (i % cols + .5f) * step, cy = gy + (i / cols + .5f) * sy; bool past = i + 1 < now; if (i + 1 == now) { G.Dot(cx, cy, r * 2.1f, Look.Accent.At(.35f)); G.Dot(cx, cy, r * 1.45f, Look.Accent); } else G.Dot(cx, cy, r, past ? k.Ink : k.Soft.At(k.Soft.A * .38f)); } G.Text(left == 0 ? "The last day" : left == 1 ? "1 day left" : left + " days left", x + 17, y + 146, 12, k.Soft, 600); if (!small) G.Text(t.ToString("MMMM d", en), x + w - 17, y + 146, 12, k.Soft, 600, 1);
    }

    // ---- the large clock of glass ----
    static void Big(Surface s, Placed p, Pen k, float x, float y, float w, float h, bool live) { var c = City.From(p.Arg); var t = live ? c?.Time ?? DateTime.Now : DateTime.Today.AddHours(9).AddMinutes(41); string day = t.ToString("dddd, MMMM d", en) + (c != null ? "  ·  " + c.Name : ""); G.Text(day, x + w / 2, y + 25, 17, Look.Gray(0, .22f), 600, 0, w); G.Text(day, x + w / 2, y + 24, 17, Look.Gray(1, .93f), 600, 0, w); G.GlassText(t.ToString(Set.I.H24 ? "HH:mm" : "h:mm", en), x + w / 2, y + 96, 118, live); }

    // ---- the countdown ----
    /// Arg = name, day and picture, with tabs between them.
    public static (string name, DateTime? day, string pic) Aim(Placed p) { var a = p.Arg.Split('\t'); return (a[0], a.Length > 1 && DateTime.TryParseExact(a[1], "yyyy-MM-dd", en, DateTimeStyles.None, out var d) ? d : null, a.Length > 2 ? a[2] : ""); }
    static void Count(Surface s, Placed p, Pen k, float x, float y, float w, float h, bool live, Album pics)
    {
        var (name, day, _) = Aim(p); if (live && day == null) { if (Empty(s, k, x, y, w, h, "calendar_badge_plus", "Countdown", "Choose a Day", live)) Board.Flip(p); return; } if (!live) { name = "Holidays"; day = DateTime.Today.AddDays(38); } var c = k; if (pics?.Pic != null) { G.Photo(pics.Pic, x, y, w, h, R, 1, 0, .4f); G.Fall(x, y, w, h, R, Look.Gray(0, .05f), Look.Gray(0, .62f)); c = new Pen(1); }
        int n = (day.Value - DateTime.Today).Days; string num = Math.Abs(n).ToString(), unit = n == 0 ? "" : Math.Abs(n) == 1 ? "day" : "days"; float low = y + h - 21; G.Text(day.Value.ToString("MMMM d, yyyy", en), x + 17, low, 11.5f, c.Soft, 600, -1, w - 30); if (n == 0) G.Text("Today", x + 16, low - 27, 30, c.Ink, 700); else { G.Text(num, x + 16, low - 28, 36, c.Ink, 700); G.Text(n < 0 ? unit + " ago" : unit, x + 21 + G.Wide(num, 36, 700), low - 22, 15, c.Ink, 600); } G.Text(name == "" ? "Countdown" : name, x + 17, low - 57, 13.5f, c.Ink, 600, -1, w - 30);
        if (live && !Board.Editing && s.Click("count", x, y, w, h)) Board.Flip(p);
    }

    // ---- the player, in the colours of the cover ----
    /// The card under it: the cover, so blurred that only its colours are left.
    public static void Mist(Surface s, float x, float y, float w, float h)
    {
        var (was, t) = s.Change("mist", Player.Turn.ToString(), .6f); void One(Art a, float on) { if (a?.Mist is { } q) G.Photo(q, x, y, w, h, R, on); } if (was != null) One(Player.Was, 1); One(Player.Cover, was == null ? 1 : t); G.Fall(x, y, w, h, R, Look.Gray(0, .10f), Look.Gray(0, .34f)); G.Ring(x, y, w, h, R, Look.Gray(1, .14f), 1);
    }
    public static bool Coloured(Placed p) => p.Kind == "music" && p.Style is -1 or 2 && Player.Any && Player.Cover?.Mist != null;
    static void Music(Surface s, Placed p, Pen k, float x, float y, float w, float h, bool live)
    {
        bool any = !live || Player.Any, on = !live || Player.On; if (live && Coloured(p)) k = new Pen(1); string title = live ? any ? Player.Title : "Not Playing" : "Song Title", by = live ? Player.By : "Artist"; float a = p.Size == 0 ? 78 : p.Size == 1 ? 124 : 176, ax = p.Size == 2 ? x + (w - a) / 2 : x + (p.Size == 0 ? 15 : 20), ay = y + (p.Size == 0 ? 15 : p.Size == 1 ? 20 : 24);
        void Bare() { if (any) { G.Fall(ax, ay, a, a, a * .14f, Look.C(0xFF5E7E), Look.C(0xB03BE8)); G.Sym("music_note_2", ax + a / 2, ay + a / 2, a * .5f, Look.Gray(1)); } else { G.Box(ax, ay, a, a, a * .14f, k.Fill()); G.Sym("music_note", ax + a / 2, ay + a / 2, a * .42f, k.Soft); } } if (live) s.Cover(ax, ay, a, p.Size == 0 ? .16f : .11f, true, Bare); else Bare();
        void Key(string id, string icon, float cx, float cy, float size, float r, Action act, bool plate, bool can) { can = can || !live; bool over = live && can && s.Over(cx - r, cy - r, 2 * r, 2 * r); if (live && s.Click(id, cx - r, cy - r, 2 * r, 2 * r) && can) act(); if (plate || over) G.Dot(cx, cy, r, k.Fill(over ? 1.6f : 1)); float press = live ? s.Ease(id + "p", s.Is(id) && can ? 1 : 0, .12f) : 0; s.Sym(id + "s", icon, cx, cy, size, can ? k.Ink : k.Soft.At(.35f), 1 - .12f * press); } string play = on && any ? "pause_fill" : "play_fill", back = live && Player.Left == 2 ? "gobackward_10" : "backward_fill", next = live && Player.Right == 2 ? "goforward_10" : "forward_fill";
        if (p.Size == 0) { if (any) Key("play", play, x + 129, y + 33, 15, 17.5f, Player.Toggle, true, Player.Can); s.Text("title", title, x + 16, y + 116, 13.5f, any ? k.Ink : k.Soft, 600, -1, 134); s.Text("by", by, x + 16, y + 135, 12.5f, k.Soft, 500, -1, 134); return; }
        void Line(float lx, float ly, float lw) // where it is, and how long it takes
        {
            bool known = !live || Player.Long > TimeSpan.Zero; var all = live ? Player.Long : TimeSpan.FromSeconds(242); float v = live ? known ? (float)(Player.At / all) : 0 : .42f; if (live && Player.Seeks && s.Drag("!seek", lx - 5, ly - 9, lw + 10, 18)) { v = Math.Clamp((s.MouseX - lx) / lw, 0, 1); if (s.Let) Player.Seek(v); } float th = live ? 4.5f + 3 * s.Ease("seekb", s.Is("!seek") || Player.Seeks && s.Over(lx, ly - 9, lw, 18) ? 1 : 0, .16f) : 4.5f; G.Box(lx, ly - th / 2, lw, th, th / 2, k.Fill(1.5f)); if (!known) return; G.Box(lx, ly - th / 2, Math.Max(th, lw * v), th, th / 2, k.Ink); G.Text(Player.Say(all * v), lx, ly + 13, 10.5f, k.Soft, 600); G.Text(Player.Say(all), lx + lw, ly + 13, 10.5f, k.Soft, 600, 1); if (live && on) App.After("song" + s.In, 500, () => s.Dirty = true);
        }
        if (p.Size == 1) { float mx = x + 160, mw = w - 160 - 18, c = mx + mw / 2; s.Text("title", title, mx, y + 35, 15, any ? k.Ink : k.Soft, 650, -1, mw); s.Text("by", by, mx, y + 55, 12.5f, k.Soft, 500, -1, mw); Line(mx, y + 78, mw); Key("back", back, c - 50, y + 126, 19, 20, Player.Previous, false, Player.Left > 0); Key("play", play, c, y + 126, 26, 23, Player.Toggle, false, Player.Can); Key("next", next, c + 50, y + 126, 19, 20, Player.Next, false, Player.Right > 0); return; }
        float mid = x + w / 2; s.Text("title", title, mid, y + 224, 17, any ? k.Ink : k.Soft, 650, 0, w - 44); s.Text("by", by + (live && Player.Album != "" && Player.Album != title ? " · " + Player.Album : ""), mid, y + 246, 13, k.Soft, 500, 0, w - 44); Line(x + 24, y + 268, w - 48); Key("back", back, mid - 66, y + 311, 23, 22, Player.Previous, false, Player.Left > 0); Key("play", play, mid, y + 311, 31, 25, Player.Toggle, false, Player.Can); Key("next", next, mid + 66, y + 311, 23, 22, Player.Next, false, Player.Right > 0);
    }
}
