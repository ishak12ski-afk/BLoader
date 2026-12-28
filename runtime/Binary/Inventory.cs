using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    // Record the original TypeRef before both Item and ChestItem become desktop Item.
    private readonly HashSet<TypeReference> chestItemTypes = new();

    private bool UseInventoryBridge(Instruction ins, string name)
    {
        var bridge = libraries[1].GetType("BunnyLoader.Interop.DesktopEntities").Methods
            .SingleOrDefault(m => m.IsStatic && m.IsPublic && m.Name == name);
        if (bridge == null) return false;
        ins.OpCode = OpCodes.Call;
        ins.Operand = mod.ImportReference(bridge);
        return true;
    }

    private bool RewriteChestSlot(MethodBody body, Instruction ins, FieldReference field)
    {
        if (!chestItemTypes.Contains(field.DeclaringType) || field.FieldType.MetadataType != MetadataType.Int16 ||
            field.Name is not ("type" or "stack") || ins.OpCode.Code is not (Code.Ldfld or Code.Stfld) ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        return UseInventoryBridge(ins, (ins.OpCode == OpCodes.Ldfld ? "Read" : "Write") +
            (field.Name == "type" ? "ChestType" : "ChestStack"));
    }

    private bool RewriteChestCopy(Instruction ins, TypeReference type)
    {
        if (!chestItemTypes.Contains(type) || ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        return ins.OpCode.Code switch {
            Code.Ldobj => UseInventoryBridge(ins, "ReadChestSlot"),
            Code.Stobj => UseInventoryBridge(ins, "WriteChestSlot"),
            _ => false
        };
    }

    private bool RewriteWorldTiming(MethodBody body, Instruction ins, MethodReference call)
    {
        if (call.HasThis || call.HasParameters || call.ReturnType.FullName != "System.Int32&" ||
            FindRefAccess(body, ins, null, Code.Ldind_I4, Code.Stind_I4) is not {} access) return false;
        string name = (access.OpCode == OpCodes.Ldind_I4 ? "Read" : "Write") +
            (call.Name == "get_dayRate" ? "DayRate" : "RainTime");
        if (!UseInventoryBridge(access, name)) return false;
        ins.OpCode = OpCodes.Nop;
        ins.Operand = null;
        return true;
    }

    private static bool ValidateInventoryCall(MethodBody body, Instruction ins, MethodReference call, string name)
    {
        var tail = ins.Previous;
        if (name == "ProjectileFillWhipControlPoints")
            return tail?.OpCode == OpCodes.Ldc_I4_0 && tail.Previous?.OpCode == OpCodes.Ldc_I4_0 &&
                IsSoundExpression(body, new HashSet<Instruction> { tail, ins });
        if (name == "ItemDefaultToMusicBox") {
            // The single-int overload can be a mobile style. Only treat it as a
            // tile id when this ModItem registers that same tile at frame zero.
            string tile = RegisteredType(tail, "TileType");
            if (tile == null || !IsSoundExpression(body, new HashSet<Instruction> { ins })) return false;
            var item = body.Method.DeclaringType;
            return item.Methods.Where(m => m.Name == "SetStaticDefaults" && m.HasBody)
                .SelectMany(m => m.Body.Instructions).Any(i => i.OpCode == OpCodes.Call &&
                    i.Operand is MethodReference registration && registration.Name == "AddMusicBox" &&
                    registration.DeclaringType.FullName == "Terraria.ModLoader.MusicLoader" &&
                    registration.Parameters.Count == 5 && i.Previous?.OpCode == OpCodes.Ldc_I4_0 &&
                    RegisteredType(i.Previous.Previous, "TileType") == tile &&
                    RegisteredType(i.Previous.Previous.Previous, "ItemType") == item.FullName);
        }
        if (name != "ItemNewItem") return true;

        // No ownership transfer exists in the PC overload. Match the explicit
        // None constant before the optional velocity, delegate and broadcast flag.
        var expression = new HashSet<Instruction> { ins };
        if (call.Parameters.Count == 9) {
            if (tail?.OpCode.Code is not (Code.Ldc_I4_0 or Code.Ldc_I4_1)) return false;
            expression.Add(tail);
            tail = tail.Previous;
            for (int i = 7; i >= 6; i--) {
                if (tail?.OpCode.Code is not (Code.Ldloc or Code.Ldloc_S or Code.Ldloc_0 or Code.Ldloc_1 or
                    Code.Ldloc_2 or Code.Ldloc_3 or Code.Ldarg or Code.Ldarg_S or Code.Ldarg_0 or Code.Ldarg_1 or
                    Code.Ldarg_2 or Code.Ldarg_3)) return false;
                expression.Add(tail);
                tail = tail.Previous;
                if (tail?.OpCode != OpCodes.Initobj) continue;
                if (tail.Operand is not TypeReference type || type.FullName != call.Parameters[i].ParameterType.FullName ||
                    tail.Previous?.OpCode.Code is not (Code.Ldloca or Code.Ldloca_S)) return false;
                expression.Add(tail);
                expression.Add(tail.Previous);
                tail = tail.Previous.Previous;
            }
        }
        return tail?.OpCode == OpCodes.Ldc_I4_0 && IsSoundExpression(body, expression);
    }

    private static string RegisteredType(Instruction ins, string method) =>
        ins?.OpCode == OpCodes.Call && ins.Operand is GenericInstanceMethod call && call.Name == method &&
        call.DeclaringType.FullName == "Terraria.ModLoader.ModContent" && call.GenericArguments.Count == 1 &&
        !call.HasThis && !call.HasParameters && call.ReturnType.MetadataType == MetadataType.Int32
            ? call.GenericArguments[0].FullName : null;
}
