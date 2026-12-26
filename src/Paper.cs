using Vortice.DirectWrite;
namespace MacLook;

/// Where a note is written, in front of its widget. Every change is kept at once.
sealed class Paper : Pop
{
    const int Pad = 40, Wd = 360, Hg = 360, In = 20, Top = 52, Room = Hg - Top - 50, Most = 4000; const float Size = 14.5f; readonly Placed p; string t; int at, from; float scroll; bool still, seek = true; IDWriteTextLayout l; readonly Stack<(string t, int at)> old = new();
    static float Mid(float v, float half, float low, float high) => Math.Clamp(v - half, low, Math.Max(low, high - 2 * half));
    /// x, y = the middle of the widget on the screen.
    public Paper(Mon m, Placed p, int x, int y) : base("paper", m, Mid((x - m.R.L) / m.Z, Wd / 2f, 8, m.Wd - 8) - Pad, Mid((y - m.R.T) / m.Z, Hg / 2f, 36, m.Hg - 8) - Pad, Wd + 2 * Pad, Hg + 2 * Pad) { this.p = p; t = p.Arg; at = from = t.Length; Zone(Pad, Pad, Pad + Wd, Pad + Hg); App.Every("caret", 530, () => { still = !still; Dirty = true; }); }
    public override void Destroy() { App.Stop("caret"); base.Destroy(); l?.Dispose(); l = null; }

    protected override void Body()
    {
        float x = Pad + In, y = Pad + Top, w = Wd - 2 * In; l ??= G.Page(t, Size, w); G.Zoom(.92f + .08f * Seen, Pad + Wd / 2f, Pad + Hg / 2f); G.Glass(Pad, Pad, Wd, Hg, 26, Look.Panel); G.Sym("square_pencil", x + 8, Pad + 27, 17, Face.Gold(Look.Dark)); G.Text("Note", x + 24, Pad + 27.5f, 15, Look.Ink, 700);
        if (Drag("text", Pad, y - 6, Wd, Room + 12)) Go(Hit(MX - x, MY - y + scroll), Shift || DragX != 0 || DragY != 0);
        var line = l.HitTestTextPosition((uint)at, false, out var c); float tall = l.Metrics.Height, most = Math.Max(0, tall - Room); if (seek) { seek = false; scroll = Math.Clamp(scroll, c.Y + line.Height - Room, c.Y); } scroll = Math.Clamp(scroll - Wheel * 50, 0, most); float s = Ease("s", scroll, .14f);
        G.Clip(new(Pad, y - 2, Wd, Room + 4)); if (at != from) foreach (var r in l.HitTestTextRange((uint)Math.Min(at, from), (uint)Math.Abs(at - from), x, y - s)) G.Box(r.Left, r.Top, Math.Max(4, r.Width), r.Height, 3, Look.Accent.At(.35f)); if (t == "") G.Text("Write something", x, y + line.Height / 2, Size, Look.Soft.At(.38f)); else G.Page(l, x, y - s, Look.Ink); if (!still) G.Box(x + c.X - .8f, y + c.Y - s + 1, 1.6f, line.Height - 2, .8f, Look.Accent); G.Clip(null);
        G.Text(t.Length >= Most ? "The note is full" : "Saved by itself", x, Pad + Hg - 25, 11.5f, Look.Soft); if (Push("done", Pad + Wd - 88, Pad + Hg - 25, 70, "Done", true)) Back();
    }

    static bool Shift => HotKeys.Down(16); static bool Ctrl => HotKeys.Down(17);
    int Hit(float x, float y) { var m = l.HitTestPoint(x, y, out var late, out _); int i = Math.Min((int)m.TextPosition + (late ? (int)m.Length : 0), t.Length); return late && i > 0 && t[i - 1] == '\n' ? i - 1 : i; } // behind the end of a line lies its line break, not the next line
    void Go(int to, bool more) { to = Math.Clamp(to, 0, t.Length); at = to; if (!more) from = at; seek = true; still = false; Dirty = true; }
    int Step(int i, int d) { i = Math.Clamp(i + d, 0, t.Length); return i > 0 && i < t.Length && char.IsLowSurrogate(t[i]) ? i + d : i; }
    int Word(int i, int d) { do i = Step(i, d); while (i > 0 && i < t.Length && !(char.IsWhiteSpace(t[i - 1]) && !char.IsWhiteSpace(t[i]))); return i; }
    /// Puts text where the mark is, or in place of what is marked.
    void Put(string s)
    {
        int a = Math.Min(at, from), b = Math.Max(at, from); if (s == "" && a == b) return; int free = Most - t.Length + b - a; if (s.Length > free) s = s[..free]; if (s.Length != 1 || char.IsWhiteSpace(s[0]) || a != b || old.Count == 0) old.Push((t, at)); Turn(t[..a] + s + t[b..], a + s.Length);
    }
    void Turn(string now, int to) { t = now; l?.Dispose(); l = null; Go(to, false); Board.Note(p, t); }
    static void Clip(Action a) { try { a(); } catch (Exception e) { App.Log("clipboard: " + e.Message); } } // another app may have it open just now
    protected override void Char(char c)
    {
        string marked = t[Math.Min(at, from)..Math.Max(at, from)]; switch ((int)c)
        {
            case 1: from = 0; at = t.Length; Dirty = true; break; case 3 or 24: if (marked != "") Clip(() => { System.Windows.Forms.Clipboard.SetText(marked.ReplaceLineEndings()); if (c == 24) Put(""); }); break; case 22: Clip(() => Put(System.Windows.Forms.Clipboard.GetText().ReplaceLineEndings("\n"))); break;
            case 26: if (old.TryPop(out var o)) Turn(o.t, o.at); break; case 13: Put("\n"); break; case 8: case 127: if (at == from) from = c == 8 ? Step(at, -1) : Word(at, -1); Put(""); break; default: if (c >= 32) Put(c.ToString()); break;
        }
    }
    protected override void Key(int k)
    {
        if (l == null) l = G.Page(t, Size, Wd - 2 * In); var m = l.HitTestTextPosition((uint)at, false, out var c); switch (k)
        {
            case 37 or 39: int d = k - 38; if (at != from && !Shift && !Ctrl) Go(d < 0 ? Math.Min(at, from) : Math.Max(at, from), false); else Go(Ctrl ? Word(at, d) : Step(at, d), Shift); break;
            case 38: Go(c.Y < 1 ? 0 : Hit(c.X, c.Y - 2), Shift); break; case 40: Go(c.Y + m.Height + 1 > l.Metrics.Height ? t.Length : Hit(c.X, c.Y + m.Height + 2), Shift); break;
            case 36: Go(Ctrl ? 0 : Hit(-9, c.Y + 2), Shift); break; case 35: Go(Ctrl ? t.Length : Hit(9999, c.Y + 2), Shift); break; case 46: if (at == from) from = Ctrl ? Word(at, 1) : Step(at, 1); Put(""); break; default: base.Key(k); break;
        }
    }
}
