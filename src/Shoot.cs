using Vortice.Mathematics;
namespace MacLook;

/// "MacLook --shot folder [parts]": draws the parts into picture files without showing anything, to check how they look.
static class Shoot
{
    public static void Run(string dir, string[] want)
    {
        Directory.CreateDirectory(dir); foreach (var w in want.Where(w => w.StartsWith("wall="))) Desk.Pretend(w[5..]); foreach (var w in want.Where(w => w.StartsWith("zoom="))) Set.I.Zoom = float.Parse(w[5..], System.Globalization.CultureInfo.InvariantCulture); want = want.Where(w => !w.Contains('=')).ToArray(); var main = N.Monitors().First(m => m.Primary);
        void Wait(int ms) { long t = Environment.TickCount64 + ms; while (Environment.TickCount64 < t) { App.Turn(); Desk.Search(); Thread.Sleep(4); } }
        bool Do(string n) => want.Length == 0 || want.Contains(n); void Save(Surface s, string n) { s.Render(); G.Shot(s, Path.Combine(dir, n + ".png")); }
        if (Do("bar"))
        {
            Shell.Aim(N.Windows().FirstOrDefault(w => !Shell.Finder(w))); foreach (var n in new[] { (IntPtr)32512, 32513, 32514, 32515, 32516, 32518 }) if (N.IconPixels(N.LoadIconW(0, n), out int w, out int h) is { } px) Tray.Items.Add(new TrayIcon { Id = (uint)n, Tip = "Example " + n, Pic = G.Picture(px, w, h) });
            var b = new Bar(main); Shell.Bars.Add(b); b.Show(true); Wait(900); b.Recheck(); b.Tick(); Wait(900); Save(b, "bar"); b.Press(b.W - 225); Wait(900); Save(b, "bar-all"); b.Point(b.W - 330, 14); Wait(500); Save(b, "bar-tip");
        }
        if (want.Contains("widgets"))
        {
            var o = Set.I; var g = new Genie(main.R); g.Show(true); g.Render(); Player.Title = "Midnight Drive"; Player.By = "The Examples"; Player.Any = Player.On = Player.Can = true; Player.Left = Player.Right = 1; Stats.Cpu = .34f; Stats.Gpu = .58f; Stats.Mem = .46f; Stats.Disk = .71f; Battery.Pretend = true; string city = "Cupertino|37.32|-122.03|America/Los_Angeles";
            var l = new List<Placed>(); void P(string k, int size, float x, float y, string arg = "") => l.Add(new() { Kind = k, Size = size, X = 16 + x * 180, Y = 14 + y * 180, Arg = arg }); P("clock", 0, 0, 0); P("calendar", 0, 1, 0); P("weather", 1, 0, 1, city); P("system", 1, 0, 2); P("music", 1, 0, 3); P("weather", 2, 2, 0, city); P("world", 1, 2, 2, Face.Cities); P("calendar", 1, 2, 3); P("reminders", 0, 4, 0); P("weather", 0, 5, 0, city); P("reminders", 1, 4, 1); P("reminders", 2, 4, 2); P("system", 0, 6, 0); P("battery", 0, 7, 0); P("music", 0, 6, 1); P("photos", 0, 7, 1, Path.Combine(App.Home, "docs", "wallpaper.jpg")); P("weather", 1, 6, 2); P("photos", 1, 6, 3);
            var todo = new[] { "Water the plants", "Call grandma", "Finish the video", "Book the train tickets" }.Select(t => new Todo { Text = t }).ToList(); bool was = Look.Dark; foreach (var (n, style, dark) in new[] { ("w-clear", 0, true), ("w-frost", 1, true), ("w-solid", 2, true), ("w-light", 1, false), ("w-solidlight", 2, false) }) { if (want.Length > 1 && !want.Contains(n)) continue; o.WidgetStyle = style; Look.Dark = dark; Board.Pretend(l, todo); Board.Build(); Wait(1300); foreach (var w in Board.Shown) w.Render(); G.Shot(g, Path.Combine(dir, n + ".png"), Board.Shown.ToArray()); } Look.Dark = was;
        }
        if (want.Contains("show")) // the pictures on the GitHub page: --shot docs wall=docs\wallpaper.jpg show, and again with wallpaper-dark.jpg and dark
        {
            bool dark = Look.Dark = want.Contains("dark"); Set.I = new(); Stats.Cpu = .18f; Stats.Gpu = .31f; Stats.Mem = .46f; Stats.Disk = .58f; Player.Title = "Midnight Drive"; Player.By = "The Examples"; Player.Any = Player.On = Player.Can = true; Player.Left = Player.Right = 1; string sys = Environment.SystemDirectory;
            Placed P(string k, int size, float x, float y) => new() { Kind = k, Size = size, X = 16 + x * 180, Y = 44 + y * 180, Arg = k == "weather" ? "Cupertino|37.32|-122.03|America/Los_Angeles" : "" }; Board.Pretend([P("clock", 0, 0, 0), P("calendar", 0, 1, 0), P("weather", 1, 0, 1), P("system", 1, 0, 2)]);
            Item I(string n, string exe) => new() { Name = n, Exe = exe, Launch = exe, Pin = true }; Dock.Pretend([new() { Name = "Finder", Pin = true }, I("Microsoft Edge", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"), I("Notepad", Path.Combine(sys, "notepad.exe")), I("Remote Desktop", Path.Combine(sys, "mstsc.exe")), I("Task Manager", Path.Combine(sys, "Taskmgr.exe")), new() { Name = "System Settings", Launch = Dock.SettingsApp, Pin = true }]);
            var g = new Genie(main.R); g.Show(true); g.Render(); Board.Build(); var d = new Dock(main); Shell.Aim(d); var b = new Bar(main); Shell.Bars.Add(b); b.Show(true); d.Show(true); void All(string n, params Surface[] top) { Wait(4000); b.Recheck(); b.Tick(); Wait(900); G.Shot(g, Path.Combine(dir, n + ".png"), [.. Board.Shown, b, d, .. top]); }
            if (dark) { Lamp.All.Add(new() { H = main.H, V = .7f }); var c = new Center(main); c.Show(true); All("controls", c); } else { SettingsWindow.Toggle(main, 1); All("desktop", SettingsWindow.Open); SettingsWindow.Open.Destroy(); var f = new AppsPanel(main, false); f.Show(true); f.Type("scre"); All("search", f); }
        }
        if (want.Contains("player")) // Do the buttons beside "play" do what they show? Tried on a silent piece of a minute, never on what the user plays.
        {
            const string name = "Mac Look test"; int len = 8000 * 60; var wav = new MemoryStream(); using (var w = new BinaryWriter(wav, System.Text.Encoding.ASCII, true)) { w.Write("RIFF"u8); w.Write(36 + len); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(8000); w.Write(8000); w.Write((short)1); w.Write((short)8); w.Write("data"u8); w.Write(len); w.Write(Enumerable.Repeat((byte)128, len).ToArray()); } wav.Position = 0;
            var it = new Windows.Media.Playback.MediaPlaybackItem(Windows.Media.Core.MediaSource.CreateFromStream(wav.AsRandomAccessStream(), "audio/wav")); var say = it.GetDisplayProperties(); say.Type = Windows.Media.MediaPlaybackType.Music; say.MusicProperties.Title = name; it.ApplyDisplayProperties(say); using var mp = new Windows.Media.Playback.MediaPlayer { Source = it }; var com = mp.CommandManager; int skipped = 0; com.NextReceived += (_, _) => skipped++; mp.Play();
            var r = new List<string>(); void Press(Action a) { if (Player.Title != name) throw new Exception("something else plays now"); a(); } void Settle() { for (int i = 0; i < 12; i++) { Player.Look(); Wait(60); } } double At() => mp.PlaybackSession.Position.TotalSeconds; void Is(string what, bool ok, string but) => r.Add((ok ? "ok     " : "WRONG  ") + what + (ok ? "" : ": " + but));
            for (int i = 0; i < 80 && Player.Title != name; i++) { Player.Look(); Wait(60); } if (Player.Title != name) { File.WriteAllText(Path.Combine(dir, "player.txt"), "the test piece did not show up"); return; }
            Settle(); Is("a piece alone: both buttons jump", (Player.Can, Player.Left, Player.Right) == (true, 2, 2), $"{Player.Can} {Player.Left} {Player.Right}"); double from = At(); for (int i = 0; i < 3; i++) { Press(Player.Next); Wait(80); } Settle(); double by = At() - from; Is("three times on, quickly: 30 s", by is > 30 and < 33, $"{by:0.0} s"); from = At(); Press(Player.Previous); Settle(); by = At() - from; Is("once back: 10 s", by is > -11 and < -8, $"{by:0.0} s"); Press(Player.Previous); Press(Player.Previous); Press(Player.Previous); Settle(); Is("back past the start stops there", At() is >= 0 and < 2, $"{At():0.0} s");
            Press(Player.Toggle); Settle(); from = At(); Press(Player.Next); Settle(); by = At() - from; Is("paused: 10 s on", !Player.On && by is > 9.8 and < 10.2, $"{Player.On} {by:0.0} s"); com.NextBehavior.EnablingRule = Windows.Media.Playback.MediaCommandEnablingRule.Always; Settle(); Press(Player.Next); Settle(); Is("a player with a next piece: skips once", Player.Right == 1 && skipped == 1, $"{Player.Right} {skipped}");
            com.PositionBehavior.EnablingRule = Windows.Media.Playback.MediaCommandEnablingRule.Never; Settle(); from = At(); Press(Player.Previous); Settle(); Is("a player that allows neither: grey, does nothing", Player.Left == 0 && Math.Abs(At() - from) < .3, $"{Player.Left} {At() - from:0.0} s"); r.Add(r.All(l => l.StartsWith("ok")) ? "all good" : "NOT GOOD"); File.WriteAllLines(Path.Combine(dir, "player.txt"), r); return;
        }
        if (want.Contains("another")) // opens programs for real: only for the clean PC
        {
            var r = new List<string>(); foreach (var (open, end) in new[] { ("charmap.exe", "charmap.exe"), ("taskmgr.exe", "Taskmgr.exe"), ("ms-settings:", "") })
            {
                var had = N.Windows().Select(w => w.H).ToList(); N.Open(open); Win w0 = null; for (int i = 0; i < 100 && w0 == null; i++) { Wait(100); w0 = N.Windows().FirstOrDefault(w => !had.Contains(w.H) && (end == "" || w.Exe.EndsWith(end, StringComparison.OrdinalIgnoreCase))); } if (w0 == null) { r.Add(open + ": did not open"); continue; }
                Wait(1500); int one = N.Windows().Count(w => w.Exe == w0.Exe); Dock.Another(open, w0.Exe); Wait(9500); r.Add($"{open}: {one} window, asked for another, now {N.Windows().Count(w => w.Exe == w0.Exe)}; still offered: {!Set.I.Alone.Contains(w0.Exe)}");
            }
            File.WriteAllLines(Path.Combine(dir, "another.txt"), r); return;
        }
        if (want.Contains("screens")) // widgets stay on their monitor, inside it and apart, whatever happens to the screens
        {
            Mon M(int h, int x, int y, int w, int t) { var r = new RECT { L = x, T = y, R = x + w, B = y + t }; return new Mon(h, r, r, x == 0 && y == 0, 1); } var s = new List<string>(); bool good = true; Set.I.WidgetSize = 1; Set.I.Widgets = true;
            Placed P(string k, int size, int on, float x, float y) => new() { Kind = k, Size = size, Screen = on, X = x, Y = y }; var l = new List<Placed> { P("clock", 0, 0, 286, 104), P("calendar", 0, 0, 1366, 734), P("weather", 1, 0, 1186, 14), P("system", 1, 0, 106, 464), P("music", 1, 0, 1546, 374), P("clock", 0, 1, 16, 14), P("reminders", 1, 1, 646, 1454) }; Board.Pretend(l); Dictionary<Placed, RECT> first = null;
            void Look(string n, bool same, (Mon m, List<string> ids)[] now, params (int monitor, int count)[] want)
            {
                N.Pretend = now.ToList(); Board.Build(); var at = Board.Shown.ToDictionary(w => w.P, w => w.GlassZone); first ??= at; var bad = new List<string>();
                foreach (var (p, z) in at) { if (!(z.L >= p.M.R.L && z.T >= p.M.R.T && z.R <= p.M.R.R && z.B <= p.M.R.B)) bad.Add($"{p.Kind} outside at {z.L},{z.T}"); foreach (var (q, y) in at) if (q != p && N.Hits(z, y)) bad.Add($"{p.Kind} on {q.Kind}"); if (same && !first[p].Equals(z)) bad.Add($"{p.Kind} not at its old place"); }
                foreach (var (mon, c) in want) if (at.Keys.Count(p => (int)p.M.H == mon) is var has && has != c) bad.Add($"{has} on monitor {mon}, not {c}"); good &= bad.Count == 0; s.Add((bad.Count == 0 ? "ok     " : "WRONG  ") + n + (bad.Count == 0 ? "" : ": " + string.Join(", ", bad)));
            }
            List<string> a = ["a"], b = ["b"], ab = ["b", "a"]; Mon A = M(1, 0, 0, 1920, 1080), B = M(2, -1080, -515, 1080, 1920); Look("side by side", true, [(A, a), (B, b)], (1, 5), (2, 2)); Look("main one 1440x900", false, [(M(1, 0, 0, 1440, 900), a), (B, b)], (1, 5), (2, 2)); Look("main one 1024x768", false, [(M(1, 0, 0, 1024, 768), a), (B, b)], (1, 5), (2, 2)); Look("back", true, [(A, a), (B, b)], (1, 5), (2, 2));
            Look("duplicated", false, [(M(3, 0, 0, 1920, 1080), ab)], (3, 7)); Look("extended again, now the other one is the main one", false, [(M(4, 0, 0, 1080, 1920), b), (M(5, 1080, 515, 1920, 1080), a)], (5, 5), (4, 2)); Look("second one unplugged", false, [(A, a)], (1, 5)); Look("main one unplugged", false, [(M(6, 0, 0, 1080, 1920), b)], (6, 7)); Look("all as before", true, [(A, a), (B, b)], (1, 5), (2, 2));
            N.Pretend = [(M(1, 0, 0, 1440, 900), a), (B, b)]; Board.Build(); var moved = Board.Shown.First(w => w.P.Kind == "music"); Board.Drop(moved, 40, 60); var kept = l.Where(p => p.Kind != "music").Select(p => (p.X, p.Y)).ToList(); Look("one dragged while it is small", false, [(A, a), (B, b)], (1, 5), (2, 2)); if (!l.Where(p => p.Kind != "music").Select(p => (p.X, p.Y)).SequenceEqual(kept)) { good = false; s.Add("WRONG  the others forgot their places"); }
            Board.Drop(Board.Shown.First(w => w.P.Kind == "calendar"), -900, 100); Look("one dragged to the second screen", false, [(A, a), (B, b)], (1, 4), (2, 3)); N.Pretend = null; s.Add(good ? "all good" : "NOT GOOD"); var real = N.Monitors().Select(m => N.Ids(m.H)).ToList(); s.Add($"the real ones here: {string.Join(" and ", real.Select(r => r.Count))} monitor for each screen, all different: {real.SelectMany(r => r).Distinct().Count() == real.Sum(r => r.Count)}"); File.WriteAllLines(Path.Combine(dir, "screens.txt"), s);
        }
        if (want.Contains("gallery")) { foreach (var k in Board.Kinds.Select((k, i) => (k.Id, i))) { if (k.Id == "battery") continue; var c = new Gallery(main); c.Show(true); Wait(200); c.Press(120, 40 + 14 + k.i * 34 + 16); c.Point(-9999, -9999); Wait(700); Save(c, "g-" + k.Id); c.Destroy(); } var f = new CityPick(main, _ => { }); f.Show(true); Wait(200); f.Type("Tokyo"); Wait(2500); Save(f, "g-city"); var j = new Jot(main, 900, 300); j.Show(true); j.Type("Buy oat milk"); Wait(600); Save(j, "g-jot"); }
        if (Do("center")) { var c = new Center(main); c.Show(true); Wait(1500); Save(c, "center"); }
        if (Do("clock")) { var c = new ClockPanel(main); c.Show(true); Wait(900); Save(c, "clock"); }
        if (Do("menu")) { MacLook.Menu.Open(null, "m", [new("About This App", () => { }), null, new("New Window", () => { }, "⌃N"), new("Close Window", () => { }, "⌃W", false), new("Left Half", () => { }, Tick: true), null, new("Quit", () => { })], 300, 300, 1); var c = Pop.Cur; c.Point(80, 95); Wait(700); Save(c, "menu"); }
        if (Do("ask")) { Ask.Show("Restart your computer now?", "Anything you haven’t saved will be lost.", "Restart", () => { }); var c = Pop.Cur; Wait(700); Save(c, "ask"); }
        if (Do("apps")) { var c = new AppsPanel(main, true); c.Show(true); Wait(3500); c.Point(200, 260); Wait(500); Save(c, "apps"); c.Type("br"); Wait(700); Save(c, "apps-find"); c.Destroy(); var f = new AppsPanel(main, false); f.Show(true); Wait(300); Save(f, "search"); f.Type("dis"); Wait(900); Save(f, "search-find"); }
        if (want.Contains("film"))
        {
            var to = Path.Combine(dir, "film.mp4"); File.Delete(to); var w = System.Diagnostics.Stopwatch.StartNew(); var me = System.Diagnostics.Process.GetCurrentProcess(); var cpu = me.TotalProcessorTime; var f = Film.Try(main, to, 4000); me.Refresh(); double load = (me.TotalProcessorTime - cpu).TotalMilliseconds / w.ElapsedMilliseconds * 100; var c = Windows.Media.Editing.MediaClip.CreateFromFileAsync(Windows.Storage.StorageFile.GetFileFromPathAsync(to).AsTask().Result).AsTask().Result; var v = c.GetVideoEncodingProperties();
            File.WriteAllText(Path.Combine(dir, "film.txt"), $"{f.Made} pictures, {f.Missed} missed, {c.OriginalDuration.TotalSeconds:0.00} s long, {v.Width} x {v.Height}, {v.FrameRate.Numerator / (double)v.FrameRate.Denominator:0.##} a second, {new FileInfo(to).Length / 1024} KB, {load:0} % of one processor core, {me.PrivateMemorySize64 >> 20} MB\n");
        }
        if (want.Contains("files"))
        {
            var day = DateTime.Today; Names.One F(string dir, string name, int old = 0, bool folder = false) => new(dir, name, name.Replace("ộ", "o"), folder, 5000, day.AddDays(-old)); Names.One[] l = [F(@"C:\u\deep\er", "video one.mp4"), F(@"C:\u", "video.py"), F(@"C:\u", "my video.mp4"), F(@"C:\u", "Video two.mp4", 3), F(@"C:\u", "videos", 9, true), F(@"C:\u", "Nội dung.docx"), F(@"C:\u", "oldvideo.mp4")];
            var r = new List<string>(); void Is(string q, string want1) { var got = string.Join(", ", Names.Match(l, q, 9).Select(o => o.Name)); r.Add((got == want1 ? "OK   " : "FAIL ") + q + ": " + got); } Is("video", "Video two.mp4, videos, video one.mp4, my video.mp4, oldvideo.mp4, video.py"); Is("noi", "Nội dung.docx"); Is("video mp4 two", "Video two.mp4"); Is("nothing", ""); Is(" ", "");
            var w = System.Diagnostics.Stopwatch.StartNew(); Names.One[] real = []; Names.Scan(null, x => real = x); r.Add($"{real.Length} files and folders in {w.ElapsedMilliseconds} ms"); foreach (var q in new[] { "video", "a" }) { w.Restart(); int n = Names.Match(real, q, 60).Count; r.Add($"{q}: {n} in {w.ElapsedMilliseconds} ms"); } File.WriteAllLines(Path.Combine(dir, "files.txt"), r);
            foreach (var q in new[] { "video", "dark", "edge", "lo" }) { w.Restart(); var f = new AppsPanel(main, false); File.AppendAllText(Path.Combine(dir, "files.txt"), $"panel made in {w.ElapsedMilliseconds} ms\n"); f.Show(true); f.Type(q); Wait(q == "video" ? 9000 : 300); f.Again(); Wait(1800); Save(f, "find-" + q); f.Destroy(); }
        }
        if (want.Contains("lights"))
        {
            var a = new RECT { L = 0, T = 30, R = 1920, B = 1004 }; string Is(string what, int l, int t, string want1) { var p = Lights.Spot(new() { L = l, T = t, R = l + 800, B = t + 500 }, a, 72, 31); var got = p is { } q ? q.X + "," + q.Y : "bar"; return (got == want1 ? "OK   " : "FAIL ") + what + ": " + got; }
            File.WriteAllLines(Path.Combine(dir, "lights.txt"), [Is("free window", 300, 200, "300,169"), Is("full size", 0, 30, "bar"), Is("just under the bar", 500, 60, "bar"), Is("exactly enough room", 500, 61, "500,30"), Is("past the left edge", -200, 200, "0,169"), Is("past the right edge", 1900, 200, "1848,169"), Is("down on the dock", 300, 1010, "bar")]);
        }
        if (want.Contains("lids"))
        {
            var r = new List<string>(); void Is(string what, string want1, int left, int right, int ink, float z, int down, params (char sign, int at)[] signs)
            {
                static System.Drawing.Color C(int c) => System.Drawing.Color.FromArgb(c >> 16, c >> 8 & 255, c & 255); int w = (int)(240 * z), h = (int)(56 * z); using var b = new System.Drawing.Bitmap(w, h); using var g = System.Drawing.Graphics.FromImage(b); using var back = new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.Point(0, 0), new System.Drawing.Point(w, 0), C(left), C(right)); g.FillRectangle(back, 0, 0, w, h);
                using var pen = new System.Drawing.Pen(C(ink), z); float q = 4.5f * z; foreach (var (sign, at) in signs)
                {
                    float x = w - at * z - .5f, y = down * z - .5f; void L(float a, float b1, float c, float d) => g.DrawLine(pen, x + a * q, y + b1 * q, x + c * q, y + d * q);
                    if (sign == 'x') { L(-1, -1, 1, 1); L(-1, 1, 1, -1); } else if (sign == 'o') g.DrawRectangle(pen, x - q, y - q, 2 * q, 2 * q); else if (sign == '!') g.FillRectangle(System.Drawing.Brushes.Red, x - 23 * z, 0, 46 * z, 2 * down * z); else { L(-1, 0, 1, 0); if (sign == '+') L(0, -1, 0, 1); }
                }
                var s = Lids.Find(b, 0, 0, w, h, z, what.StartsWith("faint")); var got = s == null ? "none" : string.Join(" ", s.Mid.Select(m => MathF.Round(m / z))) + "/" + MathF.Round(s.Down / z); r.Add((got == want1 ? "OK   " : "FAIL ") + what + ": " + got);
            }
            Is("browser", "23 69 115/20", 0x202124, 0x202124, 0xFFFFFF, 1, 20, ('x', 23), ('o', 69), ('-', 115)); Is("close together, on a picture", "16 52 88/16", 0xE8D0C4, 0xECDCCB, 0x5C4453, 1, 16, ('x', 16), ('o', 52), ('-', 88)); Is("everything half as large again", "24 70 116/17", 0x1A2436, 0x2A384A, 0xFFFFFF, 1.5f, 17, ('x', 24), ('o', 70), ('-', 116));
            Is("pale, window in the back", "24 70 116/16", 0xF3F3F3, 0xF3F3F3, 0x9A9A9A, 1, 16, ('x', 24), ('o', 70), ('-', 116)); Is("mouse on the cross", "24 70 116/16", 0x202020, 0x202020, 0xFFFFFF, 1, 16, ('!', 24), ('x', 24), ('o', 70), ('-', 116)); Is("no square", "23 69/16", 0x202020, 0x202020, 0xFFFFFF, 1, 16, ('x', 23), ('-', 69)); Is("cross alone", "23/16", 0x202020, 0x202020, 0xFFFFFF, 1, 16, ('x', 23));
            Is("faint square", "23 69 115/16", 0xF3F3F3, 0xF3F3F3, 0x101010, 1, 16, ('x', 23), ('-', 115)); Is("something else far from a cross", "23/16", 0xF3F3F3, 0xF3F3F3, 0x101010, 1, 16, ('x', 23), ('-', 115)); Is("no buttons", "none", 0x202020, 0x404040, 0xFFFFFF, 1, 16); Is("only the cross of a tab", "none", 0x202020, 0x202020, 0xFFFFFF, 1, 16, ('x', 70)); Is("a plus in the corner", "none", 0x202020, 0x202020, 0xFFFFFF, 1, 16, ('+', 23), ('o', 69), ('-', 115)); File.WriteAllLines(Path.Combine(dir, "lids.txt"), r);
        }
        if (want.Contains("drag"))
        {
            var r = new List<string>(); var d = new Dock(main); Shell.Aim(d); d.Show(true); Wait(900); string Names() => string.Join(" ", Dock.Apps.Where(a => a.Pin).Select(a => a.Name.Replace(" ", ""))); float At(string n) => Dock.Apps.First(a => a.Name == n).Mid; r.Add("start: " + Names());
            void Move(float x0, float x1, float y1, string shot) { d.Point(x0, d.H - 40); Wait(200); d.Hold(true); for (int i = 1; i <= 20; i++) { d.Point(x0 + (x1 - x0) * i / 20, d.H - 40 + (y1 - d.H + 40) * i / 20); d.Render(); Wait(12); } Wait(250); Save(d, shot); d.Hold(false); Wait(500); }
            float want1 = At("Brave"); Move(At("Discord"), want1 - 20, d.H - 40, "drag1"); r.Add("Discord moved before Brave: " + Names()); Move(At("Liner"), At("Liner"), 60, "drag2"); r.Add("Liner pulled out: " + Names()); Move(At("Finder"), At("Finder") + 10, 60, "drag3"); r.Add("Finder stays: " + Names()); d.Point(-9999, -9999); Wait(600); Save(d, "drag4");
            r.Add("saved: " + string.Join(" ", File.ReadAllLines(Path.Combine(App.Home, "pins.txt")).Select(l => l.Split('|')[0].Replace(" ", "")))); r.AddRange(["", "keep: " + Catalogued("Notepad++", true), "remove: " + Catalogued("Notepad++", false)]); string Catalogued(string n, bool on) { Catalog.Load(); Wait(1500); Dock.Keep(Catalog.All.First(e => e.Name == n), on); Wait(600); return Names(); }
            File.WriteAllLines(Path.Combine(dir, "check.txt"), r);
        }
        if (want.Contains("speed"))
        {
            var r = new List<string>(); void Time(Surface s, string n, Action<int> each) { s.Show(true); Wait(1200); var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 300; i++) { each(i); s.Render(); } G.Ctx.Flush(); double cpu = w.Elapsed.TotalMilliseconds / 300; Desk.Luma(0, 0, 10, 10); r.Add($"{n}: {cpu:n2} ms for one picture on the processor, {w.Elapsed.TotalMilliseconds / 300:n2} ms with the graphics card"); }
            Time(new Dock(main), "dock with the mouse moving over it", i => shotDock(i)); void shotDock(int i) => ((Dock)Surface.All.Last()).Point(500 + i * 3, 300); Time(new Center(main), "control center", _ => { }); Time(new Bar(main), "bar", _ => { }); File.WriteAllLines(Path.Combine(dir, "speed.txt"), r);
        }
        if (want.Contains("genie"))
        {
            var g = new Genie(main.R); var d = new Dock(main); Shell.Aim(d); d.Show(true); SettingsWindow.Toggle(main, 1); Wait(1500); var pic = SettingsWindow.Open.Copy(); g.Show(true); var o = Set.I; int side = o.Side;
            void Film(string name, RECT from, RECT to) { for (int i = 0; i <= 10; i++) { Genie.Pose(pic, from, to, i / 10f - .008f); g.Render(); d.Render(); G.Shot(g, Path.Combine(dir, $"{name}{i:00}.png"), d); } }
            RECT Icon(string n) { var i = Dock.Apps.First(a => a.Name == n); int x = (int)i.Mid, s = (int)i.Size; return new() { L = x - s / 2, T = 1080 - 19 - s, R = x + s / 2, B = 1080 - 19 }; }
            Film("mid", new() { L = 420, T = 90, R = 420 + 1100, B = 90 + 830 }, Icon("Discord")); Film("far", new() { L = 1050, T = 40, R = 1050 + 860, B = 40 + 700 }, Icon("Finder"));
            o.Side = 1; Film("left", new() { L = 500, T = 150, R = 500 + 1000, B = 150 + 760 }, new() { L = 19, T = 480, R = 64, B = 525 }); o.Side = side;
        }
        if (Do("styles"))
        {
            var o = Set.I; void One(string n) { var d = new Dock(main); d.Show(true); Wait(900); Save(d, "st-" + n); d.Destroy(); } bool was = Look.Dark;
            Look.Dark = true; o.Icons = new(1); One("dark"); o.Icons = new(2); One("clear"); o.Icons = new(3, 0xAF52DE); One("tint"); o.Icons = new(3, 0xFF9500, true); One("tintdark"); o.DockTint = 0x5E5CE6; o.Icons = new(0); One("color"); o.DockTint = 0; Look.Dark = false; One("light"); o.Icons = new(2); One("lightclear"); o.Icons = new(0); Look.Dark = was; o.Glass = 1; One("tinted"); o.Glass = .28f; o.Side = 1; { var d = new Dock(main); d.Show(true); Wait(500); d.Point(30, d.H / 2 - 60); Wait(700); Save(d, "st-left"); }
        }
        if (Do("set")) { var d = new Dock(main); Shell.Aim(d); for (int p = 0; p < 9; p++) { SettingsWindow.Toggle(main, p); Wait(900); Save(SettingsWindow.Open, "set" + p); if (p is 0 or 1) { SettingsWindow.Open.Roll(-9); Wait(700); Save(SettingsWindow.Open, "set" + p + "b"); } } }
        if (want.Contains("notes")) { string r; try { var l = Windows.UI.Notifications.Management.UserNotificationListener.Current; var a = l.RequestAccessAsync().AsTask().GetAwaiter().GetResult(); var n = l.GetNotificationsAsync(Windows.UI.Notifications.NotificationKinds.Toast).AsTask().GetAwaiter().GetResult(); r = a + " " + n.Count + "\n" + string.Join("\n", n.Select(i => i.AppInfo?.DisplayInfo?.DisplayName)); } catch (Exception e) { r = e.ToString(); } File.WriteAllText(Path.Combine(dir, "notes.txt"), r); }
        if (Do("dock")) { var d = new Dock(main); d.Show(true); Wait(1500); Save(d, "dock"); d.Point(d.W / 2f - 100, d.H - 40); Wait(700); Save(d, "dock-over"); }
    }
}
