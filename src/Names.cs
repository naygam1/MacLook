using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Text;
namespace MacLook;

/// The names of the user's own files on every drive of this PC. Read anew each time the search opens, let go some minutes after it closed.
static class Names
{
    public readonly record struct One(string Dir, string Name, string Plain, bool Folder, long Size, DateTime At);
    static One[] all = []; static bool busy; static long at; static volatile int asked; static readonly Dictionary<string, Tex> pics = new(); static readonly SemaphoreSlim gate = new(4); static readonly ConcurrentDictionary<string, string> kinds = new(StringComparer.OrdinalIgnoreCase);
    static readonly EnumerationOptions how = new() { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint, IgnoreInaccessible = true };
    /// The insides of Windows, of games and of programming tools: nobody looks for a file of his own there.
    static readonly HashSet<string> not = new(StringComparer.OrdinalIgnoreCase) { "Windows", "Program Files", "Program Files (x86)", "ProgramData", "AppData", "steamapps", "Riot Games", "Epic Games", "node_modules", "site-packages", "dist-packages", "__pycache__", "venv", "obj" };
    const string open = " pdf doc docx odt rtf txt md xls xlsx csv ppt pptx epub png jpg jpeg gif webp bmp svg heic tif tiff psd ai mp4 mov mkv avi webm m4v mp3 wav flac m4a ogg aac zip rar 7z iso apk exe msi lnk url drp prproj aep blend veg html ", run = " bat cmd com vbs vbe js jse wsf wsh reg py pyw scr hta jar ";
    static bool In(string list, string name) => Path.GetExtension(name) is { Length: > 1 } e && list.Contains(" " + e[1..].ToLowerInvariant() + " ");

    public static void Load()
    {
        App.Stop("files"); App.Stop("tidy"); if (busy || all.Length > 0 && Environment.TickCount64 - at < 15_000) return; busy = true;
        new Thread(() => { try { Scan(all.Length == 0 ? Take : null, Take); } catch (Exception e) { App.Log(e); } App.Post(() => { busy = false; if (Pop.Cur?.Id != "search") App.After("tidy", 500, Sweep); }); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
    }
    static void Take(One[] l) => App.Post(() => { all = l; at = Environment.TickCount64; (Pop.Cur as AppsPanel)?.Again(); });
    public static void Leave() { asked++; foreach (var t in pics.Values) t?.Dispose(); pics.Clear(); App.After("files", 600_000, () => { all = []; Sweep(); }); App.After("tidy", 3000, Sweep); }
    /// .NET would keep hundreds of MB of leftovers from the reading.
    public static void Sweep() { if (App.Moving) App.After("tidy", 600, Sweep); else Task.Run(() => GC.Collect(2, GCCollectionMode.Aggressive, true, true)); } // everything stands still for a moment

    /// each = called with what is there so far after every drive, so the first search does not have to wait for all of them.
    public static void Scan(Action<One[]> each, Action<One[]> done)
    {
        var l = new List<One>(100_000); string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), main = Path.GetPathRoot(home);
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).OrderByDescending(d => d.Name == main))
        {
            var todo = new Stack<string>(); todo.Push(d.Name == main ? home : d.Name);
            while (todo.TryPop(out var dir))
                try
                {
                    foreach (var o in new FileSystemEnumerable<One>(dir, (ref FileSystemEntry e) => { var n = e.FileName.ToString(); return new(dir, n, Plain(n), e.IsDirectory, e.IsDirectory ? 0 : e.Length, e.LastWriteTimeUtc.LocalDateTime); }, how))
                    { if (o.Name[0] is '.' or '$' || o.Folder && not.Contains(o.Name)) continue; l.Add(o); if (o.Folder) todo.Push(Path.Combine(dir, o.Name)); }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // gone meanwhile, or not ours to read
            each?.Invoke(l.ToArray());
        }
        done(l.ToArray());
    }

