using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private const string LegacyStyle = "BunnyLoader.Interop.LegacySoundStyle";
    private const string NativeStyle = "Terraria.Audio.SoundStyle";
    private const string SoundVector = "Microsoft.Xna.Framework.Vector2";
    private const string OptionalStyle = "System.Nullable`1<Terraria.Audio.SoundStyle>";
    private const string OptionalPosition = "System.Nullable`1<Microsoft.Xna.Framework.Vector2>";

    private static bool SameSoundSignature(MethodDefinition method, string name, string result, params string[] args) =>
        method.Name == name && method.IsStatic && !method.HasGenericParameters && method.ReturnType.FullName == result &&
        method.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args);

    private bool HasLegacySoundTable() => libraries[0].GetType("Terraria.ID.SoundID").Methods.Any(m =>
        SameSoundSignature(m, "GetLegacyStyle", OptionalStyle, "System.Int32", "System.Int32"));

    private MethodDefinition SoundBridge(string name, string result, params string[] args) =>
        libraries[1].GetType("BunnyLoader.Interop.DesktopSound")?.Methods.FirstOrDefault(m =>
            m.IsPublic && SameSoundSignature(m, name, result, args));

    private bool RewriteSound(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode.Code != Code.Call || call.HasGenericParameters ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        string result = call.ReturnType.FullName;
        switch (owner.FullName) {
            case "Terraria.ID.SoundID" when !call.HasThis && !call.HasParameters && call.Name.StartsWith("get_"):
                // The PC table is readonly. Only transform actual reads of mobile ref getters.
                if (result != LegacyStyle + "&" || ins.Next?.OpCode.Code != Code.Ldobj ||
                    ins.Next.Operand is not TypeReference value || value.FullName != LegacyStyle ||
                    !IsSoundExpression(body, new HashSet<Instruction> { ins.Next })) return false;
                var field = owner.Fields.FirstOrDefault(f => f.Name == call.Name[4..] && f.IsPublic && f.IsStatic &&
                    !f.IsLiteral && f.FieldType.FullName == NativeStyle);
                var wrap = SoundBridge("FromStyle", LegacyStyle, NativeStyle);
                if (field == null || wrap == null) return false;
                ins.OpCode = OpCodes.Ldsfld;
                ins.Operand = mod.ImportReference(field);
                ins.Next.OpCode = OpCodes.Call;
                ins.Next.Operand = mod.ImportReference(wrap);
                return true;

            case "Terraria.Item" when call.Name == "get_UseSound":
            case "Terraria.NPC" when call.Name is "get_DeathSound" or "get_HitSound":
            case "Terraria.Audio.ActiveSound" when call.Name == "get_Position":
                return RewriteSoundRef(body, ins, call, owner);

            case NativeStyle when call.HasThis && call.Name.StartsWith("set_") && call.Parameters.Count == 1:
                // The Bunny init property has an IsExternalInit modreq. tML exposes a regular setter.
                if (call.ReturnType is not RequiredModifierType init || init.ElementType.MetadataType != MetadataType.Void ||
                    init.ModifierType.FullName != "System.Runtime.CompilerServices.IsExternalInit") return false;
                var setter = owner.Methods.FirstOrDefault(m => m.IsSetter && m.Name == call.Name && m.IsPublic && m.HasThis &&
                    m.ReturnType.MetadataType == MetadataType.Void && m.Parameters.Count == 1 &&
                    m.Parameters[0].ParameterType.FullName == call.Parameters[0].ParameterType.FullName);
                if (setter == null) return false;
                ins.Operand = mod.ImportReference(setter);
                return true;

            case NativeStyle when !call.HasThis && call.Name == "op_Implicit" && call.Parameters.Count == 1:
                string from = call.Parameters[0].ParameterType.FullName;
                MethodDefinition conversion = (from, result) switch {
                    (NativeStyle, LegacyStyle) => SoundBridge("FromStyle", result, from),
                    ("System.Int32", NativeStyle) when HasLegacySoundTable() => SoundBridge("FromType", result, from),
                    _ => null
                };
                if (conversion == null) return false;
                ins.Operand = mod.ImportReference(conversion);
                return true;

            case "Terraria.Audio.SoundEngine" when call.Name == "PlaySound" && !call.HasThis && call.HasParameters:
                var bridge = SoundBridge(call.Name, result, call.Parameters.Select(p => p.ParameterType.FullName).ToArray());
                if (bridge == null || (call.Parameters[0].ParameterType.MetadataType == MetadataType.Int32 && !HasLegacySoundTable()))
                    return false;
                ins.Operand = mod.ImportReference(bridge);
                return true;
            default: return false;
        }
    }

    // These Bunny ref properties are nullable fields on desktop. Convert the paired access,
    // preserving real writes and null clears without reinterpreting the struct layouts.
    private bool RewriteSoundRef(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        bool position = owner.FullName == "Terraria.Audio.ActiveSound";
        string source = position ? SoundVector : LegacyStyle;
        string target = position ? OptionalPosition : OptionalStyle;
        if (!call.HasThis || call.HasParameters || call.ReturnType.FullName != source + "&" ||
            !wrappers.Contains(owner.FullName)) return false;
        var field = owner.Fields.FirstOrDefault(f => f.Name == call.Name[4..] && f.IsPublic && !f.IsStatic &&
            !f.IsInitOnly && f.FieldType.FullName == target);
        if (field == null || FindRefAccess(body, ins, source) is not {} access) return false;
        if (access.OpCode.Code == Code.Initobj && !position) {
            access.Operand = mod.ImportReference(field.FieldType);
        } else {
            var helper = access.OpCode.Code switch {
                Code.Ldobj when !position => SoundBridge("ReadStyle", source, target + "&"),
                Code.Stobj => SoundBridge(position ? "WritePosition" : "WriteStyle", "System.Void", target + "&", source),
                _ => null
            };
            if (helper == null) return false;
            access.OpCode = OpCodes.Call;
            access.Operand = mod.ImportReference(helper);
        }
        ins.OpCode = OpCodes.Ldind_Ref;
        ins.Operand = null;
        var il = body.GetILProcessor();
        il.InsertAfter(ins, il.Create(OpCodes.Ldflda, mod.ImportReference(field)));
        return true;
    }

    // A second entry into the expression would have a mobile pointer on the stack.
    private static bool IsSoundExpression(MethodBody body, HashSet<Instruction> expression)
    {
        foreach (var i in body.Instructions) {
            if (expression.Contains(i)) continue;
            if (i.Operand is Instruction target && expression.Contains(target) ||
                i.Operand is Instruction[] targets && targets.Any(expression.Contains)) return false;
        }
        return !body.ExceptionHandlers.Any(h => expression.Contains(h.TryStart) || expression.Contains(h.TryEnd) ||
            expression.Contains(h.HandlerStart) || expression.Contains(h.HandlerEnd) || expression.Contains(h.FilterStart));
    }

    // Track only values pushed above the ref. Accept straight-line and conditional assignments
    // if every path consumes that exact ref at a single matching ldobj, initobj or stobj.
    private static Instruction FindRefAccess(MethodBody body, Instruction getter, string value,
        Code read = Code.Nop, Code write = Code.Nop, int depthAtStart = 0)
    {
        var depths = new Dictionary<Instruction, int>();
        var pending = new Stack<(Instruction instruction, int depth)>();
        pending.Push((getter.Next, depthAtStart));
        Instruction access = null;
        while (pending.TryPop(out var step)) {
            var (i, depth) = step;
            if (i == null || depths.Count > 96 || i.OpCode.OpCodeType == OpCodeType.Prefix) return null;
            if (depths.TryGetValue(i, out int existing)) {
                if (existing != depth) return null;
                continue;
            }
            depths.Add(i, depth);
            if (read != Code.Nop && ((depth == 0 && i.OpCode.Code == read) || (depth == 1 && i.OpCode.Code == write))) {
                if (access != null) return null;
                access = i;
                continue;
            }
            if (depth == 0 && i.OpCode.Code is Code.Ldobj or Code.Initobj || depth == 1 && i.OpCode.Code == Code.Stobj) {
                if (i.Operand is not TypeReference type || type.FullName != value || access != null) return null;
                access = i;
                continue;
            }
            int pop, push;
            if (i.OpCode.Code is Code.Call or Code.Callvirt or Code.Newobj && i.Operand is MethodReference method) {
                bool create = i.OpCode.Code == Code.Newobj;
                pop = method.Parameters.Count + (method.HasThis && !create ? 1 : 0);
                var result = method.ReturnType is RequiredModifierType init ? init.ElementType : method.ReturnType;
                push = create || result.MetadataType != MetadataType.Void ? 1 : 0;
            } else {
                pop = i.OpCode.StackBehaviourPop switch {
                    StackBehaviour.Pop0 => 0,
                    StackBehaviour.Pop1 or StackBehaviour.Popi or StackBehaviour.Popref => 1,
                    StackBehaviour.Pop1_pop1 or StackBehaviour.Popi_popi or StackBehaviour.Popref_popi => 2,
                    _ => -1
                };
                push = i.OpCode.StackBehaviourPush switch {
                    StackBehaviour.Push0 => 0,
                    StackBehaviour.Push1 or StackBehaviour.Pushi or StackBehaviour.Pushi8 or StackBehaviour.Pushr4 or
                        StackBehaviour.Pushr8 or StackBehaviour.Pushref => 1,
                    StackBehaviour.Push1_push1 => 2,
                    _ => -1
                };
            }
            if (pop < 0 || pop > depth || push < 0) return null;
            depth += push - pop;
            if (i.OpCode.FlowControl is FlowControl.Branch or FlowControl.Cond_Branch) {
                if (i.Operand is not Instruction target || target.Offset <= i.Offset) return null;
                pending.Push((target, depth));
                if (i.OpCode.FlowControl == FlowControl.Branch) continue;
            } else if (i.OpCode.FlowControl is not (FlowControl.Next or FlowControl.Call)) return null;
            pending.Push((i.Next, depth));
        }
        return access != null && IsSoundExpression(body, depths.Keys.ToHashSet()) ? access : null;
    }
}
