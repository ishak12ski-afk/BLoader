// Single-player adaptation of the Split Team / Mantovani stranded ship layout.
using System;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using static Terraria.ModLoader.ModContent;

namespace Split.Content.Tiles.StrandedShip;

public sealed class ShipSystem : ModSystem
{
    internal const int Width = 131, Height = 91;
    internal Point Origin;
    internal int WoodCount;
    private byte[,] shape, walls;
    public override void ClearWorld() { Origin = Point.Zero; WoodCount = 0; }
    public override void SaveWorldData(TagCompound tag)
    {
        if (Origin == Point.Zero) return;
        tag["shipLeft"] = Origin.X;
        tag["shipTop"] = Origin.Y;
    }
    public override void LoadWorldData(TagCompound tag) => Origin = new Point(tag.GetInt("shipLeft"), tag.GetInt("shipTop"));
    public override void TileCountsAvailable(ReadOnlySpan<int> counts) => WoodCount = counts[TileType<FrostbiteWoodTile>()];
    public override void PostSetupContent()
    {
        shape = ReadGrid("Shape", true);
        walls = ReadGrid("Walls", false);
        Mod.Logger.Info("Stranded Ship: both 131x91 maps ready.");
    }
    private byte[,] ReadGrid(string name, bool isShape)
    {
        string path = "Data/WorldGen/StrandedShip" + name + ".csv";
        var rows = Encoding.UTF8.GetString(Mod.GetFileBytes(path)).Trim().TrimStart('\uFEFF').Split('\n');
        if (rows.Length != Height) throw new FormatException(path);
        byte[,] grid = new byte[Width, Height];
        for (int y = 0; y < Height; y++)
        {
            var row = rows[y].Split(',');
            if (row.Length != Width) throw new FormatException(path);
            for (int x = 0; x < Width; x++)
                if (!byte.TryParse(row[x], out grid[x,y]) || (grid[x,y] > 3 && !(isShape && grid[x,y] == 5)))
                    throw new FormatException(path);
        }
        return grid;
    }
    private static bool Vacant(int left, int top)
    {
        if (!WorldGen.InWorld(left, top, 40) || !WorldGen.InWorld(left + Width, top + Height, 40)) return false;
        var area = new Rectangle(left - 3, top - 3, Width + 6, Height + 6);
        for (int x = area.Left; x < area.Right; x++)
        for (int y = area.Bottom - 1; y >= area.Top; y--)
        {
            Tile t = Main.tile[x, y];
            if (t.HasTile || t.WallType != 0 || t.LiquidAmount != 0 || t.HasActuator || t.IsActuated ||
                t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire || t.IsTileInvisible || t.IsWallInvisible ||
                t.TileColor != 0 || t.WallColor != 0 || t.IsTileFullbright || t.IsWallFullbright) return false;
        }
        int free = 0;
        foreach (var chest in Main.chest)
            if (chest == null) free++;
            else if (area.Contains(chest.x, chest.y)) return false;
        foreach (var point in TileEntity.ByPosition.Keys)
            if (area.Contains(point.X, point.Y)) return false;
        var pixels = new Rectangle(area.X * 16, area.Y * 16, area.Width * 16, area.Height * 16);
        foreach (var p in Main.player) if (p.active && pixels.Intersects(p.Hitbox)) return false;
        foreach (var npc in Main.npc) if (npc.active && pixels.Intersects(npc.Hitbox)) return false;
        foreach (var item in Main.item) if (item.active && pixels.Intersects(item.Hitbox)) return false;
        return free >= 3;
    }
    internal bool TryBuild(Player player)
    {
        if (Origin != Point.Zero) return false;
        for (int k = 0; k < 13; k++)
        {
            int left = (int)player.Center.X / 16 - Width / 2 + (k % 2 == 0 ? 1 : -1) * ((k+1) / 2) * 80;
            for (int top = (int)Main.worldSurface - Height - 6; top >= 40; top -= 8)
            {
                if (!Vacant(left, top)) continue;
                Stamp(left, top);
                Origin = new Point(left, top);
                return true;
            }
        }
        return false;
    }
    private void Stamp(int left, int top)
    {
        int[] blocks = {0, TileType<FrostbiteWoodTile>(), TileType<FrostbiteWoodPlatformTile>(), TileType<WhiteWoodenBeamTile>()};
        int[] back = {0, WallType<FrostbiteWoodWallWall2>(), WallType<FrostbiteSailWall>(), WallType<FrostbiteWoodFenceWall>()};
        // The original value 5 excavates a cave. Sky placement never clears anything.
        for (int x = 0; x < Width; x++)
        for (int y = 0; y < Height; y++)
        {
            Tile t = Main.tile[left+x, top+y];
            if (shape[x,y] is >= 1 and <= 3) t.ResetToType((ushort)blocks[shape[x,y]]);
            if (walls[x,y] > 0) t.WallType = (ushort)back[walls[x,y]];
        }
        for (int x = left; x < left + Width; x++)
        for (int y = top; y < top + Height; y++)
        {
            Tile t = Main.tile[x,y];
            if (t.HasTile) WorldGen.TileFrame(x, y, true, false);
            if (t.WallType != 0) Framing.WallFrame(x, y, true);
        }
        void Place(int x, int y, int type, int style = 0) => WorldGen.PlaceTile(left+x, top+y, type, mute: true, style: style);
        Place(10,66,TileID.ClosedDoor); Place(27,66,TileID.ClosedDoor);
        Place(18,76,TileID.ClosedDoor); Place(66,76,TileID.ClosedDoor);
        Place(22,76,TileType<FrostbiteWoodStatueKnightTile>()); Place(62,76,TileType<FrostbiteWoodStatueTile>());
        Place(42,71,TileType<FrostbiteMapTile>()); Place(25,76,TileType<FrostbiteWoodWorkbenchTile>());
        Place(22,66,TileID.Tables); Place(24,66,TileID.Chairs); Place(27,76,TileID.Chairs);
        Place(70,76,TileID.Bookcases); Place(78,76,TileID.Bookcases);
        foreach (int x in new[] {14, 36, 61, 73}) Place(x,66,TileID.Torches,9);
        foreach (int x in new[] {29, 58, 74}) Place(x,86,TileID.Torches,9);
        Treasure(left+23, top+34, ItemType<FrostyGlove>());
        Treasure(left+79, top+30, ItemType<StarburstStaff>());
        Treasure(left+47, top+10, ItemType<Klobbe>());
        foreach (int x in new[] {32, 70})
            NPC.NewNPC(new EntitySource_Misc("SplitShip"), (left+x)*16, (top+77)*16, NPCType<HeadlessPirate>());
    }
    private void Treasure(int x, int y, int weapon)
    {
        int id = WorldGen.PlaceChest(x, y, TileID.Containers, false, 11);
        if (id < 0) { Mod.Logger.Warn($"No chest at {x}, {y}"); return; }
        Item[] slots = Main.chest[id].item;
        void Put(int slot, int type, int quantity) { slots[slot].SetDefaults(type); slots[slot].stack = quantity; }
        Put(0, weapon, 1);
        Put(1, ItemID.GoldCoin, Main.rand.Next(2,4));
        Put(2, ItemID.HealingPotion, 3);
        Put(3, ItemID.RecallPotion, 2);
        Put(4, weapon == ItemType<Klobbe>() ? ItemID.MusketBall : ItemID.Rope, 100);
        if (Mod.TryFind<ModItem>("MoonDust", out var dust)) Put(5, dust.Type, 4);
    }
    internal bool Visit(Player player)
    {
        if (!WorldGen.InWorld(Origin.X, Origin.Y, 40) || !WorldGen.InWorld(Origin.X + Width, Origin.Y + Height, 40)) return false;
        for (int column = 31; column <= 72; column++)
        {
            int x = Origin.X + column, y = Origin.Y + 67;
            bool safe = true;
            for (int i = x-1; i <= x+1; i++)
            {
                Tile floor = Main.tile[i,y];
                if (!floor.HasUnactuatedTile || floor.TileType != TileType<FrostbiteWoodTile>() || floor.IsHalfBlock || floor.Slope != 0) safe = false;
                for (int j = y-5; j < y; j++)
                    if (Main.tile[i,j].HasTile || Main.tile[i,j].LiquidAmount > 0) safe = false;
            }
            if (!safe) continue;
            player.mount.Dismount(player);
            player.RemoveAllGrapplingHooks();
            player.velocity = Vector2.Zero;
            player.Teleport(new Vector2(x*16 + 8 - player.width/2, y*16-player.height), TeleportationStyleID.RecallPotion);
            player.fallStart = y;
            return true;
        }
        return false;
    }
}

