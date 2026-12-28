// PC item definitions for the local Split 1.3.8 package. Art and text stay in the archive.
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Split.Content.Materials;
using Split.Content.Materials.BigGem;
using Split.Content.Tiles.CraftingStations;

namespace Split
{
    public abstract class VanityPiece : ModItem
    {
        protected abstract (int Width, int Height, int Rarity, int Value) Stats { get; }
        public sealed override void SetDefaults()
        {
            (Item.width, Item.height, Item.rare, Item.value) = Stats;
            Item.vanity = true;
        }
    }
}

namespace Split.Content.Armor
{
    [AutoloadEquip(EquipType.Legs)]
    public sealed class ArachnidLegs : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 14;
            Item.value = Item.sellPrice(0, 0, 10, 0);
            Item.rare = 2;
            Item.defense = 4;
        }
        public override void UpdateEquip(Player player) { player.GetDamage(DamageClass.Summon) += .06f; player.maxTurrets++; player.moveSpeed += .1f; }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class FootballHelmet : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 24;
            Item.value = Item.buyPrice(0, 5, 0, 0);
            Item.rare = 3;
            Item.defense = 4;
        }
        public override void UpdateEquip(Player player) { player.moveSpeed += .25f; }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class ImperialGoldCrown : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 24;
            Item.value = Item.buyPrice(0, 5, 0, 0);
            Item.rare = 4;
            Item.defense = 4;
        }
        public override void SetStaticDefaults() => ItemID.Sets.ShimmerTransformToItem[Type] = ModContent.ItemType<ImperialPlatinumCrown>();
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class ImperialPlatinumCrown : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 24;
            Item.value = Item.buyPrice(0, 5, 0, 0);
            Item.rare = 4;
            Item.defense = 4;
        }
        public override void SetStaticDefaults() => ItemID.Sets.ShimmerTransformToItem[Type] = ModContent.ItemType<ImperialGoldCrown>();
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class PaperBag : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 24;
            Item.value = Item.sellPrice(0, 0, 20, 0);
            Item.rare = 2;
            Item.defense = 2;
        }
        public override void UpdateEquip(Player player) { player.aggro -= 400; }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class RavenMask : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 24;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = 2;
            Item.defense = 3;
        }
        public override void UpdateEquip(Player player) { player.maxMinions++; player.maxTurrets++; }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class YellowObsidianSkull : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 38;
            Item.height = 22;
            Item.rare = 2;
            Item.defense = 3;
            Item.value = Item.sellPrice(0, 1, 0, 0);
        }
        public override void UpdateEquip(Player player) { player.pickSpeed -= .25f; player.armorEffectDrawShadow = true; }
    }
}

