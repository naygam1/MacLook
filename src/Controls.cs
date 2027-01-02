using System.Runtime.InteropServices;
using Vortice.Mathematics;
namespace MacLook;

/// The controls that panels and the settings share.
abstract partial class Surface
{
    /// Returns true while it is being moved. v goes from 0 to 1; ticks = it stops at so many places.
    protected bool Slider(string id, float x, float y, float w, ref float v, Color4? fill = null, int ticks = 0)
    {
        bool moved = false; if (Drag(id, x - 6, y - 14, w + 12, 28)) { float n = Math.Clamp((MX - x - 10) / (w - 20), 0, 1); if (ticks > 1) n = MathF.Round(n * (ticks - 1)) / (ticks - 1); moved = n != v; v = n; }
        float s = Ease(id + "v", v, .10f), big = Ease(id + "b", Active == id, .18f), k = x + 10 + (w - 20) * s; G.Box(x, y - 3, w, 6, 3, Look.Fill(1.6f)); G.Box(x, y - 3, k - x, 6, 3, fill ?? Look.Accent);
        if (ticks > 1) for (int i = 0; i < ticks; i++) G.Box(x + 9.5f + (w - 20) * i / (ticks - 1), y + 7, 1, 4, 0, Look.Soft.At(.5f));
        float kw = 24 + 5 * big, kh = 16 + 3 * big; G.Box(k - kw / 2 - 1, y - kh / 2, kw + 2, kh + 2, kh / 2 + 1, Look.Gray(0, .10f)); G.Box(k - kw / 2 - .5f, y - kh / 2 - .5f, kw + 1, kh + 1.5f, kh / 2 + .5f, Look.Gray(0, .14f)); G.Box(k - kw / 2, y - kh / 2, kw, kh, kh / 2, Look.Gray(1)); return moved;
    }
    /// Returns true when it was switched.
    protected bool Switch(string id, float x, float y, bool on)
    {
        bool hit = Click(id, x - 4, y - 14, 46, 28); float t = Ease(id, on ? 1 : 0, .26f, .85f), p = Ease(id + "p", Active == id, .16f), c = Math.Clamp(t, 0, 1); G.Box(x, y - 10, 38, 20, 10, Look.Fill(1.9f)); if (c > 0) G.Box(x, y - 10, 38, 20, 10, Look.Accent.At(c));
        if (Set.I.Hearts) { float hx = x + 10 + 18 * t; G.Sym("heart_fill", hx, y + .8f, 15 + 2 * p, Look.Gray(0, .18f)); G.Sym("heart_fill", hx, y, 15 + 2 * p, Look.Gray(1)); return hit; }
        float kw = 21 + 3 * p, kx = x + 2 + (34 - kw) * t; G.Box(kx - .5f, y - 7.5f, kw + 1, 16.5f, 8.25f, Look.Gray(0, .16f)); G.Box(kx, y - 8, kw, 16, 8, Look.Gray(1)); return hit;
    }
    protected bool Push(string id, float x, float y, float w, string text, bool main = false, float h = 26)
    {
        bool hit = Click(id, x, y - h / 2, w, h); float p = Ease(id, Active == id && Over(x, y - h / 2, w, h), .12f); G.Box(x, y - h / 2, w, h, h / 2, main ? Look.Accent : Look.Fill(1.5f)); if (p > .01f) G.Box(x, y - h / 2, w, h, h / 2, Look.Gray(Look.Dark ? 1 : 0, .14f * p)); G.Text(text, x + w / 2, y - .5f, 13, main ? Look.Gray(1) : Look.Ink, 500, 0, w - 12); return hit;
    }
    protected static float Wide(string[] names) => names.Sum(n => G.Wide(n, 12.5f, 500) + 26);
    /// One of a few names; w = Wide(names).
    protected bool Pick(string id, float x, float y, float w, string[] names, ref int v)
    {
        G.Box(x, y - 13, w, 26, 13, Look.Fill(1.1f)); float px = x, sx = 0, sw = 0; bool hit = false; for (int i = 0; i < names.Length; i++) { float iw = G.Wide(names[i], 12.5f, 500) + 26; if (i == v) { sx = px; sw = iw; } px += iw; }
        float ax = Ease(id + "x", sx - x, .26f, .86f) + x, aw = Ease(id + "w", sw, .26f, .86f); G.Box(ax + 1.5f, y - 11.5f, aw - 3, 23, 11.5f, Look.Accent); px = x; for (int i = 0; i < names.Length; i++) { float iw = G.Wide(names[i], 12.5f, 500) + 26; G.Text(names[i], px + iw / 2, y - .5f, 12.5f, i == v ? Look.Gray(1) : Look.Ink, 500, 0); if (Click(id + i, px, y - 13, iw, 26) && v != i) { v = i; hit = true; } px += iw; } return hit;
    }
    /// A bar of colours.
    protected bool Band(string id, float x, float y, float w, ref float v, Func<float, Color4> col)
    {
        G.Dot(x, y, 7, col(0)); G.Dot(x + w, y, 7, col(1)); for (int i = 0; i < 80; i++) G.Box(x + w * i / 80, y - 7, w / 80 + .8f, 14, 0, col(i / 79f)); bool hit = false; if (Drag(id, x - 8, y - 11, w + 16, 22)) { float n = Math.Clamp((MX - x) / w, 0, 1); hit = n != v; v = n; } G.Dot(x + w * v, y, 9.5f, Look.Gray(1)); G.Dot(x + w * v, y, 7, col(v)); return hit;
    }
    /// hue 0 to 1; light 0 = black, .5 = the pure colour, 1 = white
    protected static Color4 Hue(float h, float l) { float F(float n) { float k = (n + h * 12) % 12; return l - Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)); } return new(F(0), F(8), F(4)); }
    protected static (float h, float l) Hsl(uint c) { var v = Look.Rgb(c); float a = Math.Max(v.X, Math.Max(v.Y, v.Z)), b = Math.Min(v.X, Math.Min(v.Y, v.Z)), d = a - b; if (d < .001f) return (0, a); float h = a == v.X ? (v.Y - v.Z) / d + 6 : a == v.Y ? (v.Z - v.X) / d + 2 : (v.X - v.Y) / d + 4; return (h % 6 / 6, (a + b) / 2); }
    /// Lets something glide to the place that draws it near, and away from there again, instead of jumping. key = that place, or NaN while it only follows the mouse.
    protected float Pull(string id, float to, float key, ref (float at, float seen) o) { if (!key.Equals(o.at)) Kick(id, o.seen - to); o = (key, to + Ease(id, 0, .14f)); return o.seen; }
    readonly Dictionary<string, (string now, string was)> shown = new();
    /// What was shown before in this place, and how far the change has come, from 0 to 1.
    internal (string was, float t) Change(string id, string now, float time)
    {
        ref var f = ref CollectionsMarshal.GetValueRefOrAddDefault(shown, id, out bool had); if (!had) f = (now, null); else if (f.now != now) { f = (now, f.now); Kick("to " + id, 0); }
        float t = Math.Clamp(Ease("to " + id, 1, time), 0, 1); if (t >= 1) f.was = null; return (f.was, t);
    }
    /// A symbol that can become another one: the old one shrinks away while the new one grows in its place.
    internal protected void Sym(string id, string icon, float x, float y, float size, Color4 c, float grow = 1)
    {
        var (was, t) = Change(id, icon, .30f); if (was != null) G.Sym(was, x, y, size, c.At(c.A * (1 - t)), grow * (1 - .5f * t)); G.Sym(icon, x, y, size, c.At(c.A * t), grow * (.5f + .5f * t));
    }
    /// A line that can become another one: the old one leaves upwards while the new one comes from below.
    internal protected void Text(string id, string s, float x, float y, float size, Color4 c, int weight, int align = -1, float max = 0)
    {
        var (was, t) = Change(id, s, .34f); float a = Math.Clamp(1 - 2 * t, 0, 1), b = was == null ? 1 : Math.Clamp(1.6f * t - .6f, 0, 1); if (a > 0 && was != null) G.Text(was, x, y - 9 * t, size, c.At(c.A * a), weight, align, max); G.Text(s, x, y + 9 * (1 - t), size, c.At(c.A * b), weight, align, max);
    }
    /// The picture of what is playing: a new one comes out of the old one. none = draws what is there without a picture.
    internal protected void Cover(float x, float y, float size, float round, bool shadow, Action none)
    {
        var (was, t) = Change("cover", Player.Turn.ToString(), .5f); float all = G.Alpha; void One(Art a, bool shade) { if (a?.Pic != null) G.Icon(a, x, y, size, round, new(0), 0, 1, shade); else none(); }
        if (was != null) One(Player.Was, shadow); G.Alpha = all * t; One(Player.Cover, shadow && was == null); G.Alpha = all;
    }
    /// The three round buttons of a window. works = 1 for the red one, 2 for the yellow one and 4 for the green one, added up; the others are grey. Returns the one that was clicked, or -1.
    protected int Buttons(float x, float y, int works)
    {
        int hit = -1; bool near = Over(x - 12, y - 16, 66, 32); (uint c, string s)[] l = [(0xFF5F57, "xmark"), (0xFEBC2E, "minus"), (0x28C840, "plus")];
        for (int i = 0; i < 3; i++) { float at = x + i * 21; bool can = (works >> i & 1) != 0; G.Dot(at, y, 6.5f, can ? Look.C(l[i].c) : Look.Fill(1.8f)); if (!can) continue; if (near) G.Sym(l[i].s, at, y, 8.5f, Look.Gray(0, .55f)); if (Click("light" + i, at - 10.5f, y - 16, 21, 32)) hit = i; } return hit;
    }
}

