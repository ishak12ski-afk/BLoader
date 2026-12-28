using System.Collections.Generic;
using System.Linq;
using BLPCExample.Content.Items;
using BLPCExample.Content.Items.Accessories;
using BLPCExample.Content.Items.Placeable.Furniture;
using BLPCExample.Content.Items.Weapons;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace BLPCExample;

public sealed class Starter : ModPlayer
{
    internal static IEnumerable<Item> Kit()
    {
        yield return new Item(ModContent.ItemType<ExampleSword>());
        yield return new Item(ModContent.ItemType<ExampleWings>());
        yield return new Item(ModContent.ItemType<ExampleWorkbench>());
        yield return new Item(ModContent.ItemType<ExampleItem>(), 100);
    }

    public override IEnumerable<Item> AddStartingItems(bool mediumCoreDeath) =>
        mediumCoreDeath ? Enumerable.Empty<Item>() : Kit();

    public override void OnEnterWorld()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
            return;
        Main.NewText(Language.ActiveCulture.Name == "ru-RU"
            ? "BLPC • Поставь верстак из набора и открой инвентарь. Получить набор снова — /blpc."
            : "BLPC • Place the workbench and open your inventory. Type /blpc for another starter kit.", 103, 231, 192);
    }
}

public sealed class StarterCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "blpc";
    public override string Description => "Example Mod starter kit (single player)";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
            return;
        foreach (Item item in Starter.Kit())
            caller.Player.QuickSpawnItem(caller.Player.GetSource_GiftOrReward(), item.type, item.stack);
    }
}

public sealed class RegistrationReport : ModSystem
{
    public override void PostSetupRecipes()
    {
        var items = Mod.GetContent<ModItem>().ToList();
        var recipes = Main.recipe.Take(Recipe.numRecipes).Where(r => r.Mod == Mod).ToList();
        var missing = items.Where(i => !recipes.Any(r => r.createItem.type == i.Type)).Select(i => i.Name);
        Mod.Logger.Info($"BLPC ready: {items.Count} items, {recipes.Count} recipes, " +
            $"{Mod.GetContent<ModProjectile>().Count()} projectiles. Missing recipes: [{string.Join(", ", missing)}]");
        Mod.Logger.Info("BLPC starter: " + string.Join(", ", Starter.Kit().Select(i => $"{i.ModItem.Name} x{i.stack}")));
    }
}