public sealed class ShipCommand : ModCommand
{
    public override string Command => "splitship";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/splitship [create]";
    public override string Description => "Переход на корабль Split в одиночной игре";
    public override void Action(CommandCaller caller, string input, string[] args)
    {
        var player = caller.Player;
        if (Main.netMode != NetmodeID.SinglePlayer || player.dead || player.gravDir < 0 || player.pulley)
        { caller.Reply("Нужна одиночная игра. Встань на землю с обычной гравитацией."); return; }
        bool create = args.Length == 1 && args[0].Equals("create", StringComparison.OrdinalIgnoreCase);
        if (args.Length != 0 && !create) { caller.Reply(Usage); return; }
        var system = GetInstance<ShipSystem>();
        if (system.Origin == Point.Zero)
        {
            if (!create) { caller.Reply("Корабля ещё нет. Команда /splitship create навсегда добавит его в пустое небо этого мира и перенесёт тебя на палубу. Возьми зелье возврата.", Color.Gold); return; }
            if (!system.TryBuild(player)) { caller.Reply("Нет свободного места или слотов сундуков. Попробуй дальше от этого места."); return; }
        }
        if (!system.Visit(player)) caller.Reply("На палубе нет безопасного места для переноса.");
        else caller.Reply("На мачтах спрятаны три ледяных сундука. Вернуться сюда можно по /splitship.", Color.LightSkyBlue);
    }
}

