// Split 1.3.8 • One-Shot encounter for desktop Terraria. Resources come from the local package.
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Split.Content.Bosses.TheSpirit;
using Split.Content.Materials;
using Split.Content.Tiles.CraftingStations;
using Split.Content.Tiles.StrandedShip;
using static Terraria.ModLoader.ModContent;

namespace Split.Content.Bosses.OneShot;

public sealed class SnowBeacon : ModItem
{
    public override string Texture => OneShot.Path + "Drops/SnowBeacon";
    public override void SetStaticDefaults() => ItemID.Sets.SortingPriorityBossSpawns[Type] = 6;
    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 16;
        Item.rare = ItemRarityID.Green;
        Item.useAnimation = Item.useTime = 45;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.UseSound = SoundID.Roar;
    }
    public override bool CanUseItem(Player player) => !NPC.AnyNPCs(NPCType<OneShot>());
    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SpawnBossUseLicenseStartEvent, number: player.whoAmI, number2: NPCType<OneShot>());
            else
                NPC.SpawnOnPlayer(player.whoAmI, NPCType<OneShot>());
        }
        return true;
    }
    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        // The beacon also works in pre-existing worlds without a stranded ship.
        tooltips.RemoveAll(line => line.Mod == "Terraria" && line.Name == "Tooltip1");
    }
    public override void AddRecipes()
    {
        foreach (int bar in new[] {ItemID.DemoniteBar, ItemID.CrimtaneBar})
        {
            CreateRecipe().AddIngredient(bar, 3).AddIngredient(ItemID.MeteoriteBar, 3)
                .AddIngredient<MoonDust>(9).AddTile<Amplifier>().Register();
        }
    }
}

public sealed class OneShotWorld : ModSystem
{
    internal static bool Downed;
    public override void ClearWorld() => Downed = false;
    public override void SaveWorldData(TagCompound tag) { if (Downed) tag["downedOneShot"] = true; }
    public override void LoadWorldData(TagCompound tag) => Downed = tag.ContainsKey("downedOneShot");
    public override void PostUpdateNPCs()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Downed || !SpiritWorld.Downed || Main.GameUpdateCount % 60 != 0) return;
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead || !player.InModBiome<StrandedShipBiome>() ||
            NPC.AnyNPCs(NPCType<OneShot>()) || NPC.AnyNPCs(NPCType<OneShotIcePrison>())) return;
        Point ship = GetInstance<ShipSystem>().Origin;
        if (ship == Point.Zero || !WorldGen.InWorld(ship.X + 70, ship.Y + 67, 10)) return;
        // The ship blueprint marks the prison at (70,65), two blocks above its deck.
        int x = ship.X + 70, y = ship.Y + 67;
        Vector2 bottom = new(x * 16 + 8, y * 16);
        Tile floor = Main.tile[x, y];
        if (!floor.HasUnactuatedTile || floor.TileType != TileType<FrostbiteWoodTile>() ||
            Collision.SolidCollision(bottom - new Vector2(30, 120), 60, 120) ||
            player.Distance(bottom) > 1400) return;
        NPC.NewNPC(new EntitySource_Misc("SplitIcePrison"), (int)bottom.X, (int)bottom.Y, NPCType<OneShotIcePrison>());
    }
}

[AutoloadBossHead]
public sealed class OneShotIcePrison : ModNPC
{
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 4;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }
    public override void SetDefaults()
    {
        NPC.aiStyle = -1;
        NPC.rarity = 1;
        NPC.width = 60;
        NPC.height = 120;
        NPC.lifeMax = 250;
        NPC.defense = 30;
        NPC.damage = 0;
        NPC.npcSlots = NPC.knockBackResist = 0;
        NPC.lavaImmune = NPC.dontTakeDamageFromHostiles = true;
        NPC.chaseable = false;
        NPC.HitSound = SoundID.Item50;
        NPC.DeathSound = SoundID.Item62;
    }
    private bool Targeted => Main.netMode == NetmodeID.SinglePlayer && NPC.Hitbox.Contains(Main.MouseWorld.ToPoint());
    public override bool? CanBeHitByItem(Player player, Item item) => Targeted ? null : false;
    public override bool? CanBeHitByProjectile(Projectile p) =>
        Targeted && p.owner == Main.myPlayer && !p.minion && !p.sentry && !ProjectileID.Sets.MinionShot[p.type] ? null : false;
    public override bool CanBeHitByNPC(NPC attacker) => false;
    public override void AI()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Main.LocalPlayer.Distance(NPC.Center) > 1500 ||
            OneShotWorld.Downed || NPC.AnyNPCs(NPCType<OneShot>())) { NPC.active = false; return; }
        float damage = 1f - NPC.life / (float)NPC.lifeMax;
        NPC.ai[0] = Math.Min(1, NPC.ai[0] + .05f);
        if (++NPC.ai[1] >= 180 - damage * 110) { NPC.ai[1] = 0; NPC.ai[2] = 1; }
        NPC.ai[2] = Math.Max(0, NPC.ai[2] - .035f);
        Lighting.AddLight(NPC.Center, .12f, .33f + damage * .3f, .56f + damage * .32f);
        if (Main.rand.NextBool(6)) Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.IceTorch);
    }
    public override void HitEffect(NPC.HitInfo hit)
    {
        NPC.ai[2] = 1;
        if (!Main.dedServ)
            for (int i = 0; i < (NPC.life <= 0 ? 48 : 6); i++)
                Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.IceTorch, Scale: 1.5f);
    }
    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.SinglePlayer && !OneShotWorld.Downed && !NPC.AnyNPCs(NPCType<OneShot>()))
            NPC.NewNPC(NPC.GetSource_Death(), (int)NPC.Center.X, (int)NPC.Bottom.Y, NPCType<OneShot>(), ai3: 1);
    }
    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        float damage = 1f - NPC.life / (float)NPC.lifeMax;
        int stage = Math.Clamp((int)(damage * 4), 0, 3);
        var pos = NPC.Center - screenPos;
        var shake = Vector2.UnitX * (MathF.Sin(Main.GlobalTimeWrappedHourly * 65) * NPC.ai[2] * (1 + damage * 3));
        var tint = Color.Lerp(drawColor, Color.White, .33f) * NPC.ai[0];
        var body = TextureAssets.Npc[Type].Value;
        batch.Draw(body, pos + shake, new Rectangle(0, stage * 120, 70, 120), tint, 0, new Vector2(35, 60), 1, SpriteEffects.None, 0);
        batch.Draw(body, pos + shake, new Rectangle(70, stage * 120, 70, 120), Color.White * NPC.ai[0], 0, new Vector2(35, 60), 1, SpriteEffects.None, 0);
        batch.Draw(Request<Texture2D>(Texture + "Foreground").Value, pos - shake, null, tint, 0, new Vector2(65, 60), 1, SpriteEffects.None, 0);
        return false;
    }
}

