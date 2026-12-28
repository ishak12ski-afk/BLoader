using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Web.Script.Serialization;

internal sealed class BunnyPackage
{
    public string uid { get; set; }
    public string id { get; set; }
    public string name { get; set; }
    public string version { get; set; }
    public int blVersion { get; set; }
    public string entry { get; set; }
    public string[] dependencies { get; set; }
    internal PackageFiles Files { get; private set; }

    internal static BunnyPackage Read(string path)
    {
        return Read(path, null);
    }

    internal static BunnyPackage Read(string path, Dictionary<string, string> modules)
    {
        using (ZipArchive archive = ZipFile.OpenRead(path))
        {
            var manifests = archive.Entries.Where(item =>
                item.Name == "manifest.json" && item.FullName.Count(c => c == '/') <= 1).ToArray();
            if (manifests.Length != 1 || manifests[0].Length > 262144)
                throw new InvalidDataException("Нужен один manifest.json в корне пакета или в одной общей папке.");

            ZipArchiveEntry manifest = manifests[0];
            BunnyPackage package;
            using (var reader = new StreamReader(manifest.Open()))
                package = new JavaScriptSerializer().Deserialize<BunnyPackage>(reader.ReadToEnd());

            Guid uid;
            if (package == null || !Guid.TryParseExact(package.uid, "D", out uid) ||
                string.IsNullOrWhiteSpace(package.id) || string.IsNullOrWhiteSpace(package.version))
                throw new InvalidDataException("В манифесте нужны uid, id и version.");
            if (package.blVersion == 3)
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(package.id, @"^[A-Za-z_][A-Za-z0-9_]*$"))
                    throw new InvalidDataException("Некорректный C# ID пакета.");
                string packageRoot = manifest.FullName.Substring(0, manifest.FullName.Length - manifest.Name.Length);
                package.Files = new PackageFiles(Path.GetFullPath(path), packageRoot);
                if (archive.GetEntry(packageRoot + package.id + ".cs") != null)
                    package.entry = package.id + ".cs";
                else if (archive.GetEntry(packageRoot + package.id + ".dll") != null)
                    package.entry = package.id + ".dll";
                else
                    throw new InvalidDataException("В пакете отсутствует " + package.id + ".cs или .dll.");
                if (modules != null)
                    ReadSources(archive, packageRoot, modules);
                return package;
            }
            if (package.blVersion != 2)
                throw new InvalidDataException("Поддерживаются форматы Bunny Loader 2 и 3.");

            string entry = string.IsNullOrWhiteSpace(package.entry) ? "main.js" : package.entry;
            if (!entry.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                entry.Any(c => c == '\\' || c == ':' || char.IsControl(c)) ||
                entry.Split('/').Any(part => part == "" || part == "." || part == ".."))
                throw new InvalidDataException("Некорректный путь к JavaScript-файлу в манифесте.");

            string prefix = manifest.FullName.Substring(0, manifest.FullName.Length - manifest.Name.Length);
            string script = prefix + "content/" + entry;
            if (archive.Entries.Count(item => item.FullName == script && item.Length > 0) != 1)
                throw new InvalidDataException("В пакете отсутствует однозначная точка входа: " + script);
            package.entry = entry;
            if (modules != null)
            {
                string root = prefix + "content/";
                long total = 0;
                foreach (ZipArchiveEntry item in archive.Entries.Where(item =>
                    item.FullName.StartsWith(root, StringComparison.Ordinal) && item.Name.EndsWith(".js", StringComparison.Ordinal)))
                {
                    total += item.Length;
                    if (total > 8 * 1024 * 1024 || modules.Count >= 1024)
                        throw new InvalidDataException("Слишком большой набор JS-модулей в пакете.");
                    string name = item.FullName.Substring(root.Length);
                    if (name.Any(c => c == '\\' || c == ':' || char.IsControl(c)) ||
                        name.Split('/').Any(part => part == "" || part == "." || part == "..") || modules.ContainsKey(name))
                        throw new InvalidDataException("Некорректный или повторяющийся JS-модуль: " + name);
                    using (var reader = new StreamReader(item.Open()))
                        modules.Add(name, reader.ReadToEnd());
                }
            }
            return package;
        }
    }

    private static void ReadSources(ZipArchive archive, string root, Dictionary<string, string> sources)
    {
        long total = 0;
        foreach (ZipArchiveEntry item in archive.Entries)
        {
            if (!item.FullName.StartsWith(root, StringComparison.Ordinal) ||
                !item.Name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                continue;
            string name = item.FullName.Substring(root.Length);
            if (name.Split('/').Any(part => part == "bin" || part == "obj"))
                continue;
            total += item.Length;
            if (total > 8 * 1024 * 1024 || sources.Count >= 1024)
                throw new InvalidDataException("Слишком большой набор C#-исходников.");
            if (sources.ContainsKey(name))
                throw new InvalidDataException("Повторяющийся файл: " + name);
            using (var reader = new StreamReader(item.Open()))
                sources.Add(name, reader.ReadToEnd());
        }
    }

    internal string Describe()
    {
        return string.Format(CultureInfo.InvariantCulture, "{0}  ·  {1}\r\n{2}  ·  {3} / формат {4}\r\n{5}",
            string.IsNullOrWhiteSpace(name) ? id : name, version, id,
            blVersion == 3 ? "C#" : "JS", blVersion, blVersion == 3 ? entry : "content/" + entry);
    }
}
