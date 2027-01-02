using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;
namespace MacLook;

/// A look: a wallpaper, and the colours, icons and widgets that go with it. What is null stays as it is.
sealed class Theme
{
    /// Walls = pictures, or projects of Wallpaper Engine (their project.json). With more than one they take turns every so many minutes. Pic = what its card shows, if that is something else.
    public string Name = "", Pic = ""; public List<string> Walls = new(); public int Minutes = 60; public uint? Accent, Tone; public float? Glass; public bool? Dark, Hearts; public bool Follow; public IconLook? Icons; public int? Widgets;
    /// The colours are taken from its picture as soon as that has been loaded.
    [System.Text.Json.Serialization.JsonIgnore] public bool Auto;
}
[Flags] enum Part { Wall = 1, Color = 2, Icons = 4, Widgets = 8, All = 15 }

/// All looks there are: his own, those of the skin, those that came with the app, and one for each wallpaper in Wallpaper Engine.
static class Themes
{
    public static readonly string Walls = Path.Combine(AppContext.BaseDirectory, "assets", "walls");
    static Theme Own(string name, string file, uint accent, uint tone, int icons = 0) => new() { Name = name, Walls = [Path.Combine(Walls, file)], Accent = accent, Tone = tone, Icons = new(icons, accent), Widgets = 0 };
    public static readonly List<Theme> Made = [Own("Aurora", "aurora.jpg", 0x2FB6A0, 0x2A6F7A), Own("Dusk", "dusk.jpg", 0xF0567C, 0x6A4FA8), Own("Lagoon", "lagoon.jpg", 0x1E8FE8, 0x2F6FB0), Own("Dune", "dune.jpg", 0xE88A3A, 0x9A6A48), Own("Graphite", "graphite.jpg", 0x8C93A0, 0x59606E)];
    static List<Theme> engine; static bool busy; public static bool Bare; // Bare = without what is on this PC, for the pictures on the GitHub page

