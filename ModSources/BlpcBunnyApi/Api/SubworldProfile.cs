using System;
using System.IO;
using System.Linq;

namespace BlpcBunnyApi;

// SubworldLibrary saves the active world and player when switching. Only
// opt into travel for a fresh, disposable profile, never the launcher's profile.
internal sealed class SubworldProfile
{
    private readonly string worlds, players;
    private SubworldProfile(string worlds, string players) => (this.worlds, this.players) = (worlds, players);

    private static bool Same(string a, string b) => Path.GetRelativePath(a, b) == ".";
    private static bool Plain(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
    private static bool Empty(string path) => !Directory.Exists(path) ||
        (Plain(path) && !Directory.EnumerateFileSystemEntries(path).Any());

    internal static SubworldProfile Open(string[] args, string savePath, string worldPath, string playerPath)
    {
        if (!args.Contains("-blpc-subworld-test")) return null;
        int i = Array.IndexOf(args, "-tmlsavedirectory");
        if (i < 0 || i + 1 >= args.Length || !Path.IsPathFullyQualified(args[i + 1])) return null;
        try {
            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(args[i + 1]));
            string worlds = Path.Combine(root, "Worlds"), players = Path.Combine(root, "Players");
            if (!Path.GetFileName(root).StartsWith("blpc-subworld-", StringComparison.Ordinal) ||
                !Same(Path.GetDirectoryName(root), Path.GetTempPath()) || !Same(root, savePath) ||
                !Same(worlds, worldPath) || !Same(players, playerPath) ||
                !Plain(root) || !Empty(worlds) || !Empty(players)) return null;
            return new SubworldProfile(worlds, players);
        } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return null; }
    }

    internal static bool ValidName(string name) => !string.IsNullOrEmpty(name) && name.Length <= 160 &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    internal bool Allows(string worldPath, string playerPath, string worldFile, string playerFile,
        bool cloud, bool entering, Guid worldId, string fileName)
    {
        if (!ValidName(fileName)) return false;
        if (cloud || string.IsNullOrWhiteSpace(worldFile) || string.IsNullOrWhiteSpace(playerFile) ||
            !Path.IsPathFullyQualified(worldFile) || !Path.IsPathFullyQualified(playerFile)) return false;
        try {
            if (!Same(worldPath, worlds) || !Same(playerPath, players) || !Plain(Path.GetDirectoryName(worlds)) ||
                !Plain(worlds) || !Plain(players) || !Same(Path.GetDirectoryName(playerFile), players) ||
                !playerFile.EndsWith(".plr", StringComparison.OrdinalIgnoreCase) || !Plain(playerFile)) return false;
            string folder = Path.Combine(worlds, worldId.ToString());
            if (worldId == Guid.Empty || (Directory.Exists(folder) && !Plain(folder))) return false;
            // Non-persistent subworlds can exist solely in memory, with no .wld file yet.
            string subworld = Path.Combine(folder, fileName + ".wld");
            if (File.Exists(subworld) && !Plain(subworld)) return false;
            return entering
                ? Same(Path.GetDirectoryName(worldFile), worlds) && worldFile.EndsWith(".wld", StringComparison.OrdinalIgnoreCase) && Plain(worldFile)
                : Same(worldFile, subworld);
        } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return false; }
    }
}
