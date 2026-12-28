using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Terraria;
using Terraria.ModLoader;
using Loader = Terraria.ModLoader.ModLoader;

namespace BlpcBunnyApi;

// This component belongs only to the editable ModSources project. A server,
// workshop mod or standalone API without the local tools does not run imports.
[Autoload(Side = ModSide.Client)]
public sealed class LocalInbox : ModSystem
{
    private FileSystemWatcher watcher;
    private Timer timer;
    private string root, inbox, python, tools, install, output;
    private readonly object gate = new();
    private Process worker;
    private bool closed;

    public override void Load()
    {
        if (Main.dedServ) return;
        output = Path.TrimEndingDirectorySeparator(Loader.ModPath);
        root = Path.Combine(Path.GetDirectoryName(output), "ModSources", Mod.Name);
        inbox = Path.Combine(root, "mods");
        tools = Path.Combine(root, "Tools", "runtime", "inbox.py");
        if (!File.Exists(tools)) return;
        install = Path.GetDirectoryName(typeof(Mod).Assembly.Location);
        python = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "Python", "Python312", "python.exe");
        if (!File.Exists(python)) {
            Mod.Logger.Warn("BLoader: Python 3.12 missing at " + python);
            return;
        }
        Directory.CreateDirectory(inbox);
        timer = new Timer(Scan, null, Timeout.Infinite, Timeout.Infinite);
        watcher = new FileSystemWatcher(inbox) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
        watcher.Filters.Add("*.bl");
        watcher.Filters.Add("*.bmod");
        watcher.Filters.Add("disabled.json");
        watcher.Created += Changed;
        watcher.Changed += Changed;
        watcher.Renamed += Changed;
        watcher.EnableRaisingEvents = true;
        Mod.Logger.Info("BLoader: watching " + inbox);
        timer.Change(1200, Timeout.Infinite);
    }

    private void Changed(object sender, FileSystemEventArgs args)
    {
        lock (gate) if (!closed) timer.Change(1800, Timeout.Infinite);
    }

    private void Scan(object state)
    {
        lock (gate) {
            if (closed) return;
            try {
                if (worker != null && !worker.HasExited) { timer.Change(3000, Timeout.Infinite); return; }
                if (!Directory.EnumerateFiles(inbox).Any(f => Path.GetExtension(f).ToLowerInvariant() is ".bl" or ".bmod")) return;
                var start = new ProcessStartInfo(python) {
                    CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = root,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                foreach (string arg in new[] {"-I", "-B", "-X", "utf8", tools, install, output})
                    start.ArgumentList.Add(arg);
                worker?.Dispose();
                worker = Process.Start(start);
                worker.Exited += Finished;
                worker.EnableRaisingEvents = true;
            } catch (Exception ex) { Mod.Logger.Error("BLoader: could not start importer", ex); }
        }
    }

    private void Finished(object sender, EventArgs args)
    {
        lock (gate) {
            if (closed || sender != worker) return;
            if (worker.ExitCode == 3) { timer.Change(3000, Timeout.Infinite); return; }
            string message = "BLoader: " + Path.Combine(root, "import.log");
            if (worker.ExitCode == 0) Mod.Logger.Info(message);
            else Mod.Logger.Warn(message);
        }
    }

    public override void Unload()
    {
        lock (gate) {
            closed = true;
            timer?.Dispose();
            if (worker != null) { worker.Exited -= Finished; worker.Dispose(); }
        }
        watcher?.Dispose();
    }
}