    /// Name of the shelf and what is on it. The wallpapers that go with the skin stand with its own themes.
    public static List<(string name, List<Theme> l)> Shelves()
    {
        if (Bare) engine ??= []; if (engine == null && !busy) Look0(); var r = new List<(string, List<Theme>)>(); var likes = Skin.I.Likes.Split('|', StringSplitOptions.RemoveEmptyEntries); var all = (engine ?? []).Where(t => !Skin.I.Themes.Any(s => s.Walls.Count == 1 && Same(s.Walls[0], t.Walls[0]))).ToList(); bool Liked(Theme t) => likes.Any(w => t.Name.Contains(w, StringComparison.OrdinalIgnoreCase));
        if (Skin.Here) r.Add((Skin.I.Shelf, Skin.I.Themes.Concat(all.Where(Liked)).ToList())); r.Add(("Made for this app", Made.Where(t => File.Exists(t.Walls[0])).ToList())); r.Add(("From Wallpaper Engine", all.Where(t => !Liked(t)).ToList())); return r.Where(s => s.Item2.Count > 0).ToList();
    }
    /// For pictures without colours.
    public static (uint, uint) Plain => (Skin.I.Themes.FirstOrDefault()?.Accent ?? 0x8C93A0, 0x4A4F5C);
    public static string Preview(string project) => Read(project)?.Pic ?? "";
    static bool Same(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    // ---- Wallpaper Engine ----
    /// Its program, if it is on this PC.
    static string Engine()
    {
        foreach (var n in new[] { "wallpaper64", "wallpaper32" }) foreach (var p in Process.GetProcessesByName(n)) using (p) if (N.Proc((uint)p.Id).exe is { Length: > 0 } exe) return exe;
        try { if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\WallpaperEngine", "installPath", null) is string f && File.Exists(f)) return File.Exists(f.Replace("wallpaper32", "wallpaper64")) ? f.Replace("wallpaper32", "wallpaper64") : f; } catch (Exception e) { App.Log(e); } return null;
    }
    static bool Runs => Process.GetProcessesByName("wallpaper64").Concat(Process.GetProcessesByName("wallpaper32")).Any();
    static void Tell(string exe, params string[] what) { var i = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true }; i.ArgumentList.Add("-control"); foreach (var w in what) i.ArgumentList.Add(w); using var p = Process.Start(i); }

    /// Reads what wallpapers there are, next to the drawing: each has a small file with its name and its picture.
    static void Look0()
    {
        busy = true; Task.Run(() =>
        {
            var l = new List<Theme>(); try
            {
                if (Engine() is { } exe)
                {
                    var home = Path.GetDirectoryName(exe); var steam = Path.GetFullPath(Path.Combine(home, "..", "..")); foreach (var d in new[] { Path.Combine(steam, "workshop", "content", "431960"), Path.Combine(home, "projects", "myprojects") }) if (Directory.Exists(d)) foreach (var p in Directory.EnumerateDirectories(d)) if (Read(Path.Combine(p, "project.json")) is { } t) l.Add(t);
                }
            }
            catch (Exception e) { App.Log("themes: " + e.Message); }
            App.Post(() => { engine = l.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); busy = false; if (SettingsWindow.Open != null) SettingsWindow.Open.Dirty = true; });
        });
    }
    static Theme Read(string file)
    {
        if (!File.Exists(file)) return null; try
        {
            using var j = JsonDocument.Parse(File.ReadAllText(file)); string S(string n) => j.RootElement.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : ""; var pic = S("preview"); if (pic == "" || S("type").Equals("application", StringComparison.OrdinalIgnoreCase)) return null;
            return new() { Name = S("title").Trim(), Walls = [file], Pic = Path.Combine(Path.GetDirectoryName(file), pic), Auto = true };
        }
        catch (Exception) { return null; } // not finished downloading, or broken
    }
    /// What Wallpaper Engine shows on the main screen now, with the others it takes turns with. Null = it says nothing about that.
    public static Theme Playing()
    {
        try
        {
            if (Engine() is not { } exe) return null; var f = Path.Combine(Path.GetDirectoryName(exe), "config.json"); using var j = JsonDocument.Parse(File.ReadAllText(f)); foreach (var user in j.RootElement.EnumerateObject())
            {
                if (user.Value.ValueKind != JsonValueKind.Object || !user.Value.TryGetProperty("general", out var g) || !g.TryGetProperty("wallpaperconfig", out var c) || !c.TryGetProperty("selectedwallpapers", out var s) || !s.TryGetProperty("Monitor0", out var m)) continue;
                string Project(string p) { var q = Path.Combine(Path.GetDirectoryName(p), "project.json"); return File.Exists(q) ? q : p.Replace('/', '\\'); } var t = new Theme(); if (m.TryGetProperty("playlist", out var l) && l.TryGetProperty("items", out var items)) { foreach (var i in items.EnumerateArray()) t.Walls.Add(Project(i.GetString())); if (l.TryGetProperty("settings", out var o) && o.TryGetProperty("delay", out var d) && d.ValueKind == JsonValueKind.Number) t.Minutes = Math.Max(1, (int)d.GetDouble()); }
                if (t.Walls.Count == 0 && m.TryGetProperty("file", out var one)) t.Walls.Add(Project(one.GetString())); return t.Walls.Count > 0 ? t : null;
            }
        }
        catch (Exception e) { App.Log("themes: " + e.Message); } return null;
    }

