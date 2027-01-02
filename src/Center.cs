using System.Globalization;
using Vortice.Mathematics;
namespace MacLook;

/// The control center: only things that really work on this PC.
sealed class Center : Pop
{
    const int Pad = 40, Wd = 312, Gap = 10; readonly Mon mon; float vol; bool dark, mic, micOff, list; bool? quiet; string speaker = ""; List<(string id, string name, bool on)> outs = new(); long held; int acts; bool asking;
    public Center(Mon m) : base("center", m, m.Wd - Wd - 10 - Pad, Set.I.BarSize + 6 - Pad, Wd + 2 * Pad, Math.Min(780, m.Hg - 160) + 2 * Pad) { mon = m; if (Set.I.Display && !App.Shots) Lamp.Find(); Take(known.Outs == null ? Ask() : known); App.Every("center", 500, Again); Again(); }
    public override void Destroy() { App.Stop("center"); base.Destroy(); }
    protected override float OpenTime => .42f; protected override float OpenDamp => .80f;
    /// What was true the last time it was open. It opens with that at once, and a moment later with what is true now.
    static Now known; public static void Prime() => Task.Run(() => { try { var s = Ask(); App.Post(() => known = s); } catch (Exception e) { App.Log(e); } });
    record struct Now(float Vol, bool? Quiet, bool Dark, bool Mic, bool MicOff, List<(string id, string name, bool on)> Outs, string Speaker);
    static Now Ask() { var o = Set.I; bool mic = o.Mic && Hw.HasMic; var outs = o.Speakers ? Hw.Speakers() : new(); return new(Hw.Volume, o.Focus ? Hw.Quiet : null, Hw.Dark, mic, mic && Hw.MicOff, outs, App.Shots ? "Speakers" : outs.FirstOrDefault(s => s.on).name ?? Hw.Speaker); }
    void Take(Now s) { known = s; if (Environment.TickCount64 - held > 600) vol = s.Vol; (quiet, dark, mic, micOff, outs, speaker) = (s.Quiet, s.Dark, s.Mic, s.MicOff, s.Outs, s.Speaker); if (Set.I.Media && !App.Shots) Player.Look(); Dirty = true; }
    /// Asks away from the thread that draws, since the answers take longer than one picture may. An answer from before a click is not used.
    async void Again() { if (asking) return; asking = true; int before = acts; try { var s = await Task.Run(Ask); if (acts == before) Take(s); } finally { asking = false; } }

