using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static class Play
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool check = args.Length == 1 && args[0] == "--check";
        if (args.Length != 0 && !check)
            return 2;
        try
        {
            string profile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ExampleMod-PC");
            string mods = Path.Combine(profile, "Mods");
            string workshop = Path.Combine(profile, "Workshop");
            string engine = TerrariaDiscovery.FindSteamFile(@"steamapps\common\tModLoader\tModLoader.dll");
            if (engine == null)
                throw new FileNotFoundException("Не найден tModLoader в библиотеках Steam.");
            string folder = Path.GetDirectoryName(engine);
            string runtime = Path.Combine(folder, @"dotnet\dotnet.exe");
            if (!File.Exists(runtime))
                throw new FileNotFoundException("Не найден dotnet.exe в папке tModLoader.");

            string mod = Path.Combine(mods, "BLPCExample.tmod");
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(mod))
            using (var hash = Assembly.GetExecutingAssembly().GetManifestResourceStream("BLPCExample.sha256"))
            using (var reader = new BinaryReader(hash))
                if (!sha.ComputeHash(file).SequenceEqual(reader.ReadBytes(32)))
                    throw new InvalidDataException("BLPCExample.tmod изменился. Проверь мод и пересобери лаунчер.");

            string enabled = File.ReadAllText(Path.Combine(mods, "enabled.json"));
            if (!Regex.IsMatch(enabled, "^\\s*\\[\\s*\"BLPCExample\"\\s*\\]\\s*$"))
                throw new InvalidDataException("В ExampleMod-PC\\Mods\\enabled.json должен быть включён только BLPCExample.");
            var start = new ProcessStartInfo(runtime,
                "tModLoader.dll -tmlsavedirectory \"" + profile + "\" -modpath \"" + mods +
                "\" -steamworkshopfolder \"" + workshop + "\"")
            {
                WorkingDirectory = folder,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            start.EnvironmentVariables["PATH"] = Path.Combine(folder, @"Libraries\Native\Windows") + ";" +
                start.EnvironmentVariables["PATH"];
            start.EnvironmentVariables["DOTNET_ROLL_FORWARD"] = "Disable";
            if (check)
                return 0;
            Directory.CreateDirectory(workshop);
            using (Process game = Process.Start(start))
            {
                game.WaitForExit();
                return game.ExitCode;
            }
        }
        catch (Exception error)
        {
            if (!check)
                MessageBox.Show(error.GetBaseException().Message, "BLPC — Example Mod", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
