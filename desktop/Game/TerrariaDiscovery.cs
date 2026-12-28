using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

internal static class TerrariaDiscovery
{
    private const string RelativeGamePath = @"steamapps\common\Terraria\Terraria.exe";
    private static readonly string DefaultSteam = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");

    internal static string FindOrDefault()
    {
        try { return Find(); }
        catch (FileNotFoundException) { return Path.Combine(DefaultSteam, RelativeGamePath); }
    }

    internal static string Find()
    {
        string adjacent = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Terraria.exe");
        if (File.Exists(adjacent))
            return adjacent;

        string installed = FindSteamFile(RelativeGamePath);
        if (installed == null)
            throw new FileNotFoundException("BLPC could not find Terraria.exe beside the launcher or in your Steam libraries.");
        return installed;
    }

    internal static string FindSteamFile(string relativePath)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string steam in SteamRoots())
        {
            foreach (string library in Libraries(steam))
            {
                if (!seen.Add(library))
                    continue;
                string game = Path.Combine(library, relativePath);
                if (File.Exists(game))
                    return game;
            }
        }
        return null;
    }

    private static IEnumerable<string> SteamRoots()
    {
        yield return DefaultSteam;
        string userPath = ReadRegistryPath(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath");
        if (!string.IsNullOrWhiteSpace(userPath))
            yield return userPath;
        string machinePath = ReadRegistryPath(@"HKEY_LOCAL_MACHINE\Software\Valve\Steam", "InstallPath");
        if (!string.IsNullOrWhiteSpace(machinePath))
            yield return machinePath;
    }

    private static string ReadRegistryPath(string key, string value)
    {
        try { return Registry.GetValue(key, value, null) as string; }
        catch (System.Security.SecurityException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static IEnumerable<string> Libraries(string steam)
    {
        yield return steam;
        string config = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
        if (!File.Exists(config))
            yield break;
        string configuration;
        try { configuration = File.ReadAllText(config); }
        catch (IOException) { yield break; }
        catch (UnauthorizedAccessException) { yield break; }

        foreach (Match match in Regex.Matches(configuration, @"(?m)^\s*""path""\s*""([^""]+)"""))
        {
            string path = match.Groups[1].Value.Replace(@"\\", @"\");
            if (Path.IsPathRooted(path) && path.IndexOfAny(Path.GetInvalidPathChars()) < 0)
                yield return path;
        }
    }
}