namespace Split.Content.Armor.BewitchedHats
{
    [AutoloadEquip(EquipType.Head)]
    public sealed class WitchAmberHat : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 26;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = 3;
            Item.defense = 2;
        }
        public override void UpdateEquip(Player player) { player.GetModPlayer<ManaOverloadPlayer>().Bonus += 0.4f; player.GetDamage(DamageClass.Magic) += 0.18f; }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(238, 1).AddIngredient(999, 3).AddTile(86).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class WitchAmethystHat : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 26;
            Item.value = Item.sellPrice(0, 0, 50, 0);
            Item.rare = 3;
            Item.defense = 2;
        }
        public override void UpdateEquip(Player player) { player.GetModPlayer<ManaOverloadPlayer>().Bonus += 0.8f; player.GetDamage(DamageClass.Magic) += 0.12f; }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(238, 1).AddIngredient(181, 3).AddTile(86).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class WitchDiamondHat : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 26;
            Item.value = Item.sellPrice(0, 3, 0, 0);
            Item.rare = 3;
            Item.defense = 3;
        }
        public override void UpdateEquip(Player player) { player.GetModPlayer<ManaOverloadPlayer>().Bonus += 0.4f; player.GetDamage(DamageClass.Magic) += 0.2f; }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(238, 1).AddIngredient(182, 3).AddTile(86).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class WitchEmeraldHat : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 26;
            Item.value = Item.sellPrice(0, 2, 0, 0);
            Item.rare = 3;
            Item.defense = 3;
        }
        public override void UpdateEquip(Player player) { player.GetModPlayer<ManaOverloadPlayer>().Bonus += 0.6f; player.GetDamage(DamageClass.Magic) += 0.18f; }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(238, 1).AddIngredient(179, 3).AddTile(86).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class WitchRubyHat : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 26;
            Item.value = Item.sellPrice(0, 2, 50, 0);
            Item.rare = 3;
            Item.defense = 3;
        }
        public override void UpdateEquip(Player player) { player.GetModPlayer<ManaOverloadPlayer>().Bonus += 0.4f; player.GetDamage(DamageClass.Magic) += 0.18f; }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(238, 1).AddIngredient(178, 3).AddTile(86).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class WitchSapphireHat : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 26;
            Item.value = Item.sellPrice(0, 1, 50, 0);
            Item.rare = 3;
            Item.defense = 2;
        }
        public override void UpdateEquip(Player player) { player.GetModPlayer<ManaOverloadPlayer>().Bonus += 0.6f; player.GetDamage(DamageClass.Magic) += 0.15f; }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(238, 1).AddIngredient(177, 3).AddTile(86).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class WitchTopazHat : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 26;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = 3;
            Item.defense = 2;
        }
        public override void UpdateEquip(Player player) { player.GetModPlayer<ManaOverloadPlayer>().Bonus += 0.8f; player.GetDamage(DamageClass.Magic) += 0.15f; }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(238, 1).AddIngredient(180, 3).AddTile(86).Register();
        }
    }
}

namespace Split.Content.Armor.Frostbite
{
    [AutoloadEquip(EquipType.Body)]
    public sealed class FrostbiteBreastplate : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 38;
            Item.height = 22;
            Item.value = Item.sellPrice(0, 0, 10, 0);
            Item.rare = 1;
            Item.defense = 4;
        }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(Mod.Find<ModItem>("FrostbiteWood").Type, 30).AddTile(18).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class FrostbiteHelmet : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 38;
            Item.height = 22;
            Item.value = Item.sellPrice(0, 0, 10, 0);
            Item.rare = 1;
            Item.defense = 3;
        }
        public override bool IsArmorSet(Item head, Item body, Item legs) => body.type == ModContent.ItemType<FrostbiteBreastplate>() && legs.type == ModContent.ItemType<FrostbiteLeggings>();
        public override void UpdateArmorSet(Player player) { player.resistCold = true; player.buffImmune[BuffID.Chilled] = true; player.setBonus = Language.GetTextValue("Mods.Split.Items.FrostbiteHelmet.SetBonus"); }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(Mod.Find<ModItem>("FrostbiteWood").Type, 20).AddTile(18).Register();
        }
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class FrostbiteLeggings : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 38;
            Item.height = 22;
            Item.value = Item.sellPrice(0, 0, 10, 0);
            Item.rare = 1;
            Item.defense = 3;
        }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(Mod.Find<ModItem>("FrostbiteWood").Type, 25).AddTile(18).Register();
        }
    }
}

