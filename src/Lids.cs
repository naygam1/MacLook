using System.Collections.Concurrent;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.Mathematics;
namespace MacLook;

static unsafe partial class N
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct THUMB { public uint f; public RECT to, from; public byte see; public int on, inner; }
    [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr to, IntPtr from, out IntPtr id);
    [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr id);
    [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr id, ref THUMB t);
    [DllImport(U)] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport(U)] public static extern bool IsHungAppWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct PLACE { public uint cb, f, show; public POINT small, large; public RECT free; }
    [DllImport(U)] public static extern bool GetWindowPlacement(IntPtr h, ref PLACE p);
    [DllImport(U)] public static extern bool SetWindowPlacement(IntPtr h, ref PLACE p);
    [DllImport(U)] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport(U)] public static extern bool PostThreadMessageW(uint thread, uint m, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport(U)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr to, POINT* at, POINT* size, IntPtr from, POINT* start, uint key, uint* blend, uint f);
    /// Gives a layered window its picture.
    public static void Fill(IntPtr h, int[] px, int w)
    {
        var i = Info(w, px.Length / w); var m = CreateCompatibleDC(0); var b = CreateDIBSection(0, ref i, 0, out uint* bits, 0, 0); var old = SelectObject(m, b); Marshal.Copy(px, 0, (IntPtr)bits, px.Length);
        POINT size = new() { X = w, Y = px.Length / w }, start = default; uint blend = 0x1FF0000; UpdateLayeredWindow(h, 0, null, &size, m, &start, 0, &blend, 2); SelectObject(m, old); DeleteObject(b); DeleteDC(m);
    }
}

/// Where a window has its own buttons. Mid = the middle of cross, square and line, counted from its right edge. Down = how far down they are. Half = half the width of a patch over one of them.
/// Pic = that corner without them, W wide. Round = the part at its right end that belongs to the round corner of the window.
sealed record Signs(int[] Mid, int Down, int Half, int W, int Round, int[] Pic);

/// Hides the buttons that Windows apps have on the right, because the round ones do their job. Every app draws its own, so they can't be switched off: a small window lies on them and shows the empty title bar around them instead, live.
/// The apps themselves are not changed, so without Mac Look their buttons are simply back. Only windows that get the round buttons lose the others (see Lights.Aim).
/// Windows' own effects show the real buttons while a window grows or opens, so those are off for these windows, except when one is minimized: the dock effect needs them (see Genie).
static class Lids
{
    sealed class Lid { public IntPtr Win, Me, Hook; public volatile Signs At; public Signs Has; public volatile int Turn; public bool Open = true, Full, On; public int X, Y; public volatile int Cut; public long Wait, Left; public (int x, int y, bool full) From; public readonly List<IntPtr> Parts = new(); }
    static readonly ConcurrentDictionary<IntPtr, Lid> all = new(), mine = new(); static uint thread; static List<Mon> mons; static N.WndProc proc; static N.EventProc moved, front;

