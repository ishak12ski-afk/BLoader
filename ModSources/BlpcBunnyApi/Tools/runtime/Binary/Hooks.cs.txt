using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    // A mod can put the first override several classes below the loader type.
    // If the mobile slot already exists in the mod, its bridge is inherited.
    private TypeDefinition FindHookParent(MethodDefinition method, TypeReference parent)
    {
        for (int depth = 0; depth < 64 && parent != null; depth++) {
            if (parent.GetElementType() is TypeDefinition local && local.Module == mod) {
                if (local.Methods.Any(m => m.IsVirtual && Matches(m, method))) return null;
                parent = local.BaseType;
                continue;
            }
            if (!mapped.TryGetValue(parent.FullName, out var type)) return null;
            // An intermediate generic mod class can declare unrelated hooks
            // with closed type parameters. Only adapt known loader signatures.
            return depth == 0 || DesktopHook(method, type, out _) != null ? type : null;
        }
        return null;
    }

    // The CLR substitutes the entity type and mod type when inheriting, for example,
    // ModType<Item, ModItem>.Clone(!0). Cecil's open definition still contains !0 / !1.
    private static bool ClosedHook(MethodDefinition method, TypeDefinition parent)
    {
        if (method.Name is not ("Clone" or "AppliesToEntity" or "SetDefaults")) return false;
        foreach (var type in Hierarchy(parent)) {
            if (type.BaseType is not GenericInstanceType closed || closed.ContainsGenericParameter) continue;
            string Concrete(TypeReference arg) => arg is GenericParameter { Type: GenericParameterType.Type } p
                ? closed.GenericArguments[p.Position].FullName : arg.FullName;
            var definition = closed.ElementType.Resolve();
            if (definition != null && definition.Methods.Any(m => m.Name == method.Name && m.IsVirtual &&
                !m.IsFinal && m.IsPublic && !m.HasGenericParameters && Concrete(m.ReturnType) == method.ReturnType.FullName &&
                m.Parameters.Select(p => Concrete(p.ParameterType)).SequenceEqual(method.Parameters.Select(p => p.ParameterType.FullName))))
                return true;
        }
        return false;
    }

    // Only remove a known extra Bunny argument and require every other parameter,
    // including ref/out positions, to match the desktop hook exactly.
    private static MethodDefinition DesktopHook(MethodReference mobile, TypeDefinition parent, out int slot)
    {
        slot = -1;
        if (!mobile.HasThis || mobile.HasGenericParameters || parent.Namespace != "Terraria.ModLoader") return null;
        string extra;
        switch (parent.Name) {
            case "ModItem" when mobile.Name is "OnSpawn" or "Update" or "PostUpdate" or "CanStackInWorld"
                or "GrabRange" or "GrabStyle" or "CanPickup" or "OnPickup" or "PreDrawInWorld" or "PostDrawInWorld":
                slot = 0;
                extra = "Terraria.Item";
                break;
            case "ModProjectile" or "GlobalProjectile" when mobile.Name is "PreDraw" or "PostDraw" or "PreDrawExtras":
                slot = parent.Name == "ModProjectile" ? 0 : 1;
                extra = "Terraria.Player";
                break;
            case "ModTile" or "GlobalTile" or "ModWall" or "GlobalWall" when mobile.Name == "RandomUpdate":
                slot = parent.Name.StartsWith("Mod") ? 2 : 3;
                extra = "System.Boolean";
                break;
            default: return null;
        }
        if (mobile.Parameters.Count <= slot || mobile.Parameters[slot].ParameterType.FullName != extra) return null;
        var args = mobile.Parameters.Select(p => p.ParameterType.FullName).ToList();
        args.RemoveAt(slot);
        return Hierarchy(parent).SelectMany(t => t.Methods).FirstOrDefault(m =>
            m.Name == mobile.Name && m.IsPublic && m.IsVirtual && !m.IsFinal && !m.HasGenericParameters &&
            m.ReturnType.FullName == mobile.ReturnType.FullName &&
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
    }

    private bool AdaptHook(MethodDefinition method, TypeDefinition baseType)
    {
        if (method.HasOverrides || method.HasGenericParameters || !method.IsPublic) return false;
        if (ClosedHook(method, baseType)) return true;
        var target = DesktopHook(method, baseType, out int slot);
        if (target == null || method.DeclaringType.HasGenericParameters ||
            method.DeclaringType.Methods.Any(m => Matches(m, target))) return false;

        var bridge = new MethodDefinition(target.Name, MethodAttributes.Public | MethodAttributes.Virtual |
            MethodAttributes.HideBySig, mod.ImportReference(target.ReturnType)) { IsFinal = method.IsFinal };
        foreach (var arg in target.Parameters)
            bridge.Parameters.Add(new ParameterDefinition(arg.Name, arg.Attributes, mod.ImportReference(arg.ParameterType)));
        var il = bridge.Body.GetILProcessor();
        il.Emit(OpCodes.Ldarg_0);
        for (int i = 0; i < method.Parameters.Count; i++) {
            if (i == slot) {
                if (!EmitHookArgument(il, bridge, baseType, method.Parameters[i].ParameterType.FullName)) return false;
            } else il.Emit(OpCodes.Ldarg, bridge.Parameters[i < slot ? i : i - 1]);
        }
        // Keep the old overload and its token for in-mod calls and subclass overrides.
        // Only the desktop overload occupies the base loader's virtual slot.
        il.Emit(OpCodes.Callvirt, method);
        il.Emit(OpCodes.Ret);
        method.IsNewSlot = true;
        method.DeclaringType.Methods.Add(bridge);
        rewrites++;
        return true;
    }

    private bool EmitHookArgument(ILProcessor il, MethodDefinition bridge, TypeDefinition parent, string extra)
    {
        bool LoadEntity(string name)
        {
            var getter = parent.Methods.FirstOrDefault(m => m.Name == "get_" + name && m.IsPublic &&
                m.HasThis && !m.HasParameters && m.ReturnType.FullName == "Terraria." + name);
            if (getter == null) return false;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, mod.ImportReference(getter));
            return true;
        }
        if (extra == "Terraria.Item") return LoadEntity("Item");

        // The mobile assembly doesn't necessarily mention Main or Projectile directly.
        var main = libraries[0].GetType("Terraria.Main");
        if (extra == "System.Boolean") {
            // Desktop RandomUpdate doesn't pass Bunny's underground flag.
            var surface = main.Fields.FirstOrDefault(f => f.Name == "worldSurface" && f.IsPublic &&
                f.IsStatic && f.FieldType.MetadataType == MetadataType.Double);
            if (surface == null) return false;
            il.Emit(OpCodes.Ldarg, bridge.Parameters[1]);
            il.Emit(OpCodes.Conv_R8);
            il.Emit(OpCodes.Ldsfld, mod.ImportReference(surface));
            il.Emit(OpCodes.Cgt);
            return true;
        }
        var players = main.Fields.FirstOrDefault(f => f.Name == "player" && f.IsPublic && f.IsStatic &&
            f.FieldType.FullName == "Terraria.Player[]");
        var owner = libraries[0].GetType("Terraria.Projectile").Fields.FirstOrDefault(f =>
            f.Name == "owner" && f.IsPublic && !f.IsStatic && f.FieldType.MetadataType == MetadataType.Int32);
        if (players == null || owner == null) return false;
        il.Emit(OpCodes.Ldsfld, mod.ImportReference(players));
        if (parent.Name == "GlobalProjectile") il.Emit(OpCodes.Ldarg, bridge.Parameters[0]);
        else if (!LoadEntity("Projectile")) return false;
        il.Emit(OpCodes.Ldfld, mod.ImportReference(owner));
        il.Emit(OpCodes.Ldelem_Ref);
        return true;
    }

    // A mobile call to the loader itself (including base.PreDraw) must target the
    // desktop signature. Preserve argument evaluation, dispatch and branch targets.
    private bool RewriteHookCall(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode != OpCodes.Call && ins.OpCode != OpCodes.Callvirt ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        var target = DesktopHook(call, owner, out int slot);
        if (target == null) return false;
        var il = body.GetILProcessor();
        var dispatch = il.Create(ins.OpCode, mod.ImportReference(target));
        var tail = call.Parameters.Skip(slot + 1).Select(p => new VariableDefinition(p.ParameterType)).ToArray();
        foreach (var arg in tail.Reverse()) {
            body.Variables.Add(arg);
            ins.OpCode = OpCodes.Stloc;
            ins.Operand = arg;
            var next = il.Create(OpCodes.Nop);
            il.InsertAfter(ins, next);
            ins = next;
        }
        ins.OpCode = OpCodes.Pop;
        ins.Operand = null;
        foreach (var arg in tail) {
            var next = il.Create(OpCodes.Ldloc, arg);
            il.InsertAfter(ins, next);
            ins = next;
        }
        il.InsertAfter(ins, dispatch);
        rewrites++;
        return true;
    }
}
