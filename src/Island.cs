using System.Numerics;
using Vortice.Mathematics;
namespace MacLook;

/// The island at the top of the main screen: what is playing, a timer, a recording, a file that has arrived. It is only there while there is something to say, and grows when the mouse comes.
sealed class Island : Surface
{
    /// The later ones push the earlier ones aside; the second one waits as a small dot beside it.
    public enum Kind { None, Night, Music, Timer, Film, Power, File, Note, Ring }
    /// Something that happened. It is shown once, for a few seconds. Act = what a click on it does.
    public sealed class News { public Kind K; public string Title = "", Text = ""; public Art Icon; public Tex Pic; public float Share; public int Stay = 5500; public Action Act, Show; public long Since; }

    const int Wd = 660, Hg = 320; const float Mid = Wd / 2f; static Island one; static News cur; static readonly Queue<News> next = new(); static bool played; static long silent; readonly Mon mon; Kind now, side, want; bool open; long over0, left0, drawn; float level, clear, says; string pose = ""; (float x, float w) bubble;
    static readonly Color4 white = Look.Gray(1, .96f), soft = Look.Gray(1, .60f), orange = Look.C(0xFF9F0A), red = Look.C(0xFF453A), green = Look.C(0x30D158), blue = Look.C(0x0A84FF);

    public static void Make(Mon m) { if (Set.I.Isle < 2) one = new Island(m); }
    public static Island At => one;
    public Island(Mon m) : base(m, (m.Wd - Wd) / 2, 0, Wd, Hg, true, title: "Island") { mon = m; one = this; Zone(Mid, 0, Mid, 0); }
    public override void Destroy() { base.Destroy(); if (one == this) one = null; }
    public override bool Live => Scene != null && (clear > .01f || open); public override float Sigma => 11;
    RECT glass; public override RECT GlassZone => glass;

    // ---- what there is ----
    static Placed Egg0() => Board.Of("timer").Where(p => Egg.Of(p).Runs).MinBy(p => Egg.Of(p).Now);
    static bool Has(Kind k) => k switch
    {
        Kind.Ring => Set.I.IsleTimer && Bell.Rings, Kind.Note or Kind.File or Kind.Power => cur?.K == k, Kind.Film => Set.I.IsleFilm && Film.On, Kind.Timer => Set.I.IsleTimer && Egg0() != null,
        Kind.Music => Set.I.IsleMusic && Player.Any && Player.Can && (Player.On || Environment.TickCount64 - silent < 6000 || one is { open: true, now: Kind.Music }), Kind.Night => Night.Here, _ => false
    };
    /// Takes the ringing of a timer upon itself. False = there is no island, or nobody would see it.
    public static bool Rings() { if (one == null || !Set.I.IsleTimer || Shell.Full(one.mon.R)) return false; Check(); return true; }
    public static void Tell(News n) { if (one == null || next.Count > 4) { n.Pic?.Dispose(); return; } next.Enqueue(n); Advance(); }
    static void Advance()
    {
        if (cur == null && next.TryDequeue(out cur)) { cur.Since = Environment.TickCount64; App.After("isle-news", cur.Stay, Over); } Check();
        void Over() { if (one is { open: true } i && i.MX > -9000) { App.After("isle-news", 1200, Over); return; } cur?.Pic?.Dispose(); cur = null; Advance(); } // while the mouse is on it, it stays
    }
    /// Something has changed: shows itself, or goes.
    public static void Check()
    {
        if (played != Player.On) { played = Player.On; if (!played) silent = Environment.TickCount64; } if (one is not { } i) return; i.Choose(); bool any = i.now != Kind.None && !Shell.Full(i.mon.R); if (any && !i.Visible) { i.Kick("seen", 0); i.Kick("w", 46); i.Kick("h", i.H0); i.clear = 0; i.Show(true); i.Layer(-1); } else if (i.Visible && Shell.Full(i.mon.R)) i.Show(false); i.Dirty = true;
    }
    static int turn; public static void Tick() { if (one == null) return; if (++turn % 12 == 0 && Set.I.IsleMusic && !Shell.Gaming) Player.Look(); Night.Look(); if (Battery.Here && Battery.Plugged != plugged) { if (plugged != null) Tell(new() { K = Kind.Power, Stay = 3500 }); plugged = Battery.Plugged; } Check(); } static bool? plugged;
    void Choose()
    {
        now = side = Kind.None; if (want != Kind.None && !Has(want)) want = Kind.None; for (var k = Kind.Ring; k > Kind.None; k--) { if (!Has(k)) continue; if (now == Kind.None) now = k; else if (side == Kind.None && k != Kind.Night) side = k; } if (want != Kind.None && want != now && now < Kind.Power) (now, side) = (want, now);
    }
    float H0 => Math.Clamp(Set.I.BarSize - 4, 24, 36);

