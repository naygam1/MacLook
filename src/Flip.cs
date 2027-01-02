using System.Globalization;
using System.Numerics;
using Vortice.Mathematics;
namespace MacLook;

/// The back of a widget. The card turns around once and grows, and on its back it can be changed; afterwards it turns around again.
sealed class Back0 : Pop
{
    const int Pad = 60, Wd = 300; readonly Widget w; readonly Placed p; readonly Field f; readonly CultureInfo en = CultureInfo.InvariantCulture; Tex front, back; DateTime month; DateTime? day; string pic; Tex small; string smallOf = ""; bool pose, picking, done; readonly float hg, fx, fy, bx, by; static float High => 420;
    static (float l, float t, float r, float b) Room(Widget w) { float a = (w.X - w.On.R.L) / w.On.Z, b = (w.Y - w.On.R.T) / w.On.Z, ww = w.PW / w.On.Z, hh = w.PH / w.On.Z, cx = Math.Clamp(a + ww / 2, Wd / 2f + 12, w.On.Wd - Wd / 2f - 12), cy = Math.Clamp(b + hh / 2, High / 2 + 44, w.On.Hg - High / 2 - 12); return (Math.Min(a, cx - Wd / 2f), Math.Min(b, cy - High / 2), Math.Max(a + ww, cx + Wd / 2f), Math.Max(b + hh, cy + High / 2)); }
    public Back0(Widget w) : base("flip", w.On, Room(w).l - Pad, Room(w).t - Pad, Room(w).r - Room(w).l + 2 * Pad, Room(w).b - Room(w).t + 2 * Pad)
    {
        this.w = w; p = w.P; hg = High; f = new Field(this); var (name, d, file) = Face.Aim(p); f.Text = name; day = d; pic = file; month = (d ?? DateTime.Today) is var m ? new(m.Year, m.Month, 1) : default; fx = (w.X + w.PW / 2f - X) / Z; fy = (w.Y + w.PH / 2f - Y) / Z; var r = Room(w); bx = Math.Clamp(fx, Pad + Wd / 2f, W - Pad - Wd / 2f); by = Math.Clamp(fy, Pad + hg / 2, H - Pad - hg / 2);
        front = w.Copy(); pose = true; back = Copy(); pose = false; Look0();
    }
    protected override bool Raw => pose; protected override float OpenTime => .66f; protected override float OpenDamp => .88f; protected override float CloseTime => .52f;
    public override void Destroy() { if (!w.Gone) w.Show(!Shell.Full(w.On.R)); f.Stop(); front?.Dispose(); back?.Dispose(); small?.Dispose(); base.Destroy(); }
    public override void Close() { if (done) return; done = true; Save(); back.Dispose(); pose = true; back = Copy(); pose = false; front.Dispose(); front = w.Copy(); base.Close(); }
    protected override void Focus(bool on) { if (!picking) base.Focus(on); }
    void Save() { string name = f.Text.Trim(), arg = day is { } d ? $"{name}\t{d:yyyy-MM-dd}\t{pic}" : ""; if (arg == p.Arg) return; bool other = Face.Aim(p).pic != pic; Board.Note(p, arg); if (other) { w.Pics?.Free(); w.Pics = pic == "" ? null : new Album(pic, () => w.Dirty = true); } }
    void Look0() { if (pic == smallOf) return; smallOf = pic; var want = pic; if (want == "") { small?.Dispose(); small = null; return; } Task.Run(async () => { try { var (px, a, b) = await Photo.Read(want, 220); App.Post(() => { if (Gone || want != pic) return; small?.Dispose(); small = G.Picture(px, a, b); Dirty = true; }); } catch (Exception e) { App.Log("photo: " + e.Message); } }); }

