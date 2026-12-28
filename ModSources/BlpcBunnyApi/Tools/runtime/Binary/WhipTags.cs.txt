using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private bool RewriteWhipTag(Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode != OpCodes.Call || call.HasParameters || !call.ReturnType.IsByReference ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        string name = (owner.FullName, call.Name, call.HasThis) switch {
            ("Terraria.ID.ItemID/Sets", "get_UniqueTagEffects", false) => call.Name,
            ("Terraria.Player", "get_TagEffectStack", true) => "TagEffectStack",
            ("Terraria.Player", "get_maxTagEffects", true) => "MaxTagEffects",
            ("Terraria.Player", "get_tagEffectDuration", true) => "TagEffectDuration",
            ("Terraria.Projectile", "get_tagEffectType", true) => "TagEffectType",
            ("Terraria.Projectile" or "Terraria.Item", "get_bonusTagDamage", true) => "BonusTagDamage",
            _ => null
        };
        if (name == null || call.HasThis && !wrappers.Contains(owner.FullName)) return false;
        var target = libraries[1].GetType("Terraria.GameContent.Items.DesktopWhipTags")?.Methods.SingleOrDefault(m =>
            m.IsStatic && m.IsPublic && m.Name == name && m.ReturnType.FullName == call.ReturnType.FullName &&
            (call.HasThis ? m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == owner.FullName + "&"
                          : !m.HasParameters));
        if (target == null) return false;
        ins.Operand = mod.ImportReference(target);
        return true;
    }
}
