using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

internal sealed class PackageSelection
{
    private readonly string path;
    private readonly HashSet<string> disabled;

    private PackageSelection(string path, IEnumerable<string> disabled)
    {
        this.path = path;
        this.disabled = new HashSet<string>(disabled, StringComparer.OrdinalIgnoreCase);
    }

    internal static PackageSelection Read(string root)
    {
        string path = Path.Combine(root, "mods", "disabled.json");
        if (!File.Exists(path))
            return new PackageSelection(path, new string[0]);
        string[] values = new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(path));
        if (values == null || values.Any(value => !IsUid(value)))
            throw new InvalidDataException("mods/disabled.json должен содержать список UID пакетов.");
        return new PackageSelection(path, values);
    }

    private static bool IsUid(string value)
    {
        Guid uid;
        return Guid.TryParseExact(value, "D", out uid);
    }

    internal bool IsEnabled(string uid) { return !disabled.Contains(uid); }

    internal void Toggle(string uid)
    {
        if (!disabled.Remove(uid))
            disabled.Add(uid);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(
                disabled.OrderBy(value => value, StringComparer.OrdinalIgnoreCase).ToArray()));
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