    protected override void Body()
    {
        if (pose || Seen > .998f && !done) { Page(bx - Wd / 2f, by - hg / 2); return; } if (w.Visible && Seen > .01f) w.Show(false); G.Alpha = 1;
        // the card on its way: seen from the front until it stands on its edge, then from behind
        float q = Math.Clamp(Seen, 0, 1.06f), a = q * MathF.PI, cx = Look.Mix(fx, bx, q), cy = Look.Mix(fy, by, q), fw = w.PW / Z - 2 * Widget.Pad * w.Z / Z, fh = w.PH / Z - 2 * Widget.Pad * w.Z / Z, cw = Look.Mix(fw, Wd, q), ch = Look.Mix(fh, hg, q), half = cw / 2 * MathF.Abs(MathF.Cos(a)), deep = MathF.Sin(a) * .16f, lh = ch / 2 * (1 + deep), rh = ch / 2 * (1 - deep); bool behind = MathF.Cos(a) < 0;
        Span<Vector2> at = [new(cx - half, cy - lh), new(cx + half, cy - rh), new(cx + half, cy + rh), new(cx - half, cy + lh)]; var t = behind ? back : front; float dim = 1 - .25f * MathF.Sin(a); float pw = Widget.Pad * w.Z; var part = behind ? new Vector4((bx - Wd / 2f) / W, (by - hg / 2) / H, (bx + Wd / 2f) / W, (by + hg / 2) / H) : new Vector4(pw / w.PW, pw / w.PH, 1 - pw / w.PW, 1 - pw / w.PH);
        if (half > .5f) G.Pane(t.S, at, cw, ch, Look.Mix(Face.R, 24, q), 1, .34f, dim, part);
    }
    void Page(float x, float y)
    {
        G.Glass(x, y, Wd, hg, 24, Look.Panel with { TintA = Math.Max(.84f, Look.Panel.TintA) }); if (!pose) Zone(x, y, x + Wd, y + hg); G.Text("Countdown", x + 20, y + 28, 15, Look.Ink, 700); G.Box(x + 18, y + 48, Wd - 36, 34, 10, Look.Fill(1.1f)); G.Ring(x + 18, y + 48, Wd - 36, 34, 10, Look.Accent, 1.8f); f.Draw("Name", x + 30, y + 65, 14, Wd - 62);
        float gy = y + 104; G.Text(month.ToString("MMMM yyyy", en), x + 20, gy, 13.5f, Look.Ink, 600); if (Arrow("prev", x + Wd - 60, gy, "chevron_left")) month = month.AddMonths(-1); if (Arrow("next", x + Wd - 30, gy, "chevron_right")) month = month.AddMonths(1); if (Wheel != 0) month = month.AddMonths(Wheel > 0 ? -1 : 1);
        var first = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek; float cw = (Wd - 28) / 7f; for (int i = 0; i < 7; i++) G.Text(((DayOfWeek)(((int)first + i) % 7)).ToString()[..1], x + 14 + cw * (i + .5f), gy + 25, 10.5f, Look.Soft, 600, 0); int off = ((int)month.DayOfWeek - (int)first + 7) % 7, days = DateTime.DaysInMonth(month.Year, month.Month);
        for (int d = 1; d <= days; d++) { int c = (off + d - 1) % 7, r = (off + d - 1) / 7; float dx = x + 14 + cw * (c + .5f), dy = gy + 48 + r * 27; var on = month.AddDays(d - 1); bool me = on == day, over = Over(dx - cw / 2, dy - 13, cw, 26); if (me) G.Dot(dx, dy, 13, Look.Accent); else if (over) G.Dot(dx, dy, 13, Look.Fill(1.1f)); else if (on == DateTime.Today) G.Circle(dx, dy, 12.5f, Look.Soft, 1.2f); G.Text(d.ToString(), dx, dy - .3f, 12.5f, me ? Look.Gray(1) : Look.Ink, me ? 700 : 500, 0); if (Click("d" + d, dx - cw / 2, dy - 13, cw, 26)) { day = on; Dirty = true; } }
        float py = y + 326; if (small != null) { G.Photo(small, x + 20, py, 46, 46, 10, 1, .2f, .3f); if (Push("pick", x + 76, py + 23, 124, "Change Photo…")) Choose(); if (Push("drop", x + 206, py + 23, 76, "Remove")) { pic = ""; Look0(); } } else if (Push("pick", x + 20, py + 23, 120, "Add a Photo…")) Choose();
        if (Push("done", x + Wd - 96, y + hg - 24, 78, "Done", true, 30)) App.Post(Back);
    }
    bool Arrow(string id, float x, float y, string icon) { bool hit = Click(id, x - 13, y - 13, 26, 26); float o = Ease(id, Over(x - 13, y - 13, 26, 26), .14f); G.Dot(x, y, 12, Look.Fill(.7f + o * .8f)); G.Sym(icon, x, y, 11, Look.Ink); if (hit) Dirty = true; return hit; }
    void Choose() { picking = true; Files.Pick(s => { pic = s; Look0(); Dirty = true; }, () => { picking = false; if (!Gone) N.SetForegroundWindow(In); }); }
    protected override void Char(char c) => f.Char(c);
    protected override void Key(int k) { if (k == 13) Back(); else base.Key(k); }
}