    /// Opens with a little spring, one tile after the other.
    float From(int i, float x, float y) { float late = i * .05f, s = App.Shots ? 1 : Math.Clamp((Seen - late) / (1 - late), 0, 1.08f); G.Alpha = Math.Clamp(s * 1.4f, 0, 1); G.Zoom(.82f + .18f * s, x, y); return s; }
    protected override void Body()
    {
        var o = Set.I; float x = Pad, y = Pad; int n = 0; float right = Pad + Wd - 60; var small = new List<(string icon, string name, string say, bool on, Color4 c, Action act)>();
        if (Ears.Any) { From(n++, right, Pad); float cx = Pad + Wd / 2f, all = 0; var who = Ears.Camera.Select(a => (a, true)).Concat(Ears.Mic.Except(Ears.Camera).Select(a => (a, false))).Take(3).ToList(); foreach (var (a, _) in who) all += Math.Min(G.Wide(a, 12, 600), 110) + 42; cx -= (all - 6) / 2; foreach (var (a, cam) in who) { float cw = Math.Min(G.Wide(a, 12, 600), 110) + 36; G.Glass(cx, y, cw, 26, 13, Look.Panel); G.Dot(cx + 14, y + 13, 7.5f, cam ? Look.C(0x30D158) : Look.C(0xFF9F0A)); G.Sym(cam ? "videocam_fill" : "mic_fill", cx + 14, y + 13, 9, Look.Gray(1)); G.Text(a, cx + 26, y + 12.5f, 12, Look.Ink, 600, -1, 110); cx += cw + 6; } y += 26 + Gap; }
        if (o.DarkMode) small.Add(("circle_lefthalf_fill", "Dark Mode", dark ? "On" : "Off", dark, Look.Gray(Look.Dark ? .95f : .15f), () => { dark = !dark; App.Post(() => Hw.Dark = dark); }));
        if (o.StageTile) small.Add(("sidebar_left", "Stage Manager", Stage.On ? "On" : "Off", Stage.On, Look.Accent, () => App.Post(() => Stage.Switch(!Stage.On))));
        if (mic) small.Add((micOff ? "mic_slash_fill" : "mic_fill", "Microphone", micOff ? "Muted" : "On", !micOff, Look.C(0xFF9F0A), () => { Hw.MicOff = micOff = !micOff; }));

        float half = (Wd - Gap) / 2f; int rows = o.Media ? Math.Max(1, small.Count) : (small.Count + 1) / 2; float th = o.Media ? (small.Count == 0 ? 0 : (Math.Max(150, rows * 46 + (rows - 1) * Gap) - (rows - 1) * Gap) / rows) : 50, tall = o.Media ? 150 + (rows > 2 ? rows * 46 + (rows - 1) * Gap - 150 : 0) : rows * (50 + Gap) - Gap;
        for (int i = 0; i < small.Count; i++)
        {
            var t = small[i]; bool wide = !o.Media && small.Count % 2 == 1 && i == small.Count - 1; float tx = o.Media ? x : x + i % 2 * (half + Gap), ty = y + (o.Media ? i : i / 2) * (th + Gap), w = wide ? Wd : half; From(n++, right, Pad); if (Tile("s" + i, tx, ty, w, th, t.icon, t.name, t.say, t.on, t.c)) { t.act(); acts++; Dirty = true; }
        }
        if (o.Media) { From(n++, right, Pad); Media(small.Count == 0 ? x : x + half + Gap, y, small.Count == 0 ? Wd : half, tall); }
        if (tall > 0) y += tall + Gap; small.Clear(); if (o.Screenshot) small.Add(("camera_viewfinder", "Screenshot", "", false, Look.Accent, Shot.Start)); if (o.Recording) small.Add((Film.On ? "stop_fill" : "smallcircle_fill_circle", Film.On ? "Stop" : "Record", Film.On ? Film.Time : "", Film.On, Look.C(0xFF3B30), () => Film.Toggle(mon)));
        int round = quiet == null ? 0 : small.Count; if (quiet is { } q) small.Add(("moon_fill", "Focus", q ? "On" : "Off", q, Look.C(0x5E5CE6), () => { quiet = !q; Hw.Quiet = !q; })); float bx = x; for (int i = 0; i < small.Count; i++) { var t = small[i]; float w = i < round ? 50 : (Pad + Wd - bx - (small.Count - 1 - i) * Gap) / (small.Count - i); From(n++, right, Pad); if (Tile("r" + i, bx, y, w, 50, t.icon, t.name, t.say, t.on, t.c)) { t.act(); acts++; Dirty = true; } bx += w + Gap; }
        if (small.Count > 0) y += 50 + Gap; if (o.Display) foreach (var l in Lamp.All.OrderBy(l => l.H != mon.H).ThenBy(l => l.R.L).ToList()) { From(n++, right, Pad); y += Light(l, x, y) + Gap; } if (o.Sound) { From(n++, right, Pad); y += Sound(x, y) + Gap; } From(n++, right, Pad); if (Pill("edit", "Edit Controls", Pad + Wd / 2f, y)) { Close(); App.Post(() => SettingsWindow.Toggle(mon, "Control Center")); } y += 30 + Gap;
        Zone(Pad, Pad, Pad + Wd, (int)Math.Max(Pad + 10, y - Gap)); G.Zoom(1, 0, 0);
    }
    bool Tile(string id, float x, float y, float w, float h, string icon, string name, string say, bool on, Color4 c)
    {
        bool hit = Click(id, x, y, w, h); float p = Ease(id + "p", Active == id, .14f), l = Ease(id + "l", on, .2f), g = -p * 1.5f; G.Glass(x - g, y - g, w + 2 * g, h + 2 * g, Math.Min(h / 2, 25), Look.Panel); bool bare = w < 60; float r = bare ? 25 : 15, cx = x + (bare ? w / 2 : 24), cy = y + h / 2; if (!bare) G.Dot(cx, cy, r, Look.Fill(1.5f)); if (l > .01f) G.Dot(cx, cy, r * (.7f + .3f * l), c.At(l));
        Sym(id + "s", icon, cx, cy, bare ? 21 : 16, Color4.Lerp(Look.Ink, Look.Gray(c.R > .8f && c.G > .8f ? 0 : 1), Math.Clamp(l, 0, 1))); if (bare) return hit; G.Text(name, x + 47, y + h / 2 - (say == "" ? 0 : 7.5f), 13, Look.Ink, 600, -1, w - 54); if (say.Contains(':')) G.Text(say, x + 47, y + h / 2 + 8, 11.5f, Look.Soft, 400, -1, w - 54); else Text(id + "t", say, x + 47, y + h / 2 + 8, 11.5f, Look.Soft, 400, -1, w - 54); return hit;
    }
    void Media(float x, float y, float w, float h)
    {
        G.Glass(x, y, w, h, 25, Look.Panel); float s = 50; Cover(x + 14, y + 14, s, .18f, false, () => { G.Box(x + 14, y + 14, s, s, 10, Look.Fill(1.3f)); G.Sym("music_note", x + 14 + s / 2, y + 14 + s / 2, 22, Look.Soft); });
        if (Player.Any) { Text("title", Player.Title, x + 14, y + 80, 13, Look.Ink, 600, -1, w - 26); Text("by", Player.By, x + 14, y + 96, 11.5f, Look.Soft, 400, -1, w - 26); } else G.Text("Not Playing", x + 14, y + 86, 13, Look.Soft, 500);
        float by = y + h - 24, c = x + w / 2; Key("back", Player.Left == 2 ? "gobackward_10" : "backward_fill", c - 40, by, 17, Player.Previous, Player.Left > 0); Key("play", Player.On ? "pause_fill" : "play_fill", c, by, 22, Player.Toggle, Player.Can); Key("next", Player.Right == 2 ? "goforward_10" : "forward_fill", c + 40, by, 17, Player.Next, Player.Right > 0);
    }
    void Key(string id, string icon, float x, float y, float size, Action act, bool on) { if (Click(id, x - 18, y - 18, 36, 36) && on) act(); float p = Ease(id, Active == id && on, .12f); if (p > .01f) G.Dot(x, y, 18, Look.Fill(1.3f * p)); Sym(id + "s", icon, x, y, size, Look.Ink.At(on ? Look.Ink.A : .3f), 1 - .14f * p); }