[AutoloadBossHead]
public sealed class OneShot : ModNPC
{
    internal const string Path = "Split/Content/Bosses/OneShot/";
    private const int Appear = 0, Teleport = 1, Mark = 2, Mine = 3, WalterShot = 4, Jump = 5, Wave = 6, Leave = 7;
    private int State => (int)NPC.ai[0];
    private int Timer => (int)NPC.ai[1];
    private bool Second => NPC.life < NPC.lifeMax * .5f;
    private int frame;
    private bool lostGlasses;
    private bool Server => Main.netMode != NetmodeID.MultiplayerClient;
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 10;
        NPCID.Sets.MPAllowedEnemies[Type] = true;
        NPCID.Sets.TrailCacheLength[Type] = 8;
        NPCID.Sets.TrailingMode[Type] = 1;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers
        {
            CustomTexturePath = "Split/Data/OneShotPortrait", Position = new Vector2(12, 26), PortraitPositionYOverride = 12
        });
    }
    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry) =>
        entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.Split.Bestiary.Bosses.OneShot"));
    public override void SetDefaults()
    {
        NPC.width = 35;
        NPC.height = 70;
        NPC.lifeMax = 4000;
        NPC.damage = 40;
        NPC.defense = 15;
        NPC.boss = true;
        NPC.aiStyle = -1;
        NPC.knockBackResist = 0;
        NPC.value = Item.buyPrice(gold: 5);
        NPC.npcSlots = 25;
        NPC.lavaImmune = true;
        NPC.HitSound = NPC.DeathSound = SoundID.NPCDeath50;
        foreach (int buff in new[] {20, 44, 70, 69, 31, 39, 24}) NPC.buffImmune[buff] = true;
        if (!Main.dedServ) Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/OneShot");
    }
    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)(NPC.lifeMax * .625f * balance);
        NPC.damage = (int)(NPC.damage * .6f);
    }
    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        var normal = new LeadingConditionRule(new Conditions.NotExpert());
        normal.OnSuccess(ItemDropRule.Common(ItemType<OneShotMask>(), 6));
        normal.OnSuccess(Weapon());
        npcLoot.Add(normal);
        npcLoot.Add(ItemDropRule.BossBag(ItemType<OneShotBag>()));
        npcLoot.Add(ItemDropRule.Common(ItemType<AmplifierItem>()));
        if (Mod.TryFind<ModItem>("OneShotTrophy", out var trophy)) npcLoot.Add(ItemDropRule.Common(trophy.Type, 6));
        if (Mod.TryFind<ModItem>("RelicOneShot", out var relic)) npcLoot.Add(ItemDropRule.MasterModeCommonDrop(relic.Type));
    }
    internal static IItemDropRule Weapon() => ItemDropRule.OneFromOptions(1, ItemType<Walter>(), ItemType<Sparky>(),
        ItemType<DeadMansSaw>(), ItemType<RazorfrostStaff>());
    public override void OnKill()
    {
        if (!Server) return;
        Item.NewItem(NPC.GetSource_Loot(), NPC.Hitbox, ItemType<ElementOfIce>(), OneShotWorld.Downed ? 1 : 3);
        if (OneShotWorld.Downed) return;
        Item.NewItem(NPC.GetSource_Loot(), NPC.Hitbox, ItemType<BulletproofCoin>());
        Item.NewItem(NPC.GetSource_Loot(), NPC.Hitbox, ItemType<SnowBeacon>());
        OneShotWorld.Downed = true;
    }
    private void Change(int next)
    {
        if (!Server) return;
        if (next == Teleport)
        {
            int choice;
            do choice = Main.rand.Next(Mark, Wave + 1); while (choice == State);
            NPC.ai[2] = choice;
        }
        else if (next == Mine) NPC.ai[2] = Main.rand.Next(2);
        NPC.ai[1] = next == Teleport && State == Jump ? 44 : 0;
        NPC.ai[0] = next;
        NPC.netUpdate = true;
    }
    // Try the predicted landing point on solid ground, then fall back to the player's current height.
    private void MoveNear(Player player, int distance, bool level = false, bool intro = false)
    {
        Vector2 goal = player.Center + (intro ? Vector2.Zero : player.velocity * 45 * MathHelper.Clamp(player.velocity.Length() / 10, .5f, 1.5f));
        int cx = Math.Clamp((int)(goal.X / 16), 12, Main.maxTilesX - 12);
        int cy = Math.Clamp((int)(goal.Y / 16), 12, Main.maxTilesY - 15);
        int side = intro ? player.direction : (Main.rand.NextBool() ? 1 : -1);
        Vector2 fallback = new(Math.Clamp(cx + distance * side, 10, Main.maxTilesX - 10) * 16, cy * 16);
        NPC.velocity = Vector2.Zero;
        for (int i = 0; i < 100; i++)
        {
            int x = cx + side * (intro ? distance : Main.rand.Next(distance, Math.Max(distance + 2, 22)));
            side *= -1;
            int y = cy - (level ? 3 : 8);
            if (x < 6 || x >= Main.maxTilesX - 6) continue;
            for (; y <= cy + (level ? 6 : 10); y++)
            {
                if (!WorldGen.SolidTile(x, y) && !TileID.Sets.Platforms[Main.tile[x, y].TileType]) continue;
                Vector2 bottom = new(x * 16 + 8, y * 16);
                if (!Main.tile[x, y].HasUnactuatedTile || Collision.SolidCollision(bottom - new Vector2(NPC.width / 2, NPC.height), NPC.width, NPC.height)) continue;
                NPC.Bottom = bottom;
                NPC.netUpdate = true;
                return;
            }
        }
        NPC.Center = fallback;
        NPC.netUpdate = true;
    }
    private void Shoot<T>(Vector2 origin, Vector2 velocity, int damage, float data = 0) where T : ModProjectile
    {
        if (Server) Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, velocity, ProjectileType<T>(), damage, 0, Main.myPlayer, data);
    }
    private void Sound(string name) => SoundEngine.PlaySound(new SoundStyle("Split/Assets/Sounds/" + name), NPC.Center);
    private void Face(Player player) => NPC.spriteDirection = NPC.direction = player.Center.X > NPC.Center.X ? 1 : -1;
    private void Frost(int count)
    {
        if (Main.dedServ) return;
        for (int i = 0; i < count; i++)
        {
            Dust d = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.IceTorch, Scale: 1.45f);
            d.velocity = Main.rand.NextVector2Circular(2, 3) - Vector2.UnitY;
            d.noGravity = true;
        }
    }
    public override void AI()
    {
        if (!NPC.HasValidTarget || NPC.Distance(Main.player[NPC.target].Center) > 2500) NPC.TargetClosest(false);
        if (State != Leave && (!NPC.HasValidTarget || Main.player[NPC.target].dead || NPC.Distance(Main.player[NPC.target].Center) > 2500))
            Change(Leave);
        int t = Timer;
        NPC.ai[1]++;
        NPC.damage = State is Appear or Teleport or Leave ? 0 : NPC.defDamage;
        NPC.dontTakeDamage = State is Appear or Leave;
        NPC.noGravity = NPC.noTileCollide = State == Jump && t >= 60;
        NPC.rotation = NPC.velocity.X * .035f;
        Lighting.AddLight(NPC.Center, .11f, .19f, Second ? .65f : .33f);
        if (State == Leave)
        {
            frame = Math.Min(t / 4, 10);
            if (t == 20) Sound("OneShot_Teleport_1");
            if (t > 20) Frost(2);
            if (t >= 45 && Server) { NPC.active = false; NPC.netUpdate = true; }
            return;
        }
        if (!NPC.HasValidTarget) return;
        Player player = Main.player[NPC.target];
        if (t == 0) Face(player);
        if (Second && !lostGlasses)
        {
            lostGlasses = true;
            Frost(20);
            SoundEngine.PlaySound(SoundID.Item14, NPC.position);
            if (!Main.dedServ && Mod.TryFind<ModGore>("OneShotGlassess", out var glasses))
                Gore.NewGore(NPC.GetSource_FromAI(), NPC.position, NPC.velocity, glasses.Type);
        }
        switch (State)
        {
            case Appear:
                if (t == 0)
                {
                    if (Server && NPC.ai[3] == 0) MoveNear(player, 16, intro: true);
                    Face(player);
                    Sound("OneShot_Spawn");
                }
                if (t < 60) Frost(2);
                if (t is 132 or 182) SoundEngine.PlaySound(SoundID.Item18, NPC.position);
                frame = Math.Clamp((t - 90) / 7, 0, 16);
                if (t >= 206) Change(Teleport);
                break;
            case Teleport:
                frame = t < 50 ? Math.Min(10, t / 4) : Math.Min(17, 10 + (t - 50) / 4);
                if (t == 20) Sound("OneShot_Teleport_1");
                if (t >= 20 && t < 75) Frost(t is 45 or 55 ? 18 : 2);
                if (t == 45 && Server)
                {
                    int attack = (int)NPC.ai[2];
                    MoveNear(player, attack == Mark ? 35 : attack == WalterShot ? 20 : 8, attack is Mine or Wave);
                }
                if (t >= 45) Face(player);
                if (t == 55) Sound("OneShot_Teleport_2");
                if (t > 80) Change((int)NPC.ai[2]);
                break;
            case Mark:
                Face(player);
                frame = t < 10 ? 31 + t / 4 : t < 150 ? 37 : t < 154 ? 32 : 31;
                for (int i = 0; i < 5; i++)
                {
                    if (Second)
                    {
                        Reticle(t - (30 + i * 2), player.Center + new Vector2(i * 64 - 128, i * 64 - 128));
                        Reticle(t - (60 + i * 2), player.Center + new Vector2(128 - i * 64, i * 64 - 128));
                    }
                    else Reticle(t - (30 + i * 10), player.Center);
                }
                if (t > 158) Change(Teleport);
                break;
            case Mine:
                Face(player);
                int windup = (t - 25) % 60;
                frame = t < 25 ? 0 : windup < 9 ? 1 + windup / 3 : windup < 54 ? 39 : windup < 57 ? 40 : 0;
                if (windup == 9 && t >= 25)
                {
                    Vector2 source = NPC.Center + Vector2.UnitX * (NPC.direction * 20);
                    SoundEngine.PlaySound(SoundID.Item1, source);
                    Shoot<FrostMine>(source, new Vector2(NPC.direction * 5, -16 + NPC.ai[2] * 4), 13, NPC.ai[2]);
                    if (Second && NPC.ai[2] == 0) Shoot<FrostMine>(source, new Vector2(NPC.direction * 5, 16), 13);
                }
                if (t > 200) Change(Teleport);
                break;
            case WalterShot:
                int volley = t / 30;
                frame = t < 10 ? 31 + t / 4 : t < 120 ? 33 : t < 124 ? 32 : 31;
                if (t >= 30 && t < 120)
                {
                    if (t % 30 < 4) frame = 35 - t % 30 / 2;
                    if (t % 30 == 0)
                    {
                        Face(player);
                        Sound("Item_Solaris_Break_2");
                        Vector2 aim = (player.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction);
                        Vector2 source = NPC.Center + Vector2.UnitX * (NPC.direction * 60);
                        for (int i = 0; i < volley + 2; i++)
                            Shoot<OneshotHolowave>(source, aim.RotatedBy(MathHelper.ToRadians((volley == 3 ? -40 : -30) + i * (volley == 1 ? 30 : 20))) * 7, 12);
                        Frost(6);
                    }
                }
                if (t > 128) Change(Teleport);
                break;
            case Jump:
                if (t < 55) frame = Math.Min(26, 23 + t / 4);
                if (t >= 55 && t < 355)
                {
                    int step = (t - 55) % 50;
                    frame = step < 3 ? 27 : step < 35 ? 28 : 29;
                    if (step == 0) SoundEngine.PlaySound(SoundID.Item39, NPC.position);
                    if (step >= 5 && step < 35)
                        NPC.velocity = Vector2.Lerp(NPC.velocity, (player.Center - new Vector2(0, 350) - NPC.Center) * .1f, .15f);
                    if (step == 35)
                    {
                        SoundEngine.PlaySound(SoundID.NPCHit11, NPC.position);
                        Shoot<OneshotBomb>(NPC.Center + new Vector2(0, 24), new Vector2(NPC.velocity.X * .5f, 9.5f), 14, player.Center.Y - 64);
                    }
                    if (step >= 35) NPC.velocity *= .9f;
                }
                if (t >= 355) NPC.velocity *= .9f;
                if (t >= 385) Change(Teleport);
                break;
            case Wave:
                frame = t < 50 ? 40 + Math.Min(t / 4, 3) : t < 55 ? 44 : t < 87 ? 45 : 40;
                if (t == 10) Sound("Sfx_FrostBoom");
                if (t == 55)
                {
                    SoundEngine.PlaySound(SoundID.Item62, NPC.position);
                    Shoot<SnowWave>(NPC.Center + new Vector2(NPC.direction * 80, 9), new Vector2(NPC.direction * (Second ? 10 : 6), 0), 13);
                }
                if (t > 90) Change(Teleport);
                break;
        }
    }
    private void Reticle(int tick, Vector2 target)
    {
        if (tick == 0)
        {
            SoundEngine.PlaySound(SoundID.Item20, NPC.position);
            Shoot<FrostMark>(target, Vector2.Zero, 0);
        }
        if (tick == 40) { frame = 38; SoundEngine.PlaySound(SoundID.Item41, NPC.position); Frost(4); }
        if (tick >= 44) frame = 36;
    }
    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        bool intro = State == Appear;
        string sheet = intro ? "OneShotSpawn" : "OneShot";
        int index = intro ? Math.Clamp(frame, 0, 16) : frame;
        var src = new Rectangle(index / 10 * 100, index % 10 * 84, 100, 84);
        Vector2 at = NPC.Center - screenPos + Vector2.UnitY * NPC.gfxOffY;
        SpriteEffects flip = NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        void Layer(string key, Vector2 pos, Color color, float scale = 1) => batch.Draw(Request<Texture2D>(Path + key).Value,
            pos, src, color, NPC.rotation, new Vector2(50, 42), NPC.scale * scale, flip, 0);
        if (State == Jump)
            for (int i = NPC.oldPos.Length - 1; i >= 0; i--)
                Layer(sheet, at + NPC.oldPos[i] - NPC.position, drawColor * (.33f * (1 - i / (float)NPC.oldPos.Length)));
        if (lostGlasses)
            Layer(sheet, at, new Color(40, 170, 255, 0) * .52f, 1.08f + .04f * MathF.Sin(Main.GlobalTimeWrappedHourly * 6));
        Layer(sheet, at, drawColor);
        if (!intro)
        {
            Layer("OneShot_Glow", at, Color.White);
            Layer("OneShotEye", at, Color.White);
        }
        if (!lostGlasses) Layer(sheet + "Glasses", at, Color.White);
        return false;
    }
}

