using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private const string ShopEvents = "Terraria.GameContent.On_ShopHelper";
    private const string DialogueBridge = "BunnyLoader.Interop.DesktopDialogue";
    private const string DialogueActions = "BunnyLoader.Interop.DesktopInteractions";

    // Keep references to ModNPC and GlobalNPC in signatures intact. Only classes
    // that override a mobile button hook need another base in their inheritance chain.
    private void AdaptDialogueTypes()
    {
        var roots = new System.Collections.Generic.Dictionary<TypeDefinition, TypeDefinition>();
        foreach (var type in mod.GetTypes()) {
            var hooks = type.Methods.Where(m => m.IsPublic && m.IsVirtual && !m.IsNewSlot &&
                m.Name is "RegisterChatButtons" or "OnChatButtonClicked" or "PreChatButtonClicked").ToArray();
            if (hooks.Length == 0) continue;
            var root = type;
            int depth = 0;
            while (root.BaseType?.GetElementType() is TypeDefinition local && local.Module == mod && depth++ < 64)
                root = local;
            if (root.BaseType == null || !mapped.ContainsKey(root.BaseType.FullName)) continue;
            var bridge = root.BaseType.FullName switch {
                "Terraria.ModLoader.ModNPC" => libraries[1].GetType("BunnyLoader.Interop.DialogueNPC"),
                "Terraria.ModLoader.GlobalNPC" => libraries[1].GetType("BunnyLoader.Interop.DialogueGlobalNPC"),
                _ => null
            };
            if (bridge != null && hooks.Any(h => bridge.Methods.Any(m => m.IsVirtual && Matches(m, h))))
                roots[root] = bridge;
        }
        foreach (var (type, bridge) in roots) {
            var original = type.BaseType.FullName;
            type.BaseType = mod.ImportReference(bridge);
            mapped[bridge.FullName] = bridge;
            foreach (var method in type.Methods.Where(m => m.HasBody && m.IsConstructor && !m.IsStatic))
                foreach (var ins in method.Body.Instructions)
                    if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference call &&
                        call.Name == ".ctor" && call.DeclaringType.FullName == original && !call.HasParameters) {
                        ins.Operand = mod.ImportReference(bridge.Methods.Single(m => m.IsConstructor && !m.IsStatic && !m.HasParameters));
                        rewrites++;
                    }
        }
    }

    private bool RewriteInteraction(Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode.Code is not (Code.Call or Code.Callvirt) || call.HasGenericParameters ||
            call is GenericInstanceMethod || ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        MethodDefinition dest;
        if (owner.FullName is "Terraria.ModLoader.ModNPC" or "Terraria.ModLoader.GlobalNPC" && call.HasThis &&
            call.Name is "RegisterChatButtons" or "OnChatButtonClicked" or "PreChatButtonClicked") {
            var bridge = libraries[1].GetType(owner.Name == "ModNPC"
                ? "BunnyLoader.Interop.DialogueNPC" : "BunnyLoader.Interop.DialogueGlobalNPC");
            dest = bridge?.Methods.FirstOrDefault(m => m.IsPublic && m.IsVirtual && Matches(m, call));
            if (dest == null) return false;
            if (ins.OpCode == OpCodes.Call) {
                ins.Operand = mod.ImportReference(dest);
                return true;
            }
        } else if (!(owner.FullName == "Terraria.ModLoader.NPCShop" && call.HasThis && call.Name == "Open") &&
                   !(owner.FullName == "Terraria.ModLoader.NPCShopDatabase" && !call.HasThis &&
                       call.Name is "OpenShop" or "GetShop" or "TryGetNPCShop") &&
                   !(owner.FullName == "Terraria.ModLoader.NPCLoader" && !call.HasThis &&
                       call.Name is "RegisterChatButtons" or "OnChatButtonClicked" or "PreChatButtonClicked")) return false;
        var args = call.Parameters.Select(p => p.ParameterType.FullName);
        if (call.HasThis) args = args.Prepend(owner.FullName);
        dest = libraries[1].GetType(DialogueActions)?.Methods.FirstOrDefault(m => m.IsPublic && m.IsStatic &&
            m.Name == call.Name && m.ReturnType.FullName == call.ReturnType.FullName &&
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
        if (dest == null) return false;
        ins.OpCode = OpCodes.Call;
        ins.Operand = mod.ImportReference(dest);
        return true;
    }

    private static bool RelationshipEvent(string name) => name is
        "LoveNPC" or "LikeNPC" or "DislikeNPC" or "HateNPC" or
        "LoveBiome" or "LikeBiome" or "DislikeBiome" or "HateBiome";

    // Keep events such as ProcessMood on TerrariaHooks. Only the eight mobile
    // relationship events need new delegate types and a target on the API assembly.
    private static string DialogueName(string name)
    {
        const string prefix = ShopEvents + "/";
        if (!name.StartsWith(prefix, System.StringComparison.Ordinal)) return name;
        string nested = name[prefix.Length..];
        return (nested.StartsWith("orig_") || nested.StartsWith("hook_")) && RelationshipEvent(nested[5..])
            ? DialogueBridge + "/" + nested : name;
    }

    private bool RewriteDialogue(Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (RewriteInteraction(ins, call, owner)) return true;
        if (ins.OpCode.Code != Code.Call || call.HasGenericParameters || call is GenericInstanceMethod ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        MethodDefinition bridge;
        if (owner.FullName == ShopEvents && !call.HasThis) {
            string key = call.Name.StartsWith("add_") ? call.Name[4..] : call.Name.StartsWith("remove_") ? call.Name[7..] : "";
            if (!RelationshipEvent(key)) return false;
            bridge = libraries[1].GetType(DialogueBridge)?.Methods.FirstOrDefault(m =>
                (m.IsAddOn || m.IsRemoveOn) && m.IsPublic && m.IsStatic && Matches(m, call));
        } else if (owner.FullName == "Terraria.GameContent.ShopHelper" && call.HasThis && wrappers.Contains(owner.FullName)) {
            bool read = call.Name == "get__currentHappiness" && !call.HasParameters && call.ReturnType.MetadataType == MetadataType.String;
            bool write = call.Name == "set__currentHappiness" && call.Parameters.Count == 1 &&
                call.Parameters[0].ParameterType.MetadataType == MetadataType.String && call.ReturnType.MetadataType == MetadataType.Void;
            if (!(read || write) || !owner.Fields.Any(f => f.Name == "_currentHappiness" && !f.IsStatic &&
                !f.IsInitOnly && f.FieldType.MetadataType == MetadataType.String)) return false;
            var args = call.Parameters.Select(p => p.ParameterType.FullName).Prepend(owner.FullName + "&");
            bridge = libraries[1].GetType(DialogueBridge)?.Methods.FirstOrDefault(m =>
                m.Name == (read ? "GetHappiness" : "SetHappiness") && m.IsPublic && m.IsStatic && !m.HasGenericParameters &&
                m.ReturnType.FullName == call.ReturnType.FullName && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
        } else return false;
        if (bridge == null) return false;
        ins.Operand = mod.ImportReference(bridge);
        return true;
    }
}