    /// The brightness of one monitor, and which one it is if there are more.
    float Light(Lamp l, float x, float y)
    {
        RECT a = mon.R, b = l.R; string where = App.Shots || N.Monitors().Count < 2 ? "" : l.H == mon.H ? "This screen" : b.R <= a.L ? "Left screen" : b.L >= a.R ? "Right screen" : b.B <= a.T ? "Upper screen" : "Lower screen";
        G.Glass(x, y, Wd, 66, 25, Look.Panel); G.Text("Display", x + 17, y + 19, 12.5f, Look.Ink, 600); G.Text(where, x + 70, y + 19, 12, Look.Soft); G.Sym("sun_min_fill", x + 25, y + 45, 17, Look.Ink); G.Sym("sun_max_fill", x + Wd - 25, y + 45, 19, Look.Ink);
        float v = l.V; if (Slider("light" + l.H, x + 44, y + 45, Wd - 88, ref v, Look.Dark ? Look.Gray(.96f) : null)) l.Turn(v); return 66;
    }
    float Sound(float x, float y)
    {
        bool pick = Set.I.Speakers && outs.Count > 1; float open = pick ? Ease("list", list ? 1 : 0, .34f, .9f) : 0, h = 66 + open * (outs.Count * 34 + 12); G.Glass(x, y, Wd, h, 25, Look.Panel); G.Text("Sound", x + 17, y + 19, 12.5f, Look.Ink, 600); if (speaker != "" && pick) G.Text(speaker, x + 62, y + 19, 12, Look.Soft, 400, -1, Wd - 80);
        float e = pick ? 46 : 17; if (Click("mute", x + 10, y + 32, 28, 28)) { Hw.Volume = vol = vol > 0 ? 0 : .3f; held = Environment.TickCount64; } Sym("speaker", vol <= 0 ? "speaker_slash_fill" : vol < .34f ? "speaker_1_fill" : vol < .67f ? "speaker_2_fill" : "speaker_3_fill", x + 25, y + 45, 16, Look.Ink);
        if (Slider("vol", x + 44, y + 45, Wd - 44 - e - 4, ref vol, Look.Dark ? Look.Gray(.96f) : null)) { Hw.Volume = vol; held = Environment.TickCount64; }
        if (pick) { bool hit = Click("outs", x + Wd - 40, y + 32, 28, 28); G.Dot(x + Wd - 26, y + 45, 13, list ? Look.Accent : Look.Fill(1.5f)); G.Sym("hifispeaker_fill", x + Wd - 26, y + 45, 14, list ? Look.Gray(1) : Look.Ink); if (hit) list = !list; }
        if (open < .02f) return h; G.Clip(new(x, y + 64, Wd, Math.Max(0, h - 68))); G.Box(x + 17, y + 66, Wd - 34, 1, 0, Look.Line);
        for (int i = 0; i < outs.Count; i++)
        {
            var o = outs[i]; float ry = y + 73 + i * 34; if (Over(x + 8, ry, Wd - 16, 32)) G.Box(x + 8, ry, Wd - 16, 32, 10, Look.Fill(.7f)); if (list && Click("o" + i, x + 8, ry, Wd - 16, 32) && !o.on) { var id = o.id; Hw.UseSpeaker(id); acts++; Take(Ask()); }
            G.Dot(x + 27, ry + 16, 11, o.on ? Look.Accent : Look.Fill(1.5f)); G.Sym(o.name.Contains("eadphone") || o.name.Contains("eadset") ? "headphones" : "speaker_2_fill", x + 27, ry + 16, 12, o.on ? Look.Gray(1) : Look.Ink); G.Text(o.name, x + 47, ry + 16, 12.5f, Look.Ink, 400, -1, Wd - 64);
        }
        G.Clip(null); return h;
    }
}

