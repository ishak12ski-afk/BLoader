using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

[Serializable]
public sealed class GameSettings
{
    public bool? showFrameRate { get; set; }
    public float? minimumZoom { get; set; }

    internal bool IsEmpty { get { return !showFrameRate.HasValue && !minimumZoom.HasValue; } }

    internal void Validate()
    {
        if (minimumZoom.HasValue && !(minimumZoom.Value >= 0.5f && minimumZoom.Value <= 2f))
            throw new InvalidDataException("Некорректный минимальный зум.");
    }

    internal void Merge(GameSettings settings)
    {
        showFrameRate = settings.showFrameRate ?? showFrameRate;
        minimumZoom = settings.minimumZoom ?? minimumZoom;
    }
}

public sealed class DesktopGameBridge : MarshalByRefObject
{
    private CheatMenuController menu;
    private readonly List<CSharpSession> sessions = new List<CSharpSession>();
    private string modLog;

    public override object InitializeLifetimeService() { return null; }

    public void Prepare(string game, string root)
    {
        string report;
        GameSettings settings = ModDirectory.Load(root, out report, game, sessions);
        string mods = Path.Combine(root, "mods");
        if (Directory.Exists(mods))
        {
            modLog = Path.Combine(mods, "blpc.log");
            try { File.WriteAllText(modLog, report); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        foreach (CSharpSession session in sessions)
            session.Mod.Logger.SetSink(WriteLog);
        if (!settings.IsEmpty)
            Apply(game, settings);
        menu = new CheatMenuController(Assembly.LoadFrom(game), UpdateMods);
    }

    public void StopMenu()
    {
        if (menu != null)
            menu.Dispose();
        menu = null;
        for (int i = sessions.Count - 1; i >= 0; i--)
            sessions[i].Unload(WriteLog);
        sessions.Clear();
    }

    private void UpdateMods(bool inWorld)
    {
        foreach (CSharpSession session in sessions)
            session.Update(inWorld, WriteLog);
    }

    private void WriteLog(string message)
    {
        if (modLog == null)
            return;
        try { File.AppendAllText(modLog, message + Environment.NewLine); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Apply(string game, GameSettings settings)
    {
        settings.Validate();
        Type main = Assembly.LoadFrom(game).GetType("Terraria.Main", true);
        FieldInfo fps = FindField(main, "showFrameRate", typeof(bool));
        FieldInfo zoom = FindField(main, "ForcedMinimumZoom", typeof(float));
        if (settings.showFrameRate.HasValue)
            fps.SetValue(null, settings.showFrameRate.Value);
        if (settings.minimumZoom.HasValue)
            zoom.SetValue(null, settings.minimumZoom.Value);
    }

    private static FieldInfo FindField(Type type, string name, Type fieldType)
    {
        FieldInfo field = type.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null || field.IsInitOnly || field.IsLiteral || field.FieldType != fieldType)
            throw new MissingFieldException(type.FullName, name);
        return field;
    }
}
