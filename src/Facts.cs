using System.Globalization;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using Windows.Graphics.Imaging;
namespace MacLook;

/// A place on earth; kept as "name|latitude|longitude|time zone".
sealed record City(string Name, double Lat, double Lon, string Zone, string Where = "")
{
    static readonly CultureInfo inv = CultureInfo.InvariantCulture; static readonly HttpClient http = Web.New();
    public string Key => string.Join("|", Name.Replace('|', ' ').Replace(';', ' '), Lat.ToString("0.##", inv), Lon.ToString("0.##", inv), Zone);
    public static City From(string s) { var p = (s ?? "").Split('|'); return p.Length == 4 && double.TryParse(p[1], NumberStyles.Float, inv, out double a) && double.TryParse(p[2], NumberStyles.Float, inv, out double b) ? new(p[0], a, b, p[3]) : null; }
    public static List<City> List(string s) => (s ?? "").Split(';').Select(From).Where(c => c != null).ToList();
    public DateTime Time { get { try { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(Zone)); } catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { return DateTime.Now; } } }
    /// Cities whose name starts like this, the large ones first.
    public static async Task<List<City>> Find(string q)
    {
        using var d = JsonDocument.Parse(await http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=6&language=en&format=json&name=" + Uri.EscapeDataString(q))); var l = new List<City>(); if (!d.RootElement.TryGetProperty("results", out var all)) return l;
        foreach (var r in all.EnumerateArray()) { string S(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : ""; l.Add(new(S("name"), r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble(), S("timezone"), string.Join(", ", new[] { S("admin1"), S("country") }.Where(t => t != "" && t != S("name")).Distinct()))); }
        return l;
    }
}

static class Web { public static HttpClient New() { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(12) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("MacLook/1.0"); return h; } }

/// The weather from open-meteo.com: free, without an account. It is only told the coordinates of the chosen city.
static class Weather
{
    public sealed class Report { public float Now, High, Low; public int Code; public bool Day; public List<(DateTime at, float t, int code, bool day)> Hours = new(); public List<(DateTime on, int code, float low, float high)> Days = new(); }
    sealed class Kept { public Report R; public long Due; public bool Busy; } static readonly Dictionary<string, Kept> all = new(); static readonly HttpClient http = Web.New(); static readonly CultureInfo inv = CultureInfo.InvariantCulture;
    public static string Problem = "";

    public static bool F => Set.I.Fahrenheit ?? !RegionInfo.CurrentRegion.IsMetric;
    public static string Deg(float c) => MathF.Round(F ? c * 1.8f + 32 : c, MidpointRounding.AwayFromZero).ToString("0", inv).Replace("-0", "0").Replace('-', '−') + "°";
    /// The newest report; asks for another one when it is older than a quarter of an hour.
    public static Report Of(City c) { if (App.Shots) return Sample; if (!all.TryGetValue(c.Key, out var k)) all[c.Key] = k = new(); if (!k.Busy && Environment.TickCount64 >= k.Due) Load(c, k); return k.R; }
    static async void Load(City c, Kept k)
    {
        k.Busy = true; int wait = 15 * 60_000;
        try
        {
            using var d = JsonDocument.Parse(await http.GetStringAsync(string.Format(inv, "https://api.open-meteo.com/v1/forecast?latitude={0:0.##}&longitude={1:0.##}&current=temperature_2m,weather_code,is_day&hourly=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=6", c.Lat, c.Lon)));
            var root = d.RootElement; var cur = root.GetProperty("current"); var h = root.GetProperty("hourly"); var y = root.GetProperty("daily"); var r = new Report { Now = cur.GetProperty("temperature_2m").GetSingle(), Code = cur.GetProperty("weather_code").GetInt32(), Day = cur.GetProperty("is_day").GetInt32() == 1 }; DateTime At(JsonElement e) => DateTime.Parse(e.GetString(), inv); var now = At(cur.GetProperty("time"));
            float Num(JsonElement e, string n, int i) => e.GetProperty(n)[i] is { ValueKind: JsonValueKind.Number } v ? v.GetSingle() : 0; for (int i = 0; i < h.GetProperty("time").GetArrayLength() && r.Hours.Count < 12; i++) { var t = At(h.GetProperty("time")[i]); if (t > now.AddHours(-1)) r.Hours.Add((t, Num(h, "temperature_2m", i), (int)Num(h, "weather_code", i), Num(h, "is_day", i) == 1)); }
            for (int i = 0; i < y.GetProperty("time").GetArrayLength(); i++) r.Days.Add((At(y.GetProperty("time")[i]), (int)Num(y, "weather_code", i), Num(y, "temperature_2m_min", i), Num(y, "temperature_2m_max", i))); r.High = Math.Max(r.Days[0].high, r.Now); r.Low = Math.Min(r.Days[0].low, r.Now); k.R = r; Problem = "";
        }
        catch (Exception e) { Problem = "No connection"; App.Log("weather: " + e.Message); wait = 60_000; }
        k.Due = Environment.TickCount64 + wait; k.Busy = false; Board.Touch("weather");
    }
    /// What the picture in the gallery shows.
    public static readonly Report Sample = Make();
    static Report Make()
    {
        var t = DateTime.Today.AddHours(DateTime.Now.Hour); var r = new Report { Now = 24, High = 27, Low = 18, Code = 2, Day = true }; float[] h = [24, 25, 26, 27, 26, 24]; int[] c = [2, 1, 0, 0, 1, 2], d = [2, 0, 61, 95, 3, 1]; float[] lo = [18, 19, 17, 16, 15, 17], hi = [27, 28, 23, 21, 22, 26]; for (int i = 0; i < 6; i++) { r.Hours.Add((t.AddHours(i), h[i], c[i], true)); r.Days.Add((DateTime.Today.AddDays(i), d[i], lo[i], hi[i])); } return r;
    }
    public static string Say(int code, bool day) => code switch { 0 => day ? "Sunny" : "Clear", 1 => day ? "Mostly Sunny" : "Mostly Clear", 2 => "Partly Cloudy", 3 => "Cloudy", 45 or 48 => "Fog", 51 or 53 or 55 => "Drizzle", 56 or 57 or 66 or 67 => "Freezing Rain", 61 or 63 => "Rain", 65 => "Heavy Rain", 71 or 73 or 77 => "Snow", 75 => "Heavy Snow", 80 or 81 or 82 => "Showers", 85 or 86 => "Snow Showers", >= 95 => "Thunderstorm", _ => "" };
}

/// How busy the PC is, from 0 to 1.
static unsafe class Stats
{
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m); [StructLayout(LayoutKind.Sequential)] struct MEM { public int cb, load; public long all, free, a, b, c, d, e; }
    [DllImport("pdh.dll")] static extern int PdhOpenQueryW(IntPtr s, IntPtr u, out IntPtr q); [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr q);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounterW(IntPtr q, string path, IntPtr u, out IntPtr c);
    [DllImport("pdh.dll")] static extern int PdhGetFormattedCounterArrayW(IntPtr c, uint f, ref uint size, out uint n, ITEM* i); [StructLayout(LayoutKind.Sequential)] struct ITEM { public char* name; public uint status; public double v; }
    [DllImport("iphlpapi.dll")] static extern int GetBestInterface(uint to, out uint index); [DllImport("iphlpapi.dll")] static extern int GetIfEntry2(byte* row);
    /// What goes through the connection to the internet, in bytes per second: the last ones, the newest at the end.
    public static readonly List<(float down, float up)> Net = new(); public static bool Online = true; static long down0, up0, net0; static uint way;
    public static void Traffic()
    {
        byte* r = stackalloc byte[1352]; new Span<byte>(r, 1352).Clear(); long now = Environment.TickCount64; Online = GetBestInterface(0x08080808, out uint i) == 0; *(uint*)(r + 8) = i; if (!Online || GetIfEntry2(r) != 0) { Online = false; net0 = 0; return; } long down = *(long*)(r + 1208), up = *(long*)(r + 1280);
        if (net0 != 0 && way == i && now - net0 is > 200 and < 5000) { float t = (now - net0) / 1000f; Net.Add((Math.Max(0, down - down0) / t, Math.Max(0, up - up0) / t)); if (Net.Count > 40) Net.RemoveAt(0); } (down0, up0, net0, way) = (down, up, now, i);
    }
    /// The drives of this PC, the one with Windows first.
    public static List<(string name, long free, long all)> Drives = new(); static bool asking;
    public static void Room()
    {
        if (asking) return; asking = true;
        Task.Run(() =>
        {
            var l = new List<(string, long, long)>(); foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable).OrderBy(d => d.Name[0] != Environment.SystemDirectory[0])) try { if (d.IsReady && d.TotalSize > 0) l.Add(($"{(d.VolumeLabel != "" ? d.VolumeLabel : "Local Disk")} ({d.Name[..2]})", d.TotalFreeSpace, d.TotalSize)); } catch (Exception e) { App.Log("drive: " + e.Message); }
            App.Post(() => { asking = false; Drives = l; Board.Touch("storage"); });
        });
    }
    public static float Cpu, Gpu, Mem, Disk, MemAll = 16; static bool busy; static long idle0, all0; static IntPtr query, gpu;

    /// Asking takes some milliseconds, so it is done next to the drawing.
    public static void Read()
    {
        if (busy) return; busy = true;
        Task.Run(() =>
        {
            float c = Cpu, g = 0, m = 0, d = 0;
            try
            {
                if (GetSystemTimes(out long i, out long k, out long u)) { long all = k + u; if (all0 != 0 && all > all0) c = Math.Clamp(1 - (i - idle0) / (float)(all - all0), 0, 1); idle0 = i; all0 = all; }
                var s = new MEM { cb = sizeof(MEM) }; if (GlobalMemoryStatusEx(ref s)) { m = 1 - s.free / (float)s.all; MemAll = MathF.Round(s.all / 1073741824f); } var v = new DriveInfo(Environment.SystemDirectory[..1]); d = 1 - v.TotalFreeSpace / (float)v.TotalSize; g = Card();
            }
            catch (Exception e) { App.Log("system: " + e.Message); }
            App.Post(() => { busy = false; Cpu = c; Gpu = g; Mem = m; Disk = d; Board.Touch("system"); Board.Touch("memory"); });
        });
    }
    /// The busiest part of the graphics card, as the Task Manager counts it.
    static float Card()
    {
        if (query == 0) { if (PdhOpenQueryW(0, 0, out query) != 0) return 0; if (PdhAddEnglishCounterW(query, @"\GPU Engine(*)\Utilization Percentage", 0, out gpu) != 0) gpu = 0; }
        if (gpu == 0 || PdhCollectQueryData(query) != 0) return 0; uint size = 0; PdhGetFormattedCounterArrayW(gpu, 0x200, ref size, out _, null); if (size == 0) return 0; var buf = new byte[size + 4096]; size += 4096; var sum = new Dictionary<string, double>();
        fixed (byte* b = buf) { if (PdhGetFormattedCounterArrayW(gpu, 0x200, ref size, out uint n, (ITEM*)b) != 0) return 0; for (uint i = 0; i < n; i++) { var t = (ITEM*)b + i; if (t->status > 1) continue; var name = new string(t->name); int at = name.IndexOf("luid"); if (at >= 0) { name = name[at..]; sum[name] = sum.GetValueOrDefault(name) + t->v; } } }
        return sum.Count == 0 ? 0 : (float)Math.Clamp(sum.Values.Max() / 100, 0, 1);
    }
}

