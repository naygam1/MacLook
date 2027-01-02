using System.Collections.Concurrent;
using Microsoft.Win32;
namespace MacLook;

/// Knows which windows are games. Those are left alone: no round buttons, no effects, no live copies, and no shortcuts while one is played.
/// In a window a game has the dock and the bar around it like any app. When it fills the screen, everything makes room (see Shell.Fullscreen).
static class Games
{
    /// Where the shops put their games. What comes after the bar is no game.
    static readonly (string dir, string[] not)[] homes = [(@"\steamapps\common\", ["wallpaper_engine", "SteamVR", "Blender", "Steamworks Shared", "Steam Controller Configs"]), (@"\Riot Games\", ["Riot Client"]), (@"\Epic Games\", ["Launcher", "Epic Online Services", "DirectXRedist", "UE_"]), (@"\XboxGames\", []), (@"\GOG Games\", []), (@"\GOG Galaxy\Games\", []), (@"\EA Games\", []), (@"\Ubisoft Game Launcher\games\", []), (@"\HoYoPlay\games\", []), (@"\osulazer\", []), (@"\osu!\", [])];
    /// The windows that the usual game engines make.
    static readonly string[] engines = ["UnityWndClass", "LWJGL", "Valve001", "grcWindow", "CryENGINE", "YYGameMakerYY", "RiotWindowClass", "SFML_Window"];
    static readonly string[] never = ["RobloxStudioBeta.exe", "UnrealEditor.exe", "EpicGamesLauncher.exe"];
    static readonly ConcurrentDictionary<string, bool> known = new(StringComparer.OrdinalIgnoreCase); static volatile HashSet<string> listed = new(); static long read;

    public static bool Is(IntPtr h)
    {
        if (h == 0) return false; N.GetWindowThreadProcessId(h, out uint pid); var exe = N.Proc(pid).exe; if (exe == "") return false; var file = Path.GetFileName(exe).ToLowerInvariant(); if (Set.I.Games.TryGetValue(file, out bool said)) return said;
        var cls = N.Class(h); long now = Environment.TickCount64; if (now - read > 60_000 || read == 0) { read = now; listed = Listed(); known.Clear(); } return known.GetOrAdd(exe + "|" + cls, _ => Guess(exe, file, cls, listed, () => N.Text(h)));
    }
    /// What he says about an app counts more than what it looks like.
    public static void Say(string exe, bool game) { Set.I.Games[Path.GetFileName(exe).ToLowerInvariant()] = game; Set.Changed(); Shell.Recheck(); }

    public static bool Guess(string exe, string file, string cls, HashSet<string> listed, Func<string> title)
    {
        bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase); if (never.Any(n => Same(n, file))) return false; if (file.StartsWith("RobloxPlayer", StringComparison.OrdinalIgnoreCase) || listed.Contains(exe) || cls.EndsWith("UnrealWindow") || engines.Contains(cls)) return true;
        if (file.StartsWith("java", StringComparison.OrdinalIgnoreCase)) return title().StartsWith("Minecraft"); bool tool = cls == "#32770" || cls.StartsWith("Qt") || cls.StartsWith("HwndWrapper") || cls.StartsWith("WindowsForms") || cls.StartsWith("GHOST_"); // settings, launchers and tools are sold in the same shops
        foreach (var (dir, not) in homes) if (exe.IndexOf(dir, StringComparison.OrdinalIgnoreCase) is var at && at >= 0) return !tool && !not.Any(n => exe.AsSpan(at + dir.Length).StartsWith(n, StringComparison.OrdinalIgnoreCase)); return false;
    }
    /// The games that Windows itself has recognised on this PC.
    static HashSet<string> Listed()
    {
        var l = new HashSet<string>(StringComparer.OrdinalIgnoreCase); try { using var k = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"); foreach (var n in k?.GetSubKeyNames() ?? []) { using var g = k.OpenSubKey(n); if (g?.GetValue("MatchedExeFullPath") is string s && s != "") l.Add(s); } } catch (Exception e) { App.Log("games: " + e.Message); } return l;
    }
}
