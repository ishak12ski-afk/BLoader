using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

internal sealed class EmbeddedGameLibraries
{
    private static readonly Dictionary<string, string> Resources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "ReLogic", "Terraria.Libraries.ReLogic.ReLogic.dll" },
        { "Newtonsoft.Json", "Terraria.Libraries.JSON.NET.Newtonsoft.Json.dll" }
    };

    private readonly Assembly game;
    private Assembly runtimeGame;
    private Assembly graphicsApi;
    internal bool HasGraphicsApi { get { return graphicsApi != null; } }

    internal EmbeddedGameLibraries(string path)
    {
        if (path != null)
            game = Assembly.ReflectionOnlyLoadFrom(path);
    }

    internal IEnumerable<string> StageReferences(string directory)
    {
        if (game == null)
            yield break;
        foreach (var resource in Resources)
        {
            using (Stream stream = game.GetManifestResourceStream(resource.Value))
            {
                if (stream == null)
                    continue;
                string path = Path.Combine(directory, resource.Key + ".dll");
                using (var output = File.Create(path))
                    stream.CopyTo(output);
                yield return path;
            }
        }
    }

    internal Assembly Resolve(object sender, ResolveEventArgs args)
    {
        if (game == null)
            return null;
        var requested = new AssemblyName(args.Name);
        if (runtimeGame != null && runtimeGame.FullName == requested.FullName)
            return runtimeGame;
        if (graphicsApi != null && graphicsApi.FullName == requested.FullName)
            return graphicsApi;
        string resource;
        if (!Resources.TryGetValue(requested.Name, out resource))
            return null;
        foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
            if (loaded.FullName == requested.FullName)
                return loaded;

        using (Stream stream = game.GetManifestResourceStream(resource))
        {
            if (stream == null)
                return null;
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                Assembly library = Assembly.Load(bytes.ToArray());
                return library.FullName == requested.FullName ? library : null;
            }
        }
    }

    internal void LoadGraphicsApi(string path)
    {
        string name = AssemblyName.GetAssemblyName(path).FullName;
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            if (assembly.FullName == name)
            {
                graphicsApi = assembly;
                return;
            }
        graphicsApi = Assembly.Load(File.ReadAllBytes(path));
    }

    internal void BindGame()
    {
        if (game != null)
            runtimeGame = Assembly.LoadFrom(game.Location);
    }
}