public sealed class StrandedShipBiome : ModBiome
{
    public override string BestiaryIcon => "Split/Content/Biomes/StrandedShipBiome_Icon";
    public override string BackgroundPath => "Split/Assets/Textures/Backgrounds/MapBG_StrandedShip";
    public override string MapBackground => BackgroundPath;
    public override int Music => MusicLoader.GetMusicSlot(Mod, "Assets/Music/StrandedShip");
    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;
    public override bool IsBiomeActive(Player player)
    {
        var system = GetInstance<ShipSystem>();
        return system.Origin != Point.Zero && system.WoodCount > 75 &&
            new Rectangle(system.Origin.X-12,system.Origin.Y-12,ShipSystem.Width+24,ShipSystem.Height+24).Contains(player.Center.ToTileCoordinates());
    }
}

public sealed class FrostbiteWood : ModItem
{
    public override void SetDefaults() { Item.DefaultToPlaceableTile(TileType<FrostbiteWoodTile>()); Item.rare = ItemRarityID.Blue; }
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<FrostbiteWoodWall>(4).AddTile(TileID.WorkBenches).Register();
        CreateRecipe().AddIngredient<FrostbiteWoodFence>(4).AddTile(TileID.WorkBenches).Register();
        CreateRecipe().AddIngredient<FrostbiteWoodPlatform>(2).Register();
        CreateRecipe().AddIngredient<WhiteWoodenBeam>(2).Register();
        CreateRecipe().AddRecipeGroup(RecipeGroupID.Wood).AddTile(TileID.IceMachine).Register();
    }
}
public sealed class FrostbiteWoodTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = Main.tileMergeDirt[Type] = Main.tileBlockLight[Type] = true;
        DustType = 80;
        foreach (int other in new[] {147,161,163,164,200}) Main.tileMerge[Type][other] = true;
        AddMapEntry(new Color(34,99,183));
    }
}
public sealed class FrostbiteWoodPlatform : ModItem
{
    public override void SetDefaults() => Item.DefaultToPlaceableTile(TileType<FrostbiteWoodPlatformTile>());
    public override void AddRecipes() => CreateRecipe(2).AddIngredient<FrostbiteWood>().Register();
}
public sealed class FrostbiteWoodPlatformTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileLighted[Type] = Main.tileFrameImportant[Type] = Main.tileSolidTop[Type] = Main.tileSolid[Type] = true;
        Main.tileNoAttach[Type] = Main.tileTable[Type] = Main.tileLavaDeath[Type] = true;
        TileID.Sets.Platforms[Type] = TileID.Sets.DisableSmartCursor[Type] = true;
        TileObjectData.newTile.CoordinateHeights = new[] {16};
        TileObjectData.newTile.CoordinateWidth = 16;
        TileObjectData.newTile.CoordinatePadding = 2;
        TileObjectData.newTile.StyleHorizontal = true;
        TileObjectData.newTile.StyleMultiplier = TileObjectData.newTile.StyleWrapLimit = 27;
        TileObjectData.newTile.UsesCustomCanPlace = false;
        TileObjectData.addTile(Type);
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsDoor);
        AdjTiles = new int[] {TileID.Platforms};
        DustType = 80;
        AddMapEntry(Color.LightSkyBlue);
    }
    public override void PostSetDefaults() => Main.tileNoSunLight[Type] = false;
}
public sealed class WhiteWoodenBeam : ModItem
{
    public override void SetDefaults() => Item.DefaultToPlaceableTile(TileType<WhiteWoodenBeamTile>());
    public override void AddRecipes() => CreateRecipe(2).AddIngredient<FrostbiteWood>().AddTile(TileID.Sawmill).Register();
}
public sealed class WhiteWoodenBeamTile : ModTile
{
    public override void SetStaticDefaults()
    {
        TileID.Sets.GemsparkFramingTypes[Type] = Type;
        DustType = 80;
        AddMapEntry(new Color(177,241,244));
    }
    public override bool TileFrame(int i,int j,ref bool resetFrame,ref bool noBreak)
    { Framing.SelfFrame8Way(i,j,Main.tile[i,j],resetFrame); return false; }
}
public sealed class FrostbiteSail : ModItem
{
    public override void SetDefaults() => Item.DefaultToPlaceableWall(WallType<FrostbiteSailWall>());
    public override void AddRecipes() => CreateRecipe().AddIngredient(2434).AddTile(TileID.IceMachine).Register();
}
public sealed class FrostbiteWoodWall : ModItem
{
    public override void SetDefaults() => Item.DefaultToPlaceableWall(WallType<FrostbiteWoodWallWall>());
    public override void AddRecipes() => CreateRecipe(4).AddIngredient<FrostbiteWood>().AddTile(TileID.WorkBenches).Register();
}
public sealed class FrostbiteWoodFence : ModItem
{
    public override void SetDefaults() => Item.DefaultToPlaceableWall(WallType<FrostbiteWoodFenceWall>());
    public override void AddRecipes() => CreateRecipe(4).AddIngredient<FrostbiteWood>().AddTile(TileID.WorkBenches).Register();
}
public sealed class FrostbiteWoodWallWall : ModWall
{
    public override void SetStaticDefaults() { Main.wallHouse[Type] = true; AddMapEntry(new Color(36,43,102)); }
}
public sealed class FrostbiteWoodWallWall2 : ModWall
{
    public override void SetStaticDefaults() { RegisterItemDrop(ItemType<FrostbiteWoodWall>()); AddMapEntry(new Color(36,43,102)); }
}
public sealed class FrostbiteSailWall : ModWall
{
    public override void SetStaticDefaults() { Main.wallHouse[Type] = true; AddMapEntry(Color.CornflowerBlue); }
}
public sealed class FrostbiteWoodFenceWall : ModWall
{
    public override void SetStaticDefaults() { Main.wallHouse[Type] = true; AddMapEntry(new Color(36,43,102)); }
}
public abstract class DeckFurniture : ModTile
{
    public override string Texture => "Split/Content/Tiles/StrandedShip/Furniture/" + Name;
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = Main.tileLavaDeath[Type] = true;
        if (this is FrostbiteWoodWorkbenchTile)
        {
            Main.tileSolidTop[Type] = Main.tileTable[Type] = true;
            TileObjectData.newTile.CopyFrom(TileObjectData.Style2x1);
            TileObjectData.newTile.CoordinateHeights = new[] {18};
            AdjTiles = new int[] {TileID.WorkBenches};
            AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTable);
        }
        else if (this is FrostbiteMapTile)
        {
            TileID.Sets.FramesOnKillWall[Type] = true;
            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3Wall);
        }
        else
        {
            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x4);
            TileObjectData.newTile.CoordinateHeights = new[] {16,16,16,18};
        }
        TileObjectData.addTile(Type);
        DustType = 80;
        AddMapEntry(Color.LightSteelBlue);
    }
}
public sealed class FrostbiteWoodWorkbenchTile : DeckFurniture { }
public sealed class FrostbiteMapTile : DeckFurniture { }
public sealed class FrostbiteWoodStatueTile : DeckFurniture { }
public sealed class FrostbiteWoodStatueKnightTile : DeckFurniture { }
public abstract class DeckItem<T> : ModItem where T : DeckFurniture
{
    public override string Texture => "Split/Content/Tiles/StrandedShip/Furniture/" + Name;
    public override void SetDefaults() => Item.DefaultToPlaceableTile(TileType<T>());
}
public sealed class FrostbiteMap : DeckItem<FrostbiteMapTile> { }
public sealed class FrostbiteWoodStatue : DeckItem<FrostbiteWoodStatueTile> { }
public sealed class FrostbiteWoodStatueKnight : DeckItem<FrostbiteWoodStatueKnightTile> { }
public sealed class FrostbiteWoodWorkbench : DeckItem<FrostbiteWoodWorkbenchTile>
{
    public override void AddRecipes() => CreateRecipe().AddIngredient<FrostbiteWood>(10).Register();
}

