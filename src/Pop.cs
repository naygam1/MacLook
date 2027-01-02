namespace MacLook;

/// A panel that opens on top and closes itself as soon as something else is clicked.
abstract class Pop : Surface
{
    public static Pop Cur; static string justShut; public readonly string Id; protected float Seen; bool closing; readonly long born = Environment.TickCount64; protected readonly IntPtr Before; static IntPtr gave; static long gaveAt;
    protected Pop(string id, Mon m, float x, float y, float w, float h) : base(m, x, y, w, h, true, false) { Id = id; Before = Cur != null ? Cur.Before : Environment.TickCount64 - gaveAt < 500 ? gave : N.GetForegroundWindow(); }
    protected virtual float OpenTime => .34f; protected virtual float OpenDamp => .86f; protected virtual float CloseTime => .18f; /// Only its content, as it is once it is open: for a picture of it.
    protected virtual bool Raw => false;

    /// A click on the bar or the dock closes what is open; the button that opened it must then not open it again.
    public static void Down() { justShut = Cur?.Id; Cur?.Close(); }
    public static bool Wanted(string id) { bool same = justShut == id; justShut = null; return !same; }
    public static void Toggle(string id, Func<Pop> make) { if (Wanted(id)) make().Open(); }
    public void Open() { Cur?.Close(); Cur = this; Show(true); Desk.Search(); if (!App.Shots) N.SetForegroundWindow(In); }

    protected sealed override void Draw()
    {
        if (Raw) { G.Alpha = 1; Body(); return; } if (!closing && !Desk.Ready && Environment.TickCount64 - born < 160) { Busy = true; return; } // the windows behind it are still being copied
        Seen = Ease("seen", closing ? 0 : 1, closing ? CloseTime : OpenTime, closing ? 1 : OpenDamp, App.Shots ? 1 : 0); if (closing && Seen < .02f) { App.Post(Destroy); return; } G.Alpha = Math.Clamp(Seen * (closing ? 1 : 1.5f), 0, 1); Body();
    }
    protected abstract void Body();
    public override void Close() { if (closing) return; closing = true; gave = Before; gaveAt = Environment.TickCount64; if (Cur == this) Cur = null; Dirty = true; if (!App.Shots) N.ShowWindow(In, 0); }
    /// The small button under the panels.
    protected bool Pill(string id, string s, float mid, float y) { const float w = 116, h = 30; float x = mid - w / 2; bool over = Over(x, y, w, h); G.Glass(x, y, w, h, 15, Look.Panel); if (over) G.Box(x, y, w, h, 15, Look.Fill()); G.Text(s, mid, y + 14.5f, 12.5f, Look.Ink, 600, 0); return Click(id, x, y, w, h); }
    /// Closes and gives the keyboard back to the app that had it.
    protected void Back() { Close(); if (Before != 0) N.SetForegroundWindow(Before); }
    protected override void Focus(bool on) { if (!on) Close(); }
    protected override void Key(int k) { if (k == 27) Back(); }
}

/// One line of a menu; a null entry is a divider.
record MI(string Text, Action Act = null, string Key = "", bool On = true, bool Tick = false);

sealed class Menu : Pop
{
    const int Pad = 40, RowH = 25, LineH = 11; readonly List<MI> items; readonly float w, h, ax, ay; int sel = -1; float lastY; readonly bool ticks;
    public static Surface Owner => (Cur as Menu)?.owner; readonly Surface owner;

    /// way: 0 = above the point, 1 = under it, 2 = to its right, 3 = to its left
    public static void Open(Surface owner, string id, List<MI> items, int x, int y, int way) => Make(owner, id, items, x, y, way).Open();
    public static Menu Make(Surface owner, string id, List<MI> items, int x, int y, int way)
    {
        float w = 0; bool ticks = items.Any(i => i?.Tick == true); foreach (var i in items) if (i != null) w = Math.Max(w, Math.Min(330, G.Wide(i.Text, 13)) + (i.Key == "" ? 0 : G.Wide(i.Key, 12) + 30)); w = MathF.Ceiling(w) + 36 + (ticks ? 16 : 0); float h = items.Sum(i => i == null ? LineH : RowH) + 12;
        var m = N.Monitors().FirstOrDefault(q => x >= q.R.L && x < q.R.R && y >= q.R.T && y <= q.R.B) ?? N.Monitors()[0]; float px = (x - m.R.L) / m.Z, py = (y - m.R.T) / m.Z;
        float l = way == 0 ? px - w / 2 : way == 3 ? px - w : px, t = way == 0 ? py - h : way == 1 ? py : py - h / 2; l = Math.Clamp(l, 6, m.Wd - w - 6); t = Math.Clamp(t, 6, m.Hg - h - 6); return new Menu(owner, id, items, m, l, t, w, h, px - l, py - t, ticks);
    }
    Menu(Surface owner, string id, List<MI> items, Mon m, float l, float t, float w, float h, float ax, float ay, bool ticks) : base(id, m, l - Pad, t - Pad, w + 2 * Pad, h + 2 * Pad) { this.owner = owner; this.items = items; this.w = w; this.h = h; this.ax = ax; this.ay = ay; this.ticks = ticks; Zone(Pad, Pad, Pad + w, Pad + h); }
    protected override float OpenTime => .24f; protected override float OpenDamp => 1;
    public override void Destroy() { base.Destroy(); if (owner != null) owner.Dirty = true; }

    protected override void Body()
    {
        G.Zoom(.94f + .06f * Seen, Pad + ax, Pad + ay); G.Glass(Pad, Pad, w, h, 13, Look.Panel); float y = Pad + 6; int n = 0; if (MX < -9000 && lastY != -1) { sel = -1; lastY = -1; }
        foreach (var i in items)
        {
            if (i == null) { G.Box(Pad + 16, y + LineH / 2, w - 32, 1, 0, Look.Line); y += LineH; n++; continue; }
            if (i.On && Over(Pad + 6, y, w - 12, RowH) && lastY != MY) { sel = n; lastY = MY; } bool lit = sel == n; float x = Pad + 17 + (ticks ? 16 : 0); var c = lit ? Look.Gray(1) : i.On ? Look.Ink : Look.Ink.At(.32f);
            if (lit) G.Box(Pad + 6, y, w - 12, RowH, 8, Look.Accent); if (i.Tick) G.Sym(Set.I.Hearts ? "heart_fill" : "checkmark_alt", Pad + 20, y + RowH / 2f, 13, c); G.Text(i.Text, x, y + RowH / 2f, 13, c, 400, -1, 332); if (i.Key != "") G.Text(i.Key, Pad + w - 17, y + RowH / 2f, 12, lit ? c : Look.Soft, 400, 1);
            if (Up && lit && Over(Pad, y, w, RowH)) Choose(i); y += RowH; n++;
        }
    }
    void Choose(MI i) { Back(); if (i.Act != null) App.Post(i.Act); }
    protected override void Key(int k)
    {
        if (k is 38 or 40) { for (int t = 0; t < items.Count; t++) { sel = (sel + (k == 40 ? 1 : sel < 0 ? items.Count : items.Count - 1)) % items.Count; if (items[sel] is { On: true }) break; } Dirty = true; } else if (k == 13 && sel >= 0 && items[sel] is { On: true } i) Choose(i); else base.Key(k);
    }
}