    // ---- using one ----
    /// Takes the chosen parts of a theme. The rest stays, so several can be mixed.
    public static void Use(Theme t, Part what)
    {
        var o = Set.I; if (what.HasFlag(Part.Color)) { if (t.Accent is { } a) o.Accent = a; if (t.Tone is { } b) o.Tone = b; if (t.Glass is { } g) o.Glass = g; if (t.Hearts is { } h) o.Hearts = h; o.DockTint = 0; o.Follow = t.Follow; Wind(); if (t.Dark is { } d && d != Look.Dark) { o.AutoDark = false; Hw.Dark = d; } }
        if (what.HasFlag(Part.Icons)) o.Icons = t.Icons ?? new(0); if (what.HasFlag(Part.Widgets)) o.WidgetStyle = t.Widgets ?? 0; if (what.HasFlag(Part.Wall) && t.Walls.Count > 0) { o.Walls = t.Walls.ToList(); o.WallEvery = t.Minutes; o.WallAt = Random.Shared.Next(t.Walls.Count); Show(); } Set.Changed(); Look.Glide();
    }
    /// The look as it is now, to be kept under a name.
    public static Theme Now(string name) { var o = Set.I; var t = new Theme { Name = name, Accent = o.Accent, Tone = o.Tone, Glass = o.Glass, Dark = Look.Dark, Hearts = o.Hearts, Follow = o.Follow, Icons = o.Icons, Widgets = o.WidgetStyle }; if (o.Walls.Count > 0) (t.Walls, t.Minutes) = (o.Walls.ToList(), o.WallEvery); else if (Playing() is { } p) (t.Walls, t.Minutes) = (p.Walls, p.Minutes); return t; }
    /// Puts the wallpaper on the screen, and the next one of several when its time is over.
    static void Show()
    {
        var o = Set.I; if (App.Shots || o.Walls.Count == 0) return; if (o.Walls.Count > 1) App.After("walls", Math.Max(1, o.WallEvery) * 60_000, () => { int n = o.Walls.Count; if (n > 1) { o.WallAt = (o.WallAt + Random.Shared.Next(1, n)) % n; Show(); Set.Changed(); } }); else App.Stop("walls");
        var w = o.Walls[o.WallAt % o.Walls.Count]; bool all = o.WallAll; var l = N.Monitors().OrderByDescending(m => m.Primary).ThenBy(m => m.R.L).ToList(); var ids = l.Select(m => N.Ids(m.H).FirstOrDefault()).ToList(); Task.Run(async () =>
        {
            try
            {
                if (!File.Exists(w)) { App.Log("the wallpaper is gone: " + Path.GetFileName(w)); return; } var exe = Engine(); int n = all ? l.Count : 1; if (w.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    if (exe == null) return; if (!Runs) { using (Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true })) { } await Task.Delay(5000); } for (int i = 0; i < n; i++) { Tell(exe, "openWallpaper", "-file", w, "-monitor", i.ToString()); if (i < n - 1) await Task.Delay(300); } return;
                }
                if (exe != null && Runs) for (int i = 0; i < n; i++) Tell(exe, "closeWallpaper", "-monitor", i.ToString()); // it would lie over the picture
                var t = new Thread(() => { try { var d = (IDesktopWallpaper)new DesktopWallpaper(); d.SetPosition(4); if (all || ids[0] == null) d.SetWallpaper(null, w); else d.SetWallpaper(ids[0], w); Marshal.ReleaseComObject(d); } catch (Exception e) { App.Log("wallpaper: " + e.Message); } }); t.SetApartmentState(ApartmentState.STA); t.Start();
            }
            catch (Exception e) { App.Log("wallpaper: " + e.Message); }
        });
    }
    /// After a start: wallpapers that take turns go on taking turns.
    public static void Wind() { if (Set.I.Walls.Count > 1) App.After("walls", Math.Max(1, Set.I.WallEvery) * 60_000, () => { Set.I.WallAt++; Show(); Set.Changed(); }); if (Set.I.Follow) App.Every("follow", 3000, Follow); else App.Stop("follow"); }
    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class DesktopWallpaper { }
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDesktopWallpaper { void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string file); void a(); void b(); void c(); void d(); void e(); void f(); void SetPosition(int how); }

    // ---- colours of a picture ----
    /// The strongest colour of a picture, made bright enough for switches and buttons, and the one that lies over all of it. A picture without colours gives none.
    public static (uint accent, uint tone)? Colours(ReadOnlySpan<byte> px)
    {
        Span<float> bins = stackalloc float[24]; float many = 0; Vector3 mean = default; int n = px.Length / 4; if (n == 0) return null;
        for (int i = 0; i < px.Length; i += 4) { var (h, s, l) = Hsl(px[i + 2] / 255f, px[i + 1] / 255f, px[i] / 255f); float w = s * (1 - MathF.Abs(2 * l - 1)); mean += new Vector3(px[i + 2], px[i + 1], px[i]) / 255f; if (w < .06f) continue; bins[(int)(h * 24) % 24] += w * w; many += w; }
        mean /= n; if (many / n < .035f) return null; int top = 0; float best = -1; for (int i = 0; i < 24; i++) { float v = bins[i] + .6f * (bins[(i + 1) % 24] + bins[(i + 23) % 24]); if (v > best) { best = v; top = i; } }
        float hue = 0, sat = 0, sum = 0; for (int i = 0; i < px.Length; i += 4) { var (h, s, l) = Hsl(px[i + 2] / 255f, px[i + 1] / 255f, px[i] / 255f); float w = s * (1 - MathF.Abs(2 * l - 1)), d = h * 24 - top - .5f; if (d > 12) d -= 24; if (d < -12) d += 24; if (MathF.Abs(d) > 1.6f || w < .06f) continue; hue += d * w; sat += s * w; sum += w; } if (sum <= 0) return null;
        hue = ((top + .5f + hue / sum) / 24 + 1) % 1; sat = Math.Clamp(sat / sum * 1.15f, .55f, .88f); bool pale = hue is > .11f and < .20f; var (mh, ms, _) = Hsl(mean.X, mean.Y, mean.Z); return (Rgb(hue, sat, pale ? .46f : .58f), ms < .05f ? Rgb(hue, .30f, .42f) : Rgb(mh, Math.Clamp(ms * 1.3f, .22f, .55f), .42f));
    }
    public static (float h, float s, float l) Hsl(float r, float g, float b) { float a = Math.Max(r, Math.Max(g, b)), c = Math.Min(r, Math.Min(g, b)), d = a - c, l = (a + c) / 2; if (d < .004f) return (0, 0, l); float h = a == r ? (g - b) / d + 6 : a == g ? (b - r) / d + 2 : (r - g) / d + 4; return (h % 6 / 6, d / (1 - MathF.Abs(2 * l - 1) + .0001f), l); }
    public static uint Rgb(float h, float s, float l) { float F(float n) { float k = (n + h * 12) % 12; return l - s * Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)); } return (uint)(Math.Clamp(F(0), 0, 1) * 255 + .5f) << 16 | (uint)(Math.Clamp(F(8), 0, 1) * 255 + .5f) << 8 | (uint)(Math.Clamp(F(4), 0, 1) * 255 + .5f); }
    public static float Apart(uint a, uint b) { var x = Look.Rgb(a) - Look.Rgb(b); return x.Length(); }

    static uint seen; static int same; static long changed;
    /// The colours go with whatever wallpaper there is. A new one has to stay for a few seconds first, because moving ones change all the time.
    static void Follow()
    {
        if (!Set.I.Follow || App.Moving || Shell.Gaming || Shell.Playing || !Desk.On || N.Monitors().Find(m => m.Primary) is not { } m) return; var c = Colours(Desk.Sample(m.R)) ?? Plain;
        if (Apart(c.accent, seen) > .22f) { seen = c.accent; same = 0; return; } if (++same < 2 || Apart(c.accent, Set.I.Accent) < .12f && Apart(c.tone, Set.I.Tone) < .12f || Environment.TickCount64 - changed < 12_000) return; changed = Environment.TickCount64; (Set.I.Accent, Set.I.Tone) = c; Set.Changed(); Look.Glide();
    }
}
