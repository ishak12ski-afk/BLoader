using System;
using System.Collections.Generic;
using Terraria.ModLoader;

internal sealed class CSharpSession
{
    private readonly Dictionary<Type, object> instances;
    private readonly List<ModSystem> systems = new List<ModSystem>();
    private bool inWorld;
    private bool disabled;
    private readonly EmbeddedGameLibraries libraries;
    private readonly List<Mod> loadedMods;

    internal readonly Mod Mod;

    internal CSharpSession(Mod mod, Dictionary<Type, object> instances, EmbeddedGameLibraries libraries, List<Mod> loadedMods)
    {
        Mod = mod;
        this.instances = instances;
        this.libraries = libraries;
        this.loadedMods = loadedMods;
    }

    internal void Add(ModSystem system)
    {
        system.Mod = Mod;
        if (!system.IsLoadingEnabled(Mod))
            return;
        instances.Add(system.GetType(), system);
        systems.Add(system);
        system.Load();
    }

    internal void NotifyLoaded()
    {
        foreach (ModSystem system in systems) system.OnModLoad();
    }

    internal void Update(bool world, Action<string> log)
    {
        if (disabled || systems.Count == 0)
            return;
        try
        {
            Mod.Logger.SetSink(log);
            InContext(delegate
            {
                if (world != inWorld)
                {
                    inWorld = world;
                    foreach (ModSystem system in systems)
                        if (world) system.OnWorldLoad();
                        else system.OnWorldUnload();
                }
                if (world)
                    foreach (ModSystem system in systems) system.PostUpdateEverything();
            });
        }
        catch (Exception error)
        {
            disabled = true;
            log(Mod.Name + ": игровые callbacks отключены: " + error.GetBaseException().Message);
        }
    }

    internal void Unload(Action<string> log)
    {
        Mod.Logger.SetSink(log);
        InContext(delegate
        {
            if (inWorld)
            {
                inWorld = false;
                foreach (ModSystem system in systems)
                    Run(system.OnWorldUnload, log);
            }
            for (int i = systems.Count - 1; i >= 0; i--)
            {
                Run(systems[i].OnModUnload, log);
                Run(systems[i].Unload, log);
            }
            Run(Mod.Unload, log);
        });
        loadedMods.Remove(Mod);
    }

    private void Run(Action callback, Action<string> log)
    {
        try { callback(); }
        catch (Exception error) { log(Mod.Name + ": " + error.GetBaseException().Message); }
    }

    private void InContext(Action callback)
    {
        var previous = ModContent.Current;
        var previousMods = ModLoader.Current;
        ModContent.Current = instances;
        ModLoader.Current = loadedMods;
        AppDomain.CurrentDomain.AssemblyResolve += libraries.Resolve;
        try { callback(); }
        finally
        {
            AppDomain.CurrentDomain.AssemblyResolve -= libraries.Resolve;
            ModContent.Current = previous;
            ModLoader.Current = previousMods;
        }
    }
}