public sealed class HeadlessPirate : ModNPC
{
    public override string Texture => "Split/Content/NPCs/Enemies/StrandedShip/HeadlessPirate/HeadlessPirate";
    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 16;
    public override void SetDefaults()
    {
        NPC.width=18; NPC.height=40; NPC.lifeMax=90; NPC.damage=22; NPC.defense=12; NPC.knockBackResist=.3f;
        NPC.aiStyle=3; AIType=269; AnimationType=104;
        NPC.HitSound=SoundID.NPCHit1; NPC.DeathSound=SoundID.NPCDeath2; NPC.value=333;
        NPC.buffImmune[24]=NPC.coldDamage=NPC.lavaImmune=true;
        SpawnModBiomes = new[] { GetInstance<StrandedShipBiome>().Type };
    }
    public override float SpawnChance(NPCSpawnInfo info) => info.Player.InModBiome<StrandedShipBiome>() && info.SpawnTileType == TileType<FrostbiteWoodTile>() ? .8f : 0;
    public override void ModifyNPCLoot(NPCLoot loot)
    {
        if (Mod.TryFind<ModItem>("PieceOfGlass", out var glass)) loot.Add(ItemDropRule.Common(glass.Type));
    }
    public override void PostDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor) =>
        batch.Draw(Request<Texture2D>(Texture+"Glow").Value, NPC.Center-screenPos + new Vector2(0,NPC.gfxOffY-6), NPC.frame, Color.White,
            NPC.rotation, NPC.frame.Size()/2, NPC.scale, NPC.spriteDirection==-1 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
    public override void OnKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.NewProjectile(NPC.GetSource_Death(), NPC.Center, Vector2.Zero, ProjectileType<PirateBlast>(), 11, .75f, Main.myPlayer);
    }
}
public sealed class PirateBlast : ModProjectile
{
    public override string Texture => "Split/Content/NPCs/Enemies/StrandedShip/HeadlessPirate/HeadlessPirateExplode";
    public override void SetStaticDefaults() => Main.projFrames[Type] = 10;
    public override void SetDefaults()
    {
        Projectile.width=40; Projectile.height=64; Projectile.hostile=true; Projectile.tileCollide=false;
        Projectile.timeLeft=40; Projectile.penetrate=-1; Projectile.coldDamage=true;
    }
    public override bool? CanDamage() => false;
    public override void AI() => Projectile.frame = Math.Clamp((40-Projectile.timeLeft)/4,0,9);
    public override void OnKill(int timeLeft)
    {
        SoundEngine.PlaySound(SoundID.Item14,Projectile.Center);
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.NewProjectile(Projectile.GetSource_Death(),Projectile.Center,Vector2.Zero,ProjectileType<PirateFrostWave>(),11,.75f,Main.myPlayer);
    }
}
public sealed class PirateFrostWave : ModProjectile
{
    public override string Texture => "Split/Content/Bosses/OneShot/Projectiles/FrostWave";
    public override void SetStaticDefaults() => Main.projFrames[Type] = 5;
    public override void SetDefaults()
    {
        Projectile.width=Projectile.height=144; Projectile.hostile=true; Projectile.tileCollide=false;
        Projectile.timeLeft=15; Projectile.penetrate=-1; Projectile.coldDamage=true; Projectile.light=.7f;
    }
    public override void AI() => Projectile.frame = Math.Clamp((15-Projectile.timeLeft)/3,0,4);
    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (Main.expertMode && Main.rand.NextBool()) target.AddBuff(44,60);
        if (Main.rand.NextBool()) target.AddBuff(46,60);
    }
}
public sealed class HauntedAnchor : ModNPC
{
    public override string Texture => "Split/Content/NPCs/Enemies/StrandedShip/HauntedAnchor/HauntedAnchor";
    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 6;
    public override void SetDefaults()
    {
        NPC.width=NPC.height=40; NPC.lifeMax=180; NPC.damage=80; NPC.defense=33; NPC.knockBackResist=.4f;
        NPC.aiStyle=-1; NPC.noGravity=NPC.noTileCollide=true;
        NPC.HitSound=SoundID.NPCHit4; NPC.DeathSound=SoundID.NPCDeath6; NPC.value=2000;
        NPC.buffImmune[20]=NPC.buffImmune[24]=NPC.buffImmune[39]=NPC.coldDamage=NPC.lavaImmune=true;
        SpawnModBiomes = new[] { GetInstance<StrandedShipBiome>().Type };
    }
    public override float SpawnChance(NPCSpawnInfo info) => Main.hardMode && info.Player.InModBiome<StrandedShipBiome>() ? .1f : 0;
    public override void ModifyNPCLoot(NPCLoot loot)
    {
        loot.Add(ItemDropRule.Common(891,50));
        if (Mod.TryFind<ModItem>("FrozenBangle",out var bangle)) loot.Add(ItemDropRule.Common(bangle.Type,50));
    }
    public override void FindFrame(int h) => NPC.frame.Y = ((int)++NPC.frameCounter/6%6)*h;
    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (Main.expertMode && Main.rand.NextBool(4)) target.AddBuff(44,360);
        if (Main.rand.NextBool()) target.AddBuff(23,180);
    }
    public override void AI()
    {
        Lighting.AddLight(NPC.Center,.05f,.2f,.3f);
        if (!NPC.HasValidTarget) NPC.TargetClosest();
        if (!NPC.HasValidTarget) { NPC.EncourageDespawn(30); return; }
        if (NPC.ai[0]==0)
        {
            NPC.velocity = (Main.player[NPC.target].Center-NPC.Center).SafeNormalize(Vector2.UnitY)*16;
            NPC.rotation = NPC.velocity.ToRotation()+MathHelper.PiOver4;
            NPC.ai[0]=1; NPC.ai[1]=0; NPC.netUpdate=true;
        }
        else if (NPC.ai[0]==1)
        {
            NPC.velocity *= .99f;
            if (NPC.justHit || ++NPC.ai[1]>=100)
            { NPC.ai[0]=2; NPC.ai[1]=0; NPC.velocity=Vector2.Zero; NPC.netUpdate=true; }
        }
        else
        {
            if (NPC.justHit) NPC.ai[1]=0;
            NPC.velocity *= .96f;
            NPC.rotation += (.1f+NPC.ai[1]/300f)*NPC.direction;
            if (++NPC.ai[1]>=120) { NPC.ai[0]=0; NPC.netUpdate=true; }
        }
    }
}