namespace Split.Content.Materials
{
    public sealed class BlackAlloy : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 1, 42, 0);
            Item.rare = 4;
        }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddRecipeGroup("Split:CobaltBar", 1).AddRecipeGroup("Split:MythrilBar", 1).AddRecipeGroup("Split:AdamantiteBar", 1).AddTile<BlastForge>().Register();
        }
    }

    public sealed class BlueAlloy : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 16;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 12, 0);
            Item.rare = 4;
        }
    }

    public sealed class BottleOfGlue : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 2, 0);
            Item.rare = 2;
        }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(126, 1).AddIngredient(23, 1).AddTile(13).Register();
        }
    }

    public sealed class BurningCoal : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 22;
            Item.height = 26;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 2, 50);
            Item.rare = 3;
        }
    }

    public sealed class ChthonicPearl : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.rare = 4;
            Item.createTile = ModContent.TileType<ChthonicPearlTile>();
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = 1;
            Item.consumable = true;
        }
    }

    public sealed class CrabShell : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = 10000;
            Item.rare = 2;
        }
    }

    public sealed class ElementOfAir : ElementItem { }

    public sealed class ElementOfArt : ElementItem { }

    public sealed class ElementOfDarkness : ElementItem { }

    public sealed class ElementOfDeath : ElementItem { }

    public sealed class ElementOfEarth : ElementItem { }

    public sealed class ElementOfFire : ElementItem { }

    public sealed class ElementOfIce : ElementItem { }

    public sealed class ElementOfLife : ElementItem { }

    public sealed class ElementOfLight : ElementItem { }

    public sealed class ElementOfPain : ElementItem { }

    public sealed class ElementOfSpace : ElementItem { }

    public sealed class ElementOfWater : ElementItem { }

    public sealed class Ether : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 14;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 2, 50);
            Item.rare = 2;
        }
        public override void PostUpdate() => Lighting.AddLight(Item.Center, .13f, .22f, .35f);
    }

    public sealed class EtherealFeather : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 14;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = 8;
        }
    }

    public sealed class GlacialZircon : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 20;
            Item.height = 16;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 2, 50);
            Item.rare = 6;
        }
    }

    public sealed class GlassBlossom : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 16;
            Item.height = 20;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 2, 50);
            Item.rare = 1;
        }
    }

    public sealed class GoldenGel : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 16;
            Item.height = 14;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 2, 50);
            Item.rare = 2;
        }
    }

    public sealed class GreenAlloy : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 16;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 12, 0);
            Item.rare = 4;
        }
    }

    public sealed class HemostoneItem : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 2, 0);
            Item.rare = 3;
            Item.DefaultToPlaceableTile(ModContent.TileType<Hemostone>(), 0);
        }
    }

    public sealed class IrradiantQuartz : ModItem
    {
        public override void SetDefaults()
        {
            Item.height = 30;
            Item.width = 30;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = 6;
        }
    }

    public sealed class LightCore : ModItem
    {
        public override void SetDefaults()
        {
            Item.height = 26;
            Item.width = 26;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = 6;
        }
    }

    public sealed class LordsCogItem : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 22;
            Item.height = 32;
            Item.maxStack = Item.CommonMaxStack;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = 1;
            Item.consumable = true;
            Item.rare = 4;
            Item.value = Item.buyPrice(0, 5, 0, 0);
            Item.createTile = ModContent.TileType<LordsCog>();
        }
    }

    public sealed class MoltenHook : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = 10000;
            Item.rare = 4;
        }
    }

    public sealed class MoonDust : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 22;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 2, 0);
            Item.rare = 2;
        }
        public override void PostUpdate() => Lighting.AddLight(Item.Center, .13f, .22f, .35f);
    }

    public sealed class PieceOfGlass : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = 3000;
            Item.rare = 1;
            Item.alpha = 50;
        }
    }

    public sealed class PossessedArmorPiece : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 14;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 3, 33, 0);
            Item.rare = 8;
        }
    }

    public sealed class ShinyDust : ModItem
    {
        public override void SetDefaults()
        {
            Item.height = 26;
            Item.width = 14;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = 4;
        }
    }

    public sealed class StellarBar : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 8, 0);
            Item.rare = 1;
            Item.DefaultToPlaceableTile(ModContent.TileType<StellarBarTile>(), 0);
        }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(1257, 1).AddIngredient(75, 2).AddCondition(Condition.TimeNight).AddTile<Amplifier>().Register();
            CreateRecipe(1).AddIngredient(57, 1).AddIngredient(75, 2).AddCondition(Condition.TimeNight).AddTile<Amplifier>().Register();
        }
    }

    public sealed class TectonicPlate : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = 30000;
            Item.rare = 4;
        }
    }

    public sealed class WildPetal : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 14;
            Item.maxStack = Item.CommonMaxStack;
            Item.value = Item.sellPrice(0, 0, 2, 50);
            Item.rare = 2;
        }
    }
}

