using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

internal static class TerrariaInstallation
{
    internal static string Check(string path)
    {
        string game = Path.GetFullPath(path);
        if (!File.Exists(game) || !string.Equals(Path.GetFileName(game), "Terraria.exe", StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("Выбери Terraria.exe из папки установленной игры.", game);

        string version = FileVersionInfo.GetVersionInfo(game).FileVersion;
        if (version != "1.4.5.8")
            throw new InvalidDataException("Поддерживается Terraria 1.4.5.8. Найдена версия " + version);

        string folder = Path.GetDirectoryName(game);
        CheckAsset(folder, @"Content\PixelShader.xnb");
        CheckAsset(folder, @"Content\Images\SplashScreens\Splash_7_0.xnb");
        if (Assembly.ReflectionOnlyLoadFrom(game).EntryPoint == null)
            throw new InvalidDataException("У Terraria.exe нет управляемой точки входа.");

        return game;
    }

    private static void CheckAsset(string folder, string relativePath)
    {
        string file = Path.Combine(folder, relativePath);
        using (var stream = File.OpenRead(file))
        {
            if (stream.ReadByte() != 'X' || stream.ReadByte() != 'N' || stream.ReadByte() != 'B')
                throw new InvalidDataException("Некорректный заголовок XNB: " + relativePath);
        }
    }
}
