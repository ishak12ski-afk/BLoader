using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private bool RewriteUI(Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode.Code is not (Code.Call or Code.Callvirt) || call.HasGenericParameters ||
            call is GenericInstanceMethod || ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        const string ui = "BunnyLoader.Interop.DesktopUI";
        string target;
        if (owner.FullName == "Terraria.UI.UIElement" && call.HasThis && call.Parameters.Count == 1 &&
            call.Name is "add_OnDraw" or "remove_OnDraw" && call.Parameters[0].ParameterType.FullName == ui + "/DrawEvent" &&
            call.ReturnType.MetadataType == MetadataType.Void) {
            target = call.Name == "add_OnDraw" ? "AddDraw" : "RemoveDraw";
        } else if (owner.FullName == "Terraria.ID.BuffID/Sets" && !call.HasThis &&
            call.Name == "get_BuffTextHandlers" && !call.HasParameters &&
            call.ReturnType.FullName == ui + "/BuffTextHandlerTable") {
            target = call.Name;
        } else return false;
        var args = call.Parameters.Select(p => p.ParameterType.FullName);
        if (call.HasThis) args = args.Prepend(owner.FullName);
        var method = libraries[1].GetType(ui)?.Methods.FirstOrDefault(m => m.IsPublic && m.IsStatic &&
            m.Name == target && m.ReturnType.FullName == call.ReturnType.FullName &&
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
        if (method == null) return false;
        ins.OpCode = OpCodes.Call;
        ins.Operand = mod.ImportReference(method);
        return true;
    }
}