/// A line to type in, with a blinking mark at its end.
sealed class Field
{
    public string Text = ""; bool still; readonly Surface on; readonly Action then;
    public Field(Surface s, Action then = null) { on = s; this.then = then; App.Every("caret", 530, () => { still = !still; on.Dirty = true; }); }
    public void Stop() => App.Stop("caret");
    public void Draw(string hint, float x, float y, float size, float max)
    {
        float w = Text == "" ? 0 : G.Wide(Text, size), at = Math.Max(0, w - max); if (at > 0) G.Clip(new(x, y - size, max + 3, 2 * size)); G.Text(Text == "" ? hint : Text, x - at, y, size, Text == "" ? Look.Soft.At(.38f) : Look.Ink); if (!still) G.Box(x + 1 + w - at, y - size * .55f, 1.6f, size * 1.1f, .8f, Look.Accent); if (at > 0) G.Clip(null);
    }
    public void Char(char c)
    {
        var t = Text; if (c == 8) { if (t != "") t = t[..^1]; } else if (c == 127) t = ""; else if (c == 22) { try { t += System.Windows.Forms.Clipboard.GetText().ReplaceLineEndings(" "); } catch { } } else if (c >= 32) t += c; else return; if (t.Length > 120) t = t[..120]; still = false; on.Dirty = true; if (t == Text) return; Text = t; then?.Invoke();
    }
}
