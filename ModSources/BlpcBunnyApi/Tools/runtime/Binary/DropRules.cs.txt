using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private const string DropNamespace = "Terraria.GameContent.ItemDropRules.";

    private static string DropRuleName(string name)
    {
        const string prefix = DropNamespace + "Conditions/";
        if (!name.StartsWith(prefix, System.StringComparison.Ordinal)) return null;
        string kind = name[prefix.Length..];
        return kind is "DropExtraGel" or "NotDropExtraGel" or "Easymode" or
            "EyeOfCthulhuDefeatedAndNoAltarsInWorld" or "NotRemixSeedEasymode" or
            "NotRemixSeedHardmode" or "RedHatSkeletron" or "SkyblockIsNotUp" or
            "SkyblockIsUp" or "SkyblockIsUpNoSickle"
            ? DropNamespace + "DesktopDropConditions/" + kind : null;
    }

    private bool RewriteDropRule(Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (owner.Namespace != "Terraria.GameContent.ItemDropRules" ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        TypeDefinition target;
        if (owner.Name == "ItemDropRule" && ins.OpCode == OpCodes.Call && !call.HasThis &&
            call.Name is "Gel" or "ScalingWithOnlyBadLuck") {
            target = libraries[1].GetType(DropNamespace + "DesktopDropFactories");
        } else if (call.HasThis && ins.OpCode == OpCodes.Callvirt) {
            // Vanilla desktop rules implement the interfaces directly. Dispatch
            // through their slots even for a call inherited from a Bunny base.
            string contract = owner.Name switch {
                "NativeDropRule" => "IItemDropRule",
                "NativeDropCondition" when call.Name == "GetConditionDescription" => "IProvideItemConditionDescription",
                "NativeDropCondition" => "IItemDropRuleCondition",
                _ => null
            };
            if (contract == null) return false;
            target = libraries[0].GetType(DropNamespace + contract);
        } else return false;
        var method = target?.Methods.SingleOrDefault(m => m.IsPublic && Matches(m, call));
        if (method == null) return false;
        ins.Operand = mod.ImportReference(method);
        return true;
    }
}