public abstract class IceAttack : ModProjectile
{
    public override string Texture => OneShot.Path + "Projectiles/" + Name;
    protected void Init(int size, int life, int frames = 1)
    {
        Projectile.width = Projectile.height = size;
        Projectile.hostile = true;
        Projectile.coldDamage = true;
        Projectile.timeLeft = life;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Main.projFrames[Type] = frames;
    }
    public override Color? GetAlpha(Color lightColor) => Color.White * Projectile.Opacity;
    protected void Emit<T>(Vector2 pos, Vector2 velocity, int damage) where T : ModProjectile
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), pos, velocity, ProjectileType<T>(), damage, 1, Main.myPlayer);
    }
    protected void Chill(Player target)
    {
        if (Main.expertMode && Main.rand.NextBool()) target.AddBuff(BuffID.Frostburn, 60);
        if (Main.rand.NextBool()) target.AddBuff(BuffID.Chilled, 60);
    }
}
public sealed class FrostMark : IceAttack
{
    public override void SetDefaults() { Init(80, 50); Projectile.hostile = false; }
    public override void AI()
    {
        Projectile.rotation += .1f;
        Projectile.scale = 1 + Math.Max(0, Projectile.timeLeft - 40) / 20f;
        Projectile.Opacity = .3f + .7f * Math.Min(1, (50 - Projectile.timeLeft) / 20f);
    }
    public override void OnKill(int timeLeft) => Emit<FrostExplo>(Projectile.Center, Vector2.Zero, 14);
}
public sealed class FrostExplo : IceAttack
{
    public override void SetDefaults() => Init(80, 15, 5);
    public override void AI() { Projectile.frame = (15 - Projectile.timeLeft) / 3; Projectile.light = .9f; }
    public override void OnHitPlayer(Player target, Player.HurtInfo info) => Chill(target);
    public override void OnKill(int timeLeft) => SoundEngine.PlaySound(SoundID.Item50, Projectile.Center);
}
public sealed class FrostWave : IceAttack
{
    public override void SetDefaults() { Init(144, 15, 5); Projectile.scale = 1.25f; }
    public override void AI() { Projectile.frame = (15 - Projectile.timeLeft) / 3; Projectile.light = .9f; }
    public override void OnHitPlayer(Player target, Player.HurtInfo info) => Chill(target);
}
public sealed class OneshotBomb : IceAttack
{
    public override void SetDefaults() { Init(22, 150, 2); Projectile.penetrate = 1; }
    public override void AI()
    {
        Projectile.frame = Projectile.timeLeft / 4 % 2;
        Projectile.tileCollide = Projectile.Center.Y > Projectile.ai[0];
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
    }
    public override void OnKill(int timeLeft)
    {
        SoundEngine.PlaySound(SoundID.Item62, Projectile.Center);
        Emit<FrostWave>(Projectile.Center - Vector2.UnitY * 36, Vector2.Zero, 14);
    }
}
public sealed class FrostMine : IceAttack
{
    public override void SetDefaults() => Init(56, 300, 2);
    public override void AI()
    {
        float age = ++Projectile.localAI[0];
        if (Projectile.ai[0] > 0)
        {
            if (age == 1) Projectile.timeLeft = 250;
            if (age < 100) Projectile.velocity = Projectile.velocity.RotatedBy(.000875f * age * Projectile.direction) * 1.003f;
        }
        else
        {
            Projectile.velocity.Y += Projectile.ai[1] == 0 ? .5f : -.5f;
            if (Projectile.velocity.Y > 15) Projectile.ai[1] = 1;
            if (Projectile.velocity.Y < -15) Projectile.ai[1] = 0;
        }
        Projectile.rotation += age * .5f;
        if (age == 58) { Projectile.frame = 1; SoundEngine.PlaySound(SoundID.Item22, Projectile.Center); }
    }
}
public sealed class SnowWave : IceAttack
{
    public override void SetDefaults() => Init(70, 420, 6);
    public override void AI()
    {
        Projectile.velocity.Y -= .01f;
        Projectile.frame = (420 - Projectile.timeLeft) / 4 % 6;
        Projectile.spriteDirection = Projectile.direction;
        if (Projectile.timeLeft % 24 == 0) Emit<FrostSpark>(Projectile.Center, new Vector2(Main.rand.Next(-8, 8), -8), 13);
        if (!Main.dedServ) Dust.NewDust(Projectile.position, 70, 70, DustID.IceTorch);
    }
    public override void OnHitPlayer(Player target, Player.HurtInfo info) => Chill(target);
}
public sealed class FrostSpark : IceAttack
{
    public override void SetDefaults() => Init(28, 300);
    public override void AI() { Projectile.velocity.Y += .25f; Projectile.rotation += .2f; }
}
public sealed class OneshotHolowave : IceAttack
{
    public override void SetDefaults() { Init(20, 300, 10); Projectile.penetrate = 1; }
    public override void AI()
    {
        Projectile.frame = Math.Min(8, (300 - Projectile.timeLeft) / 2);
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.Opacity = Math.Min(1, Projectile.timeLeft / 20f);
        if (!Main.dedServ) Dust.NewDustPerfect(Projectile.Center, DustID.IceTorch, Vector2.Zero).noGravity = true;
    }
}

