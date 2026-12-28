using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Split.Content.Materials;

namespace Split.Content.Materials
{
    public abstract class ElementItem : ModItem
    {
        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 3;
            ItemID.Sets.ItemNoGravity[Type] = true;
        }
        public override void SetDefaults()
        {
            Item.width = Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = ItemRarityID.Green;
        }
        public override Color? GetAlpha(Color color) => Color.White;
        public override void PostUpdate() => Lighting.AddLight(Item.Center, .16f, .2f, .28f);
    }

    public abstract class SolidOre : ModTile
    {
        public override void SetStaticDefaults()
        {
            Main.tileSolid[Type] = Main.tileMergeDirt[Type] = Main.tileBlockLight[Type] = true;
            HitSound = SoundID.Tink;
            DustType = 136;
            MineResist = 2f;
        }
    }

    public sealed class Hemostone : SolidOre
    {
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            AddMapEntry(new Color(205, 51, 51), ModContent.GetInstance<HemostoneItem>().DisplayName);
        }
    }

    public abstract class DisplayBar : ModTile
    {
        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = Main.tileSolidTop[Type] = true;
            Main.tileSolid[Type] = Main.tileLavaDeath[Type] = true;
            Main.tileShine[Type] = 1100;
            TileObjectData.newTile.CopyFrom(TileObjectData.Style1x1);
            TileObjectData.newTile.CoordinateHeights = new[] { 16 };
            TileObjectData.addTile(Type);
            AddMapEntry(new Color(121, 158, 234));
        }
    }
    public sealed class StellarBarTile : DisplayBar { }
    public sealed class ChthonicPearlTile : ModTile
    {
        public override string Texture => "Split/Content/Tiles/UnderworldDomain/ChthonicPearlTile";
        public override void SetStaticDefaults()
        {
            Main.tileLighted[Type] = Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
            DustType = 67;
            MinPick = 110;
            HitSound = SoundID.Item27;
            MineResist = 2f;
            TileObjectData.newTile.CopyFrom(TileObjectData.Style1x1);
            TileObjectData.addTile(Type);
            AddMapEntry(new Color(255, 142, 55));
        }
        public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b) => (r,g,b) = (.55f,.23f,.08f);
    }
    public abstract class Station : ModTile
    {
        protected void Setup(int rows, ModItem item)
        {
            Main.tileFrameImportant[Type] = Main.tileLighted[Type] = TileID.Sets.DisableSmartCursor[Type] = true;
            TileObjectData.newTile.CopyFrom(rows == 4 ? TileObjectData.Style3x4 : TileObjectData.Style3x3);
            TileObjectData.newTile.Origin = new Point16(1, rows - 1);
            TileObjectData.newTile.CoordinateHeights = rows == 4 ? new[] {16,16,16,16} : new[] {16,16,18};
            TileObjectData.newTile.StyleHorizontal = true;
            TileObjectData.addTile(Type);
            DustType = 1;
            AddMapEntry(new Color(178,147,105), item.DisplayName);
        }
    }
    public sealed class LordsCog : Station
    {
        public override void SetStaticDefaults()
        {
            Setup(3, ModContent.GetInstance<LordsCogItem>());
            AnimationFrameHeight = 56;
        }
        public override void AnimateTile(ref int frame, ref int frameCounter)
        {
            if (++frameCounter < 6) return;
            frameCounter = 0;
            frame = (frame + 1) % 5;
        }
    }
}

namespace Split.Content.Materials.Lazurite
{
    public sealed class LazuriteBarTile : DisplayBar { }
    public sealed class LazuriteOre : SolidOre
    {
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            Main.tileSpelunker[Type] = true;
            Main.tileOreFinderPriority[Type] = 275;
            DustType = 56;
            MineResist = 3f;
            MinPick = 55;
            AddMapEntry(new Color(66,58,225), ModContent.GetInstance<LazuriteItem>().DisplayName);
        }
    }
    public sealed class LazuriteBrickTile : SolidOre
    {
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            AddMapEntry(new Color(55,64,210));
        }
    }
    public sealed class LazuriteBrickWall : ModWall
    {
        public override void SetStaticDefaults()
        {
            Main.wallHouse[Type] = true;
            AddMapEntry(new Color(38,48,168));
        }
    }
}

namespace Split.Content.Materials.BigGem
{
    public sealed class BigGemTile : ModTile
    {
        public override void SetStaticDefaults()
        {
            Main.tileOreFinderPriority[Type] = 550;
            Main.tileFrameImportant[Type] = Main.tileShine2[Type] = true;
            Main.tileShine[Type] = 1100;
            TileObjectData.newTile.CopyFrom(TileObjectData.Style2xX);
            TileObjectData.newTile.Height = 3;
            TileObjectData.newTile.Origin = new Point16(1,2);
            TileObjectData.newTile.CoordinateHeights = new[] {16,16,18};
            TileObjectData.newTile.StyleHorizontal = true;
            TileObjectData.newTile.StyleWrapLimit = 9;
            TileObjectData.addTile(Type);
            AddMapEntry(new Color(88,252,118));
        }
    }
}

namespace Split.Content.Tiles.CraftingStations
{
    public sealed class Amplifier : Station
    {
        public override void SetStaticDefaults() => Setup(4, ModContent.GetInstance<AmplifierItem>());
    }
    public sealed class BlastForge : Station
    {
        public override string Texture => "Split/Content/Tiles/CraftingStations/BlastForge/BlastForge";
        public override void SetStaticDefaults()
        {
            Setup(3, ModContent.GetInstance<BlastForgeItem>());
            AdjTiles = new int[] { TileID.Furnaces, TileID.Hellforge, TileID.AdamantiteForge };
        }
        public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b) => (r,g,b) = (.75f,.34f,.09f);
    }
    public sealed class BlastForgeItem : ModItem
    {
        public override string Texture => "Split/Content/Tiles/CraftingStations/BlastForge/BlastForgeItem";
        public override void SetDefaults()
        {
            Item.DefaultToPlaceableTile(ModContent.TileType<BlastForge>(), 1);
            Item.width = 22;
            Item.height = 32;
            Item.rare = 4;
            Item.value = Item.buyPrice(gold: 5);
        }
        public override void AddRecipes()
        {
            foreach (var forge in new[] { ItemID.AdamantiteForge, ItemID.TitaniumForge })
                CreateRecipe().AddIngredient(forge).AddIngredient<LordsCogItem>().AddTile(TileID.HeavyWorkBench).Register();
        }
    }
}