namespace Split.Content.Materials.BigGem
{
    public sealed class Agate : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 32;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = 3;
            Item.value = Item.sellPrice(0, 0, 20, 0);
            Item.DefaultToPlaceableTile(ModContent.TileType<BigGemTile>(), 3);
        }
    }

    public sealed class Jade : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 32;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = 3;
            Item.value = Item.sellPrice(0, 0, 20, 0);
            Item.DefaultToPlaceableTile(ModContent.TileType<BigGemTile>(), 0);
        }
    }

    public sealed class Tourmaline : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 32;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = 3;
            Item.value = Item.sellPrice(0, 0, 20, 0);
            Item.DefaultToPlaceableTile(ModContent.TileType<BigGemTile>(), 6);
        }
    }
}

namespace Split.Content.Materials.Lazurite
{
    public sealed class LazuriteBar : ModItem
    {
        public override void SetDefaults()
        {
            Item.value = Item.sellPrice(0, 0, 8, 0);
            Item.rare = ItemRarityID.LightRed;
            Item.DefaultToPlaceableTile(ModContent.TileType<LazuriteBarTile>(), 0);
            Item.maxStack = Item.CommonMaxStack;
        }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient<LazuriteItem>(4).AddTile(220).Register();
        }
    }

    public sealed class LazuriteBrick : ModItem
    {
        public override void SetDefaults()
        {
            Item.value = Item.sellPrice(0, 0, 0, 0);
            Item.rare = ItemRarityID.LightRed;
            Item.DefaultToPlaceableTile(ModContent.TileType<LazuriteBrickTile>(), 0);
            Item.maxStack = Item.CommonMaxStack;
        }
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(3, 1).AddIngredient<LazuriteItem>(1).AddTile(17).Register();
            CreateRecipe(1).AddIngredient<LazuriteBrickWallItem>(4).AddTile(18).Register();
        }
    }

    public sealed class LazuriteBrickWallItem : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 12;
            Item.height = 12;
            Item.maxStack = Item.CommonMaxStack;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 7;
            Item.useStyle = 1;
            Item.consumable = true;
            Item.createWall = ModContent.WallType<LazuriteBrickWall>();
        }
        public override void AddRecipes()
        {
            CreateRecipe(4).AddIngredient<LazuriteBrick>(1).AddTile(18).Register();
        }
    }

    public sealed class LazuriteItem : ModItem
    {
        public override void SetDefaults()
        {
            Item.value = Item.sellPrice(0, 0, 2, 0);
            Item.rare = ItemRarityID.LightRed;
            Item.DefaultToPlaceableTile(ModContent.TileType<LazuriteOre>(), 0);
            Item.maxStack = Item.CommonMaxStack;
        }
    }
}

namespace Split.Content.Tiles.CraftingStations
{
    public sealed class AmplifierItem : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 22;
            Item.height = 32;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = 1;
            Item.value = Item.buyPrice(0, 5, 0, 0);
            Item.DefaultToPlaceableTile(ModContent.TileType<Amplifier>(), 0);
        }
    }
}

namespace Split.Content.Vanity
{
    [AutoloadEquip(EquipType.Head)]
    public sealed class BejeweledCrown : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 4, Item.buyPrice(0, 6, 0, 0));
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(264, 1).AddIngredient<ShinyDust>(3).AddIngredient<Tourmaline>(3).AddIngredient<Jade>(3).AddIngredient<Agate>(3).AddTile(134).Register();
            CreateRecipe(1).AddIngredient(715, 1).AddIngredient<ShinyDust>(3).AddIngredient<Tourmaline>(3).AddIngredient<Jade>(3).AddIngredient<Agate>(3).AddTile(134).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class BlueCup : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 3, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class BlueStripedHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 2, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class Comedy : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 3, Item.buyPrice(0, 0, 50, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class DerpMask : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 8, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class FeralSlimeMask : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 1, Item.sellPrice(0, 0, 20, 0));
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(225, 1).AddIngredient(181, 1).AddTile(86).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class FrogHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 4, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class FunkyHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 2, Item.buyPrice(0, 0, 50, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class GyrosHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 2, Item.sellPrice(0, 0, 20, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class LowkeyHorns : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 4, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class MaskoftheFather : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 3, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class RedCup : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 3, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class RedStripedHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 2, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class SentinelsHood : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 6, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class StarHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 2, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class Tragedy : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 24, 3, Item.buyPrice(0, 0, 50, 0));
    }
}

