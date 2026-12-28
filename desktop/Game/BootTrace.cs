using System;
using System.IO;

internal static class BootTrace
{
    internal static void Start(string root, string game)
    {
        Write(root, "Игра: " + game, false);
    }

    internal static void Step(string root, string message)
    {
        Write(root, message, true);
    }

    private static void Write(string root, string message, bool append)
    {
        string path = Path.Combine(root, "blpc-bootstrap.log");
        string line = DateTimeOffset.Now.ToString("O") + "  " + message + Environment.NewLine;
        try
        {
            if (append) File.AppendAllText(path, line);
            else File.WriteAllText(path, line);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
