using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Loader;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Mono.Cecil;

// Top-level statements select this entry point instead of Converter.Main.
// Read SDK dependencies in place so the tool needs no extra copies of Roslyn.
AssemblyLoadContext.Default.Resolving += (context, name) => name.Name switch {
    "Microsoft.CodeAnalysis" or "Microsoft.CodeAnalysis.CSharp" =>
        context.LoadFromAssemblyPath(Path.Combine(args[0], name.Name + ".dll")),
    "Mono.Cecil" => context.LoadFromAssemblyPath(args[1]),
    _ => null
};
Converter.MeasureSources(args[2], args[3] == "1", args[4..]);

internal sealed partial class Converter
{
    // Match the IsDocumented filter in upstream-bunny-loader/tools/docs/ApiReference/Program.cs.
    private static bool IsDocumented(string name)
    {
        if (name.Contains(".Core.") || name.StartsWith("Terraria.ModLoader.Core")) return false;
        if (Regex.IsMatch(name, @"^BunnyLoader\.(Interop\.)?(Abi|CallFrame|DrawCapture|GameArrayBuilder|GameConfiguration|GameDelegates|GameInterop|GameTipData|GameTipID|Hook|Hooks\.HookChain|Hooks\.HookErrors|Layouts|MethodRef|Ret[A-Z0-9].*|StaticRef|VirtualCache)$")) return false;
        return name.StartsWith("Terraria") || name.StartsWith("ReLogic") || name.StartsWith("Microsoft.Xna") ||
            name.StartsWith("BunnyLoader.Interop") || name.StartsWith("BunnyLoader.Hooks");
    }

    private static string DocName(string metadataName) =>
        Regex.Replace(metadataName.Replace('/', '.'), @"\x60[0-9]+", "");