    // ---- drawing ----
    protected override void Draw()
    {
        long t = Environment.TickCount64; drawn = t; Choose(); bool hang = Set.I.Isle == 1, inside = MX > -9000, shown = now != Kind.None; float h0 = H0, top = hang ? 0 : 2, past = hang ? 16 : 0;
        // it opens when the mouse stays for a moment, and closes a moment after it has gone
        if (inside) { left0 = 0; if (over0 == 0) over0 = t; } else { over0 = 0; if (left0 == 0) left0 = t; } if (Down) Pop.Down(); bool self = now == Kind.Ring || now is Kind.File or Kind.Note && cur != null && t - cur.Since < cur.Stay - 1600, can = now is not (Kind.None or Kind.Power or Kind.Night);
        bool was = open; open = can && (self || Held || inside && (t - over0 > 110 || was || Down) || was && !inside && t - left0 < 280); if (!open && !inside && t - left0 > 1500) want = Kind.None; if (open != inside && !self || was != open) App.After("isle", 120, () => Dirty = true);
        if (inside && !open && bubble.w > 0 && MX >= bubble.x && side != Kind.None && t - over0 > 110) { want = side; Dirty = true; }

        string title = now == Kind.Music ? Player.Title : ""; bool tell = now == Kind.Music && t - Player.Since < 7000 && Player.On && title != ""; if (tell) App.After("isle-title", (int)(7050 - (t - Player.Since)), () => Dirty = true); says = Ease("says", tell ? 1 : 0, tell ? .30f : .16f); float tw = tell ? Math.Min(G.Wide(title, 12.5f, 600), 210) + 20 : 0;
        (float w, float h) to = open ? now switch { Kind.Music => (368, 146), Kind.Timer => (300, 88), Kind.Film => (290, 76), Kind.File => (340, 118), Kind.Note => (372, 84), _ => (318, 84) } : now switch { Kind.Music => (h0 * 2 + 34 + tw, h0), Kind.Timer => (G.Wide(Left(), 12.5f, 600) + h0 + 34, h0), Kind.Film => (G.Wide(Film.Time, 12.5f, 600) + h0 + 20, h0), Kind.Power => (172, h0), Kind.File or Kind.Note => (h0 * 2 + 30, h0), Kind.Night => (h0 * 2 + 6, h0), _ => (46, h0) };
        float w = Ease("w", to.w, .44f, .76f), h = Ease("h", to.h, .44f, .78f), k = Math.Clamp(Ease("k", open ? 1 : 0, open ? .44f : .36f, .9f), 0, 1), seen = Ease("seen", shown ? 1 : 0, shown ? .40f : .30f, .9f), b = Ease("b", shown && side != Kind.None && !open ? 1 : 0, .52f, .74f), r = Look.Mix(h0 / 2, 30, k); clear = Ease("clear", open && h > to.h * .86f ? 1 : 0, open ? .5f : .18f);
        if (!shown && seen < .01f) { App.Post(() => { if (now == Kind.None) Show(false); }); return; } w = Math.Max(h0, w); h = Math.Max(h0 * .8f, h); G.Alpha = Math.Clamp(seen * 1.3f, 0, 1); G.Zoom(.72f + .28f * seen, Mid, top); w *= .72f + .28f * seen; h *= .72f + .28f * seen; G.Zoom(1, 0, 0);
        float px = Mid - w / 2 - (h0 + 6) / 2 * Math.Clamp(b, 0, 1), bx = Look.Mix(px + w - h0, px + w + 6, b); bubble = (bx, b > .5f ? h0 : 0); glass = new RECT { L = SX(px), T = SY(top), R = SX(px + w), B = SY(top + h) };
        G.Isle((px, top - past, w, h + past), r, b > .02f ? (bx, top, h0, h0) : default, h0 / 2, top + h * .46f, top + h, .80f * clear, hang ? 13 : 0, .34f * k);

        // what is in it; the old thing goes while the new one comes
        float all = G.Alpha; G.Clip(new(px, 0, w, top + h)); for (var i = Kind.Night; i <= Kind.Ring; i++) { float a = Ease("c" + (int)i, i == now ? 1 : 0, i == now ? .30f : .13f); if (a < .02f) continue; G.Alpha = all * a; Inside(i, px, top, w, h, h0, k, a); } G.Clip(null);
        if (b > .3f) { G.Alpha = all * Math.Clamp((b - .3f) * 2, 0, 1); Small(side, bx + h0 / 2, top + h0 / 2, h0); } G.Alpha = all; bool moves = Figure(px, top, w, h, k, t); Calm = moves || shown && (now == Kind.Music || side == Kind.Music) && Player.On || now is Kind.Film or Kind.Ring;
        float more = bubble.w > 0 ? 6 + h0 : 0; if (!Held) Zone(px - 2, 0, px + w + more + 2, top + h + 2);
    }
    static string Left() => Egg0() is { } p ? Clock(Egg.Of(p).Now) : "0:00"; static string Clock(long ms) { int n = (int)((ms + 999) / 1000); return n >= 3600 ? $"{n / 3600}:{n / 60 % 60:00}:{n % 60:00}" : $"{n / 60}:{n % 60:00}"; }

