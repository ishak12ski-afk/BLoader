using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    // Bunny exposes narrow integral ref properties. Use the full PC field on both
    // reads and writes. Never write through a byte pointer into an Int32 field.
    private bool RewriteNumber(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode != OpCodes.Call || !call.HasThis || call.HasParameters || !call.Name.StartsWith("get_") ||
            call.ReturnType is not ByReferenceType type || !wrappers.Contains(owner.FullName)) return false;
        string name = call.Name[4..];
        if (name == "armorPenetration" && owner.FullName is "Terraria.Item" or "Terraria.Projectile" &&
            type.ElementType.MetadataType == MetadataType.Int32) {
            var property = owner.Properties.FirstOrDefault(p => p.Name == "ArmorPenetration" && p.PropertyType.MetadataType == MetadataType.Int32);
            var use = FindRefAccess(body, ins, null, Code.Ldind_I4, Code.Stind_I4);
            if (use == null || property == null) return false;
            var target = use.OpCode == OpCodes.Ldind_I4 ? property.GetMethod : property.SetMethod;
            if (target == null || !target.IsPublic || target.IsStatic) return false;
            ins.OpCode = OpCodes.Ldind_Ref;
            ins.Operand = null;
            use.OpCode = OpCodes.Callvirt;
            use.Operand = mod.ImportReference(target);
            return true;
        }
        if (owner.FullName is not ("Terraria.Item" or "Terraria.NPC" or "Terraria.Player")) return false;
        var (read, write, convert) = type.ElementType.MetadataType switch {
            MetadataType.Byte => (Code.Ldind_U1, Code.Stind_I1, OpCodes.Conv_U1),
            MetadataType.SByte => (Code.Ldind_I1, Code.Stind_I1, OpCodes.Conv_I1),
            MetadataType.Int16 => (Code.Ldind_I2, Code.Stind_I2, OpCodes.Conv_I2),
            MetadataType.UInt16 => (Code.Ldind_U2, Code.Stind_I2, OpCodes.Conv_U2),
            _ => (Code.Nop, Code.Nop, OpCodes.Nop)
        };
        if (read == Code.Nop) return false;
        var field = owner.Fields.FirstOrDefault(f => f.Name == name && f.IsPublic && !f.IsStatic && !f.IsInitOnly &&
            f.FieldType.MetadataType == MetadataType.Int32);
        if (field == null || FindRefAccess(body, ins, null, read, write) is not {} access) return false;
        var il = body.GetILProcessor();
        ins.OpCode = OpCodes.Ldind_Ref;
        ins.Operand = null;
        bool loading = access.OpCode.Code == read;
        if (loading) {
            access.OpCode = OpCodes.Ldfld;
            access.Operand = mod.ImportReference(field);
            il.InsertAfter(access, il.Create(convert));
        } else {
            access.OpCode = convert;
            access.Operand = null;
            il.InsertAfter(access, il.Create(OpCodes.Stfld, mod.ImportReference(field)));
        }
        return true;
    }
}