namespace Split.Content.Vanity.BlackKnight
{
    [AutoloadEquip(EquipType.Body)]
    public sealed class BlackKnightBreastplate : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 3, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class BlackKnightGreaves : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (22, 18, 3, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class BlackKnightHelmet : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 3, Item.buyPrice(0, 1, 0, 0));
    }
}

namespace Split.Content.Vanity.CheapAstrologist
{
    [AutoloadEquip(EquipType.Body)]
    public sealed class CheapAstrologistCape : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 1, Item.buyPrice(0, 3, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class CheapAstrologistHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 1, Item.buyPrice(0, 3, 0, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class CheapAstrologistTights : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (22, 18, 1, Item.buyPrice(0, 3, 0, 0));
    }
}

namespace Split.Content.Vanity.Clever
{
    [AutoloadEquip(EquipType.Head)]
    public sealed class CleverNightCap : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 6, Item.buyPrice(0, 10, 0, 0));
    }

    [AutoloadEquip(EquipType.Body, EquipType.Legs)]
    public sealed class CleverPajama : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 6, Item.buyPrice(0, 10, 0, 0));
        public override void SetMatch(bool male, ref int equipSlot, ref bool robes) { robes = true; equipSlot = EquipLoader.GetEquipSlot(Mod, Name, EquipType.Legs); }
    }
}

namespace Split.Content.Vanity.Demifiend
{
    [AutoloadEquip(EquipType.Legs)]
    public sealed class DemonicShorts : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (22, 18, 6, Item.buyPrice(0, 3, 0, 0));
    }

    [AutoloadEquip(EquipType.Body)]
    public sealed class DemonicTattoosBody : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 6, Item.buyPrice(0, 3, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class DemonicTattoosFace : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 6, Item.buyPrice(0, 3, 0, 0));
    }
}

namespace Split.Content.Vanity.DesertSorceress
{
    [AutoloadEquip(EquipType.Head)]
    public sealed class DesertSorceressHood : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 3, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class DesertSorceressSkirt : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (22, 18, 3, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Body)]
    public sealed class DesertSorceressTop : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 3, Item.buyPrice(0, 1, 0, 0));
    }
}

namespace Split.Content.Vanity.Doctor
{
    [AutoloadEquip(EquipType.Legs)]
    public sealed class PaleBraccas : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 4, Item.buyPrice(0, 21, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class PaleRostrum : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 4, Item.buyPrice(0, 21, 0, 0));
    }

    [AutoloadEquip(EquipType.Body)]
    public sealed class PaleVestis : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 4, Item.buyPrice(0, 21, 0, 0));
    }
}

namespace Split.Content.Vanity.Dreamwalker
{
    [AutoloadEquip(EquipType.Body)]
    public sealed class DreamwalkerCloak : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 6, Item.buyPrice(0, 5, 0, 0));
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(225, 9).AddIngredient<MoonDust>(3).AddIngredient<Agate>(1).AddTile(86).Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class DreamwalkerHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 6, Item.buyPrice(0, 5, 0, 0));
        public override void AddRecipes()
        {
            CreateRecipe(1).AddIngredient(225, 9).AddIngredient<MoonDust>(3).AddIngredient<Agate>(1).AddTile(86).Register();
        }
    }
}

namespace Split.Content.Vanity.Hollow
{
    [AutoloadEquip(EquipType.Body)]
    public sealed class HollowBreastplate : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 3, Item.sellPrice(0, 0, 25, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class HollowGreaves : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 3, Item.sellPrice(0, 0, 25, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class HollowHelmet : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 3, Item.sellPrice(0, 0, 25, 0));
    }
}

