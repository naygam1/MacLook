using System.Text.Json;
namespace MacLook;

/// Another name, other pictures and themes for this app, from a folder called skin next to its settings. Without that folder it is Mac Look.
sealed class Skin
{
    /// Shelf = what the themes of the skin are called, Likes = words in the names of wallpapers that belong there too, one after the other with | between them.
    public string Name = "Mac Look", Logo = "", Shelf = "", Likes = ""; public bool Hearts; public List<Theme> Themes = new();
    /// A little figure that comes out of the island when there is a reason. For each reason a picture. Who = its name.
    public Dictionary<string, string> Buddy = new(); public string Who = "The little figure";

    public static readonly string Dir = Path.Combine(App.Home, "skin"); public static readonly Skin I = Load(); public static bool Here => I.Shelf != "";
    static Skin Load()
    {
        var f = Path.Combine(Dir, "skin.json"); if (!File.Exists(f)) return new(); try { return JsonSerializer.Deserialize<Skin>(File.ReadAllText(f), new JsonSerializerOptions { IncludeFields = true }) ?? new(); } catch (Exception e) { App.Log("skin: " + e.Message); return new(); }
    }
    public static string Pic(string name) => name == "" ? "" : Path.Combine(Dir, name);
}
