using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CSharp;

internal static class CSharpRuntime
{
    internal static ModResult Evaluate(BunnyPackage package, Dictionary<string, string> sources, string game,
        List<Terraria.ModLoader.Mod> loadedMods)
    {
        if (package.entry.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Готовые мобильные DLL пока не поддерживаются. Нужен пакет с C#-исходниками.");

        if (game == null)
        {
            try { game = TerrariaDiscovery.Find(); }
            catch (FileNotFoundException) { }
        }
        var libraries = new EmbeddedGameLibraries(game);
        Assembly assembly = Compile(sources, DesktopReferences(game), libraries, package);
        AppDomain.CurrentDomain.AssemblyResolve += libraries.Resolve;
        try
        {
            if (game != null && (libraries.HasGraphicsApi || assembly.GetReferencedAssemblies().Any(reference => reference.Name == "Terraria")))
                libraries.BindGame();
            Type[] types;
            try { types = assembly.GetTypes(); }
            catch (ReflectionTypeLoadException error)
            {
                throw new InvalidDataException(string.Join(Environment.NewLine, error.LoaderExceptions
                    .Where(cause => cause != null).Select(cause => cause.Message).Distinct().Take(5)));
            }
            Type[] entries = types.Where(type => !type.IsAbstract &&
                typeof(Terraria.ModLoader.Mod).IsAssignableFrom(type)).ToArray();
            if (entries.Length != 1)
                throw new InvalidDataException("Нужен ровно один конкретный класс, унаследованный от Mod.");
            var mod = (Terraria.ModLoader.Mod)Activator.CreateInstance(entries[0]);
            mod.Uid = package.uid;
            mod.Name = package.id;
            mod.DisplayName = string.IsNullOrWhiteSpace(package.name) ? package.id : package.name;
            Version version;
            mod.Version = Version.TryParse(package.version, out version) ? version : new Version(0, 0);
            mod.Files = package.Files;
            return Load(mod, assembly, libraries, loadedMods ?? new List<Terraria.ModLoader.Mod>());
        }
        finally
        {
            AppDomain.CurrentDomain.AssemblyResolve -= libraries.Resolve;
        }
    }

    private static ModResult Load(Terraria.ModLoader.Mod mod, Assembly assembly, EmbeddedGameLibraries libraries,
        List<Terraria.ModLoader.Mod> loadedMods)
    {
        var previous = Terraria.ModLoader.ModContent.Current;
        var previousMods = Terraria.ModLoader.ModLoader.Current;
        var log = new System.Text.StringBuilder();
        mod.Logger = new Terraria.ModLoader.ModLogger(mod.Name, message => log.AppendLine(message));
        var instances = new Dictionary<Type, object> { { mod.GetType(), mod } };
        mod.Instances = instances;
        var session = new CSharpSession(mod, instances, libraries, loadedMods);
        Terraria.ModLoader.ModContent.Current = instances;
        Terraria.ModLoader.ModLoader.Current = loadedMods;
        loadedMods.Add(mod);
        try
        {
            var configs = new List<Terraria.ModLoader.Config.ModConfig>();
            foreach (Type type in assembly.GetTypes().Where(type => !type.IsAbstract && !type.ContainsGenericParameters &&
                typeof(Terraria.ModLoader.Config.ModConfig).IsAssignableFrom(type)))
            {
                var config = (Terraria.ModLoader.Config.ModConfig)Activator.CreateInstance(type);
                config.Mod = mod;
                string name = type.Name;
                if (!config.Autoload(ref name))
                    continue;
                if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    name.EndsWith(".", StringComparison.Ordinal) || name.EndsWith(" ", StringComparison.Ordinal))
                    throw new InvalidDataException("Некорректное имя конфигурации: " + name);

                config.Name = name;
                string file = Path.Combine(Path.GetDirectoryName(typeof(CSharpRuntime).Assembly.Location), "mod-configs",
                    Guid.Parse(mod.Uid).ToString("D"), name + ".json");
                Terraria.ModLoader.Config.ConfigValues.Load(config, file);
                instances.Add(type, config);
                configs.Add(config);
            }
            foreach (var config in configs)
            {
                config.OnLoaded();
                config.OnChanged();
            }
            if (mod.ContentAutoloadingEnabled)
                foreach (Type type in assembly.GetTypes().Where(type => !type.IsAbstract && !type.ContainsGenericParameters &&
                    typeof(Terraria.ModLoader.ModSystem).IsAssignableFrom(type)))
                    session.Add((Terraria.ModLoader.ModSystem)Activator.CreateInstance(type));
            mod.Load();
            session.NotifyLoaded();
            mod.Settings.Validate();
            return new ModResult { Settings = mod.Settings, Session = session, Log = log.ToString() };
        }
        catch
        {
            session.Unload(message => System.Diagnostics.Trace.WriteLine(message));
            throw;
        }
        finally
        {
            Terraria.ModLoader.ModContent.Current = previous;
            Terraria.ModLoader.ModLoader.Current = previousMods;
        }
    }