    // Upstream's Scan uses simple names without generic arity and counts
    // nested delegates as members of their owner. Keep this slice separate.
    private static IEnumerable<string> DocumentedNames(SyntaxTree tree)
    {
        foreach (var node in tree.GetRoot().DescendantNodes().OfType<MemberDeclarationSyntax>()) {
            if (!node.Modifiers.Any(SyntaxKind.PublicKeyword)) continue;
            if (node is DelegateDeclarationSyntax && node.Parent is not (BaseNamespaceDeclarationSyntax or CompilationUnitSyntax)) continue;
            if (node is not (BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)) continue;
            var parents = node.Ancestors().OfType<BaseTypeDeclarationSyntax>().Reverse().ToArray();
            if (parents.Any(p => !p.Modifiers.Any(SyntaxKind.PublicKeyword) && !p.Modifiers.Any(SyntaxKind.PartialKeyword))) continue;
            var ns = node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString());
            string name = node is BaseTypeDeclarationSyntax t ? t.Identifier.Text : ((DelegateDeclarationSyntax)node).Identifier.Text;
            string full = string.Join('.', ns.Concat(parents.Select(p => p.Identifier.Text)).Append(name));
            if (IsDocumented(full)) yield return full;
        }
    }

    private static IEnumerable<string> PublicNames(INamespaceOrTypeSymbol scope, string prefix)
    {
        foreach (var member in scope.GetMembers()) {
            if (member is INamespaceSymbol ns) {
                foreach (string child in PublicNames(ns, prefix + ns.Name + ".")) yield return child;
            } else if (member is INamedTypeSymbol type && !type.IsImplicitlyDeclared &&
                type.DeclaredAccessibility == Accessibility.Public) {
                string name = prefix + type.MetadataName;
                yield return name;
                foreach (string child in PublicNames(type, name + "/")) yield return child;
            }
        }
    }

    internal static void MeasureSources(string app, bool listMissing, string[] paths)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string source = Path.Combine(app, "src/main/csharp/BunnyLoader");
        string generated = Path.Combine(app, "build/generated/csharp");
        var files = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(p => !Path.GetRelativePath(source, p).Split(Path.DirectorySeparatorChar).Any(x => x is "bin" or "obj"))
            .ToArray();
        var proxies = Directory.Exists(generated) ? Directory.GetFiles(generated, "*.g.cs") : Array.Empty<string>();
        var trees = files.Concat(proxies).Select(p => CSharpSyntaxTree.ParseText(File.ReadAllText(p), path: p)).ToArray();
        // Create a declaration model only. Do not emit, run generators or process the mobile project.
        var model = CSharpCompilation.Create("BunnyLoader", trees);
        var errors = model.GetParseDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length > 0) throw new InvalidDataException($"{errors.Length} parser errors. {errors[0]}");
        var names = PublicNames(model.Assembly.GlobalNamespace, "").ToHashSet(StringComparer.Ordinal);
        if (names.Count == 0) throw new InvalidDataException("No public BunnyLoader source types found.");
        var modules = new List<ModuleDefinition>();
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        var matched = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int aliases = 0;
        try {
            foreach (string path in paths) modules.Add(ModuleDefinition.ReadModule(path));
            foreach (string mobile in names) {
                string target = DesktopName(mobile);
                var native = modules.Select(m => m.GetType(target)).FirstOrDefault(t => t != null);
                string module;
                if (target == "BunnyLoader.Interop.GameNullable`1") {
                    module = "System.Private.CoreLib";
                    aliases++;
                } else if (native != null && (native.IsPublic || native.IsNestedPublic)) {
                    module = native.Module.Assembly.Name.Name;
                    if (mobile != target) aliases++;
                } else {
                    missing.Add(mobile);
                    continue;
                }
                matched[module] = matched.GetValueOrDefault(module) + 1;
            }
        } finally {
            foreach (var module in modules) module.Dispose();
        }
        int found = names.Count - missing.Count;
        Console.WriteLine($"BunnyLoader source files {files.Length}, generated proxy files {proxies.Length}.");
        Console.WriteLine($"Public source types {names.Count}, mapped {found} ({100.0 * found / names.Count:F1}%), " +
            $"including {aliases} aliases, missing {missing.Count}.");
        foreach (var entry in matched) Console.WriteLine($"  {entry.Key} {entry.Value}");
        var filtered = names.Where(n => IsDocumented(DocName(n))).ToArray();
        int filteredCount = filtered.Count(n => !missing.Contains(n));
        Console.WriteLine($"Public types passing IsDocumented {filtered.Length}, mapped {filteredCount} " +
            $"({100.0 * filteredCount / filtered.Length:F1}%), missing {filtered.Length - filteredCount}.");
        var pages = trees.Take(files.Length).SelectMany(DocumentedNames).ToHashSet(StringComparer.Ordinal);
        var declarations = names.ToLookup(DocName, StringComparer.Ordinal);
        int covered = pages.Count(n => declarations.Contains(n) && declarations[n].All(type => !missing.Contains(type)));
        int partial = pages.Count(n => declarations[n].Any(missing.Contains) && declarations[n].Any(type => !missing.Contains(type)));
        Console.WriteLine($"Upstream documentation names {pages.Count}, all variants mapped {covered} " +
            $"({100.0 * covered / pages.Count:F1}%), some variants mapped {partial}, none mapped {pages.Count - covered - partial}.");
        Console.WriteLine("This counts type names only. Member signatures, hooks and gameplay need separate tests.");
        if (proxies.Length == 0) Console.WriteLine("The generated mobile proxies are absent and excluded from these counts.");
        if (listMissing) {
            foreach (string name in missing) {
                string group = IsDocumented(DocName(name)) ? "documented" : "other";
                Console.WriteLine($"missing {group} {name}");
            }
            foreach (string page in pages.OrderBy(n => n, StringComparer.Ordinal))
                if (declarations[page].Any(missing.Contains) && declarations[page].Any(type => !missing.Contains(type)))
                    Console.WriteLine($"partially mapped documentation name {page}");
        }
    }
}
