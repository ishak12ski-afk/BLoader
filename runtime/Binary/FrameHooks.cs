using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private const string FrameHookType = "BunnyLoader.Interop.DesktopFrameHooks";

    private static string FrameHookName(string name) => name switch {
        "Terraria.On_Main/orig_DoUpdate" or "Terraria.On_Main/hook_DoUpdate" or
        "Terraria.Graphics.Renderers.On_LegacyPlayerRenderer/orig_DrawPlayers" or
        "Terraria.Graphics.Renderers.On_LegacyPlayerRenderer/hook_DrawPlayers" =>
            FrameHookType + name[name.IndexOf('/')..],
        _ => null
    };

    private bool RewriteFrameHook(Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (owner.FullName is not ("Terraria.On_Main" or "Terraria.Graphics.Renderers.On_LegacyPlayerRenderer") ||
            ins.OpCode != OpCodes.Call || call.HasThis || call.Parameters.Count != 1 ||
            !call.Parameters[0].ParameterType.FullName.StartsWith(FrameHookType + "/hook_") ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        var bridge = libraries[1].GetType(FrameHookType)?.Methods.SingleOrDefault(m =>
            (m.IsAddOn || m.IsRemoveOn) && m.IsPublic && m.IsStatic && Matches(m, call));
        if (bridge == null) return false;
        ins.Operand = mod.ImportReference(bridge);
        return true;
    }
}