    /// Without accents, so "noi" also finds "nội".
    static string Plain(string s)
    {
        if (Ascii.IsValid(s)) return s; var b = new StringBuilder(s.Length); foreach (char c in s.Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(c switch { 'đ' => 'd', 'Đ' => 'D', _ => c }); return b.ToString();
    }
    /// Best first: the name starts with it, a word in it does, it is somewhere inside; what people open before code and the like; what is not buried deep; the newest. Every word has to be there.
    public static List<One> Match(One[] from, string q, int most)
    {
        var words = Plain(q).Split(' ', StringSplitOptions.RemoveEmptyEntries); var l = new List<(One o, int rank)>(); if (words.Length == 0) return [];
        foreach (var o in from)
        {
            int rank = 0; foreach (var w in words) { int i = o.Plain.IndexOf(w, StringComparison.OrdinalIgnoreCase); if (i < 0) { rank = 9; break; } if (i > 0) rank = Math.Max(rank, char.IsLetterOrDigit(o.Plain[i - 1]) ? 2 : 1); }
            if (rank < 9) l.Add((o, rank + (o.Folder || In(open, o.Name) ? 0 : 3)));
        }
        return l.OrderBy(p => p.rank).ThenBy(p => p.o.Dir.AsSpan().Count('\\')).ThenByDescending(p => p.o.At).Take(most).Select(p => p.o).ToList();
    }
    public static void Ask(string q, Action<List<Entry>> then) { int n = ++asked; var from = all; Task.Run(() => { if (n != asked) return; var l = Match(from, q, 60).Select(Row).ToList(); App.Post(() => { if (n == asked) then(l); }); }); }

    /// Scripts are only shown in their folder: one Enter too many must not run something.
    static Entry Row(One o)
    {
        var path = Path.Combine(o.Dir, o.Name); bool script = !o.Folder && In(run, o.Name); var en = CultureInfo.InvariantCulture; int days = (DateTime.Today - o.At.Date).Days; var parts = new List<string> { Kind(o) }; if (!o.Folder) parts.Add(Size(o.Size)); parts.Add(days == 0 ? "Today" : days == 1 ? "Yesterday" : o.At.ToString(o.At.Year == DateTime.Today.Year ? "MMM d" : "MMM d, yyyy", en)); parts.Add(Path.GetFileName(o.Dir) is { Length: > 0 } f ? f : o.Dir.TrimEnd('\\'));
        return new Entry { Name = o.Name, Path = path, Exe = path, Group = 2, Say = string.Join(" · ", parts), Do = script ? "Show in Finder" : "Open", Act = () => { if (script) Show(path); else N.Open(path); } };
    }
    public static void Show(string path) => N.Open("explorer.exe", $"/select,\"{path}\"");
    public static string Size(long n) => n < 1000 ? n + " bytes" : n < 1_000_000 ? (n / 1e3).ToString("0", CultureInfo.InvariantCulture) + " KB" : n < 1_000_000_000 ? (n / 1e6).ToString("0.#", CultureInfo.InvariantCulture) + " MB" : (n / 1e9).ToString("0.##", CultureInfo.InvariantCulture) + " GB";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct INFO { public IntPtr Icon; public int Index; public uint Attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string path, uint attr, ref INFO i, int size, uint flags);
    /// What Windows calls this kind of file; it only looks at the ending.
    static string Kind(One o) => o.Folder ? "Folder" : kinds.GetOrAdd(Path.GetExtension(o.Name), e => { var i = new INFO(); return SHGetFileInfoW("x" + e, 0x80, ref i, Marshal.SizeOf<INFO>(), 0x410) != 0 && !string.IsNullOrEmpty(i.Type) ? i.Type : "File"; });

    /// The picture Windows shows for a file; it loads in the background and is kept until the search closes.
    public static Tex Pic(string path)
    {
        if (pics.TryGetValue(path, out var t)) return t; pics[path] = null;
        Task.Run(async () => { await gate.WaitAsync(); try { if (N.Icon(path, 64, out int w, out int h) is { } px) App.Post(() => { if (!pics.ContainsKey(path)) return; pics[path] = G.Picture(px, w, h); if (Pop.Cur != null) Pop.Cur.Dirty = true; }); } catch (Exception e) { App.Log(path + " " + e.Message); } finally { gate.Release(); } }); return null;
    }
}
