using System;
using System.IO;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 2 && args[0] == "--inspect")
            {
                if (!ModDirectory.IsPackage(args[1]))
                    return 2;
                BunnyPackage.Read(args[1]);
                return 0;
            }
            if (args.Length == 2 && args[0] == "--check-mods")
            {
                string report;
                GameSettings settings = ModDirectory.Load(AppDomain.CurrentDomain.BaseDirectory, out report);
                var serializer = new System.Web.Script.Serialization.JavaScriptSerializer();
                File.WriteAllText(args[1], serializer.Serialize(new { Report = report, Settings = settings }));
                return 0;
            }
            if (args.Length == 3 && args[0] == "--run-mod")
            {
                if (!ModDirectory.IsPackage(args[1]))
                    return 2;
                try
                {
                    File.WriteAllText(args[2], ModRuntime.Run(args[1]));
                    return 0;
                }
                catch (Exception error)
                {
                    File.WriteAllText(args[2], error.GetBaseException().Message);
                    return 1;
                }
            }
            if (args.Length > 0 && args[0] == "--check")
            {
                TerrariaInstallation.Check(args.Length == 2 ? args[1] : TerrariaDiscovery.Find());
                return 0;
            }
            if (args.Length > 1)
                return 2;

            if (args.Length == 1 && args[0] == "--manage")
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new LauncherForm(TerrariaDiscovery.FindOrDefault()));
                return 0;
            }
            if (args.Length == 1 && ModDirectory.IsPackage(args[0]))
            {
                MessageBox.Show(BunnyPackage.Read(args[0]).Describe(), "BLPC");
                return 0;
            }
            if (args.Length == 1 && args[0].StartsWith("--", StringComparison.Ordinal))
                return 2;

            string game = TerrariaInstallation.Check(args.Length == 1 ? args[0] : TerrariaDiscovery.Find());
            return GameHost.Run(game);
        }
        catch (Exception error)
        {
            if (args.Length == 0 || !args[0].StartsWith("--", StringComparison.Ordinal))
                MessageBox.Show(error.GetBaseException().Message, "BLPC");
            return 1;
        }
    }
}