/// The pictures of a photo widget, laid out side by side like cards in a hand. The one that is clicked comes to the top of the stack.
sealed class Fan : Pop
{
    const float S = 200, Step = 92, Turn = .62f, Eye = 1000; readonly Widget w; readonly Album a; readonly int n, from; readonly float fx, fy, fs; int top = -1;
    static float Wide(Widget w) => Math.Min(w.On.Wd - 8, (Math.Min(w.Pics.Count, 7) - 1) * Step + S + 140);
    static (float x, float y) At(Widget w) { float cx = (w.X + w.PW / 2f - w.On.R.L) / w.On.Z, cy = (w.Y + w.PH / 2f - w.On.R.T) / w.On.Z, ww = Wide(w); return (Math.Clamp(cx - ww / 2, 4, Math.Max(4, w.On.Wd - ww - 4)), Math.Clamp(cy - S / 2 - 70, 0, Math.Max(0, w.On.Hg - S - 140))); }
    public Fan(Widget w) : base("fan", w.On, At(w).x, At(w).y, Wide(w), S + 140) { this.w = w; a = w.Pics; n = Math.Min(a.Count, 7); from = n < a.Count ? a.Now - n / 2 : 0; fx = (w.X + w.PW / 2f - X) / Z; fy = (w.Y + w.PH / 2f - Y) / Z; fs = 164 * w.Z / Z; for (int i = 0; i < n; i++) a.Card(from + i); }
    protected override float OpenTime => .58f; protected override float OpenDamp => .80f; protected override float CloseTime => .42f;
    public override void Destroy() { if (!w.Gone) w.Show(!Shell.Full(w.On.R)); base.Destroy(); }
    int Slot(float x) { float left = W / 2 - (n - 1) * Step / 2; for (int i = n - 1; i >= 0; i--) { float c = left + i * Step, half = S / 2 * MathF.Cos(Turn); if (x > c - half && x < c + half + 4) return i; } return -1; }
    protected override void Body()
    {
        G.Alpha = 1; if (w.Visible && Seen > .01f) w.Show(false); float mid = H / 2, left = W / 2 - (n - 1) * Step / 2; int over = MY > mid - S / 2 - 20 && MY < mid + S / 2 + 10 ? Slot(MX) : -1; int now = ((a.Now - from) % a.Count + a.Count) % a.Count; if (top < 0) top = now; Span<Vector2> q = stackalloc Vector2[4];
        for (int pass = 0; pass < 2; pass++) for (int i = 0; i < n; i++)
        {
            if (pass == 1 != (i == top && Seen < .5f)) continue; float t = Math.Clamp(Seen * 1.25f - .25f * MathF.Abs(i - top) / n, 0, 1.08f), up = Ease("up" + i, over == i ? 1 : 0, .26f, .78f), th = Turn * t * (1 - .62f * up), cx = Look.Mix(fx + (i == top ? 0 : 5 * Math.Min(MathF.Abs(i - top), 2)), left + i * Step, t), cy = Look.Mix(fy, mid, t) - 16 * up, s = Look.Mix(fs, S, t) * (1 + .04f * up), c = MathF.Cos(th) * s / 2, z = MathF.Sin(th) * s / 2, l = Eye / (Eye - z), r = Eye / (Eye + z);
            q[0] = new(cx - c * l, cy - s / 2 * l); q[1] = new(cx + c * r, cy - s / 2 * r); q[2] = new(cx + c * r, cy + s / 2 * r); q[3] = new(cx - c * l, cy + s / 2 * l); var pic = a.Card(from + i); if (pic == null) { G.Pane(Empty.S, q, s, s, 24, 1, .3f); continue; } float pw = Math.Min(1, pic.H / (float)pic.W), ph = Math.Min(1, pic.W / (float)pic.H); G.Pane(pic.S, q, s, s, 24, 1, .36f, 1 - .10f * t * (1 - up), new(.5f - pw / 2, .5f - ph / 2, .5f + pw / 2, .5f + ph / 2));
        }
        Zone(left - S / 2, mid - S / 2 - 20, left + (n - 1) * Step + S / 2, mid + S / 2 + 20); if (Up) { if (over >= 0) { top = over; a.Go(from + over); } App.Post(Back); }
    }
    static Tex empty; static Tex Empty => empty ??= G.Picture([0xFF3A3A40], 1, 1);
}
