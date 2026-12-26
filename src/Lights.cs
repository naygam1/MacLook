namespace MacLook;

/// The three round buttons of the window in front. They sit just above its top left corner: inside it they would cover buttons of the app itself. A window that leaves no room there has them at the left end of the menu bar.
sealed class Lights : Surface
{
    const float Wd = 72, Hg = 26, Gap = 5, Pad = 2; static readonly List<Lights> all = new(); static IntPtr win, hook; static long since; readonly Mon mon;
    static readonly N.EventProc moved = (_, _, h, what, _, _, _) => { if (h != win || what != 0) return; try { Follow(); } catch (Exception e) { App.Log(e); } }; // Windows calls this directly, so an error in here would end the program
    /// The screen whose menu bar has them now, and which of them the window can use (see Buttons).
    public static RECT? InBar { get; private set; } public static int Works { get; private set; }

    /// One for each screen, because screens can have different sizes of everything.
    public Lights(Mon m) : base(m, 0, 0, Wd + 2 * Pad, Hg + 2 * Pad, false) { mon = m; Zone(Pad, Pad, Pad + Wd, Pad + Hg); all.Add(this); }

    /// Looks which window is in front now.
    public static void Aim()
    {
        var h = !Shell.Gaming && Shell.Front is { Exe: not "" } f && N.Handles().Contains(f.H) && (f.H == win || N.Obeys(f.H)) ? f.H : 0;
        if (h != 0) { long s = N.GetWindowLongPtrW(h, -16); Works = 1 | ((s & 0x20000) != 0 ? 2 : 0) | ((s & 0x10000) != 0 ? 4 : 0); }
        if (h != win)
        {
            win = h; since = Environment.TickCount64; if (hook != 0) N.UnhookWinEvent(hook); hook = 0; foreach (var l in all) { l.Kick("seen", 0); l.Dirty = true; }
            if (h != 0) { uint t = N.GetWindowThreadProcessId(h, out uint p); hook = N.SetWinEventHook(0x800B, 0x800B, 0, moved, p, t, 0); } // tells us when it moves
        }
        Follow();
    }
    /// Puts them where the window is now.
    public static void Follow()
    {
        Lights to = null; RECT? bar = null;
        if (win != 0 && !Mission.Shown && N.IsWindowVisible(win) && !N.IsIconic(win))
        {
            var r = N.Frame(win); var on = all.MaxBy(l => Math.Max(0, Math.Min(l.mon.R.R, r.R) - Math.Max(l.mon.R.L, r.L)) * (long)Math.Max(0, Math.Min(l.mon.R.B, r.B) - Math.Max(l.mon.R.T, r.T)));
            if (Spot(r, Shell.Area(on.mon), (int)(Wd * on.Z), (int)((Hg + Gap) * on.Z)) is { } p) { to = on; int x = p.X - (int)(Pad * on.Z), y = p.Y - (int)(Pad * on.Z); if (x != on.X || y != on.Y) on.Move(x, y); if (!on.Visible) { on.Kick("seen", 0); on.Show(true); } }
            else bar = (Shell.Bars.Find(b => b.Mon.R.Equals(on.mon.R)) ?? Shell.Bars.Find(b => b.Mon.Primary))?.Mon.R;
        }
        foreach (var l in all) if (l != to) l.Show(false); if (!Equals(bar, InBar)) { InBar = bar; foreach (var b in Shell.Bars) b.Dirty = true; }
    }
    /// Their top left corner for a window at r. Null = no room between the menu bar and the window, or they would lie on the dock.
    public static POINT? Spot(RECT r, RECT area, int w, int h) => r.T - h < area.T || r.T > area.B ? null : new POINT { X = Math.Clamp(r.L, area.L, area.R - w), Y = r.T - h };

    /// 0 = close, 1 = minimize, 2 = as large as the screen, or back.
    public static void Do(int i)
    {
        if (i < 0 || win == 0 || Environment.TickCount64 - since < 400) return; // the second half of a double click must not close the next window as well
        if (i == 0) N.PostMessageW(win, 0x10, 0, 0); else if (i == 1) Lids.Down(win); else N.ShowWindowAsync(win, N.IsZoomed(win) ? 9 : 3);
    }
    /// No glass: that would have to be drawn again for every picture of a moving wallpaper.
    protected override void Draw() { if (Down) Pop.Down(); G.Alpha = Ease("seen", 1, .22f); G.Box(Pad, Pad, Wd, Hg, Hg / 2, Look.Gray(Look.Dark ? .12f : .97f, .90f)); G.Ring(Pad, Pad, Wd, Hg, Hg / 2, Look.Line); Do(Buttons(Pad + 15, Pad + Hg / 2, Works)); }
}
