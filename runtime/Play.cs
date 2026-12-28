using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

internal static class Play
{
    private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

    // Keep the winexe subsystem so that --sync never opens even a transient window.
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();

    private static int Main(string[] args)
    {
        bool silent = args.Length == 1 && args[0] == "--sync";
        if (args.Length != 0 && !silent)
            return 1;
        try
        {
            if (!silent)
            {
                if (!AllocConsole() && Marshal.GetLastWin32Error() != 5) // Already attached
                    return 1;
                Console.OutputEncoding = new UTF8Encoding(false);
                Console.Title = "BLPC | Terraria";
                Console.WriteLine("BLPC   |   Press Ctrl + L in single-player to open the menu.");
            }
            bool first;
            using (var guard = new Mutex(true, @"Local\BLPC-Play", out first))
            {
                if (!first)
                    throw new InvalidOperationException("BLPC is already running.");
                string engine = TerrariaDiscovery.FindSteamFile(@"steamapps\common\tModLoader\tModLoader.dll");
                if (engine == null)
                    throw new FileNotFoundException("BLPC could not find tModLoader in your Steam libraries.");
                string folder = Path.GetDirectoryName(engine);
                if (silent)
                    return Sync(folder, line => { });
                int result;
                while ((result = Sync(folder, Console.WriteLine)) != 0)
                {
                    if (result == 2)
                        Console.WriteLine("BLPC skipped some mods. Press 1 to play without them.");
                    else
                        Console.WriteLine("BLPC could not prepare the mods. The game will stay closed.");
                    if (Console.IsInputRedirected)
                        return result;
                    Console.WriteLine("Press 2 to retry the import or Enter to exit.");
                    ConsoleKey key = Console.ReadKey(true).Key;
                    if (key == ConsoleKey.D2 || key == ConsoleKey.NumPad2)
                        continue;
                    if (result == 2 && (key == ConsoleKey.D1 || key == ConsoleKey.NumPad1))
                        break;
                    return result;
                }

                Console.WriteLine("Starting Terraria. Keep this console open until you exit the game.");
                using (Process game = StartGame(folder))
                {
                    game.WaitForExit();
                    if (game.ExitCode != 0)
                        ShowError("Terraria exited with code " + game.ExitCode + ". See the log at " +
                                  Path.Combine(folder, @"tModLoader-Logs\client.log"));
                    return game.ExitCode;
                }
            }
        }
        catch (Exception error)
        {
            if (!silent)
                ShowError(error.GetBaseException().Message);
            return 1;
        }
    }

    private static void ShowError(string message)
    {
        Console.Error.WriteLine(message);
        if (!Console.IsInputRedirected)
        {
            Console.WriteLine("Press Enter to exit.");
            Console.ReadLine();
        }
    }

    private static string PythonPath()
    {
        using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("BLPC.python"))
        using (var reader = new StreamReader(resource, Encoding.UTF8))
        {
            string path = reader.ReadLine();
            if (File.Exists(path))
            {
                using (var stream = File.OpenRead(path))
                using (var sha = SHA256.Create())
                {
                    string digest = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                    if (string.Equals(digest, reader.ReadLine(), StringComparison.OrdinalIgnoreCase))
                        return path;
                }
            }
            throw new InvalidDataException("Python has changed or is missing. Rebuild BLPC with python.exe -I -B runtime\\build_launcher.py.");
        }
    }

    internal static int Sync(string folder, Action<string> log)
    {
        string script = Path.Combine(Root, @"runtime\sync.py");
        if (!File.Exists(script))
            throw new FileNotFoundException("BLPC could not find the import script at " + script);
        var start = new ProcessStartInfo(PythonPath(), "-I -B -X utf8 \"" + script + "\" \"" + folder + "\"")
        {
            WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        using (Process process = Process.Start(start))
        {
            process.ErrorDataReceived += (sender, e) => { if (e.Data != null) log(e.Data); };
            process.BeginErrorReadLine();
            string line;
            bool reported = false;
            while ((line = process.StandardOutput.ReadLine()) != null)
            {
                if (!string.IsNullOrWhiteSpace(line))
                    reported = true;
                log(line);
            }
            process.WaitForExit();
            // Python also returns 2 if it cannot open the script. Never offer stale mods then.
            if (process.ExitCode == 2 && reported)
                return 2;
            return process.ExitCode == 0 ? 0 : 1;
        }
    }

    internal static Process StartGame(string folder)
    {
        string profile = Path.Combine(Root, "BLPC-Profile");
        string mods = Path.Combine(profile, "Mods");
        string workshop = Path.Combine(profile, "Workshop");
        string runtime = Path.Combine(folder, @"dotnet\dotnet.exe");
        if (!File.Exists(runtime))
            throw new FileNotFoundException("BLPC could not find the tModLoader runtime at " + runtime);
        string enabled = Path.Combine(mods, "enabled.json");
        if (!File.Exists(enabled))
            throw new FileNotFoundException("BLPC could not find the list of enabled mods at " + enabled);
        Directory.CreateDirectory(workshop);
        var start = new ProcessStartInfo(runtime,
            "tModLoader.dll -console -tmlsavedirectory \"" + profile + "\" -modpath \"" + mods +
            "\" -steamworkshopfolder \"" + workshop + "\"")
        {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = false
        };
        start.EnvironmentVariables["PATH"] = Path.Combine(folder, @"Libraries\Native\Windows") + ";" +
            start.EnvironmentVariables["PATH"];
        start.EnvironmentVariables["DOTNET_ROLL_FORWARD"] = "Disable";
        return Process.Start(start);
    }
}