public sealed class BulletproofCoin : ModItem
{
    public override string Texture => OneShot.Path + "Drops/BulletproofCoin";
    public override void SetDefaults() { Item.width = Item.height = 32; Item.rare = ItemRarityID.Orange; }
}
[AutoloadEquip(EquipType.Head)]
public sealed class OneShotMask : ModItem
{
    public override string Texture => OneShot.Path + "Drops/OneShotMask";
    public override void SetStaticDefaults() => ArmorIDs.Head.Sets.DrawHatHair[Item.headSlot] = true;
    public override void SetDefaults() { Item.width = 20; Item.height = 24; Item.rare = ItemRarityID.Blue; Item.vanity = true; }
}
public sealed class OneShotBag : ModItem
{
    public override string Texture => OneShot.Path + "Drops/OneShotBag";
    public override void SetStaticDefaults()
    {
        ItemID.Sets.BossBag[Type] = ItemID.Sets.PreHardmodeLikeBossBag[Type] = true;
        Item.ResearchUnlockCount = 3;
    }
    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = Item.expert = true;
        Item.rare = ItemRarityID.Cyan;
    }
    public override bool CanRightClick() => true;
    public override void ModifyItemLoot(ItemLoot itemLoot)
    {
        itemLoot.Add(OneShot.Weapon());
        itemLoot.Add(ItemDropRule.NotScalingWithLuck(ItemType<OneShotMask>(), 6));
        itemLoot.Add(ItemDropRule.CoinsBasedOnNPCValue(NPCType<OneShot>()));
        if (Mod.TryFind<ModItem>("Starshroom", out var star)) itemLoot.Add(ItemDropRule.Common(star.Type));
    }
}