/// The battery of a laptop.
static class Battery
{
    [StructLayout(LayoutKind.Sequential)] struct STATE { public byte line, flag, percent, saver; public int left, full; } [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out STATE s);
    static STATE now; static long at = -9999; public static bool Pretend; static STATE Now { get { if (Pretend) return new STATE { line = 1, flag = 8, percent = 82, left = -1 }; if (Environment.TickCount64 - at > 1500) { at = Environment.TickCount64; if (!GetSystemPowerStatus(out now)) now = new STATE { flag = 128 }; } return now; } }
    public static bool Here => (Now.flag & 128) == 0 && Now.percent <= 100; public static float Full => Now.percent / 100f; public static bool Plugged => Now.line == 1; public static bool Charging => (Now.flag & 8) != 0 && Now.flag != 255;
    /// Minutes left; 0 = Windows does not know yet.
    public static int Left => Plugged || Now.left < 60 ? 0 : Now.left / 60;
}

static class Photo
{
    /// Loads a picture the right way up, no larger than needed. Everything Windows itself can open works.
    public static async Task<(byte[] px, int w, int h)> Read(string file, int most)
    {
        using var f = File.OpenRead(file); var d = await BitmapDecoder.CreateAsync(f.AsRandomAccessStream()); float k = Math.Min(1, most / (float)Math.Max(d.PixelWidth, d.PixelHeight)); uint w = Math.Max(1, (uint)(d.PixelWidth * k)), h = Math.Max(1, (uint)(d.PixelHeight * k)); bool turned = d.OrientedPixelWidth != d.PixelWidth;
        var p = await d.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform { ScaledWidth = w, ScaledHeight = h, InterpolationMode = BitmapInterpolationMode.Fant }, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb); return (p.DetachPixelData(), (int)(turned ? h : w), (int)(turned ? w : h));
    }
}

