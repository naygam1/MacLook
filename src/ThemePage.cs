using Vortice.Mathematics;
namespace MacLook;

/// The page of the settings where looks are chosen, mixed and kept.
sealed partial class SettingsWindow
{
    /// The pictures on the cards. Each is loaded when its card is first seen; only the last ones are kept.
    readonly Dictionary<Theme, (Tex pic, long at)> cards = new(); readonly HashSet<Theme> coming = new();
    void Leave0() { foreach (var c in cards.Values) c.pic?.Dispose(); cards.Clear(); }
    Tex Picture(Theme t)
    {
        long now = Environment.TickCount64; if (cards.TryGetValue(t, out var c)) { cards[t] = (c.pic, now); return c.pic; } if (!coming.Add(t)) return null; string file = t.Pic != "" ? t.Pic : t.Walls.Count == 0 ? "" : t.Walls[0].EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? Themes.Preview(t.Walls[0]) : t.Walls[0];
        Task.Run(async () =>
        {
            byte[] px = null; int w = 0, h = 0; (uint, uint)? col = null; try { if (file != "") { (px, w, h) = await Photo.Read(file, 380); if (t.Auto) col = Themes.Colours(px) ?? Themes.Plain; } } catch (Exception e) { App.Log("theme: " + e.Message); }
            App.Post(() => { coming.Remove(t); if (Gone) return; if (col is { } k) (t.Accent, t.Tone) = k; cards[t] = (px == null ? null : G.Picture(px, w, h), Environment.TickCount64); Dirty = true; if (cards.Count > 36) { var old = cards.MinBy(c => c.Value.at); old.Value.pic?.Dispose(); cards.Remove(old.Key); } });
        });
        return null;
    }