public sealed class Walter : ModItem
{
    public override string Texture => "Split/Content/Weapons/Magic/Walter/Walter";
    private int cooldown;
    private int Used => (cooldown + 39) / 40;
    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 26;
        Item.DefaultToMagicWeapon(ProjectileType<HoloclipBolt>(), 24, 18, true);
        Item.SetWeaponValues(21, 0, 12);
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(gold: 1, silver: 10);
        Item.mana = 8;
        Item.UseSound = new SoundStyle("Split/Assets/Sounds/Item_Walter") { Volume = .2f };
    }
    public override float UseSpeedMultiplier(Player player) => Used switch { 0 => .75f, 1 => 1, 2 => 1.5f, _ => 2 };
    public override void UpdateInventory(Player player)
    {
        if (cooldown <= 0 || player.ItemAnimationActive) return;
        if (--cooldown % 40 == 0 && player.whoAmI == Main.myPlayer) SoundEngine.PlaySound(SoundID.MaxMana, player.Center);
    }
    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        damage *= Used switch { 0 => 4, 3 => 1, _ => 2 };
        velocity = velocity.RotatedByRandom(.1f * Math.Max(0, Used - 1));
        Projectile.NewProjectile(source, position + velocity.SafeNormalize(Vector2.Zero) * 32, velocity, type, damage, knockback, player.whoAmI, (3 - Used) * .35f);
        cooldown = 120;
        return false;
    }
}
public sealed class HoloclipBolt : ModProjectile
{
    public override string Texture => "Split/Content/Weapons/Magic/Walter/HoloclipBoom";
    public override void SetStaticDefaults() => Main.projFrames[Type] = 5;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.timeLeft = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
    }
    public override void AI()
    {
        Projectile.scale = .5f + Projectile.ai[0];
        Projectile.rotation += .35f;
        Projectile.frame = 1 + Projectile.timeLeft / 4 % 3;
        Lighting.AddLight(Projectile.Center, 0, .4f, .85f);
        if (!Main.dedServ) Dust.NewDustPerfect(Projectile.Center, DustID.IceTorch, Vector2.Zero).noGravity = true;
    }
    public override Color? GetAlpha(Color lightColor) => Color.White;
}
public sealed class DeadMansSaw : ModItem
{
    public override string Texture => "Split/Content/Weapons/Magic/DeadMansSaw/DeadMansSaw";
    public override void SetDefaults()
    {
        Item.width = 14;
        Item.height = 24;
        Item.DefaultToMagicWeapon(ProjectileType<DeadMansSawBolt>(), 20, 24, false);
        Item.SetWeaponValues(18, 0, 5);
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(gold: 1, silver: 50);
        Item.UseSound = SoundID.Item1;
        Item.noUseGraphic = true;
        Item.mana = 4;
        Item.useStyle = ItemUseStyleID.Swing;
    }
}
public sealed class DeadMansSawBolt : ModProjectile
{
    public override string Texture => "Split/Content/Weapons/Magic/DeadMansSaw/DeadMansSaw";
    public override void SetDefaults()
    {
        Projectile.DamageType = DamageClass.Magic;
        Projectile.width = Projectile.height = 24;
        Projectile.friendly = Projectile.usesLocalNPCImmunity = Projectile.ignoreWater = true;
        Projectile.localNPCHitCooldown = 30;
        Projectile.timeLeft = 60;
        Projectile.penetrate = -1;
        Projectile.scale = .9f;
    }
    public override bool ShouldUpdatePosition() => Projectile.ai[0] == 0;
    public override bool? CanHitNPC(NPC target) => Projectile.ai[0] == 0 || Projectile.ai[0] == target.whoAmI + 1 ? null : false;
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Projectile.ai[0] == 0) return;
        modifiers.SourceDamage *= .25f;
        modifiers.DisableCrit();
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.ai[0] != 0) return;
        int count = 0;
        Projectile oldest = null;
        foreach (var saw in Main.ActiveProjectiles)
        {
            if (saw.type != Type || saw.owner != Projectile.owner || saw.ai[0] == 0) continue;
            if (oldest == null || saw.timeLeft < oldest.timeLeft) oldest = saw;
            count++;
        }
        if (count >= 3) oldest?.Kill();
        Projectile.ai[0] = target.whoAmI + 1;
        Projectile.velocity = (Projectile.Center - target.Center) * .5f;
        SoundEngine.PlaySound(SoundID.Item22, Projectile.Center);
        Projectile.timeLeft = 720;
        Projectile.tileCollide = false;
        Projectile.netUpdate = true;
    }
    public override void AI()
    {
        Projectile.rotation += .5f;
        if (Projectile.ai[0] == 0) return;
        var npc = Main.npc[(int)Projectile.ai[0] - 1];
        if (!npc.active || npc.friendly || npc.dontTakeDamage) { Projectile.Kill(); return; }
        Projectile.Center = npc.Center + Projectile.velocity;
    }
}

