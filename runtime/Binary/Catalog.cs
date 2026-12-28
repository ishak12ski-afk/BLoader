using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private static string CatalogName(string name) => name switch {
        "Terraria.ID.ContentSamples/ItemSamples" => "BunnyLoader.Interop.ItemSamples",
        "Terraria.ID.ContentSamples/ProjectileSamples" => "BunnyLoader.Interop.ProjectileSamples",
        "Terraria.ID.ContentSamples/BestiaryRarityStars" => "BunnyLoader.Interop.BestiaryRarityStars",
        "Terraria.ID.NPCID/BestiaryDrawOffsets" => "BunnyLoader.Interop.BestiaryDrawOffsets",
        "Terraria.ID.NPCID/PortraitOffsetTable" => "BunnyLoader.Interop.PortraitOffsetTable",
        "Terraria.ID.AmmoID/Sets/LauncherAmmoMatches" => "BunnyLoader.Interop.LauncherAmmoMatches",
        "Terraria.ID.NPCID/PortraitTable" => "BunnyLoader.Interop.PortraitTable",
        "Terraria.ID.NPCID/Sets/BasicNPCPortrait" => "BunnyLoader.Interop.BasicNPCPortrait",
        "Terraria.ID.NPCID/Sets/NPCPortraitProvider" => "BunnyLoader.Interop.NPCPortraitProvider",
        "Terraria.ID.ArmorIDs/Head/Sets/DrawHeadSet" => "BunnyLoader.Interop.DrawHeadSet",
        "Terraria.GameContent.Bestiary.BestiaryInfoList" => "BunnyLoader.Interop.BestiaryInfoList",
        "Terraria.ID.RecipeGroups" => "BunnyLoader.Interop.RecipeGroups",
        _ => name
    };

    private MethodDefinition CatalogBridge(string name, string result, params string[] arguments) =>
        libraries[1].GetType("BunnyLoader.Interop.DesktopCatalog")?.Methods.FirstOrDefault(m =>
            m.IsPublic && m.IsStatic && !m.HasGenericParameters && m.Name == name && m.ReturnType.FullName == result &&
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(arguments));

    private bool RewriteCatalog(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode.Code != Code.Call || call.HasGenericParameters || call is GenericInstanceMethod ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        MethodDefinition bridge;
        if (call.HasThis && owner.FullName == "Terraria.ModLoader.NPCSpawnInfo" && !call.HasParameters &&
            call.Name is "get_GroundTileY" or "get_SpawnWallType") {
            bridge = CatalogBridge(call.Name[4..], call.ReturnType.FullName, owner.FullName + "&");
        } else if (call.HasThis) {
            if (owner.FullName != "Terraria.GameContent.Bestiary.BestiaryEntry" || !wrappers.Contains(owner.FullName) ||
                call.Name != "get_Info" || call.HasParameters || call.ReturnType.FullName != "BunnyLoader.Interop.BestiaryInfoList")
                return false;
            bridge = CatalogBridge("Info", call.ReturnType.FullName, owner.FullName + "&");
        } else if (owner.FullName == "Terraria.ID.ContentSamples" && call.Name == "get_NpcsByNetId") {
            // Only copy a read. Never let a write to the temporary appear to update the registry.
            if (call.HasParameters || call.ReturnType.FullName != "BunnyLoader.Interop.GameObject&" ||
                ins.Next?.OpCode.Code != Code.Ldobj || ins.Next.Operand is not TypeReference value ||
                value.FullName != "BunnyLoader.Interop.GameObject") return false;
            bridge = CatalogBridge(call.Name, value.FullName);
            if (bridge == null) return false;
            var local = new VariableDefinition(value);
            body.Variables.Add(local);
            var il = body.GetILProcessor();
            il.InsertAfter(ins, il.Create(OpCodes.Ldloca, local));
            il.InsertAfter(ins, il.Create(OpCodes.Stloc, local));
        } else {
            bool supported = owner.FullName switch {
                "Terraria.ID.ContentSamples" => call.Name is "get_ItemsByType" or "get_ProjectilesByType" or "get_NpcBestiaryRarityStars",
                "Terraria.ID.NPCID/Sets" => call.Name is "get_NPCBestiaryDrawOffset" or "get_NPCPortraits" or "BasicPortrait"
                    or "get_NPCPortraitsCloseUpOffsets" or "get_NPCPortraitsFullBodyRetroOffsets",
                "Terraria.ID.AmmoID/Sets" => call.Name == "get_SpecificLauncherAmmoProjectileMatches",
                "Terraria.ID.ArmorIDs/Head/Sets" => call.Name == "get_DrawHead",
                _ => false
            };
            if (!supported) return false;
            bridge = CatalogBridge(call.Name, call.ReturnType.FullName, call.Parameters.Select(p => p.ParameterType.FullName).ToArray());
        }
        if (bridge == null) return false;
        ins.Operand = mod.ImportReference(bridge);
        return true;
    }

    private bool RewriteCatalogField(Instruction ins, FieldReference field, TypeDefinition owner)
    {
        if (ins.OpCode.Code == Code.Ldsfld && ins.Previous?.OpCode.OpCodeType != OpCodeType.Prefix &&
            (owner.FullName, field.Name) is ("Terraria.ID.TileID/Sets", "Infectable" or "PressurePlate" or "FallingBlockProjectile")
                or ("Terraria.ID.ProjectileID/Sets", "IsInteractable" or "FallingBlockTileItem")
                or ("Terraria.ID.ItemID/Sets", "SandgunAmmoProjectileData")) {
            var getter = CatalogBridge("get_" + field.Name, field.FieldType.FullName);
            if (getter == null) return false;
            ins.OpCode = OpCodes.Call;
            ins.Operand = mod.ImportReference(getter);
            return true;
        }
        if (ins.OpCode.Code != Code.Stfld || ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix ||
            owner.FullName != "Terraria.ID.NPCID/Sets/NPCBestiaryDrawModifiers" || !owner.IsValueType ||
            field.Name != "CustomTexturePath" || field.FieldType.FullName != "BunnyLoader.Interop.GameString") return false;
        var bridge = CatalogBridge("SetTexture", "System.Void", owner.FullName + "&", field.FieldType.FullName);
        if (bridge == null) return false;
        ins.OpCode = OpCodes.Call;
        ins.Operand = mod.ImportReference(bridge);
        return true;
    }

    // Split builds this dictionary through reflection. The corresponding vanilla tags on
    // desktop are public fields. Add them at the original lookup, keeping its property walk.
    private bool RewriteCatalogPattern(MethodBody body)
    {
        var method = body.Method;
        if (method.FullName != "System.Void Split.Core.Helpers.BestiaryNames::PopulateNames(System.Type)" ||
            !method.IsStatic || method.HasGenericParameters || body.Instructions.Count < 3) return false;
        var code = body.Instructions;
        var lookup = code[2];
        if (code[0].OpCode.Code != Code.Ldarg_0 || code[1].OpCode.Code != Code.Ldc_I4_S ||
            code[1].Operand is not sbyte flags || flags != (int)(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) ||
            lookup.OpCode.Code != Code.Callvirt || lookup.Operand is not MethodReference properties ||
            properties.FullName != "System.Reflection.PropertyInfo[] System.Type::GetProperties(System.Reflection.BindingFlags)")
            return false;
        const string dictionary = "System.Collections.Generic.Dictionary`2<System.String,Terraria.GameContent.Bestiary.IBestiaryInfoElement>";
        var names = method.DeclaringType.Fields.FirstOrDefault(f => f.IsStatic && f.Name == "ElementByName" &&
            f.FieldType.FullName == dictionary);
        if (names == null || !code.Any(i => i.OpCode.Code == Code.Ldsfld && i.Operand == names) ||
            !code.Any(i => i.OpCode.Code == Code.Callvirt && i.Operand is MethodReference call &&
                call.DeclaringType.FullName == dictionary && call.Name == "TryAdd")) return false;
        var bridge = CatalogBridge("TagProperties", properties.ReturnType.FullName, "System.Type", "System.Reflection.BindingFlags", dictionary);
        if (bridge == null) return false;
        lookup.OpCode = OpCodes.Ldsfld;
        lookup.Operand = names;
        var il = body.GetILProcessor();
        il.InsertAfter(lookup, il.Create(OpCodes.Call, mod.ImportReference(bridge)));
        return true;
    }
}