    /// In its own thread, so a lid keeps up with its window while the rest is busy drawing.
    public static void Start() => new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "lids" }.Start();
    static void Try(Action a) { try { a(); } catch (Exception e) { App.Log(e); } } // Windows calls most of this directly, so an error in here would end the program
    static void Loop()
    {
        thread = N.GetCurrentThreadId(); proc = Route; var c = new N.WNDCLASSEX { cb = Marshal.SizeOf<N.WNDCLASSEX>(), style = 8, proc = proc, name = "MacLookLid", cursor = N.LoadCursorW(0, 32512) }; N.RegisterClassExW(ref c);
        moved = (_, what, h, part, _, _, _) => { if (part == 0 && all.TryGetValue(h, out var l)) Try(() => { if (what == 0x8001) Drop(l); else Place(l); }); };
        front = (_, _, h, _, _, _, _) => Try(() => { if (all.TryGetValue(h, out var l)) { Place(l); Look(l); } else Sweep(); });
        N.SetWinEventHook(3, 3, 0, front, 0, 0, 2); N.SetTimer(0, 0, 400, 0); Try(Sweep);
        while (N.GetMessageW(out var m, 0, 0, 0) > 0) if (m.m == 0x113) Try(Sweep); else if (m.m == 0x400) { if (all.TryGetValue(m.w, out var l)) Try(() => Place(l)); } else N.DispatchMessageW(ref m);
    }
    static void Sweep()
    {
        if (Shell.Gaming) { foreach (var l in all.Values) Drop(l); return; }
        mons = N.Monitors(); var open = N.Handles(); foreach (var l in all.Values) { l.Open = open.Contains(l.Win); if (!N.IsWindow(l.Win)) { Drop(l); continue; } Place(l); if (Environment.TickCount64 > l.Wait) N.Still(l.Win, true); }
        foreach (var h in open) if (!all.ContainsKey(h) && !N.IsIconic(h) && N.Obeys(h)) { var l = all[h] = new Lid { Win = h, Full = N.IsZoomed(h) }; uint t = N.GetWindowThreadProcessId(h, out uint p); l.Hook = N.SetWinEventHook(0x8001, 0x800B, 0, moved, p, t, 0); Look(l); }
    }
    /// A window was put somewhere else in the order, and its lid has to go with it. Twice, because the window may take a moment.
    public static void Follow(IntPtr h) { void Now() => N.PostThreadMessageW(thread, 0x400, h, 0); Now(); Task.Delay(40).ContinueWith(_ => Now()); }
    /// Minimizes a window with the dock effect.
    public static void Down(IntPtr h) { Stage.Last(h); if (all.TryGetValue(h, out var l)) l.Wait = Environment.TickCount64 + 1000; N.Still(h, false); N.ShowWindowAsync(h, 6); }
    public static void Stop() { foreach (var l in all.Values) N.Still(l.Win, false); }
    static void Drop(Lid l) { l.Turn++; N.Still(l.Win, false); all.TryRemove(l.Win, out _); N.UnhookWinEvent(l.Hook); foreach (var p in l.Parts) N.DwmUnregisterThumbnail(p); if (l.Me == 0) return; mine.TryRemove(l.Me, out _); N.DestroyWindow(l.Me); }

    /// Puts a lid directly above its window, so whatever covers the window covers the lid as well.
    static void Place(Lid l)
    {
        bool down = N.IsIconic(l.Win), on = l.Open && !down && N.IsWindowVisible(l.Win) && !Stage.Waits(l.Win), full = N.IsZoomed(l.Win); if (on && full != l.Full) { l.Full = full; Look(l); }
        if (!down) l.Left = 0; else if (l.On && Environment.TickCount64 < l.Wait) { if (l.Left == 0) { l.Left = Environment.TickCount64; Task.Delay(50).ContinueWith(_ => N.PostThreadMessageW(thread, 0x400, l.Win, 0)); } if (Environment.TickCount64 - l.Left < 40) return; } // with the dock effect the window is on the screen a moment longer
        var a = l.At; var r = N.Frame(l.Win); on = on && a != null && ((N.GetWindowLongPtrW(l.Win, -16) & 0xC00000) == 0xC00000 || !mons.Any(m => r.L <= m.R.L && r.T <= m.R.T && r.R >= m.R.R && r.B >= m.R.B)); // an app that fills the whole screen shows no buttons
        if (!on) { if (!l.On) return; l.On = false; N.ShowWindow(l.Me, 0); if (l.Left != 0) { l.Wait = l.Left = 0; N.Still(l.Win, true); } return; }
        int top = r.T; if (full) r = Crop(r); l.Cut = r.T - top;
        if (l.Me == 0) { l.Me = N.CreateWindowExW(0x8080080, "MacLookLid", "MacLook", 0x80000000, 0, 0, 0, 0, 0, 0, 0, 0); mine[l.Me] = l; }
        bool other = !ReferenceEquals(a, l.Has); N.GetWindowRect(l.Win, out var w); var from = (r.R - a.W - w.L, r.T - w.T, full); if (other || from != l.From) { bool fresh = other || full != l.From.full; l.Has = a; l.From = from; Paint(l, fresh); }
        bool high = (N.GetWindowLongPtrW(l.Win, -20) & 8) != 0; if (high != ((N.GetWindowLongPtrW(l.Me, -20) & 8) != 0)) N.SetWindowPos(l.Me, high ? -1 : -2, 0, 0, 0, 0, 0x13);
        var over = l.Win; for (int i = 0; i < 60; i++) { over = N.GetWindow(over, 3); if (over == 0 || over == l.Me || N.IsWindowVisible(over)) break; } bool there = over == l.Me; int x = r.R - a.W;
        if (l.On && there && !other && x == l.X && r.T == l.Y) return; l.On = true; l.X = x; l.Y = r.T; N.SetWindowPos(l.Me, there ? 0 : N.GetWindow(l.Win, 3), x, r.T, a.W, 2 * a.Down, there ? 0x54u : 0x50u);
    }
    /// What can be seen of a full-size window: some reach a little past the edges.
    static RECT Crop(RECT r) => mons.Find(m => m.R.L <= (r.L + r.R) / 2 && m.R.R > (r.L + r.R) / 2 && m.R.T <= (r.T + r.B) / 2 && m.R.B > (r.T + r.B) / 2)?.Work is { } a ? new() { L = Math.Max(r.L, a.L), T = Math.Max(r.T, a.T), R = Math.Min(r.R, a.R), B = Math.Min(r.B, a.B) } : r;
    /// The title bar as it is, and over each sign the column on its left, which fades into the one on its right. Under it lies a still picture of the same, because Windows shows nothing for a moment when the window changes its size.
    static void Paint(Lid l, bool fresh)
    {
        var a = l.Has; int n = 0, g = a.Half, top = l.From.full ? 0 : 1, end = a.W - (l.From.full ? 0 : a.Round), high = 2 * a.Down; var (x, y, _) = l.From; // the border and the round corner stay the window's own
        if (fresh) { var px = new int[a.Pic.Length]; for (int i = 0; i < px.Length; i++) px[i] = i / a.W >= top && i % a.W < end ? a.Pic[i] : 1 << 24; N.Fill(l.Me, px, a.W); } // almost see-through, but it still catches the mouse
        void Part(int from, int wide, int to, int till, int see)
        {
            if (n == l.Parts.Count) { N.DwmRegisterThumbnail(l.Me, l.Win, out var id); l.Parts.Add(id); }
            var t = new N.THUMB { f = 31, to = new() { L = to, T = top, R = till, B = high }, from = new() { L = x + from, T = y + top, R = x + from + wide, B = y + high }, see = (byte)see, on = 1 }; N.DwmUpdateThumbnailProperties(l.Parts[n++], ref t);
        }
        Part(0, end, 0, end, 255); foreach (int c in a.Mid) { int m = a.W - c - g; Part(m - 1, 1, m, m + 2 * g, 255); for (int k = 1; k < 7; k++) Part(m + 2 * g, 1, m + 2 * g * k / 7, m + 2 * g * (k + 1) / 7, 255 * k / 7); }
        for (; l.Parts.Count > n; l.Parts.RemoveAt(n)) N.DwmUnregisterThumbnail(l.Parts[n]);
    }
    static Lid held; static POINT grip; static RECT at; static bool moving;
    /// A lid is part of the title bar: a click brings the window to the front, a double click makes it large or small again, and it can be moved there.
    /// The app is told nothing of the mouse. Every way to pass the button on ends with an app that waits forever for it to be let go.
    static IntPtr Route(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        if (m == 0x21) return 3; if (!mine.TryGetValue(h, out var lid)) return N.DefWindowProcW(h, m, w, l);
        if (m == 0x201) { held = lid; moving = false; N.GetCursorPos(out grip); N.SetCapture(h); N.SetForegroundWindow(lid.Win); }
        else if (m == 0x203) { if ((N.GetWindowLongPtrW(lid.Win, -16) & 0x10000) != 0) N.ShowWindowAsync(lid.Win, N.IsZoomed(lid.Win) ? 9 : 3); }
        else if (m == 0x200 && held == lid && (w & 1) != 0) Drag(lid);
        else if (m is 0x202 or 0x215) { if (held == lid && moving) { var (win, was) = (lid.Win, at); App.Post(() => Stage.Dropped(win, was)); } held = null; if (m == 0x202) N.ReleaseCapture(); }
        else return N.DefWindowProcW(h, m, w, l); return 0;
    }
    static void Drag(Lid l)
    {
        N.GetCursorPos(out var c); if (!moving && Math.Abs(c.X - grip.X) < 5 && Math.Abs(c.Y - grip.Y) < 5) return;
        if (!moving)
        {
            moving = true; App.Post(() => Stage.Hold(l.Win)); N.GetWindowRect(l.Win, out at); if (N.IsZoomed(l.Win)) { var p = new N.PLACE { cb = 44 }; N.GetWindowPlacement(l.Win, ref p); at.L = grip.X - (int)((long)(grip.X - at.L) * p.free.W / at.W); N.ShowWindowAsync(l.Win, 9); } // a full-size window gets its own size back, under the mouse
        }
        N.SetWindowPos(l.Win, 0, at.L + c.X - grip.X, at.T + c.Y - grip.Y, 0, 0, 0x4015);
    }

    /// Takes the signs out of our own copy of a window too: for the dock effect, Mission Control, and what is seen through the glass. w = how wide the copy is.
    public static void Clean(IntPtr h, ID3D11Texture2D pic, int w)
    {
        if (!all.TryGetValue(h, out var l) || l.At is not { } a) return; int g = a.Half; if (pic.Description is var d && (d.Width < w || d.Height < l.Cut + 2 * a.Down)) return; foreach (int c in a.Mid) { int x = w - c - g; if (x >= 2 * g && c >= g) G.Ctx.CopySubresourceRegion(pic, 0, (uint)x, (uint)l.Cut, 0, pic, 0, new Box(x - 2 * g, l.Cut, 0, x, l.Cut + 2 * a.Down, 1)); } // a copy from outside the picture can take the graphics driver down
    }

    /// Looks for the signs, several times while an app is still starting. What was found before counts until then.
    static void Look(Lid l)
    {
        int turn = ++l.Turn; long s = N.GetWindowLongPtrW(l.Win, -16); int want = 1 + ((s & 0x20000) != 0 ? 1 : 0) + ((s & 0x10000) != 0 ? 1 : 0); void Tell(Signs at) { l.At = at; N.PostThreadMessageW(thread, 0x400, l.Win, 0); }
        Task.Run(() => { for (int i = 0; i < 24; i++) { N.DCompositionWaitForCompositorClock(0, 0, 50); N.PostThreadMessageW(thread, 0x400, l.Win, 0); } }); // Windows tells of a change before it is done with it, and may lift the window over its lid once more
        Task.Run(async () =>
        {
            try
            {
                int best = 0; for (int ms = 0; ms < 5000 && best < want; ms = ms * 2 + 50) { if (ms > 0) await Task.Delay(ms); if (turn != l.Turn || N.IsIconic(l.Win)) return; var at = Read(l.Win); if (turn != l.Turn) return; if (at?.Mid.Length > best) { best = at.Mid.Length; Tell(at); } }
                if (best == 0) Tell(null);
            }
            catch (Exception e) { App.Log(e); }
        });
    }
    /// Reads the top right corner out of the window's own picture, so nothing that lies on it is in the way.
    static Signs Read(IntPtr h)
    {
        if (N.IsHungAppWindow(h)) return null; N.GetWindowRect(h, out var o); var r = N.Frame(h); if (N.IsZoomed(h)) r = Crop(r); float z = N.GetDpiForWindow(h) / 96f; int w = Math.Min((int)(240 * z), r.W), hg = Math.Min((int)(56 * z), r.H), x = r.R - w - o.L, y = r.T - o.T; if (w < 60 || hg < 30 || x < 0 || y < 0) return null;
        using var b = new System.Drawing.Bitmap(x + w, y + hg, PixelFormat.Format32bppRgb); using (var g = System.Drawing.Graphics.FromImage(b)) { var dc = g.GetHdc(); N.PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
        return Find(b, x, y, w, hg, z, (N.GetWindowLongPtrW(h, -16) & 0x30000) == 0x20000);
    }
    /// Finds cross, square and line by their look. Null = there is no cross in the corner. pale = the window can't be made large, so its square may be there but too faint to see.
    public static Signs Find(System.Drawing.Bitmap pic, int px, int py, int w, int h, float z, bool pale = false)
    {
        var p = new int[w * h]; var data = pic.LockBits(new(px, py, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); for (int i = 0; i < h; i++) Marshal.Copy(data.Scan0 + i * data.Stride, p, i * w, w); pic.UnlockBits(data);
        static int Off(int a, int b) => Math.Max(Math.Abs((a >> 16 & 255) - (b >> 16 & 255)), Math.Max(Math.Abs((a >> 8 & 255) - (b >> 8 & 255)), Math.Abs((a & 255) - (b & 255))));
        int far = (int)(14 * z), edge = w - 1 - (int)(4 * z); var ink = new bool[p.Length]; for (int i = 0; i < p.Length; i++) { int x = i % w, y = i - x, a = p[y + Math.Max(x - far, 0)], c = p[y + Math.Min(x + far, edge)], unlike = Math.Min(Off(p[i], a), Off(p[i], c)); ink[i] = unlike > 20 && Off(a, c) < unlike; } // stands out from what is left and right of it, so the background may be a picture
        var seen = new bool[p.Length]; var todo = new Stack<int>(); var found = new List<(int l, int t, int r, int b)>(); for (int i = 0; i < p.Length; i++)
        {
            if (!ink[i] || seen[i]) continue; int l = w, t = h, r = 0, b = 0; seen[i] = true; todo.Push(i); while (todo.TryPop(out int k))
            {
                int x = k % w, y = k / w; l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y);
                for (int v = Math.Max(y - 1, 0); v <= Math.Min(y + 1, h - 1); v++) for (int u = Math.Max(x - 1, 0); u <= Math.Min(x + 1, w - 1); u++) { int j = v * w + u; if (ink[j] && !seen[j]) { seen[j] = true; todo.Push(j); } }
            }
            found.Add((l, t, r, b));
        }
        bool Cross(int l, int t, int r, int b) { bool Near(int i) => ink[i] || ink[i - 1] || i + 1 < ink.Length && ink[i + 1]; int n = 0, mx = (l + r) / 2, my = (t + b) / 2; for (int i = 0; i <= r - l; i++) { int y = (t + i * (b - t) / (r - l)) * w; if (Near(y + l + i)) n++; if (Near(y + r - i)) n++; } return n >= 1.5f * (r - l + 1) && !ink[t * w + mx] && !ink[b * w + mx] && !ink[my * w + l] && !ink[my * w + r]; }
        var mid = new List<float>(); float down = 0, size = 0; foreach (var (l, t, r, b) in found.OrderByDescending(f => f.r))
        {
            float bw = (r - l + 1) / z, bh = (b - t + 1) / z, c = w - (l + r + 1) / 2f, d = (t + b + 1) / 2f; if (bw is < 7 or > 15 || bh > 15) continue;
            if (mid.Count == 0) { if (c > 36 * z || d > 28 * z || bh < 7 || Math.Abs(bw - bh) > 3 || !Cross(l, t, r, b)) continue; down = d; }
            else if (pale && mid.Count == 1 && Math.Abs(d - down) <= 4 * z && (c - mid[0]) / z is > 52 and <= 104) mid.Add((c + mid[0]) / 2);
            else if (Math.Abs(d - down) > 4 * z || (c - mid[^1]) / z is < 26 or > 52 || mid.Count == 2 && Math.Abs(c - 2 * mid[1] + mid[0]) > 3 * z) continue;
            mid.Add(c); size = Math.Max(size, Math.Max(bw, bh)); if (mid.Count == 3) break;
        }
        if (mid.Count == 0) return null; var at = mid.Select(m => (int)MathF.Round(m)).ToArray(); int dn = (int)MathF.Round(down), half = (int)MathF.Ceiling((size / 2 + 1.5f) * z), wide = Math.Min(w, at[^1] + (at.Length > 1 ? at[1] - at[0] : Math.Min((int)(46 * z), 2 * at[0])) / 2); if (at[0] <= half || wide - at[^1] <= half) return null;
        var corner = new int[wide * 2 * dn]; for (int i = 0; i < corner.Length; i++) corner[i] = p[i / wide * w + w - wide + i % wide] | 255 << 24;
        foreach (int c in at) for (int y = 0; y < 2 * dn; y++) for (int l = y * wide + wide - c - half, k = 0; k < 2 * half; k++) { int Mix(int s) => ((corner[l - 1] >> s & 255) * (2 * half - k) + (corner[l + 2 * half] >> s & 255) * k) / (2 * half) << s; corner[l + k] = 255 << 24 | Mix(16) | Mix(8) | Mix(0); }
        return new(at, dn, half, wide, (int)(9 * z), corner);
    }
}