public sealed class RazorfrostStaff : ModItem
{
    internal const string Folder = "Split/Content/Weapons/Summon/Minions/RazorfrostStaff/";
    public override string Texture => Folder + Name;
    public override void SetDefaults()
    {
        Item.DamageType = DamageClass.Summon;
        Item.noMelee = true;
        Item.mana = 10;
        Item.useTime = Item.useAnimation = 26;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.UseSound = SoundID.Item44;
        Item.buffType = BuffType<RazorfrostBuff>();
        Item.shoot = ProjectileType<Razorfrost>();
        Item.shootSpeed = 10;
        Item.SetWeaponValues(7, 3, 0);
        Item.width = 26;
        Item.height = 28;
        Item.value = Item.buyPrice(gold: 3);
        Item.rare = ItemRarityID.Green;
    }
    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        player.AddBuff(Item.buffType, 2);
        for (int i = 0; i < 2; i++)
        {
            int id = player.SpawnMinionOnCursor(source, player.whoAmI, type, damage, knockback, Vector2.Zero, Vector2.Zero);
            if (id < Main.maxProjectiles) Main.projectile[id].originalDamage = Item.damage;
        }
        return false;
    }
}
public sealed class RazorfrostBuff : ModBuff
{
    public override string Texture => RazorfrostStaff.Folder + Name;
    public override void SetStaticDefaults() => Main.buffNoSave[Type] = Main.buffNoTimeDisplay[Type] = true;
    public override void Update(Player player, ref int buffIndex)
    {
        if (player.ownedProjectileCounts[ProjectileType<Razorfrost>()] > 0) player.buffTime[buffIndex] = 18000;
        else player.DelBuff(buffIndex--);
    }
}
public sealed class Razorfrost : ModProjectile
{
    public override string Texture => RazorfrostStaff.Folder + Name;
    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 3;
        ProjectileID.Sets.MinionSacrificable[Type] = ProjectileID.Sets.MinionTargettingFeature[Type] = true;
        ProjectileID.Sets.SummonTagDamageMultiplier[Type] = .5f;
    }
    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 26;
        Projectile.minionSlots = .5f;
        Projectile.minion = Projectile.ignoreWater = Projectile.usesLocalNPCImmunity = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.localNPCHitCooldown = 30;
        Projectile.extraUpdates = 1;
        Projectile.scale = .9f;
    }
    public override bool MinionContactDamage() => true;
    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead || !player.HasBuff<RazorfrostBuff>()) { Projectile.Kill(); return; }
        Projectile.timeLeft = 2;
        Projectile.rotation += .2f;
        Projectile.frame = Projectile.identity % 3;
        if (Projectile.Distance(player.Center) > 1600) Projectile.Center = player.Center;
        float range = 750;
        NPC target = null;
        if (player.HasMinionAttackTargetNPC)
        {
            var marked = Main.npc[player.MinionAttackTargetNPC];
            if (marked.CanBeChasedBy() && player.Distance(marked.Center) < 900) target = marked;
        }
        if (target == null)
        {
            foreach (var npc in Main.ActiveNPCs)
            {
                float distance = player.Distance(npc.Center);
                if (distance >= range || !npc.CanBeChasedBy() || !Projectile.CanHitWithOwnBody(npc)) continue;
                target = npc;
                range = distance;
            }
        }
        Projectile.friendly = target != null;
        float angle = ++Projectile.ai[0] * .035f + Projectile.minionPos * 2.4f;
        Vector2 goal = target == null ? player.Center + new Vector2(0, -40) + angle.ToRotationVector2() * 46
            : target.Center + angle.ToRotationVector2() * 22;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, ((goal - Projectile.Center) * .25f).Length() < 10 ?
            (goal - Projectile.Center) * .25f : Projectile.DirectionTo(goal) * 10, .19f);
    }
}

