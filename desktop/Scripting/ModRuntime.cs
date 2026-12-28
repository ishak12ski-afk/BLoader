using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

internal static class ModRuntime
{
    internal static string Run(string path)
    {
        ModResult result = Evaluate(path);
        if (result.Session == null)
            return result.Log ?? "";
        var report = new StringBuilder(result.Log ?? "");
        result.Session.Unload(message => report.AppendLine(message));
        return report.ToString();
    }

    internal static ModResult Evaluate(string path, string game = null,
        List<Terraria.ModLoader.Mod> loadedMods = null)
    {
        var modules = new Dictionary<string, string>(StringComparer.Ordinal);
        BunnyPackage package = BunnyPackage.Read(path, modules);
        if (package.blVersion == 3)
            return CSharpRuntime.Evaluate(package, modules, game, loadedMods);
        string worker;
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("BLPC.runtime.js")))
            worker = reader.ReadToEnd();

        string payload = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new { package.entry, modules });
        string encodedWorker = Convert.ToBase64String(Encoding.UTF8.GetBytes(worker));
        var info = new ProcessStartInfo("node.exe", "--experimental-vm-modules --no-warnings -e \"eval(Buffer.from('" +
            encodedWorker + "','base64').toString('utf8'))\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        info.EnvironmentVariables.Remove("NODE_OPTIONS");
        info.EnvironmentVariables.Remove("NODE_PATH");
        using (Process process = Process.Start(info))
        {
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            byte[] bytes = Encoding.UTF8.GetBytes(payload);
            var input = process.StandardInput.BaseStream.WriteAsync(bytes, 0, bytes.Length);
            try
            {
                if (!input.Wait(5000))
                    throw new TimeoutException("Node.js не принял пакет вовремя.");
                process.StandardInput.Close();
                if (!process.WaitForExit(6000))
                    throw new TimeoutException("JS-мод превысил лимит времени.");
                if (process.ExitCode != 0)
                    throw new InvalidDataException(stderr.GetAwaiter().GetResult());
                var result = new JavaScriptSerializer().Deserialize<ModResult>(stdout.GetAwaiter().GetResult());
                if (result == null || result.Settings == null)
                    throw new InvalidDataException("JS-мод не вернул результат.");
                result.Settings.Validate();
                return result;
            }
            finally
            {
                if (!process.HasExited)
                    process.Kill();
            }
        }
    }
}

internal sealed class ModResult
{
    public string Log { get; set; }
    public GameSettings Settings { get; set; }
    internal CSharpSession Session { get; set; }
}