/// How long each app was in front today. It counts only while its widget is on the desktop, stays on this PC, and starts again every day.
static class Spent
{
    [StructLayout(LayoutKind.Sequential)] struct LAST { public int cb; public uint at; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LAST l); [DllImport("powrprof.dll")] static extern int CallNtPowerInformation(int what, IntPtr a, int an, out uint state, int n);
    public sealed class Use { public int S; public string From = ""; [System.Text.Json.Serialization.JsonIgnore] public Art Pic; } public sealed class Day { public string On = ""; public int[] Hours = new int[24]; public Dictionary<string, Use> Apps = new(); }
    public const int Step = 5; static Day it; static int count; static string File0 => Path.Combine(App.Home, "screentime.json"); static readonly JsonSerializerOptions how = new() { IncludeFields = true };
    public static Day Today
    {
        get { var d = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); if (it == null && !App.Shots) try { if (File.Exists(File0)) it = JsonSerializer.Deserialize<Day>(File.ReadAllText(File0), how); if (it?.Hours?.Length != 24 || it.Apps == null) it = null; } catch (Exception e) { App.Log(e); } if (it?.On != d) it = new Day { On = d }; return it; }
    }
    /// Someone is there: keys or mouse in the last five minutes, a full screen, or a video that keeps the screen on.
    static bool Here()
    {
        var l = new LAST { cb = 8 }; GetLastInputInfo(ref l); if (unchecked((uint)Environment.TickCount - l.at) < 300_000 || Shell.Gaming) return true; Player.Look(); return Player.On && CallNtPowerInformation(16, 0, 0, out uint state, 4) == 0 && (state & 2) != 0;
    }
    public static void Count()
    {
        if (!Here() || N.Class(N.GetForegroundWindow()) == "Windows.UI.Core.CoreWindow") return; Add(Shell.NameOf(Shell.Front), Shell.Front is not { } w ? "" : w.Id?.Contains('!') == true ? @"shell:AppsFolder\" + w.Id : w.Exe); // that one is the lock screen
        if (++count % 12 == 0) { var t = File0 + ".new"; File.WriteAllText(t, JsonSerializer.Serialize(it, how)); File.Move(t, File0, true); Board.Touch("screentime"); }
    }
    public static void Add(string app, string from) { var d = Today; d.Hours[DateTime.Now.Hour] += Step; if (!d.Apps.TryGetValue(app, out var u)) d.Apps[app] = u = new Use { From = from }; u.S += Step; }
}
