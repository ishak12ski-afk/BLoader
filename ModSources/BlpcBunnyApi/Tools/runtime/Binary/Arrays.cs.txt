using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private const string AssetArrayName = "ReLogic.Content.AssetArray`1";
    private const string AssetName = "ReLogic.Content.Asset`1";
    private const string RequestMode = "ReLogic.Content.AssetRequestMode";
    private const string ColorType = "Microsoft.Xna.Framework.Color";
    private const string VectorType = "Microsoft.Xna.Framework.Vector2";

    private static string ProjectileArrayType(string getter) => getter switch {
        "get_ai" or "get_localAI" => "Float_FixedArray_3",
        "get_oldPos" => "Vector2_DynamicArray_120",
        "get_oldRot" => "Float_DynamicArray_120",
        "get_oldSpriteDirection" => "Int_DynamicArray_120",
        "get_localNPCImmunity" => "DictionaryIntArray",
        _ => null
    };

    private bool RewriteArray(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode.Code is not (Code.Call or Code.Callvirt) || ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        if (RewriteGraphics(body, ins, call, owner)) return true;
        if (owner.FullName == AssetName) return RewriteAsset(body, ins, call);
        if (!call.Name.StartsWith("get_") || call.HasParameters || call.HasGenericParameters) return false;
        var result = call.ReturnType;
        var view = result is ByReferenceType address ? address.ElementType : result;
        if (view.FullName == "Terraria.GameContent.TextureAssetArray" && !result.IsByReference &&
            owner.FullName == "Terraria.GameContent.TextureAssets" && !call.HasThis &&
            mapped.TryGetValue(view.FullName, out var textureArray)) {
            var singleton = textureArray.Fields.FirstOrDefault(f => f.Name == "For" + call.Name[4..] &&
                f.IsPublic && f.IsStatic && f.FieldType.FullName == view.FullName);
            if (singleton == null) return false;
            ins.OpCode = OpCodes.Ldsfld;
            ins.Operand = mod.ImportReference(singleton);
            return true;
        }

        bool projectile = owner.FullName == "Terraria.Projectile" && call.HasThis &&
            ProjectileArrayType(call.Name) == view.FullName;
        bool assets = !call.HasThis && owner.FullName is "Terraria.GameContent.TextureAssets" or "Terraria.GameContent.FontAssets" &&
            view.GetElementType().FullName == AssetArrayName;
        if (!projectile && !assets) return false;
        if (result.IsByReference && (ins.Next == null || ins.Next.OpCode.Code is Code.Stobj or Code.Initobj or Code.Ret))
            return false;
        if (!mapped.TryGetValue(view.GetElementType().FullName, out var bridge)) return false;
        var field = owner.Fields.FirstOrDefault(f => f.Name == call.Name[4..] && f.IsPublic && f.IsStatic != call.HasThis);
        if (field?.FieldType is not ArrayType { IsVector: true } storage) return false;
        var ctor = bridge.Methods.FirstOrDefault(m => m.IsConstructor && m.IsPublic && !m.IsStatic &&
            m.Parameters.Count == 1 && m.Parameters[0].ParameterType is ArrayType);
        if (ctor == null) return false;
        var constructor = mod.ImportReference(ctor);
        if (assets) {
            if (view is not GenericInstanceType wrapper || wrapper.GenericArguments.Count != 1 ||
                storage.ElementType is not GenericInstanceType element || element.ElementType.FullName != AssetName ||
                element.GenericArguments.Count != 1 || element.GenericArguments[0].FullName != wrapper.GenericArguments[0].FullName)
                return false;
            // The member signature still uses !0. Its declaring type supplies that argument.
            constructor.DeclaringType = wrapper;
        } else if (ctor.Parameters[0].ParameterType.FullName != storage.FullName) return false;

        // Keep the original instruction as the branch target. Mobile Projectile is
        // a struct receiver, so its address now holds a reference to a PC projectile.
        var il = body.GetILProcessor();
        var read = field.IsStatic ? OpCodes.Ldsfld : OpCodes.Ldfld;
        var desktopField = mod.ImportReference(field);
        void Append(Instruction step) { il.InsertAfter(ins, step); ins = step; }
        if (projectile && wrappers.Contains(owner.FullName)) {
            ins.OpCode = OpCodes.Ldind_Ref;
            ins.Operand = null;
            Append(il.Create(read, desktopField));
        } else {
            ins.OpCode = read;
            ins.Operand = desktopField;
        }
        Append(il.Create(OpCodes.Newobj, constructor));
        if (result.IsByReference) {
            var local = new VariableDefinition(view);
            body.Variables.Add(local);
            Append(il.Create(OpCodes.Stloc, local));
            Append(il.Create(OpCodes.Ldloca, local));
        }
        return true;
    }

    private bool RewriteAsset(MethodBody body, Instruction ins, MethodReference call)
    {
        if (call.DeclaringType is not GenericInstanceType asset || asset.GenericArguments.Count != 1) return false;
        if (call.HasThis && call.Name == "Wait" && !call.HasParameters && call.ReturnType.MetadataType == MetadataType.Void) {
            var helper = libraries.Select(m => m.GetType(AssetArrayName)).FirstOrDefault(t => t != null);
            var wait = helper?.Methods.FirstOrDefault(m => m.IsStatic && m.IsPublic && m.Name == "WaitForAsset");
            if (wait == null) return false;
            var host = new GenericInstanceType(mod.ImportReference(helper));
            host.GenericArguments.Add(asset.GenericArguments[0]);
            var target = mod.ImportReference(wait);
            target.DeclaringType = host;
            ins.OpCode = OpCodes.Call;
            ins.Operand = target;
            return true;
        }
        // ReLogic returns the actual asset object. Compare its identity directly.
        if (call.HasThis || call.Name is not ("op_Equality" or "op_Inequality") || call.Parameters.Count != 2 ||
            call.ReturnType.MetadataType != MetadataType.Boolean ||
            !call.Parameters.All(p => p.ParameterType is GenericInstanceType t && t.ElementType.FullName == AssetName &&
                t.GenericArguments.Count == 1 && t.GenericArguments[0] is GenericParameter { Position: 0, Type: GenericParameterType.Type }))
            return false;
        ins.OpCode = OpCodes.Ceq;
        ins.Operand = null;
        if (call.Name == "op_Inequality") {
            var il = body.GetILProcessor();
            il.InsertAfter(ins, il.Create(OpCodes.Ceq));
            il.InsertAfter(ins, il.Create(OpCodes.Ldc_I4_0));
        }
        return true;
    }

    // Split's trail helpers read the first inline slot by address, then call
    // Unsafe.Add or MemoryMarshal.CreateReadOnlySpan. Keep the receiver on the
    // stack, replacing the entire operation with a checked view into tML storage.
    private bool RewriteArrayField(MethodBody body, Instruction ins, FieldReference field)
    {
        if (RewriteUiField(body, ins, field)) return true;
        if (field.DeclaringType.FullName == ColorType) return RewriteColorField(body, ins, field);
        if (ins.OpCode != OpCodes.Ldflda || field.Name != "data0" || field.DeclaringType.FullName is not
            ("Vector2_DynamicArray_120" or "Float_DynamicArray_120" or "Int_DynamicArray_120") ||
            !mapped.TryGetValue(field.DeclaringType.FullName, out var view)) return false;
        var argument = ins.Next;
        if (argument == null || argument.OpCode.Code is not (Code.Ldarg or Code.Ldarg_S or Code.Ldarg_0 or
            Code.Ldarg_1 or Code.Ldarg_2 or Code.Ldarg_3 or Code.Ldloc or Code.Ldloc_S or Code.Ldloc_0 or Code.Ldloc_1 or
            Code.Ldloc_2 or Code.Ldloc_3 or Code.Ldc_I4 or Code.Ldc_I4_S or Code.Ldc_I4_0 or Code.Ldc_I4_1 or
            Code.Ldc_I4_2 or Code.Ldc_I4_3 or Code.Ldc_I4_4 or Code.Ldc_I4_5 or Code.Ldc_I4_6 or Code.Ldc_I4_7 or Code.Ldc_I4_8))
            return false;
        var last = argument.Next;
        if (last?.OpCode == OpCodes.Ldfld && last.Operand is FieldReference length && length.Name == "Length" &&
            length.DeclaringType.FullName == view.FullName && length.FieldType.MetadataType == MetadataType.Int32)
            last = last.Next;
        if (last == null || last.OpCode != OpCodes.Call || last.Operand is not GenericInstanceMethod method ||
            method.HasThis || method.GenericArguments.Count != 1 || method.GenericArguments[0].FullName != field.FieldType.FullName ||
            method.Parameters.Count != 2 || !method.Parameters[0].ParameterType.IsByReference ||
            method.Parameters[1].ParameterType.MetadataType != MetadataType.Int32) return false;
        string member = (method.DeclaringType.FullName, method.Name) switch {
            ("System.Runtime.CompilerServices.Unsafe", "Add") when method.ReturnType.IsByReference => "get_Item",
            ("System.Runtime.InteropServices.MemoryMarshal", "CreateReadOnlySpan") when
                method.ReturnType.GetElementType().FullName == "System.ReadOnlySpan`1" => "AsReadOnlySpan",
            _ => null
        };
        if (member == null || !view.Methods.Any(m => m.Name == "get_Item" && m.ReturnType is ByReferenceType item &&
            item.ElementType.FullName == field.FieldType.FullName)) return false;
        var target = view.Methods.FirstOrDefault(m => m.Name == member && m.IsPublic && !m.IsStatic);
        if (target == null) return false;
        bool Inside(Instruction i) => i != null && (i == argument || i == argument.Next || i == last);
        if (body.Instructions.Any(i => i.Operand is Instruction jump && Inside(jump) ||
                i.Operand is Instruction[] jumps && jumps.Any(Inside)) ||
            body.ExceptionHandlers.Any(h => Inside(h.TryStart) || Inside(h.TryEnd) || Inside(h.HandlerStart) ||
                Inside(h.HandlerEnd) || Inside(h.FilterStart))) return false;
        ins.OpCode = OpCodes.Nop;
        ins.Operand = null;
        last.Operand = mod.ImportReference(target);
        return true;
    }

    // The first instruction may already be a jump destination or an exception boundary.
    private static bool EmitGraphics(MethodBody body, Instruction ins, IEnumerable<Instruction> steps)
    {
        var il = body.GetILProcessor();
        bool first = true;
        foreach (var step in steps) {
            if (first) {
                ins.OpCode = step.OpCode;
                ins.Operand = step.Operand;
                first = false;
            } else {
                il.InsertAfter(ins, step);
                ins = step;
            }
        }
        return !first;
    }

    private static VariableDefinition GraphicsLocal(MethodBody body, TypeReference type)
    {
        var local = new VariableDefinition(type);
        body.Variables.Add(local);
        return local;
    }

    private static VariableDefinition[] SaveGraphicsArgs(MethodBody body, MethodReference call, int first, List<Instruction> steps)
    {
        var args = call.Parameters.Skip(first).Select(p => GraphicsLocal(body, p.ParameterType)).ToArray();
        foreach (var local in args.Reverse()) steps.Add(Instruction.Create(OpCodes.Stloc, local));
        return args;
    }

    private bool RewriteGraphics(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        switch (owner.FullName) {
            case "Terraria.Utils" or "Terraria.ModLoader.ModContent" when call.Name is "Request" or "RequestIfExists":
                return RewriteRequest(body, ins, call, owner);
            case "Microsoft.Xna.Framework.Graphics.SpriteBatch" when call.Name == "DrawString" && call.HasThis:
                return RewriteDrawString(body, ins, call, owner);
            case "Terraria.Main" when call.Name == "get_tileMerge" && !call.HasThis:
                return RewriteTileMerge(body, ins, call, owner);
            case "Terraria.Projectile" when call.Name == "get_drawLayer" && call.HasThis && wrappers.Contains(owner.FullName):
                return RewriteDrawLayer(body, ins, call);
            case "Terraria.DataStructures.PlayerDrawSet" when call.Name == "get_DrawDataCache" && call.HasThis && owner.IsValueType:
                return BindGraphics(body, ins, call, "DrawDataCache");
            case "Microsoft.Xna.Framework.Graphics.SpriteBatch" when call.HasThis && wrappers.Contains(owner.FullName):
                return RewriteBatch(body, ins, call, owner);
            case "Terraria.UI.Chat.ChatManager" when call.Name == "GetStringSize" && !call.HasThis:
                return RewriteTextSize(body, ins, call, owner);
            case "Terraria.UI.Chat.ChatManager" when !call.HasThis:
                return RewriteChat(body, ins, call, owner);
            case ColorType when !call.HasThis && !call.HasParameters && call.ReturnType.FullName == ColorType + "&":
                return RewriteNamedColor(body, ins, call, owner);
            case "Terraria.DataStructures.Point16" when call.HasThis && call.Name == "Deconstruct":
                return RewritePoint16(body, ins, call, owner);
            default: return false;
        }
    }

    private bool RewriteRequest(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (call.HasThis || call is not GenericInstanceMethod request || request.GenericArguments.Count != 1 ||
            request.GenericArguments[0].IsValueType || !mapped.TryGetValue(RequestMode, out var mode)) return false;
        bool repository = owner.FullName == "Terraria.Utils";
        int start = repository ? 1 : 0;
        if (repository && (call.Name != "Request" || call.Parameters.Count != 3 ||
            call.Parameters[0].ParameterType.FullName != "ReLogic.Content.IAssetRepository")) return false;
        if (call.Parameters.Count != start + (call.Name == "Request" ? 2 : 3) ||
            call.Parameters[start].ParameterType.MetadataType != MetadataType.String ||
            call.Parameters[^1].ParameterType.FullName != RequestMode) return false;
        bool IsAsset(TypeReference t) => t is GenericInstanceType asset && asset.ElementType.FullName == AssetName &&
            asset.GenericArguments.Count == 1 && asset.GenericArguments[0] is GenericParameter { Type: GenericParameterType.Method, Position: 0 };
        if (call.Name == "Request" ? !IsAsset(call.ReturnType) : call.ReturnType.MetadataType != MetadataType.Boolean ||
            call.Parameters[1].ParameterType is not ByReferenceType output || !IsAsset(output.ElementType)) return false;
        var target = libraries[0].GetType("Terraria.ModLoader.ModContent").Methods.FirstOrDefault(m =>
            m.Name == call.Name && m.IsPublic && m.IsStatic && m.GenericParameters.Count == 1 &&
            m.Parameters.Count == call.Parameters.Count - start && m.Parameters[0].ParameterType.MetadataType == MetadataType.String &&
            m.Parameters[^1].ParameterType.FullName == RequestMode && (call.Name == "Request" ? IsAsset(m.ReturnType) :
                m.ReturnType.MetadataType == MetadataType.Boolean && m.Parameters[1].ParameterType is ByReferenceType arg && IsAsset(arg.ElementType)));
        if (target == null) return false;
        var desktop = new GenericInstanceMethod(mod.ImportReference(target));
        desktop.GenericArguments.Add(request.GenericArguments[0]);
        // Bunny declares DoNotLoad, AsyncLoad, ImmediateLoad in that order.
        // Resolve the desktop constants by name, including non-literal call arguments.
        int? Value(string name) => mode.Fields.FirstOrDefault(f => f.Name == name && f.IsLiteral)?.Constant as int?;
        if (Value("DoNotLoad") != 0 || Value("AsyncLoad") is not int asyncValue || Value("ImmediateLoad") is not int immediateValue)
            return false;
        var local = GraphicsLocal(body, mod.TypeSystem.Int32);
        var steps = new List<Instruction> { Instruction.Create(OpCodes.Stloc, local) };
        if (repository) {
            // Bunny's UtilsExtensions.Request uses Terraria assets for every receiver.
            var path = GraphicsLocal(body, mod.TypeSystem.String);
            steps.Add(Instruction.Create(OpCodes.Stloc, path));
            steps.Add(Instruction.Create(OpCodes.Pop));
            steps.Add(Instruction.Create(OpCodes.Ldstr, "Terraria/"));
            steps.Add(Instruction.Create(OpCodes.Ldloc, path));
            steps.Add(Instruction.Create(OpCodes.Ldc_I4, (int)'\\'));
            steps.Add(Instruction.Create(OpCodes.Ldc_I4, (int)'/'));
            steps.Add(Instruction.Create(OpCodes.Callvirt, mod.ImportReference(typeof(string).GetMethod("Replace", new[] {typeof(char), typeof(char)}))));
            steps.Add(Instruction.Create(OpCodes.Call, mod.ImportReference(typeof(string).GetMethod("Concat", new[] {typeof(string), typeof(string)}))));
        }
        steps.Add(Instruction.Create(OpCodes.Ldloc, local));
        foreach (var (source, dest) in new[] { (1, asyncValue), (2, immediateValue) }) {
            if (source == dest) continue;
            steps.Add(Instruction.Create(OpCodes.Ldloc, local));
            steps.Add(Instruction.Create(OpCodes.Ldc_I4, source));
            steps.Add(Instruction.Create(OpCodes.Ceq));
            steps.Add(Instruction.Create(OpCodes.Ldc_I4, dest - source));
            steps.Add(Instruction.Create(OpCodes.Mul));
            steps.Add(Instruction.Create(OpCodes.Add));
        }
        steps.Add(Instruction.Create(OpCodes.Call, desktop));
        return EmitGraphics(body, ins, steps);
    }

    private bool RewriteDrawString(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (!call.HasParameters || call.Parameters[0].ParameterType.FullName != "ReLogic.Graphics.DynamicSpriteFont" ||
            call.ReturnType.MetadataType != MetadataType.Void || call.HasGenericParameters) return false;
        var extensions = libraries.Select(m => m.GetType("ReLogic.Graphics.DynamicSpriteFontExtensionMethods")).FirstOrDefault(t => t != null);
        var signature = call.Parameters.Select(p => p.ParameterType.FullName).Prepend(owner.FullName);
        var target = extensions?.Methods.FirstOrDefault(m => m.Name == call.Name && m.IsStatic && m.IsPublic &&
            !m.HasGenericParameters && m.ReturnType.MetadataType == MetadataType.Void &&
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(signature));
        if (target == null) return false;
        var steps = new List<Instruction>();
        if (wrappers.Contains(owner.FullName)) {
            var args = SaveGraphicsArgs(body, call, 0, steps);
            steps.Add(Instruction.Create(OpCodes.Ldind_Ref));
            foreach (var arg in args) steps.Add(Instruction.Create(OpCodes.Ldloc, arg));
        }
        steps.Add(Instruction.Create(OpCodes.Call, mod.ImportReference(target)));
        return EmitGraphics(body, ins, steps);
    }

    private bool RewriteTextSize(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (call.Parameters.Count != 4 || call.ReturnType.FullName != VectorType ||
            call.Parameters[1].ParameterType is not GenericInstanceType snippets ||
            snippets.FullName != ArrayName + "<Terraria.UI.Chat.TextSnippet>" || !mapped.TryGetValue(ArrayName, out var bridge)) return false;
        var signature = call.Parameters.Select(p => p.ParameterType.FullName).ToArray();
        signature[1] = "Terraria.UI.Chat.TextSnippet[]";
        var target = owner.Methods.FirstOrDefault(m => m.Name == call.Name && m.IsStatic && m.IsPublic &&
            m.ReturnType.FullName == VectorType && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(signature));
        var copy = bridge.Methods.FirstOrDefault(m => m.Name == "op_Implicit" && m.IsStatic && m.IsPublic && m.ReturnType is ArrayType);
        if (target == null || copy == null) return false;
        var conversion = mod.ImportReference(copy);
        conversion.DeclaringType = snippets;
        var steps = new List<Instruction>();
        var tail = SaveGraphicsArgs(body, call, 2, steps);
        steps.Add(Instruction.Create(OpCodes.Call, conversion));
        foreach (var arg in tail) steps.Add(Instruction.Create(OpCodes.Ldloc, arg));
        steps.Add(Instruction.Create(OpCodes.Call, mod.ImportReference(target)));
        return EmitGraphics(body, ins, steps);
    }

    private bool RewriteNamedColor(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        // A named color is a property on FNA. Only replace transient, read-only uses.
        if (ins.Next?.OpCode.Code != Code.Call || ins.Next.Operand is not MethodReference consumer ||
            consumer.DeclaringType.FullName != ColorType || !consumer.HasThis || consumer.HasParameters ||
            consumer.Name is not ("ToVector3" or "ToVector4" or "ToString" or "GetHashCode")) return false;
        var getter = owner.Methods.FirstOrDefault(m => m.Name == call.Name && m.IsPublic && m.IsStatic && m.IsGetter &&
            !m.HasParameters && m.ReturnType.FullName == ColorType);
        if (getter == null) return false;
        var local = GraphicsLocal(body, mod.ImportReference(owner));
        return EmitGraphics(body, ins, new[] {
            Instruction.Create(OpCodes.Call, mod.ImportReference(getter)),
            Instruction.Create(OpCodes.Stloc, local), Instruction.Create(OpCodes.Ldloca, local)
        });
    }

    // Unlike ldfld, an instance property on a struct always consumes an address.
    // Distinguish ldarg/ldloc of a Color value from the same instructions on ref Color.
    private static TypeReference GraphicsValueSource(MethodBody body, Instruction i)
    {
        if (i == null) return null;
        if (i.OpCode.Code is Code.Ldarg or Code.Ldarg_S && i.Operand is ParameterDefinition p) return p.ParameterType;
        if (i.OpCode.Code is Code.Ldloc or Code.Ldloc_S && i.Operand is VariableDefinition v) return v.VariableType;
        if (i.OpCode.Code is Code.Ldloc_0 or Code.Ldloc_1 or Code.Ldloc_2 or Code.Ldloc_3) {
            int slot = (int)i.OpCode.Code - (int)Code.Ldloc_0;
            return slot < body.Variables.Count ? body.Variables[slot].VariableType : null;
        }
        if (i.OpCode.Code is Code.Ldarg_0 or Code.Ldarg_1 or Code.Ldarg_2 or Code.Ldarg_3) {
            int slot = (int)i.OpCode.Code - (int)Code.Ldarg_0 - (body.Method.HasThis ? 1 : 0);
            return slot >= 0 && slot < body.Method.Parameters.Count ? body.Method.Parameters[slot].ParameterType : null;
        }
        if (i.OpCode.Code is Code.Call or Code.Callvirt && i.Operand is MethodReference method) return method.ReturnType;
        if (i.OpCode.Code is Code.Ldfld or Code.Ldsfld && i.Operand is FieldReference field) return field.FieldType;
        if (i.OpCode.Code is Code.Ldobj or Code.Ldelem_Any && i.Operand is TypeReference type) return type;
        if (i.OpCode.Code == Code.Newobj && i.Operand is MethodReference ctor) return ctor.DeclaringType;
        return null;
    }

    private bool RewriteColorField(MethodBody body, Instruction ins, FieldReference field)
    {
        if (ins.OpCode.Code is not (Code.Ldfld or Code.Ldflda) || field.Name is not ("R" or "G" or "B" or "A") ||
            field.FieldType.MetadataType != MetadataType.Byte || !mapped.TryGetValue(ColorType, out var owner)) return false;
        var getter = owner.Properties.FirstOrDefault(p => p.Name == field.Name && p.PropertyType.MetadataType == MetadataType.Byte)?.GetMethod;
        if (getter == null || getter.IsStatic || !getter.IsPublic) return false;
        var steps = new List<Instruction>();
        if (ins.OpCode == OpCodes.Ldflda) {
            // Split formats the channel as hex using Byte.ToString("X2"). Never
            // supply a temporary for an arbitrary call that could mutate the byte.
            if (ins.Next?.OpCode.Code != Code.Ldstr || ins.Next.Next?.OpCode.Code != Code.Call ||
                ins.Next.Next.Operand is not MethodReference format || !format.HasThis || format.Name != "ToString" ||
                format.DeclaringType.MetadataType != MetadataType.Byte || format.Parameters.Count != 1 ||
                format.Parameters[0].ParameterType.MetadataType != MetadataType.String) return false;
            var channel = GraphicsLocal(body, mod.TypeSystem.Byte);
            steps.Add(Instruction.Create(OpCodes.Call, mod.ImportReference(getter)));
            steps.Add(Instruction.Create(OpCodes.Stloc, channel));
            steps.Add(Instruction.Create(OpCodes.Ldloca, channel));
        } else {
            if (GraphicsValueSource(body, ins.Previous)?.FullName != ColorType) return false;
            var value = GraphicsLocal(body, mod.ImportReference(owner));
            steps.Add(Instruction.Create(OpCodes.Stloc, value));
            steps.Add(Instruction.Create(OpCodes.Ldloca, value));
            steps.Add(Instruction.Create(OpCodes.Call, mod.ImportReference(getter)));
        }
        return EmitGraphics(body, ins, steps);
    }

    private bool RewritePoint16(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (!owner.IsValueType || call.ReturnType.MetadataType != MetadataType.Void || call.Parameters.Count != 2 ||
            call.Parameters.Any(p => p.ParameterType.FullName != "System.Int32&")) return false;
        FieldDefinition Component(string name) => owner.Fields.FirstOrDefault(f => f.IsPublic && !f.IsStatic && f.Name == name &&
            f.FieldType.MetadataType == MetadataType.Int16);
        var x = Component("X");
        var y = Component("Y");
        if (x == null || y == null) return false;
        var steps = new List<Instruction>();
        var args = SaveGraphicsArgs(body, call, 0, steps);
        var receiver = GraphicsLocal(body, new ByReferenceType(mod.ImportReference(owner)));
        steps.Add(Instruction.Create(OpCodes.Stloc, receiver));
        for (int i = 0; i < 2; i++) {
            steps.Add(Instruction.Create(OpCodes.Ldloc, args[i]));
            steps.Add(Instruction.Create(OpCodes.Ldloc, receiver));
            steps.Add(Instruction.Create(OpCodes.Ldfld, mod.ImportReference(i == 0 ? x : y)));
            steps.Add(Instruction.Create(OpCodes.Stind_I4));
        }
        return EmitGraphics(body, ins, steps);
    }
}