    private static IEnumerable<string> DesktopReferences(string game)
    {
        if (game == null)
            yield break;
        yield return game;
        string gac = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Microsoft.NET\assembly");
        foreach (string name in new[] { "Microsoft.Xna.Framework", "Microsoft.Xna.Framework.Game",
            "Microsoft.Xna.Framework.Graphics", "Microsoft.Xna.Framework.Xact" })
        {
            foreach (string architecture in new[] { "GAC_32", "GAC_MSIL" })
            {
                string path = Path.Combine(gac, architecture, name, "v4.0_4.0.0.0__842cf8be1de50553", name + ".dll");
                if (!File.Exists(path))
                    continue;
                yield return path;
                break;
            }
        }
    }

    private static Assembly Compile(Dictionary<string, string> sources, IEnumerable<string> references,
        EmbeddedGameLibraries libraries, BunnyPackage package)
    {
        string dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT");
        if (string.IsNullOrWhiteSpace(dotnetRoot))
            dotnetRoot = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ??
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet");
        string sdkRoot = Path.Combine(dotnetRoot, "sdk");
        string compiler = Directory.Exists(sdkRoot) ? Directory.GetDirectories(sdkRoot)
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path), @"^\d+\.\d+\.\d+$"))
            .OrderByDescending(path => new Version(Path.GetFileName(path)))
            .Select(path => Path.Combine(path, @"Roslyn\bincore\csc.dll"))
            .FirstOrDefault(File.Exists) : null;
        string stage = Path.Combine(Path.GetTempPath(), "blpc-csharp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            var allReferences = references.Concat(libraries.StageReferences(stage)).ToList();
            bool graphics = sources.Values.Any(source => source.Contains("IModCameraModifier") ||
                source.Contains("IModParticle") || source.Contains("Terraria.ModLoader.UI") || source.Contains("UICommon"));
            if (compiler == null || !File.Exists(Path.Combine(dotnetRoot, "dotnet.exe")))
            {
                if (graphics)
                    throw new InvalidDataException("Для сборки совместимых интерфейсов графики нужен .NET SDK.");
                return CompileFramework(sources, allReferences);
            }
            string dotnet = Path.Combine(dotnetRoot, "dotnet.exe");
            string output = Path.Combine(stage, package.id + "." + Guid.Parse(package.uid).ToString("N") + ".dll");
            string framework = System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();
            string graphicsApi = null;
            if (graphics)
            {
                graphicsApi = Path.Combine(stage, "BLPC.VanillaGraphics.dll");
                string graphicsSource = Path.Combine(stage, "VanillaGraphics.cs");
                var launcher = typeof(CSharpRuntime).Assembly;
                using (Stream template = launcher.GetManifestResourceStream("BLPC.VanillaGraphics.cs"))
                using (Stream file = File.Create(graphicsSource))
                    template.CopyTo(file);
                var shim = BuildArguments(graphicsApi, framework, allReferences);
                shim.Add("\"" + graphicsSource + "\"");
                RunRoslyn(dotnet, compiler, Path.Combine(stage, "graphics.rsp"), shim);
                allReferences.Add(graphicsApi);
            }

            List<string> args = BuildArguments(output, framework, allReferences);
            int index = 0;
            foreach (var source in sources)
            {
                string file = Path.Combine(stage, (++index).ToString(System.Globalization.CultureInfo.InvariantCulture) + ".cs");
                string label = source.Key.Replace("\\", "/").Replace("\"", "'").Replace("\r", " ").Replace("\n", " ");
                File.WriteAllText(file, "#line 1 \"" + label + "\"\n" + source.Value);
                args.Add("\"" + file + "\"");
            }
            RunRoslyn(dotnet, compiler, Path.Combine(stage, "compile.rsp"), args);
            if (graphicsApi != null)
                libraries.LoadGraphicsApi(graphicsApi);
            return Assembly.Load(File.ReadAllBytes(output));
        }
        finally
        {
            Directory.Delete(stage, true);
        }
    }

    private static List<string> BuildArguments(string output, string framework, IEnumerable<string> references)
    {
        var args = new List<string> { "/nologo", "/utf8output", "/target:library", "/nostdlib+", "/langversion:latest",
            "/out:\"" + output + "\"", "/reference:\"" + typeof(Terraria.ModLoader.Mod).Assembly.Location + "\"" };
        foreach (string library in new[] { "mscorlib.dll", "System.dll", "System.Core.dll" })
            args.Add("/reference:\"" + Path.Combine(framework, library) + "\"");
        foreach (string reference in references)
            args.Add("/reference:\"" + reference + "\"");
        return args;
    }

    private static void RunRoslyn(string dotnet, string compiler, string response, List<string> args)
    {
        File.WriteAllLines(response, args);
        var info = new ProcessStartInfo(dotnet, "\"" + compiler + "\" @\"" + response + "\"")
        {
            UseShellExecute = false, CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        using (Process process = Process.Start(info))
        {
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(30000))
            {
                process.Kill();
                throw new TimeoutException("Истёк лимит времени компиляции C#.");
            }
            if (process.ExitCode != 0)
                throw CompilationError((stdout.Result + "\n" + stderr.Result).Split('\n').Where(line => line.Contains("error ")));
        }
    }

    private static Assembly CompileFramework(Dictionary<string, string> sources, IEnumerable<string> references)
    {
        using (var compiler = new CSharpCodeProvider())
        {
            var parameters = new CompilerParameters
            {
                GenerateInMemory = true,
                CompilerOptions = "/nologo /optimize+"
            };
            parameters.ReferencedAssemblies.Add("System.dll");
            parameters.ReferencedAssemblies.Add(typeof(Terraria.ModLoader.Mod).Assembly.Location);
            foreach (string reference in references)
                parameters.ReferencedAssemblies.Add(reference);
            CompilerResults compiled;
            try
            {
                compiled = compiler.CompileAssemblyFromSource(parameters, sources.Values.ToArray());
            }
            finally
            {
                parameters.TempFiles.Delete();
            }
            if (compiled.Errors.HasErrors)
            {
                var errors = compiled.Errors.Cast<CompilerError>().Where(error => !error.IsWarning);
                throw CompilationError(errors.Select(error => error.ErrorNumber + ": " + error.ErrorText));
            }
            return compiled.CompiledAssembly;
        }
    }

    private static InvalidDataException CompilationError(IEnumerable<string> errors)
    {
        return new InvalidDataException("C# пакет требует адаптации под BLPC. Ошибки компиляции:\r\n" +
            string.Join("\r\n", errors.Take(5).Select(line => line.Trim())));
    }
}