    void Inside(Kind i, float x, float y, float w, float h, float h0, float k, float a)
    {
        float all = G.Alpha, e = Math.Clamp((k - .5f) * 2, 0, 1), c = Math.Clamp(1 - k * 2.4f, 0, 1), my = y + h0 / 2; switch (i)
        {
            case Kind.Music:
            {
                float s = Look.Mix(h0 - 9, 54, k); var tint = Look.C(Player.Tint); Cover(x + Look.Mix(6, 17, k), y + Look.Mix(4.5f, 16, k), s, Look.Mix(.26f, .20f, k), false, () => G.Sym("music_note", x + Look.Mix(6, 17, k) + s / 2, y + Look.Mix(4.5f, 16, k) + s / 2, s * .55f, soft)); Bars(x + w - Look.Mix(11, 20, k), y + Look.Mix(h0 / 2, 42, k), Look.Mix(h0 * .50f, 25, k), tint);
                if (c * says > .01f) { G.Alpha = all * c * says * Math.Clamp((w - h0 * 2 - 50) / 30, 0, 1); G.Text(Player.Title, x + h0 + 8, my - .5f, 12.5f, white, 600, -1, w - h0 * 2 - 22); } if (e < .01f) break; G.Alpha = all * e; float up = 6 * (1 - e);
                Text("title", Player.Title, x + 84, y + 34 + up, 14.5f, white, 650, -1, w - 84 - 64); Text("by", Player.By, x + 84, y + 54 + up, 12.5f, soft, 400, -1, w - 84 - 64); float by = y + 117 + up, lx = x + 62, lw = w - 124;
                if (Player.Long > TimeSpan.Zero)
                {
                    float v = (float)(Player.At / Player.Long); if (Player.Seeks && Drag("seek", lx - 4, y + 80, lw + 8, 20)) { v = Math.Clamp((MX - lx) / lw, 0, 1); if (Up) Player.Seek(v); } var at = Player.Long * v; float big = Ease("seek", Active == "seek" || Over(lx, y + 80, lw, 20) && Player.Seeks, .16f), th = 5 + 3 * big; G.Text(Player.Say(at), x + 18, y + 89.5f + up, 11, soft, 500); G.Text("-" + Player.Say(Player.Long - at), x + w - 18, y + 89.5f + up, 11, soft, 500, 1); G.Box(lx, y + 90 - th / 2 + up, lw, th, th / 2, Look.Gray(1, .22f)); G.Box(lx, y + 90 - th / 2 + up, Math.Max(th, lw * v), th, th / 2, white); App.After("isle-at", 500, () => Dirty = true);
                }
                float mid = x + w / 2; Key("back", Player.Left == 2 ? "gobackward_10" : "backward_fill", mid - 64, by, 20, Player.Previous, Player.Left > 0); Key("play", Player.On ? "pause_fill" : "play_fill", mid, by, 26, Player.Toggle, Player.Can); Key("next", Player.Right == 2 ? "goforward_10" : "forward_fill", mid + 64, by, 20, Player.Next, Player.Right > 0); break;
            }
            case Kind.Timer:
            {
                if (Egg0() is not { } p) break; var g = Egg.Of(p); float part = Ease("part", g.Now / (g.Length * 1000f), .3f), rr = Look.Mix(h0 / 2 - 7, 25, k), cx = x + Look.Mix(h0 / 2 + 1, 44, k), cy = y + Look.Mix(h0 / 2, 44, k), th = Look.Mix(2.4f, 5, k); G.Circle(cx, cy, rr, orange.At(.28f), th); if (part > .003f) G.Arc(cx, cy, rr, 1 - part, 1, orange, th); App.After("isle-sec", (int)(g.Now % 1000) + 12, () => Dirty = true); if (c > .01f) { G.Alpha = all * c; G.Text(Clock(g.Now), x + w - 13, my - .5f, 12.5f, orange, 600, 1); }
                if (e < .01f) break; G.Alpha = all * e; G.Sym("timer", cx, cy, 20, orange); G.Text("Timer", x + 84, y + 28, 12, soft, 500); G.Text(Clock(g.Now), x + 84, y + 54, 29, white, 500); if (Round("hold", "pause_fill", x + w - 78, y + 44, 18, orange)) Egg.Go(p); if (Round("end", "xmark", x + w - 34, y + 44, 15, Look.Gray(1, .26f))) Egg.Set(p, g.Length); break;
            }
            case Kind.Film: { float pulse = .65f + .35f * MathF.Sin(Environment.TickCount64 % 100_000 / 320f); G.Dot(x + Look.Mix(h0 / 2, 36, k), y + Look.Mix(h0 / 2, 38, k), Look.Mix(4.5f, 9, k), red.At(pulse)); if (c > .01f) { G.Alpha = all * c; G.Text(Film.Time, x + w - 13, my - .5f, 12.5f, white, 600, 1); App.After("isle-sec", 500, () => Dirty = true); } if (e < .01f) break; G.Alpha = all * e; G.Text("Recording the screen", x + 58, y + 28, 12.5f, soft, 500); G.Text(Film.Time, x + 58, y + 50, 19, white, 600); if (Wide0("stop", x + w - 92, y + 24, 74, "Stop", red)) App.Post(Film.Stop); break; }
            case Kind.Power: { G.Sym(Battery.Plugged ? "bolt_fill" : "battery_100", x + 18, my, 14, Battery.Plugged ? green : white); G.Text(Battery.Plugged ? "Charging" : "On battery", x + 32, my - .5f, 12.5f, white, 600); G.Text(MathF.Round(Battery.Full * 100) + " %", x + w - 13, my - .5f, 12.5f, Battery.Plugged ? green : white, 600, 1); break; }
            case Kind.File or Kind.Note:
            {
                if (cur is not { } n || n.K != i) break; float s = Look.Mix(h0 - 9, 46, k), sx = x + Look.Mix(6, 18, k), sy = y + Look.Mix(4.5f, 18, k); if (n.Pic != null) G.Photo(n.Pic, sx, sy, s, s, s * .2f); else if (n.Icon?.Pic != null) G.Icon(n.Icon, sx, sy, s, .225f, new(0), 0, 1, false); else G.Sym("doc_fill", sx + s / 2, sy + s / 2, s * .8f, white); if (c > .01f) { G.Alpha = all * c; G.Sym("checkmark_alt", x + w - 17, my, 15, green); } if (e < .01f) break; G.Alpha = all * e;
                G.Text(n.Title, x + 78, y + 32, 14, white, 650, -1, w - 98); G.Text(n.Text, x + 78, y + 52, 12.5f, soft, 400, -1, w - 98); if (i == Kind.Note) { if (Click("note", x, y, w, h) && n.Act != null) { App.Post(n.Act); cur = null; App.Post(Advance); } break; } float bw = (w - 46) / 2; if (Wide0("show", x + 18, y + 78, bw, "Show in Finder", Look.Gray(1, .22f)) && n.Show != null) { App.Post(n.Show); cur.Since = 0; } if (Wide0("open", x + 28 + bw, y + 78, bw, "Open", blue) && n.Act != null) { App.Post(n.Act); cur.Since = 0; } break;
            }
            case Kind.Ring: { G.Alpha = all * Math.Max(e, .01f); float sway = MathF.Sin(Environment.TickCount64 % 100_000 / 1000f * MathF.Tau * 5) * 2; G.Dot(x + 42, y + 42, 24, orange); G.Sym("bell_fill", x + 42 + sway, y + 42, 24, Look.Gray(1)); G.Text("Timer", x + 80, y + 32, 14, white, 650); G.Text(Bell.What, x + 80, y + 52, 12.5f, soft, 400, -1, w - 180); if (Wide0("hush", x + w - 90, y + 28, 72, "Stop", orange)) App.Post(Egg.Hush); break; }
            case Kind.Night: for (int z = 0; z < 3; z++) { float q = (Environment.TickCount64 % 3600 / 3600f + z / 3f) % 1; G.Alpha = all * MathF.Sin(q * MathF.PI); G.Text("z", x + 20 + q * (w - 38), my + 3 - 6 * q, 9 + 5 * q, white, 600, 0); } break;
        }
        G.Alpha = all;
    }
    /// The one that waits, as a dot beside the island.
    void Small(Kind i, float x, float y, float h0)
    {
        float r = h0 / 2 - 5; switch (i) { case Kind.Music: if (Player.Cover?.Pic != null) G.Icon(Player.Cover, x - r, y - r, 2 * r, .5f, new(0), 0, 1, false); else G.Sym("music_note", x, y, 12, white); break; case Kind.Timer: if (Egg0() is { } p) { var g = Egg.Of(p); G.Circle(x, y, r - 1, orange.At(.28f), 2.4f); G.Arc(x, y, r - 1, 1 - g.Now / (g.Length * 1000f), 1, orange, 2.4f); App.After("isle-sec", (int)(g.Now % 1000) + 12, () => Dirty = true); } break; case Kind.Film: G.Dot(x, y, 4.5f, red); break; default: G.Sym("doc_fill", x, y, 13, white); break; }
    }
    /// Five bars that go with the sound. right = where they end.
    void Bars(float right, float y, float high, Color4 c)
    {
        float want1 = Player.On ? MathF.Pow(Math.Clamp(Hw.Loud * 1.15f, 0, 1), .62f) : 0, f = Math.Clamp(Dt * (want1 > level ? 26 : 9), 0, 1); level += (want1 - level) * f; double t = Environment.TickCount64 % 10_000_000 / 1000.0; float wd = high * .135f, gap = high * .115f, x = right - 5 * wd - 4 * gap;
        for (int i = 0; i < 5; i++) { float n = .5f + .28f * (float)Math.Sin(t * (5.1 + i * 1.3) + i * 2.1) + .22f * (float)Math.Sin(t * (8.7 - i * .9) + i * 4.7), v = Math.Max(wd, high * Math.Clamp(.16f + level * n * 1.15f, 0, 1)); G.Box(x + i * (wd + gap), y - v / 2, wd, v, wd / 2, c); }
    }
    void Key(string id, string icon, float x, float y, float size, Action act, bool on) { if (Click(id, x - 22, y - 20, 44, 40) && on) act(); float p = Ease(id, Active == id && on, .12f), o = Ease(id + "o", on && Over(x - 22, y - 20, 44, 40), .16f); if (o > .01f) G.Dot(x, y, 20, Look.Gray(1, .12f * o)); Sym(id + "s", icon, x, y, size, white.At(on ? .96f : .3f), 1 - .14f * p); }
    bool Round(string id, string icon, float x, float y, float size, Color4 c) { bool hit = Click(id, x - 19, y - 19, 38, 38); float p = Ease(id, Active == id, .12f), o = Ease(id + "o", Over(x - 19, y - 19, 38, 38), .16f); G.Dot(x, y, 18 * (1 - .06f * p), c.At(c.A * (.85f + .15f * o))); G.Sym(icon, x, y, size, Look.Gray(1)); return hit; }
    bool Wide0(string id, float x, float y, float w, string s, Color4 c) { bool hit = Click(id, x, y, w, 28); float p = Ease(id, Active == id, .12f), o = Ease(id + "o", Over(x, y, w, 28), .16f); G.Box(x + p, y + p, w - 2 * p, 28 - 2 * p, 14, c.At(c.A * (.86f + .14f * o))); G.Text(s, x + w / 2, y + 13.5f, 12.5f, Look.Gray(1), 600, 0, w - 12); return hit; }