public sealed class Klobbe : ModItem
{
    public override string Texture => "Split/Content/Weapons/Ranged/Klobbe/Klobbe";
    public override void SetDefaults()
    {
        Item.damage=5; Item.knockBack=.2f; Item.useAnimation=21; Item.useTime=7; Item.shootSpeed=6;
        Item.width=50; Item.height=18; Item.DamageType=DamageClass.Ranged; Item.useStyle=ItemUseStyleID.Shoot;
        Item.shoot=ProjectileID.Bullet; Item.useAmmo=AmmoID.Bullet; Item.UseSound=SoundID.Item31;
        Item.rare=1; Item.value=Item.buyPrice(0,10,50); Item.noMelee=Item.autoReuse=true;
    }
    public override bool CanConsumeAmmo(Item ammo, Player player) => !Main.rand.NextBool(4);
    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
    {
        velocity=velocity.RotatedBy(Math.Sin(Main.GlobalTimeWrappedHourly*32)*.1);
        Vector2 muzzle = position+velocity.SafeNormalize(Vector2.Zero)*48;
        if (Collision.CanHitLine(position,1,1,muzzle,1,1)) position=muzzle;
    }
}
public sealed class FrostyGlove : ModItem
{
    public override string Texture => "Split/Content/Weapons/Magic/FrostyGlove/FrostyGlove";
    public override void SetDefaults()
    {
        Item.DefaultToMagicWeapon(ProjectileType<Smallball>(),4,14,true);
        Item.width=Item.height=26; Item.damage=7; Item.useAnimation=16; Item.useTime=8; Item.mana=3; Item.rare=1;
        Item.UseSound=SoundID.Item1; Item.value=Item.sellPrice(0,4); Item.noMelee=true; Item.knockBack=2;
    }
    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
    {
        var dir=velocity.SafeNormalize(Vector2.Zero);
        position+=dir*16+dir.RotatedBy(MathHelper.PiOver2)*(player.ItemAnimationJustStarted ? -8 : 8);
        velocity=velocity.RotatedByRandom(.2);
        if (player.statMana>player.statManaMax2*.95f) { knockback*=2; damage+=12; velocity*=1.5f; }
    }
}
public sealed class Smallball : ModProjectile
{
    public override string Texture => "Split/Content/Weapons/Magic/FrostyGlove/Smallball";
    public override void SetDefaults()
    {
        Projectile.width=Projectile.height=12; Projectile.timeLeft=40; Projectile.DamageType=DamageClass.Magic; Projectile.friendly=true;
    }
    public override void AI()
    {
        if (Projectile.timeLeft<32 && Projectile.velocity.Y<8) Projectile.velocity.Y+=.5f;
        if (Projectile.velocity.LengthSquared()>300)
        {
            Projectile.scale=1.25f;
            Dust.NewDustDirect(Projectile.position,12,12,88).noGravity=true;
        }
    }
    public override void OnKill(int timeLeft)
    {
        if (timeLeft>0) SoundEngine.PlaySound(SoundID.Item48,Projectile.Center);
        for(int i=0;i<5;i++) Dust.NewDustDirect(Projectile.position,12,12,76).noGravity=true;
    }
}
public sealed class StarburstStaff : ModItem
{
    public const string Folder="Split/Content/Weapons/Summon/Minions/StarburstStaff/";
    public override string Texture => Folder+Name;
    public override void SetStaticDefaults() => ItemID.Sets.StaffMinionSlotsRequired[Type]=1;
    public override void SetDefaults()
    {
        Item.DamageType=DamageClass.Summon; Item.noMelee=true; Item.mana=10; Item.useAnimation=Item.useTime=26;
        Item.useStyle=ItemUseStyleID.Swing; Item.UseSound=SoundID.Item44; Item.buffType=BuffType<SpaceJellyfishBuff>();
        Item.shoot=ProjectileType<SpaceJellyfishSummon>(); Item.shootSpeed=10; Item.damage=14;
        Item.width=26; Item.height=28; Item.value=Item.buyPrice(0,3); Item.rare=2;
    }
    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        player.AddBuff(Item.buffType,2);
        player.SpawnMinionOnCursor(source,player.whoAmI,type,damage,knockback,Vector2.Zero,Vector2.Zero);
        return false;
    }
}
public sealed class SpaceJellyfishBuff : ModBuff
{
    public override string Texture => StarburstStaff.Folder+Name;
    public override void SetStaticDefaults() => Main.buffNoSave[Type]=Main.buffNoTimeDisplay[Type]=true;
    public override void Update(Player player,ref int buffIndex)
    {
        if (player.ownedProjectileCounts[ProjectileType<SpaceJellyfishSummon>()]>0) player.buffTime[buffIndex]=18000;
        else player.DelBuff(buffIndex--);
    }
}
public sealed class SpaceJellyfishSummon : ModProjectile
{
    public override string Texture => StarburstStaff.Folder+Name;
    private Vector2 gaze;
    public override void SetStaticDefaults()
    {
        Main.projPet[Type]=ProjectileID.Sets.MinionSacrificable[Type]=ProjectileID.Sets.MinionTargettingFeature[Type]=true;
    }
    public override void SetDefaults()
    {
        Projectile.width=Projectile.height=24; Projectile.tileCollide=false; Projectile.ignoreWater=true; Projectile.timeLeft=5;
        Projectile.DamageType=DamageClass.Summon; Projectile.minion=true; Projectile.minionSlots=1; Projectile.penetrate=-1;
    }
    public override bool? CanDamage() => false;
    public override void AI()
    {
        Player p=Main.player[Projectile.owner];
        if (!p.active || p.dead || !p.HasBuff<SpaceJellyfishBuff>()) return;
        Projectile.timeLeft=5;
        if (Projectile.Distance(p.Center)>1600) { Projectile.Center=p.Center; Projectile.netUpdate=true; }
        NPC target=p.HasMinionAttackTargetNPC ? Main.npc[p.MinionAttackTargetNPC] : null;
        if (target==null || !target.CanBeChasedBy(Projectile) || p.Distance(target.Center)>1200)
        {
            target=null;
            float best=800;
            foreach (var npc in Main.ActiveNPCs)
                if (npc.CanBeChasedBy(Projectile) && p.Distance(npc.Center)<best && Collision.CanHit(Projectile,npc))
                { target=npc; best=p.Distance(npc.Center); }
        }
        float time=Main.GlobalTimeWrappedHourly*2+Projectile.identity;
        Vector2 point=target?.Center ?? p.Center;
        Vector2 destination=point+new Vector2(MathF.Sin(time)*72,-64+MathF.Cos(time*2)*30);
        Projectile.velocity=((destination-Projectile.Center)*.06f).LengthSquared()>144 ? Projectile.DirectionTo(destination)*12 : (destination-Projectile.Center)*.06f;
        Projectile.rotation=Projectile.velocity.X*.04f;
        gaze=(point-Projectile.Center).SafeNormalize(Vector2.Zero)*4;
        if (target==null) Projectile.ai[1]=0;
        else if (++Projectile.ai[1]>60 && Projectile.Distance(point)<300)
        {
            if (Projectile.owner==Main.myPlayer)
                Projectile.NewProjectile(Projectile.GetSource_FromThis(),Projectile.Center,gaze,ProjectileType<JellyBubble>(),Projectile.damage,2.5f,p.whoAmI);
            Projectile.ai[1]=0;
        }
        Lighting.AddLight(Projectile.Center,.28f,.08f,.44f);
    }
    public override bool PreDraw(ref Color color)
    {
        var texture=TextureAssets.Projectile[Type].Value;
        var pos=Projectile.Center-Main.screenPosition;
        int frame=(int)(Main.GameUpdateCount/5%6);
        void Draw(Rectangle src, Vector2 origin, Vector2 offset, Color tint) => Main.EntitySpriteDraw(texture,pos+offset,src,tint,Projectile.rotation,origin,1,SpriteEffects.None,0);
        Draw(new Rectangle(0,38*frame,52,38),new Vector2(26,6),Vector2.Zero,color);
        Draw(new Rectangle(104,0,36,30),new Vector2(18),Vector2.Zero,color);
        Draw(new Rectangle(104,30,20,20),new Vector2(10),gaze,Color.White);
        return false;
    }
}
public sealed class JellyBubble : ModProjectile
{
    public override string Texture => "Split/Content/Particles/BubbleParticle";
    public override void SetStaticDefaults() => ProjectileID.Sets.MinionShot[Type]=true;
    public override void SetDefaults()
    {
        Projectile.width=Projectile.height=24; Projectile.timeLeft=100; Projectile.DamageType=DamageClass.Summon;
        Projectile.friendly=true; Projectile.extraUpdates=2; Projectile.tileCollide=false; Projectile.scale=.85f;
    }
    public override Color? GetAlpha(Color lightColor) => Color.Violet;
    public override void AI()
    {
        float best=600; NPC enemy=null;
        foreach (var n in Main.ActiveNPCs)
            if (n.CanBeChasedBy(Projectile) && Projectile.Distance(n.Center)<best) { enemy=n; best=Projectile.Distance(n.Center); }
        if (enemy!=null) Projectile.velocity=Projectile.velocity.ToRotation().AngleTowards(Projectile.AngleTo(enemy.Center),.015f).ToRotationVector2()*Projectile.velocity.Length();
    }
}
