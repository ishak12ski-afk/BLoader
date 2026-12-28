using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

internal sealed class PackageFiles
{
    private readonly string archivePath;
    private readonly string prefix;

    internal PackageFiles(string archivePath, string prefix)
    {
        this.archivePath = archivePath;
        this.prefix = prefix;
    }

    internal bool Exists(string name)
    {
        string entryName = prefix + Normalize(name);
        using (ZipArchive archive = ZipFile.OpenRead(archivePath))
            return archive.GetEntry(entryName) != null;
    }

    internal byte[] Read(string name)
    {
        using (ZipArchive archive = ZipFile.OpenRead(archivePath))
        {
            ZipArchiveEntry entry = archive.GetEntry(prefix + Normalize(name));
            if (entry == null || entry.Name.Length == 0)
                throw new FileNotFoundException("Файл отсутствует в пакете.", name);
            if (entry.Length > 32 * 1024 * 1024)
                throw new InvalidDataException("Файл пакета превышает 32 МиБ: " + name);
            using (Stream stream = entry.Open())
            using (var output = new MemoryStream((int)entry.Length))
            {
                stream.CopyTo(output);
                return output.ToArray();
            }
        }
    }

    internal List<string> Names()
    {
        using (ZipArchive archive = ZipFile.OpenRead(archivePath))
            return archive.Entries.Where(entry => entry.FullName.StartsWith(prefix, StringComparison.Ordinal) && entry.Name.Length != 0)
                .Select(entry => entry.FullName.Substring(prefix.Length)).ToList();
    }

    private static string Normalize(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Пустой путь файла.", "name");
        string relative = name.Replace('\\', '/');
        if (relative.Contains(":") || relative.Split('/').Any(part => part.Length == 0 || part == "." || part == ".."))
            throw new ArgumentException("Некорректный путь файла в пакете.", "name");
        return relative;
    }
}
