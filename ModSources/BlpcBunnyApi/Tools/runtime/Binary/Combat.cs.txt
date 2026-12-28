using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private const string CombatType = "BunnyLoader.Interop.DesktopCombat";

    private static string CombatName(string name) => name switch {
        "Terraria.On_NPC/orig_HitEffect" or "Terraria.On_NPC/hook_HitEffect" or
        "Terraria.On_NPC/orig_StrikeNPC" or "Terraria.On_NPC/hook_StrikeNPC" or
        "Terraria.On_NPC/orig_StrikeNPC_Inner" or "Terraria.On_NPC/hook_StrikeNPC_Inner"
            => CombatType + name[name.IndexOf('/')..],
        _ => null
    };

    private bool RewriteCombat(Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (owner.FullName != "Terraria.On_NPC" || ins.OpCode != OpCodes.Call || call.HasThis ||
            call.Parameters.Count != 1 || !call.Parameters[0].ParameterType.FullName.StartsWith(CombatType + "/hook_") ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        var bridge = libraries[1].GetType(CombatType)?.Methods.SingleOrDefault(m =>
            (m.IsAddOn || m.IsRemoveOn) && m.IsPublic && m.IsStatic && Matches(m, call));
        if (bridge == null) return false;
        ins.Operand = mod.ImportReference(bridge);
        return true;
    }
}