    // ---- the little figure of the skin ----
    static readonly Dictionary<string, Tex> poses = new(); static readonly HashSet<string> asked = new();
    static Tex Pose(string s)
    {
        if (poses.TryGetValue(s, out var t) || !asked.Add(s) || !Skin.I.Buddy.TryGetValue(s, out var f)) return t; Task.Run(async () => { try { var (px, w, h) = await Photo.Read(Skin.Pic(f), 480); App.Post(() => { poses[s] = G.Picture(px, w, h); if (one != null) one.Dirty = true; }); } catch (Exception e) { App.Log("skin: " + e.Message); } }); return null;
    }
    /// It comes only when there is a reason: a new song, a ringing timer, something that has arrived, or when it is late and nobody is there. Returns whether it is to be seen.
    bool Figure(float px, float top, float w, float h, float k, long t)
    {
        if (Skin.I.Buddy.Count == 0) return false; string want1 = !Set.I.Buddy || now == Kind.None ? "" : now switch { Kind.Ring => "ring", Kind.File or Kind.Note => open ? "bring" : "", Kind.Music => Player.On && (open || t - Player.Since < 10_000) ? "dance" : "", Kind.Night => Night.Awake ? "awake" : "sleep", _ => "" }; if (now == Kind.Music && Player.On && !open && t - Player.Since < 10_000) App.After("isle-figure", (int)(10_050 - (t - Player.Since)), () => Dirty = true);
        float b = Ease("figure", want1 != "" && (want1 == pose || pose == "") ? 1 : 0, .62f, .78f); if (b < .02f || pose == "") pose = want1; if (pose == "" || b < .01f || Pose(pose) is not { } p) return want1 != "";
        float high = Look.Mix(70, 108, k), wide = high * p.W / p.H, cx = px + w + 10 + bubble.w * 1.2f + wide / 2, feet = top + Math.Max(h, high + 6) - (1 - b) * (high + 40); double s = t % 1_000_000 / 1000.0; float tilt = 0, hop = 0, tall = 1;
        if (pose == "dance") { float sway = (float)Math.Sin(s * Math.Tau * .55); tilt = sway * .085f; hop = (1 - sway * sway) * (2 + 5 * level); tall = 1 + .02f * (float)Math.Sin(s * Math.Tau * 1.1); } else if (pose == "ring") { tilt = .05f * (float)Math.Sin(s * Math.Tau * 2.2); hop = 3 * MathF.Abs((float)Math.Sin(s * Math.Tau * 1.1)); } else tall = 1 + .012f * (float)Math.Sin(s * Math.Tau * .22);
        float sn = MathF.Sin(tilt), cs = MathF.Cos(tilt), hh = high * tall; Vector2 P(float x, float y) => new(cx + x * cs - y * sn, feet - hop + x * sn + y * cs); G.Alpha = Math.Clamp(b * 1.5f, 0, 1); G.Pane(p.S, [P(-wide / 2, -hh), P(wide / 2, -hh), P(wide / 2, 0), P(-wide / 2, 0)], wide, hh); G.Alpha = 1; return true;
    }
}