/// The calendar under the clock.
sealed class ClockPanel : Pop
{
    const int Pad = 40, Wd = 312, Hg = 900; DateTime month = DateTime.Today; int way;
    public ClockPanel(Mon m) : base("clock", m, m.Wd - Wd - 10 - Pad, Set.I.BarSize + 6 - Pad, Wd + 2 * Pad, Math.Min(Hg, m.Hg - 160) + 2 * Pad) { month = month.AddDays(1 - month.Day); App.Every("clock", 1000, () => { Notes.Read(); Dirty = true; }); Notes.Read(); }
    public override void Destroy() { App.Stop("clock"); base.Destroy(); }
    protected override float OpenTime => .42f; protected override float OpenDamp => .80f;
    void Turn(int by) { month = month.AddMonths(by); way = by; Kick("turn", 1); Dirty = true; }
    protected override void Body()
    {
        var en = CultureInfo.InvariantCulture; var now = DateTime.Now; float x = Pad, y = Pad, w = Wd; G.Zoom(.86f + .14f * Seen, Pad + Wd - 60, Pad); G.Glass(x, y, w, 96, 25, Look.Panel);
        G.Text(now.ToString("dddd", en), x + 18, y + 30, 13, Look.C(0xFF453A), 600); G.Text(now.ToString("MMMM d", en), x + 18, y + 60, 27, Look.Ink, 600); float cx = x + w - 50, cy = y + 48, r = 34; Clock(cx, cy, r, now);

        y += 106; float h = Weeks() * 32 + 88; G.Glass(x, y, w, h, 25, Look.Panel); G.Text(month.ToString("MMMM yyyy", en), x + 18, y + 27, 15, Look.Ink, 700);
        if (Round("next", x + w - 30, y + 27, "chevron_right")) Turn(1); if (Round("prev", x + w - 60, y + 27, "chevron_left")) Turn(-1); if ((month.Year != now.Year || month.Month != now.Month) && Push("today", x + w - 138, y + 27, 56, "Today", false, 24)) Turn(month > now ? -((month.Year - now.Year) * 12 + month.Month - now.Month) : (now.Year - month.Year) * 12 + now.Month - month.Month);
        if (Wheel != 0) Turn(Wheel > 0 ? -1 : 1); var first = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek; float cw = (w - 28) / 7f, t = Ease("turn", 0, .30f), a = G.Alpha; for (int i = 0; i < 7; i++) G.Text(((DayOfWeek)(((int)first + i) % 7)).ToString()[..1], x + 14 + cw * (i + .5f), y + 59, 11, Look.Soft, 600, 0);
        G.Clip(new(x + 4, y + 68, w - 8, h - 72)); G.Alpha = a * (1 - t * .8f); int off = ((int)month.DayOfWeek - (int)first + 7) % 7, days = DateTime.DaysInMonth(month.Year, month.Month);
        for (int d = 1; d <= days; d++)
        {
            int c = (off + d - 1) % 7, q = (off + d - 1) / 7; float dx = x + 14 + cw * (c + .5f) + t * way * 60, dy = y + 88 + q * 32; bool today = d == now.Day && month.Month == now.Month && month.Year == now.Year; var day = (DayOfWeek)(((int)first + c) % 7); if (today) G.Dot(dx, dy, 14, Look.C(0xFF453A));
            G.Text(d.ToString(), dx, dy - .3f, 13.5f, today ? Look.Gray(1) : day is DayOfWeek.Saturday or DayOfWeek.Sunday ? Look.Soft : Look.Ink, today ? 700 : 500, 0);
        }
        G.Clip(null); G.Alpha = a; y = Cards(x, y + h + 10, w) + 10; if (y + 30 < H - Pad) { if (Pill("widgets", "Edit Widgets", x + w / 2, y)) { Close(); App.Post(Board.Edit); } y += 30; } Zone(Pad, Pad, Pad + Wd, y);
    }
    /// What the apps have reported, newest first, one card for each app.
    float Cards(float x, float y, float w)
    {
        foreach (var g in Notes.Groups)
        {
            if (y + 66 > H - Pad) break; var n = g.List[0]; string key = "n" + g.Id; float s = Ease(key, 1, .4f, .85f, App.Shots ? 1 : 0), a = G.Alpha; G.Alpha = a * Math.Clamp(s, 0, 1); G.Zoom(.9f + .1f * s, x + w / 2, y + 33); bool over = Over(x - 6, y - 6, w + 12, 72); G.Glass(x, y, w, 66, 22, Look.Panel); G.Icon(g.Icon, x + 13, y + 14, 38, Set.I.IconRound, Set.Of(g.App), 0, 1, false);
            string ago = Ago(n.At); float tw = G.Wide(ago, 11) + 4; G.Text(n.Title, x + 62, y + 24, 13, Look.Ink, 600, -1, w - 78 - tw); G.Text(ago, x + w - 14, y + 24, 11, Look.Soft, 400, 1); G.Text(n.Text, x + 62, y + 43, 12, Look.Soft, 400, -1, w - 78 - (g.List.Count > 1 ? 30 : 0)); if (g.List.Count > 1) G.Text("+" + (g.List.Count - 1), x + w - 14, y + 43, 11, Look.Soft, 600, 1);
            float o = Ease(key + "x", over, .14f); if (o > .01f) { G.Dot(x + 5, y + 5, 10, Look.Gray(Look.Dark ? .35f : .97f, o)); G.Sym("xmark", x + 5, y + 5, 9, Look.Ink.At(o)); } bool gone = Click(key + "x", x - 6, y - 6, 22, 22); if (gone) Notes.Clear(g); else if (Click(key, x, y, w, 66) && !Over(x - 6, y - 6, 22, 22)) { Close(); Dock.Launch(@"shell:AppsFolder\" + g.Id); Notes.Clear(g); }
            G.Alpha = a; y += 76;
        }
        return y - 10;
    }
    static string Ago(DateTimeOffset t) { var d = DateTimeOffset.Now - t; return d.TotalMinutes < 1 ? "now" : d.TotalHours < 1 ? (int)d.TotalMinutes + "m" : d.TotalDays < 1 ? (int)d.TotalHours + "h" : (int)d.TotalDays + "d"; }
    int Weeks() { int off = ((int)month.DayOfWeek - (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek + 7) % 7; return (off + DateTime.DaysInMonth(month.Year, month.Month) + 6) / 7; }
    bool Round(string id, float x, float y, string icon) { bool hit = Click(id, x - 13, y - 13, 26, 26); float o = Ease(id, Over(x - 13, y - 13, 26, 26), .14f); G.Dot(x, y, 13, Look.Fill(.7f + o * .8f)); G.Sym(icon, x, y, 12, Look.Ink); return hit; }
    static void Clock(float x, float y, float r, DateTime t)
    {
        G.Dot(x, y, r, Look.Gray(Look.Dark ? 1 : .08f, .95f)); var ink = Look.Gray(Look.Dark ? .05f : 1); for (int i = 0; i < 12; i++) { float a = i * MathF.PI / 6, s = MathF.Sin(a), c = -MathF.Cos(a), l = i % 3 == 0 ? 5 : 3; G.Line(x + s * (r - 3), y + c * (r - 3), x + s * (r - 3 - l), y + c * (r - 3 - l), ink.At(i % 3 == 0 ? .9f : .45f), i % 3 == 0 ? 1.6f : 1); }
        void Hand(double turn, float len, float thick, Color4 col) { float a = (float)(turn * Math.PI * 2); G.Line(x - MathF.Sin(a) * 4, y + MathF.Cos(a) * 4, x + MathF.Sin(a) * len, y - MathF.Cos(a) * len, col, thick); }
        Hand((t.Hour % 12 + t.Minute / 60.0) / 12, r * .50f, 2.8f, ink); Hand((t.Minute + t.Second / 60.0) / 60, r * .76f, 2.2f, ink); Hand(t.Second / 60.0, r * .80f, 1, Look.C(0xFF9F0A)); G.Dot(x, y, 2.4f, Look.C(0xFF9F0A));
    }
}

/// The notifications Windows has collected.
static class Notes
{
    public record Note(uint Id, string Title, string Text, DateTimeOffset At); public sealed class Group { public string App, Id; public Art Icon; public List<Note> List = new(); }
    static HashSet<uint> known; static FileSystemWatcher eye; static bool asking;
    /// New messages for the island: Windows writes them into a file, and that is the sign to ask. Now and then it is asked anyway, in the background.
    public static void Listen()
    {
        eye?.Dispose(); eye = null; known = null; if (!Set.I.IsleNotes || Set.I.Isle > 1 || App.Shots) { App.Stop("notes"); return; } App.Every("notes", 6000, Fresh);
        try { eye = new FileSystemWatcher(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Notifications")) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size }; eye.Changed += (_, _) => App.Post(() => App.After("notes-soon", 200, Fresh)); eye.EnableRaisingEvents = true; } catch (Exception e) { App.Log("notifications: " + e.Message); }
    }
    static async void Fresh()
    {
        if (asking || Shell.Gaming || Shell.Playing || App.Moving) return; asking = true; try
        {
            from ??= Windows.UI.Notifications.Management.UserNotificationListener.Current; if (from.GetAccessStatus() != Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed) return; var ids = await Task.Run(async () => (await from.GetNotificationsAsync(Windows.UI.Notifications.NotificationKinds.Toast)).Select(n => n.Id).ToHashSet()); var fresh = known == null ? [] : ids.Where(i => !known.Contains(i)).ToHashSet(); known = ids; if (fresh.Count == 0) return;
            foreach (var (id, app, note) in (await Task.Run(Found)).Where(n => fresh.Contains(n.note.Id)).Take(3)) Island.Tell(new() { K = Island.Kind.Note, Stay = 5000, Title = note.Title, Text = note.Text, Icon = Art.Get(128, Dock.OwnIcon(app), Path.Combine(AppContext.BaseDirectory, "icons", app + ".png"), @"shell:AppsFolder\" + id), Act = () => Dock.Launch(@"shell:AppsFolder\" + id) });
        }
        catch (Exception e) { App.Log("notifications: " + e.Message); } finally { asking = false; }
    }
    public static List<Group> Groups = new(); static bool busy; static Windows.UI.Notifications.Management.UserNotificationListener from;
    public static async void Read()
    {
        if (busy) return; busy = true;
        try
        {
            from ??= Windows.UI.Notifications.Management.UserNotificationListener.Current; if (await from.RequestAccessAsync() != Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed) return; var l = new List<Group>();
            foreach (var (id, app, note) in await Task.Run(Found)) { var g = l.FirstOrDefault(g => g.Id == id); if (g == null) l.Add(g = new Group { App = app, Id = id, Icon = Art.Get(128, Dock.OwnIcon(app), Path.Combine(AppContext.BaseDirectory, "icons", app + ".png"), @"shell:AppsFolder\" + id) }); g.List.Add(note); }
            Groups = l; if (Pop.Cur != null) Pop.Cur.Dirty = true;
        }
        catch (Exception e) { App.Log("notifications: " + e.Message); }
        finally { busy = false; }
    }
    /// Windows asks every app for its name here, which takes too long for the thread that draws.
    static async Task<List<(string id, string app, Note note)>> Found()
    {
        var l = new List<(string, string, Note)>();
        foreach (var n in (await from.GetNotificationsAsync(Windows.UI.Notifications.NotificationKinds.Toast)).OrderByDescending(n => n.CreationTime))
            try
            {
                var t = n.Notification.Visual.GetBinding(Windows.UI.Notifications.KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(e => e.Text.ReplaceLineEndings(" ")).ToList(); if (t == null || t.Count == 0) continue; string app = n.AppInfo.DisplayInfo.DisplayName;
                l.Add((n.AppInfo.AppUserModelId, app, new(n.Id, t[0], t.Count > 1 ? string.Join(" ", t.Skip(1)) : app, n.CreationTime)));
            }
            catch (Exception) { } // an app that is gone: its name cannot be read any more
        return l;
    }
    public static void Clear(Group g) { foreach (var n in g.List) try { from.RemoveNotification(n.Id); } catch (Exception e) { App.Log("notifications: " + e.Message); } Groups = Groups.Where(o => o != g).ToList(); }
}
