using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.GameContent.ItemDropRules;
using Split.Content.Materials;
using Split.Content.Tiles.CraftingStations;

namespace Split;

public sealed class Split : Mod { }

public sealed class SplitSystem : ModSystem
{
    public override void AddRecipeGroups()
    {
        void Group(string name, int a, int b) => RecipeGroup.RegisterGroup("Split:" + name,
            new RecipeGroup(() => Language.GetTextValue("LegacyMisc.37") + " " + Lang.GetItemNameValue(a), a, b));
        Group("CobaltBar", ItemID.CobaltBar, ItemID.PalladiumBar);
        Group("MythrilBar", ItemID.MythrilBar, ItemID.OrichalcumBar);
        Group("AdamantiteBar", ItemID.AdamantiteBar, ItemID.TitaniumBar);
    }

    public override void PostSetupRecipes()
    {
        var items = Mod.GetContent<ModItem>().ToArray();
        var recipes = Main.recipe.Take(Recipe.numRecipes).Where(r => r.Mod == Mod).ToArray();
        var npcs = Mod.GetContent<ModNPC>().ToArray();
        var bosses = new[] { Mod.Find<ModNPC>("TheSpirit"), Mod.Find<ModNPC>("OneShot") };
        var kit = SplitCommand.Kit.Select(i => Mod.Find<ModItem>(i.Id)).ToArray();
        var textures = items.Select(i => i.Texture).Concat(npcs.Select(n => n.Texture))
            .Concat(Mod.GetContent<ModProjectile>().Select(p => p.Texture))
            .Concat(Mod.GetContent<ModTile>().Select(t => t.Texture))
            .Concat(Mod.GetContent<ModWall>().Select(w => w.Texture))
            .Concat(Mod.GetContent<ModBuff>().Select(b => b.Texture));
        var missing = textures.Where(t => t.StartsWith("Split/", StringComparison.Ordinal))
            .Where(t => !Mod.FileExists(t[6..] + ".rawimg") && !Mod.FileExists(t[6..] + ".png")).Distinct().ToArray();
        Mod.Logger.Info($"Split PC: {items.Length} items, {recipes.Length} recipes, {Mod.GetContent<ModProjectile>().Count()} projectiles, " +
            $"{npcs.Length} NPCs, {Mod.GetContent<ModTile>().Count()} tiles, {Mod.GetContent<ModWall>().Count()} walls, {Mod.GetContent<ModBuff>().Count()} buffs.");
        Mod.Logger.Info("Split bosses: " + string.Join(", ", bosses.Select(n => n.Name)));
        Mod.Logger.Info("Split starter: " + string.Join(", ", kit.Select(i => i.Name)));
        Mod.Logger.Info("Missing Split textures: [" + string.Join(", ", missing) + "]");
    }
}

public sealed class SplitLoot : GlobalNPC
{
    // Extra PC drop sources until the mobile world's full generation and vendors are available.
    public override void ModifyNPCLoot(NPC npc, NPCLoot loot)
    {
        if (npc.type == NPCID.IceSlime || npc.type == NPCID.ZombieEskimo)
            loot.Add(ItemDropRule.Common(ModContent.ItemType<GlacialZircon>(), 3, 1, 3));
        if (npc.type == NPCID.DemonEye || npc.type == NPCID.WanderingEye)
            loot.Add(ItemDropRule.Common(ModContent.ItemType<MoonDust>(), 2, 1, 3));
        if (npc.type == NPCID.IceBat)
            loot.Add(ItemDropRule.Common(ModContent.ItemType<ElementOfIce>(), 9));
        if (npc.type == NPCID.Harpy)
            loot.Add(ItemDropRule.Common(ModContent.ItemType<DiscourteosNewMoon>(), 15));
    }
    public override void ModifyShop(NPCShop shop)
    {
        if (shop.NpcType == NPCID.Merchant) shop.Add<AmplifierItem>();
    }
}

public sealed class SplitGuide : ModPlayer
{
    public override void OnEnterWorld()
    {
        if (Main.netMode == NetmodeID.SinglePlayer && Player.whoAmI == Main.myPlayer)
            Main.NewText(Language.ActiveCulture.Name == "ru-RU"
                ? "Split • /split выдаёт набор для двух боссов. Корабль — /splitship."
                : "Split • /split gives you a boss kit. Use /splitship for the ship.", 245, 193, 112);
    }
}

public sealed class SplitCommand : ModCommand
{
    internal static readonly (string Id, int Count)[] Kit = {
        ("ShadowLocket",1), ("SnowBeacon",1), ("AmplifierItem",1), ("FrostbiteWood",90),
        ("MoonDust",12), ("GlacialZircon",12), ("DiscourteosNewMoon",1), ("Klobbe",1)
    };
    public override CommandType Type => CommandType.Chat;
    public override string Command => "split";
    public override string Description => "Split • Набор для проверки боссов в одиночном мире";
    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer) return;
        var source = caller.Player.GetSource_GiftOrReward();
        foreach (var (id,count) in Kit) caller.Player.QuickSpawnItem(source, Mod.Find<ModItem>(id).Type, count);
        caller.Player.QuickSpawnItem(source, ItemID.MusketBall, 2000);
        caller.Player.QuickSpawnItem(source, ItemID.RecallPotion, 2);
        var remote = Mod.Find<ModItem>("ShadowLocket").DisplayName.Value;
        var beacon = Mod.Find<ModItem>("SnowBeacon").DisplayName.Value;
        caller.Reply(Language.ActiveCulture.Name == "ru-RU"
            ? $"«{remote}» работает ночью, «{beacon}» в любое время. Корабль создаётся один раз командой /splitship create."
            : $"Use {remote} at night or {beacon} anytime. Type /splitship create once to place the ship.", Color.Gold);
    }
}
