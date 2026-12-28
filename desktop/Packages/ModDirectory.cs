using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

internal static class ModDirectory
{
    internal static GameSettings Load(string root, out string report, string game = null, List<CSharpSession> sessions = null)
    {
        var settings = new GameSettings();
        var log = new StringBuilder();
        string folder = Path.Combine(root, "mods");
        if (Directory.Exists(folder))
        {
            PackageSelection selection = PackageSelection.Read(root);
            var packages = Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly)
                .Where(file => IsPackage(file))
                .OrderBy(file => file, StringComparer.OrdinalIgnoreCase);
            var entries = new List<PackageEntry>();
            foreach (string path in packages)
            {
                try
                {
                    BunnyPackage manifest = BunnyPackage.Read(path);
                    if (selection.IsEnabled(manifest.uid))
                        entries.Add(new PackageEntry { Path = path, Manifest = manifest });
                    else
                        log.AppendLine(Path.GetFileName(path) + ": отключён");
                }
                catch (Exception error)
                {
                    log.AppendLine(Path.GetFileName(path) + ": " + error.GetBaseException().Message);
                }
            }
            var stack = new List<PackageEntry>();
            var loadedMods = new List<Terraria.ModLoader.Mod>();
            var lifecycle = sessions ?? new List<CSharpSession>();
            foreach (PackageEntry entry in entries)
                LoadPackage(entry, entries, stack, settings, log, game, lifecycle, loadedMods);
            if (sessions == null)
                for (int i = lifecycle.Count - 1; i >= 0; i--)
                    lifecycle[i].Unload(message => log.AppendLine(message));
        }
        report = log.ToString();
        return settings;
    }

    // Follows Bunny Loader's LoadOrder.cpp: resolve UID before ID, then visit
    // dependencies before executing the package.
    private static void LoadPackage(PackageEntry entry, List<PackageEntry> entries,
        List<PackageEntry> stack, GameSettings settings, StringBuilder log, string game, List<CSharpSession> sessions,
        List<Terraria.ModLoader.Mod> loadedMods)
    {
        if (entry.Done)
            return;
        int cycleStart = stack.IndexOf(entry);
        if (cycleStart >= 0)
        {
            string cycle = string.Join(" -> ", stack.Skip(cycleStart)
                .Select(item => item.Manifest.id).Concat(new[] { entry.Manifest.id }));
            foreach (PackageEntry member in stack.Skip(cycleStart))
                member.Error = "Циклическая зависимость: " + cycle;
            return;
        }

        stack.Add(entry);
        try
        {
            if (entries.Count(candidate => string.Equals(candidate.Manifest.uid, entry.Manifest.uid,
                StringComparison.OrdinalIgnoreCase)) > 1)
                throw new InvalidDataException("В папке mods несколько пакетов с таким UID.");

            foreach (string reference in entry.Manifest.dependencies ?? new string[0])
            {
                var matches = entries.Where(candidate => string.Equals(candidate.Manifest.uid, reference,
                    StringComparison.OrdinalIgnoreCase)).ToArray();
                if (matches.Length == 0)
                    matches = entries.Where(candidate => candidate.Manifest.id == reference).ToArray();
                if (matches.Length != 1)
                    throw new InvalidDataException("Зависимость " + reference +
                        (matches.Length == 0 ? " отсутствует." : " неоднозначна. Укажи UID."));
                LoadPackage(matches[0], entries, stack, settings, log, game, sessions, loadedMods);
                if (matches[0].Error != null)
                    throw new InvalidDataException("Зависимость " + reference + " не загрузилась.");
            }

            ModResult mod = ModRuntime.Evaluate(entry.Path, game, loadedMods);
            settings.Merge(mod.Settings);
            if (mod.Session != null)
            {
                sessions.Add(mod.Session);
                mod.Session.Mod.Logger.SetSink(message => log.AppendLine(message));
            }
            log.AppendLine(Path.GetFileName(entry.Path) + ": Load() OK");
            if (!string.IsNullOrWhiteSpace(mod.Log))
                log.AppendLine(mod.Log);
        }
        catch (Exception error)
        {
            if (entry.Error == null)
                entry.Error = error.GetBaseException().Message;
            log.AppendLine(Path.GetFileName(entry.Path) + ": " + entry.Error);
        }
        finally
        {
            stack.RemoveAt(stack.Count - 1);
            entry.Done = true;
        }
    }

    private sealed class PackageEntry
    {
        internal string Path;
        internal BunnyPackage Manifest;
        internal bool Done;
        internal string Error;
    }

    internal static bool IsPackage(string path)
    {
        string extension = Path.GetExtension(path);
        return extension.Equals(".bmod", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".bl", StringComparison.OrdinalIgnoreCase);
    }
}
