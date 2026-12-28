// Translate managed Bunny v3 metadata and call sites without loading the incoming assembly.
// Desktop assemblies are metadata inputs only. Unresolved APIs prevent publication.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter : IDisposable
{
    private readonly DefaultAssemblyResolver resolver = new();
    private readonly List<ModuleDefinition> libraries = new();
    private readonly Dictionary<string, TypeDefinition> mapped = new();
    private readonly HashSet<string> wrappers = new();
    private readonly SortedSet<string> errors = new();
    private readonly ModuleDefinition mod;
    private int rewrites;
    private int calls;
    private const string ArrayName = "BunnyLoader.Interop.GameArray`1";

    private Converter(string install, string api, string original)
    {
        foreach (string dir in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(dir);
        resolver.AddSearchDirectory(RuntimeEnvironment.GetRuntimeDirectory());
        void Add(string path)
        {
            resolver.AddSearchDirectory(Path.GetDirectoryName(path));
            libraries.Add(ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = resolver }));
        }
        Add(Path.Combine(install, "tModLoader.dll"));
        Add(api);
        foreach (var name in new[] { "FNA", "ReLogic", "TerrariaHooks", "log4net", "Newtonsoft.Json" }) {
            string root = Path.Combine(install, "Libraries", name);
            if (Directory.Exists(root)) {
                var files = Directory.EnumerateFiles(root, name + ".dll", SearchOption.AllDirectories);
                if (name == "Newtonsoft.Json") files = files.Where(p => Path.GetFileName(Path.GetDirectoryName(p)) == "net6.0");
                string file = files.OrderBy(s => s).LastOrDefault();
                if (file != null) Add(file);
            }
        }
        mod = ModuleDefinition.ReadModule(original, new ReaderParameters { AssemblyResolver = resolver, InMemory = true });
    }

    public void Dispose()
    {
        mod.Dispose();
        foreach (var m in libraries) m.Dispose();
        resolver.Dispose();
    }

    public static int Main(string[] args)
    {
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        try {
            using var app = new Converter(args[0], args[1], args[2]);
            return app.Convert(args[3], args.Length > 4 ? args[4] : null);
        } catch (Exception e) {
            Console.Error.WriteLine("Bunny DLL: " + e.GetBaseException().Message);
            return 1;
        }
    }

    private static string DesktopName(string name) => name switch {
        "Microsoft.Xna.Framework.Graphics.Color" => "Microsoft.Xna.Framework.Color",
        "Microsoft.Xna.Framework.Graphics.SpriteFont" => "ReLogic.Graphics.DynamicSpriteFont",
        "Terraria.Audio.LegacySoundStyle" => "BunnyLoader.Interop.LegacySoundStyle",
        "Terraria.UtilsExtensions" => "Terraria.Utils",
        "Terraria.BlockType" => "Terraria.ID.BlockType",
        "Terraria.SlopeType" => "Terraria.ID.SlopeType",
        "Terraria.NPC/Spawner" => "Terraria.ModLoader.NPCSpawnInfo",
        "Terraria.UI.UIElement/DrawEvent" => "BunnyLoader.Interop.DesktopUI/DrawEvent",
        "Terraria.ID.BuffID/Sets/BuffTextHandlerTable" => "BunnyLoader.Interop.DesktopUI/BuffTextHandlerTable",
        "Terraria.WorldItem" => "Terraria.Item",
        "Terraria.ChestItem" => "Terraria.Item",
        "Terraria.InventoryStorage" => "Terraria.Chest",
        "Terraria.Item/NewItemModifier" => "BunnyLoader.Interop.NewItemModifier",
        "Terraria.ModLoader.ModKeybind" => "BunnyLoader.Interop.DesktopKeybind",
        "Terraria.ModLoader.KeybindLoader" => "BunnyLoader.Interop.DesktopKeybindLoader",
        "Terraria.GameContent.Dyes.HairColorMethod" => "Terraria.GameContent.Dyes.LegacyHairShaderData/ColorProcessingMethod",
        "Terraria.On_Gore/hook_NewGore" or "Terraria.On_Gore/orig_NewGore" => name + "_Vector2_Vector2_int_float",
        "Terraria.TileData" => "Terraria.Tilemap",
        "Terraria.Graphics.CameraModifiers.IModCameraModifier" => "Terraria.Graphics.CameraModifiers.ICameraModifier",
        "Terraria.Graphics.Renderers.IModParticle" => "Terraria.Graphics.Renderers.IParticle",
        _ => DropRuleName(name) ?? CombatName(name) ?? FrameHookName(name) ?? DialogueName(CatalogName(name))
    };

    private int Convert(string target, string report)
    {
        var name = Path.GetFileNameWithoutExtension(target);
        if (mod.Assembly == null || mod.Assembly.Name.Name != name || mod.Kind != ModuleKind.Dll ||
            !mod.Attributes.HasFlag(ModuleAttributes.ILOnly) || mod.Assembly.Name.HasPublicKey || mod.HasModuleReferences)
            throw new InvalidDataException($"Expected a managed {name}.dll without native dependencies or a strong name.");
        var bunny = mod.AssemblyReferences.SingleOrDefault(a => a.Name == "BunnyLoader")
            ?? throw new InvalidDataException("The DLL does not reference BunnyLoader.");
        var methods = mod.GetTypes().SelectMany(t => t.Methods).ToArray();
        // Cecil lazily reads signatures. Read IL before changing any value-type flags.
        foreach (var method in methods) {
            if (method.HasBody) _ = method.Body.Instructions.Count;
            _ = method.Overrides.Count;
            foreach (var p in method.GenericParameters) _ = p.Constraints.Count;
        }
        foreach (var definition in mod.GetTypes()) {
            _ = definition.Interfaces.Count;
            _ = definition.Fields.Count;
            _ = definition.Events.Count;
            _ = definition.Properties.Count;
            foreach (var p in definition.GenericParameters) _ = p.Constraints.Count;
        }
        var members = mod.GetMemberReferences().ToArray();
        var types = mod.GetTypeReferences().Where(t => t.Scope == bunny).OrderBy(t => t.FullName.Count(c => c == '/')).ToArray();
        foreach (var (type, mobile) in types.Select(t => (t, t.FullName)).ToArray()) {
            if (mobile == "Terraria.ChestItem") chestItemTypes.Add(type);
            string dest = DesktopName(mobile);
            TypeDefinition native = libraries.Select(m => m.GetType(dest)).FirstOrDefault(t => t != null);
            if (dest == "BunnyLoader.Interop.GameNullable`1") {
                native = mod.ImportReference(typeof(Nullable<>)).Resolve();
                dest = native.FullName;
            }
            if (native == null || !(native.IsPublic || native.IsNestedPublic)) {
                errors.Add("type " + mobile);
                continue;
            }
            if (type.IsValueType && !native.IsValueType) wrappers.Add(dest);
            if (type.IsNested && !native.IsNested) type.DeclaringType = null;
            if (native.IsNested && type.DeclaringType?.FullName != native.DeclaringType.FullName)
                type.DeclaringType = mod.ImportReference(native.DeclaringType);
            if (!type.IsNested) type.Scope = mod.ImportReference(native).Scope;
            type.Namespace = native.Namespace;
            type.Name = native.Name;
            type.IsValueType = native.IsValueType;
            mapped[dest] = native;
        }
        foreach (var t in mod.GetTypeReferences().Where(t => t.Scope is AssemblyNameReference a && a.Name == "System.Runtime").ToArray()) {
            if (t.FullName is "System.Runtime.CompilerServices.ParamCollectionAttribute" or "System.Runtime.CompilerServices.ExtensionMarkerAttribute")
                t.Scope = mod.ImportReference(libraries[1].GetType(t.FullName)).Scope;
            else if (t.FullName == "System.Runtime.InteropServices.MemoryMarshal")
                t.Scope = mod.ImportReference(typeof(MemoryMarshal)).Scope;
        }
        AdaptReferences(methods, members);
        AdaptDialogueTypes();
        // Reading a previously deferred signature in Cecil can mark a mobile
        // wrapper as a value type again. The desktop definitions are authoritative.
        foreach (var type in types) if (mapped.TryGetValue(type.FullName, out var targetType)) type.IsValueType = targetType.IsValueType;
        foreach (var a in mod.AssemblyReferences.ToArray()) {
            if (a == bunny || a.Version.Major <= Environment.Version.Major || !a.Name.StartsWith("System.")) continue;
            if (Path.GetFileName(a.Name) != a.Name || a.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("Invalid assembly name");
            var file = Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), a.Name + ".dll");
            if (File.Exists(file)) a.Version = System.Reflection.AssemblyName.GetAssemblyName(file).Version;
            else errors.Add("assembly " + a.Name);
        }
        foreach (var method in methods) {
            if (method.IsVirtual && !method.IsNewSlot && !method.IsStatic && method.DeclaringType.BaseType is {} parent &&
                FindHookParent(method, parent) is {} baseType && !Hierarchy(baseType).SelectMany(t => t.Methods)
                .Any(m => m.IsVirtual && !m.IsFinal && Matches(m, method)) && !AdaptHook(method, baseType))
                errors.Add("hook " + method.FullName);
            if (!method.HasBody) continue;
            var body = method.Body;
            int before = rewrites;
            NormalizeMobileIL(body);
            if (method.FullName == "System.Void Split.SplitTextures::Terraria.ModLoader.ILoadable.Unload()") {
                // Split clears every public field, including a const string.
                // Skip immutable fields before pushing the target and null.
                foreach (var op in body.Instructions.ToArray()) {
                    if (op.OpCode != OpCodes.Callvirt || op.Operand is not MethodReference set ||
                        set.FullName != "System.Void System.Reflection.FieldInfo::SetValue(System.Object,System.Object)" ||
                        op.Previous?.OpCode != OpCodes.Ldnull || op.Previous.Previous?.OpCode != OpCodes.Ldarg_0 ||
                        op.Previous.Previous.Previous?.OpCode != OpCodes.Ldelem_Ref || op.Next == null) continue;
                    var il = body.GetILProcessor();
                    var receiver = op.Previous.Previous;
                    var skip = il.Create(OpCodes.Pop);
                    var attributes = typeof(System.Reflection.FieldInfo).GetProperty("Attributes").GetMethod;
                    il.InsertBefore(receiver, il.Create(OpCodes.Dup));
                    il.InsertBefore(receiver, il.Create(OpCodes.Callvirt, mod.ImportReference(attributes)));
                    il.InsertBefore(receiver, il.Create(OpCodes.Ldc_I4, (int)(FieldAttributes.Literal | FieldAttributes.InitOnly)));
                    il.InsertBefore(receiver, il.Create(OpCodes.And));
                    il.InsertBefore(receiver, il.Create(OpCodes.Brtrue, skip));
                    il.InsertAfter(op, il.Create(OpCodes.Br, op.Next));
                    il.InsertAfter(op.Next, skip);
                    rewrites++;
                }
            }
            if (RewriteCatalogPattern(body)) rewrites++;
            // Several rewrites consume a later instruction (for example a stind.i4
            // becomes a desktop property setter). Never lower that setter a second time.
            var original = body.Instructions.Select(i => (Ins: i, i.OpCode, i.Operand)).ToArray();
            foreach (var (ins, code, operand) in original) {
                if (ins.OpCode != code || !ReferenceEquals(ins.Operand, operand)) continue;
                if (RewriteRuntime(body, ins)) { rewrites++; continue; }
                if (ins.Operand is MethodReference call) {
                    var owner = call.DeclaringType.GetElementType();
                    if (!mapped.TryGetValue(owner.FullName, out var type)) continue;
                    calls++;
                    if (!RewriteHookCall(body, ins, call, type) && !Rewrite(body, ins, call, type)) errors.Add("call " + call.FullName);
                } else if (ins.Operand is FieldReference field && mapped.TryGetValue(field.DeclaringType.FullName, out var container)) {
                    if (RewriteIdentityField(body, ins, field, container) || RewriteArrayField(body, ins, field) || RewriteCatalogField(ins, field, container) ||
                        RewriteChestSlot(body, ins, field)) { rewrites++; continue; }
                    if (!RewriteField(ins, field, container)) errors.Add("field " + field.FullName);
                } else if (ins.Operand is TypeReference tr && wrappers.Contains(tr.FullName)) {
                    if (RewriteChestCopy(ins, tr)) { rewrites++; continue; }
                    if (ins.OpCode == OpCodes.Box) { ins.OpCode = OpCodes.Nop; ins.Operand = null; rewrites++; }
                    else if (ins.OpCode == OpCodes.Constrained || ins.OpCode == OpCodes.Sizeof || ins.OpCode == OpCodes.Unbox)
                        errors.Add(ins.OpCode.Name + " " + tr.FullName);
                }
            }
            if (before != rewrites) ExpandBranches(body);
        }
        foreach (var member in members) {
            var owner = member.DeclaringType.GetElementType();
            if (owner is GenericParameter || member.DeclaringType is ArrayType) continue;
            if (mapped.ContainsKey(owner.FullName)) continue;
            if (owner.Scope is not AssemblyNameReference scope || scope == bunny) continue;
            try {
                if (member.Resolve() == null) errors.Add("member " + member.FullName);
            } catch (AssemblyResolutionException) { errors.Add("assembly " + scope.Name); }
        }
        string status = $"{name}: Bunny API - {mapped.Count} mapped types, {calls} calls, {rewrites} rewrites, {errors.Count} unresolved references.";
        if (report != null) File.WriteAllLines(report, new[] { status }.Concat(errors));
        Console.WriteLine(status);
        if (errors.Count != 0) {
            foreach (var error in errors.Take(6)) Console.WriteLine(error);
            return 2;
        }
        mod.AssemblyReferences.Remove(bunny);
        foreach (var type in types) if (mapped.TryGetValue(type.FullName, out var desktop)) type.IsValueType = desktop.IsValueType;
        mod.Write(target);
        return 0;
    }

    private static IEnumerable<TypeDefinition> Hierarchy(TypeDefinition type)
    {
        for (int i = 0; i < 32 && type != null; i++) {
            yield return type;
            if (type.BaseType == null || type.BaseType.Namespace == "System") yield break;
            type = type.BaseType.Resolve();
        }
    }

    private static bool Matches(MethodDefinition method, MethodReference call) =>
        method.Name == call.Name && method.HasThis == call.HasThis &&
        method.GenericParameters.Count == call.GetElementMethod().GenericParameters.Count &&
        method.ReturnType.FullName == call.ReturnType.FullName &&
        method.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(call.Parameters.Select(p => p.ParameterType.FullName));

    private bool Rewrite(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        var il = body.GetILProcessor();
        bool indirect = call.HasThis && wrappers.Contains(owner.FullName) && ins.OpCode != OpCodes.Newobj;
        bool getter = call.Name.StartsWith("get_") && call.Parameters.Count == 0;
        bool setter = call.Name.StartsWith("set_") && call.Parameters.Count == 1;
        var result = call.ReturnType;
        var value = result is ByReferenceType address ? address.ElementType : result;
        var target = ins.OpCode;
        object operand = call;
        bool localRef = false;
        MethodReference wrapArray = null;
        if (RewriteUI(ins, call, owner) || RewriteIdentity(body, ins, call, owner) || RewriteFrameHook(ins, call, owner) || RewriteDropRule(ins, call, owner) ||
            RewriteWhipTag(ins, call, owner) ||
            RewriteCombat(ins, call, owner) || RewriteDialogue(ins, call, owner) || RewriteWorld(body, ins, call, owner) ||
            RewriteTile(body, ins, call, owner) || RewriteEntity(body, ins, call, owner) || RewriteCatalog(body, ins, call, owner) ||
            RewriteNumber(body, ins, call, owner) || RewriteSound(body, ins, call, owner) ||
            RewriteArray(body, ins, call, owner) || RewriteObject(body, ins, call, owner) ||
            RewriteNullable(ins, call, owner)) { rewrites++; return true; }
        var found = call.Resolve();
        if (found != null && found.HasThis == call.HasThis && (found.IsPublic || found.IsFamily || found.IsFamilyOrAssembly)) {
            if (!indirect) return true;
            if (ins.OpCode != OpCodes.Call && ins.OpCode != OpCodes.Callvirt) return false;
            target = OpCodes.Callvirt;
        } else if (getter || setter) {
            var field = Hierarchy(owner).SelectMany(t => t.Fields)
                .FirstOrDefault(f => f.Name == call.Name[4..] && f.IsPublic && f.IsStatic != call.HasThis && !f.IsLiteral);
            if (field != null) {
                if (setter) {
                    if (field.IsInitOnly || call.Parameters[0].ParameterType.FullName != field.FieldType.FullName) return false;
                    target = field.IsStatic ? OpCodes.Stsfld : OpCodes.Stfld;
                } else {
                    bool byref = result.IsByReference;
                    if (value is GenericInstanceType array && array.ElementType.FullName == ArrayName &&
                        field.FieldType is ArrayType native && native.IsVector && native.ElementType.FullName == array.GenericArguments[0].FullName) {
                        wrapArray = new MethodReference(".ctor", mod.TypeSystem.Void, array) { HasThis = true };
                        wrapArray.Parameters.Add(new ParameterDefinition(new ArrayType(array.ElementType.GenericParameters[0])));
                        localRef = byref;
                        byref = false;
                    } else if (value.FullName != field.FieldType.FullName) return false;
                    else if (byref && field.IsInitOnly) {
                        if (!CanReadCopy(ins, value)) return false;
                        localRef = true;
                        byref = false;
                    }
                    target = field.IsStatic ? (byref ? OpCodes.Ldsflda : OpCodes.Ldsfld) : (byref ? OpCodes.Ldflda : OpCodes.Ldfld);
                }
                operand = mod.ImportReference(field);
            } else if (getter && result.IsByReference && CanReadCopy(ins, value)) {
                var property = Hierarchy(owner).SelectMany(t => t.Methods).FirstOrDefault(m => m.Name == call.Name &&
                    m.IsPublic && m.HasThis == call.HasThis && m.Parameters.Count == 0 && m.ReturnType.FullName == value.FullName);
                if (property == null) return false;
                target = call.HasThis && !owner.IsValueType ? OpCodes.Callvirt : OpCodes.Call;
                operand = mod.ImportReference(property);
                localRef = true;
            } else return false;
        } else return false;

        if (ins.OpCode != OpCodes.Call && ins.OpCode != OpCodes.Callvirt) return false;
        // Preserve branch targets by reusing the original instruction for the first operation.
        // The struct receiver is a managed address. PC instance calls require the object itself.
        var steps = new List<Instruction>();
        if (indirect) {
            var parameters = call.Parameters.Select(p => CloseType(p.ParameterType, call)).ToArray();
            if (parameters.Any(t => t == null)) return false;
            var args = parameters.Select(t => new VariableDefinition(t)).ToArray();
            foreach (var arg in args.Reverse()) { body.Variables.Add(arg); steps.Add(il.Create(OpCodes.Stloc, arg)); }
            steps.Add(il.Create(OpCodes.Ldind_Ref));
            foreach (var arg in args) steps.Add(il.Create(OpCodes.Ldloc, arg));
        }
        steps.Add(operand is FieldReference fr ? il.Create(target, fr) : il.Create(target, (MethodReference)operand));
        if (wrapArray != null) steps.Add(il.Create(OpCodes.Newobj, wrapArray));
        if (localRef) {
            var variable = new VariableDefinition(value);
            body.Variables.Add(variable);
            steps.Add(il.Create(OpCodes.Stloc, variable));
            steps.Add(il.Create(OpCodes.Ldloca, variable));
        }
        ins.OpCode = steps[0].OpCode;
        ins.Operand = steps[0].Operand;
        foreach (var step in steps.Skip(1)) { il.InsertAfter(ins, step); ins = step; }
        rewrites++;
        return true;
    }

    private static void ExpandBranches(MethodBody body)
    {
        foreach (var i in body.Instructions) if (i.OpCode.OperandType == OperandType.ShortInlineBrTarget) {
            i.OpCode = i.OpCode.Code switch {
                Code.Br_S => OpCodes.Br, Code.Brfalse_S => OpCodes.Brfalse, Code.Brtrue_S => OpCodes.Brtrue,
                Code.Beq_S => OpCodes.Beq, Code.Bge_S => OpCodes.Bge, Code.Bgt_S => OpCodes.Bgt,
                Code.Ble_S => OpCodes.Ble, Code.Blt_S => OpCodes.Blt, Code.Bne_Un_S => OpCodes.Bne_Un,
                Code.Bge_Un_S => OpCodes.Bge_Un, Code.Bgt_Un_S => OpCodes.Bgt_Un, Code.Ble_Un_S => OpCodes.Ble_Un,
                Code.Blt_Un_S => OpCodes.Blt_Un, Code.Leave_S => OpCodes.Leave, _ => i.OpCode
            };
        }
    }
}
