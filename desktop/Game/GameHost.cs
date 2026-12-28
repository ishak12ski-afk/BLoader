using System;
using System.IO;

internal static class GameHost
{
    internal static int Run(string game)
    {
        string folder = Path.GetDirectoryName(game);
        string root = AppDomain.CurrentDomain.BaseDirectory;
        BootTrace.Start(root, game);
        string previousDirectory = Directory.GetCurrentDirectory();
        var setup = new AppDomainSetup { ApplicationBase = folder, ConfigurationFile = game + ".config" };
        AppDomain domain = AppDomain.CreateDomain("Terraria", null, setup);
        try
        {
            Directory.SetCurrentDirectory(folder);
            var bridge = (DesktopGameBridge)domain.CreateInstanceFromAndUnwrap(
                typeof(DesktopGameBridge).Assembly.Location, typeof(DesktopGameBridge).FullName);
            try
            {
                BootTrace.Step(root, "Загрузка пакетов и подготовка Windows API.");
                bridge.Prepare(game, root);
                BootTrace.Step(root, "Вызов точки входа Terraria.");
                int result = domain.ExecuteAssembly(game, new string[0]);
                BootTrace.Step(root, "Terraria завершилась с кодом " + result + ".");
                return result;
            }
            finally
            {
                bridge.StopMenu();
            }
        }
        catch (Exception error)
        {
            BootTrace.Step(root, "Ошибка запуска: " + error.GetBaseException().Message);
            throw;
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            AppDomain.Unload(domain);
        }
    }
}