namespace Split.Content.Vanity.IDPD
{
    [AutoloadEquip(EquipType.Body)]
    public sealed class IDPDChestplate : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 5, Item.buyPrice(0, 21, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class IDPDGruntHelmet : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 5, Item.buyPrice(0, 21, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class IDPDInspectorHelmet : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 5, Item.buyPrice(0, 21, 0, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class IDPDPants : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 5, Item.buyPrice(0, 21, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class IDPDShielderHelmet : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 5, Item.buyPrice(0, 21, 0, 0));
    }
}

namespace Split.Content.Vanity.Lunarian
{
    [AutoloadEquip(EquipType.Head)]
    public sealed class CrownOfNothing : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 6, Item.buyPrice(0, 3, 0, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class LunarRags : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (22, 18, 6, Item.buyPrice(0, 3, 0, 0));
    }

    [AutoloadEquip(EquipType.Body)]
    public sealed class LunarScapular : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 6, Item.buyPrice(0, 3, 0, 0));
    }
}

namespace Split.Content.Vanity.Magical
{
    [AutoloadEquip(EquipType.Head)]
    public sealed class MagicalHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 6, Item.buyPrice(0, 3, 0, 0));
    }

    [AutoloadEquip(EquipType.Body)]
    public sealed class MagicalJacket : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 6, Item.buyPrice(0, 3, 0, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class MagicalSkirt : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (22, 18, 6, Item.buyPrice(0, 3, 0, 0));
    }
}

namespace Split.Content.Vanity.MoonPrince
{
    [AutoloadEquip(EquipType.Body)]
    public sealed class MoonPrinceBreastplate : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 3, Item.sellPrice(0, 0, 25, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class MoonPrinceGreaves : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 3, Item.sellPrice(0, 0, 25, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class MoonPrinceHelmet : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 3, Item.sellPrice(0, 0, 25, 0));
    }
}

namespace Split.Content.Vanity.ShovelKnight
{
    [AutoloadEquip(EquipType.Body)]
    public sealed class ArmorOfShovelry : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 3, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class HelmetOfShovelry : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 3, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class PantsOfShovelry : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (22, 18, 3, Item.buyPrice(0, 1, 0, 0));
    }
}

namespace Split.Content.Vanity.Smooth
{
    [AutoloadEquip(EquipType.Head)]
    public sealed class SmoothHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 6, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Body)]
    public sealed class SmoothJacket : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 6, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class SmoothPants : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (22, 18, 6, Item.buyPrice(0, 1, 0, 0));
    }
}

namespace Split.Content.Vanity.SnowMaiden
{
    [AutoloadEquip(EquipType.Head)]
    public sealed class BlueSnowMaidenHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 1, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Body, EquipType.Legs)]
    public sealed class BlueSnowMaidenRobe : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 1, Item.buyPrice(0, 1, 0, 0));
        public override void SetMatch(bool male, ref int equipSlot, ref bool robes) { robes = true; equipSlot = EquipLoader.GetEquipSlot(Mod, Name, EquipType.Legs); }
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class RedSnowMaidenHat : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 1, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Body, EquipType.Legs)]
    public sealed class RedSnowMaidenRobe : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 1, Item.buyPrice(0, 1, 0, 0));
        public override void SetMatch(bool male, ref int equipSlot, ref bool robes) { robes = true; equipSlot = EquipLoader.GetEquipSlot(Mod, Name, EquipType.Legs); }
    }
}

namespace Split.Content.Vanity.Spaceman
{
    [AutoloadEquip(EquipType.Legs)]
    public sealed class SpacemanBoots : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (22, 18, 6, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Body)]
    public sealed class SpacemanChestplate : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 6, Item.buyPrice(0, 1, 0, 0));
    }

    [AutoloadEquip(EquipType.Head)]
    public sealed class SpacemanHelmet : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 6, Item.buyPrice(0, 1, 0, 0));
    }
}

namespace Split.Content.Vanity.Swag
{
    [AutoloadEquip(EquipType.Head)]
    public sealed class SwagGoggles : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (32, 26, 4, Item.buyPrice(0, 5, 0, 0));
    }

    [AutoloadEquip(EquipType.Body)]
    public sealed class SwagHoodie : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (26, 18, 4, Item.buyPrice(0, 5, 0, 0));
    }

    [AutoloadEquip(EquipType.Legs)]
    public sealed class SwagPants : VanityPiece
    {
        protected override (int Width, int Height, int Rarity, int Value) Stats => (38, 22, 4, Item.buyPrice(0, 5, 0, 0));
    }
}