/// Late at night, when nobody has touched the PC for some minutes, the figure of the skin falls asleep on the island.
static class Night
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct LAST { public int cb; public uint at; } [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LAST l); static long woke; static bool slept;
    public static bool Awake => !slept; public static bool Here => Set.I.Buddy && Skin.I.Buddy.ContainsKey("sleep") && (slept || Environment.TickCount64 - woke < 2600);
    static uint Idle() { var l = new LAST { cb = 8 }; GetLastInputInfo(ref l); return unchecked((uint)Environment.TickCount - l.at); }
    public static void Look() { bool now = DateTime.Now.Hour is >= 23 or < 6 && Idle() > 240_000 && !Player.On && !Shell.Gaming; if (now == slept) return; if (slept) woke = Environment.TickCount64; slept = now; }
}

/// Notices files that arrive in the Downloads folder.
static class Arrivals
{
    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SHGetKnownFolderPath(ref Guid g, uint f, IntPtr t, out IntPtr p);
    static FileSystemWatcher eye; static readonly HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase); const string half = " .crdownload .part .partial .tmp .temp .download .opdownload .aria2 .!ut .ini ";
    static bool Half(string f) => half.Contains(" " + Path.GetExtension(f).ToLowerInvariant() + " ") || Path.GetFileName(f) is var n && (n.StartsWith('.') || n.StartsWith("~"));
    public static void Start()
    {
        eye?.Dispose(); eye = null; if (!Set.I.IsleFiles || Set.I.Isle > 1 || App.Shots) return; try
        {
            var g = new Guid("374DE290-123F-4565-9164-39C4925E467B"); if (SHGetKnownFolderPath(ref g, 0, 0, out var p) != 0) return; var d = System.Runtime.InteropServices.Marshal.PtrToStringUni(p); System.Runtime.InteropServices.Marshal.FreeCoTaskMem(p); if (!Directory.Exists(d)) return;
            eye = new FileSystemWatcher(d) { NotifyFilter = NotifyFilters.FileName }; eye.Created += (_, e) => New(e.FullPath); eye.Renamed += (_, e) => { if (Half(e.OldFullPath)) New(e.FullPath); }; eye.Error += (_, e) => App.Log("downloads: " + e.GetException().Message); eye.EnableRaisingEvents = true;
        }
        catch (Exception e) { App.Log("downloads: " + e.Message); }
    }
    /// A browser writes under another name first. Other programs write the file itself, so it counts once nobody writes to it any more.
    static void New(string f)
    {
        if (Half(f)) return; lock (seen) if (!seen.Add(f)) return; Task.Run(async () =>
        {
            try
            {
                long size = -1; for (int i = 0; i < 1200; i++) { await Task.Delay(i < 4 ? 250 : 1000); var o = new FileInfo(f); if (!o.Exists || (o.Attributes & (FileAttributes.Hidden | FileAttributes.Directory)) != 0) return; if (o.Length > 0 && o.Length == size) try { using var s = File.Open(f, FileMode.Open, FileAccess.Read, FileShare.Read); break; } catch (IOException) { } size = o.Length; }
                byte[] px = null; int w = 0, h = 0; if (" .jpg .jpeg .png .webp .gif .bmp .heic .avif ".Contains(" " + Path.GetExtension(f).ToLowerInvariant() + " ")) try { (px, w, h) = await Photo.Read(f, 200); } catch (Exception) { } // no picture, then its icon
                uint[] icon = px == null ? N.Icon(f, 128, out w, out h) : null; App.Post(() => Island.Tell(new() { K = Island.Kind.File, Title = Path.GetFileName(f), Text = "Downloaded, " + Size(size), Pic = px != null ? G.Picture(px, w, h) : icon != null ? G.Picture(icon, w, h) : null, Act = () => N.Open(f), Show = () => Names.Show(f) }));
            }
            catch (Exception e) { App.Log("downloads: " + e.Message); } finally { lock (seen) seen.Remove(f); }
        });
    }
    static string Size(long b) => b < 1000 ? b + " bytes" : b < 999_500 ? (b / 1e3).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " KB" : b < 999_500_000 ? (b / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB" : (b / 1e9).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB";
}