public sealed class Sparky : ModItem
{
    internal const string Folder = "Split/Content/Weapons/Summon/Whips/Sparky/";
    public override string Texture => Folder + Name;
    public override bool MeleePrefix() => true;
    public override void SetDefaults()
    {
        Item.DefaultToWhip(ProjectileType<SparkyProjectile>(), 15, 2.2f, 2, 25);
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(gold: 6);
    }
}
public sealed class ZapTagDebuff : ModBuff
{
    public override string Texture => Sparky.Folder + Name;
    public override void SetStaticDefaults() => BuffID.Sets.IsATagBuff[Type] = Main.debuff[Type] = true;
}
public sealed class SparkyProjectile : ModProjectile
{
    public override string Texture => Sparky.Folder + Name;
    public override void SetStaticDefaults() => ProjectileID.Sets.IsAWhip[Type] = true;
    public override void SetDefaults()
    {
        Projectile.DefaultToWhip();
        Projectile.WhipSettings.Segments = 12;
        Projectile.WhipSettings.RangeMultiplier = 2;
        Projectile.localNPCHitCooldown = 4;
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Projectile.damage = (int)(Projectile.damage * .55f);
        target.AddBuff(BuffType<ZapTagDebuff>(), 90);
        Main.player[Projectile.owner].MinionAttackTargetNPC = target.whoAmI;
    }
    public override bool PreDraw(ref Color lightColor)
    {
        var points = new List<Vector2>(16);
        Projectile.FillWhipControlPoints(Projectile, points);
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector2 pos = points[i] - Main.screenPosition;
            Vector2 delta = points[i + 1] - points[i];
            float r = delta.ToRotation();
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, pos, null, new Color(255, 222, 100), r,
                Vector2.Zero, new Vector2(delta.Length() + 1, 2), SpriteEffects.None);
            if (i != 0 && i != points.Count - 2) continue;
            var rect = new Rectangle(0, i == 0 ? 0 : 52, 26, 26);
            Main.EntitySpriteDraw(TextureAssets.Projectile[Type].Value, pos, rect, lightColor, r - MathHelper.PiOver2, new Vector2(13, 8), 1, SpriteEffects.None);
            Main.EntitySpriteDraw(Request<Texture2D>(Texture + "_Glow").Value, pos, rect, Color.White, r - MathHelper.PiOver2, new Vector2(13, 8), 1, SpriteEffects.None);
        }
        return false;
    }
}
public sealed class SparkyZap : ModProjectile
{
    public override string Texture => Sparky.Folder + Name;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.timeLeft = 8;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanHitNPC(NPC target) => target.whoAmI == (int)Projectile.ai[0] ? null : false;
    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 delta = Projectile.velocity;
        Main.EntitySpriteDraw(TextureAssets.Projectile[Type].Value, Projectile.Center - Main.screenPosition, null,
            Color.White * (Projectile.timeLeft / 8f), delta.ToRotation(), new Vector2(0, 16), new Vector2(delta.Length() / 128f, 1), SpriteEffects.None);
        return false;
    }
}
public sealed class OneShotWeaponPlayer : ModPlayer
{
    private int manaDelay;
    public override void PostUpdate() { if (manaDelay > 0) manaDelay--; }
    public override void OnHitNPCWithProj(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Player.whoAmI != Main.myPlayer) return;
        if (projectile.CountsAsClass(DamageClass.Magic) && manaDelay == 0 && projectile.type != ProjectileType<DeadMansSawBolt>() &&
            Player.ownedProjectileCounts[ProjectileType<DeadMansSawBolt>()] > 0 && Player.HasItem(ItemType<DeadMansSaw>()))
        {
            foreach (var saw in Main.ActiveProjectiles)
            {
                if (saw.type != ProjectileType<DeadMansSawBolt>() || saw.owner != Player.whoAmI || saw.ai[0] != target.whoAmI + 1) continue;
                int recovery = Math.Min(5, Player.statManaMax2 - Player.statMana);
                if (recovery > 0) { Player.statMana += recovery; Player.ManaEffect(recovery); }
                Player.GetModPlayer<ManaOverloadPlayer>().Charge(5);
                manaDelay = 38;
                break;
            }
        }
        if (!(projectile.minion || projectile.sentry || ProjectileID.Sets.MinionShot[projectile.type]) || !target.HasBuff<ZapTagDebuff>()) return;
        target.RequestBuffRemoval(BuffType<ZapTagDebuff>());
        NPC current = target;
        for (int hop = 0; hop < 2; hop++)
        {
            float range = 320;
            NPC next = null;
            foreach (var npc in Main.ActiveNPCs)
            {
                if (npc == target || npc == current || !npc.CanBeChasedBy()) continue;
                float distance = npc.Distance(current.Center);
                if (distance < range) { range = distance; next = npc; }
            }
            if (next == null) break;
            Projectile.NewProjectile(projectile.GetSource_FromThis(), next.Center, current.Center - next.Center,
                ProjectileType<SparkyZap>(), 9, 0, Player.whoAmI, next.whoAmI);
            current = next;
        }
    }
}