    void ThemePage()
    {
        var o = Set.I; string[] parts = ["Wallpaper", "Colors", "Icons", "Widgets"]; Card(new Row(50, y =>
        {
            Say(y, "A click takes", "Turn parts off to mix themes"); float x = X0 + CW - 12; for (int i = 3; i >= 0; i--) { float w = G.Wide(parts[i], 12, 500) + 20; x -= w; bool on = (o.Parts >> i & 1) != 0; float a = Ease("part" + i, on, .18f); G.Box(x, y + 12, w, 26, 13, Look.Fill(1.2f)); if (a > .01f) G.Box(x, y + 12, w, 26, 13, Look.Accent.At(a)); G.Text(parts[i], x + w / 2, y + 24.5f, 12, Color4.Lerp(Look.Ink, Look.Gray(1), a), 500, 0); if (Click("part" + i, x, y + 12, w, 26) && (o.Parts ^ 1 << i) != 0) { o.Parts ^= 1 << i; Set.Changed(); } x -= 6; }
        }), N.Monitors().Count > 1 ? Choice("Wallpaper on", ["Main screen", "All screens"], o.WallAll ? 1 : 0, v => o.WallAll = v == 1) : default, On("Colors follow the wallpaper", o.Follow, v => { o.Follow = v; Themes.Wind(); }, "They change whenever it does"));
        Head("Yours"); Grid([null, .. o.Mine], true); foreach (var (name, l) in Themes.Shelves()) { Head(name); Grid(l, false); }
    }
    void Grid(List<Theme> l, bool mine)
    {
        const int cols = 3; const float gap = 16, w = (CW - 2 * gap) / cols, h = 92, step = h + 40; for (int i = 0; i < l.Count; i++) { float x = X0 + i % cols * (w + gap), y = cy + i / cols * step; if (y < Pad + Hg && y + step > Top) Tile(l[i], x, y, w, h, mine); } cy += (l.Count + cols - 1) / cols * step + 10;
    }
    void Tile(Theme t, float x, float y, float w, float h, bool mine)
    {
        string id = t == null ? "save" : "th" + t.Name + (t.Walls.Count > 0 ? t.Walls[0] : ""); bool over = Over(x, y, w, h); float o = Ease(id + "o", over, .18f), p = Ease(id + "p", Active == id && over, .12f), z = 1 + .03f * o - .04f * p, dw = w * (z - 1) / 2, dh = h * (z - 1) / 2; (float X1, float Y1, float W1, float H1) = (x - dw, y - dh, w + 2 * dw, h + 2 * dh);
        if (t == null) { G.Box(X1, Y1, W1, H1, 14, Look.Fill(.9f + .5f * o)); G.Sym("plus", x + w / 2, y + h / 2 - 9, 22, Look.Ink); G.Text("Save this look", x + w / 2, y + h / 2 + 18, 12, Look.Soft, 500, 0); if (Click(id, x, y, w, h)) App.Post(() => new NameIt(mon, "Name of this look", "", s => { Set.I.Mine.Insert(0, Themes.Now(s)); Set.Changed(); }).Open()); return; }
        var pic = Picture(t); var a = Look.C(t.Accent ?? Set.I.Accent); var b = Look.C(t.Tone is { } n && n != 0 ? n : 0x3A3A40u); float inn = Ease(id + "in", pic != null, .3f); if (inn < .99f) G.Fall(X1, Y1, W1, H1, 14, a, b); if (pic != null) G.Photo(pic, X1, Y1, W1, H1, 14, inn, .30f, .18f); // faces are in the upper part
        bool on = Set.I.Accent == t.Accent && (t.Walls.Count == 0 || Set.I.Walls.SequenceEqual(t.Walls)); if (on) G.Ring(X1 - 4, Y1 - 4, W1 + 8, H1 + 8, 18, Look.Accent, 2.4f); float dx = X1 + W1 - 15, dy = Y1 + H1 - 15; G.Dot(dx - 11, dy, 8, Look.Gray(1)); G.Dot(dx - 11, dy, 6.5f, b); G.Dot(dx, dy, 8, Look.Gray(1)); G.Dot(dx, dy, 6.5f, a); if (t.Walls.Count > 1) { G.Box(X1 + 8, Y1 + 8, 34, 18, 9, Look.Gray(0, .55f)); G.Sym("rectangle_stack_fill", X1 + 18, Y1 + 17, 11, Look.Gray(1)); G.Text(t.Walls.Count.ToString(), X1 + 32, Y1 + 16.8f, 11, Look.Gray(1), 600, 0); }
        G.Text(t.Name, x + w / 2, y + h + 15, 12, on ? Look.Ink : Look.Soft, on ? 600 : 500, 0, w - 4); if (Click(id, x, y, w, h)) App.Post(() => Themes.Use(t, (Part)Set.I.Parts));
        if (mine && RUp && over) { int mx = SX(MX), my = SY(MY); App.Post(() => Menu.Open(this, "theme", [new("Rename…", () => new NameIt(mon, "Name of this look", t.Name, s => { t.Name = s; Set.Changed(); }).Open()), new("Update to How It Is Now", () => { int i = Set.I.Mine.IndexOf(t); if (i >= 0) Set.I.Mine[i] = Themes.Now(t.Name); Set.Changed(); }), null, new("Delete", () => { Set.I.Mine.Remove(t); Set.Changed(); })], mx, my, 2)); }
    }
}

/// Asks for a name.
sealed class NameIt : Pop
{
    const int Pad = 40, Wd = 330; readonly Field f; readonly Action<string> then; readonly string hint;
    public NameIt(Mon m, string hint, string text, Action<string> then) : base("name", m, (m.Wd - Wd) / 2 - Pad, m.Hg / 3 - Pad, Wd + 2 * Pad, 100 + 2 * Pad) { this.hint = hint; this.then = then; f = new Field(this) { Text = text }; Zone(Pad, Pad, Pad + Wd, Pad + 100); }
    public override void Destroy() { f.Stop(); base.Destroy(); }
    protected override void Body() { G.Zoom(.92f + .08f * Seen, Pad + Wd / 2f, Pad + 50); G.Glass(Pad, Pad, Wd, 100, 24, Look.Panel); f.Draw(hint, Pad + 22, Pad + 32, 17, Wd - 44); if (Push("no", Pad + Wd - 172, Pad + 73, 74, "Cancel")) Back(); if (Push("yes", Pad + Wd - 90, Pad + 73, 74, "Save", true)) Go(); }
    void Go() { var s = f.Text.Trim(); if (s == "") return; Back(); App.Post(() => then(s)); }
    protected override void Char(char c) => f.Char(c);
    protected override void Key(int k) { if (k == 13) Go(); else base.Key(k); }
}
