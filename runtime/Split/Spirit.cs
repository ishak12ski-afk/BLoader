// tModLoader implementation of the Spirit encounter from Split 1.3.8 (Split Team / Mantovani).
// Asset names, frame order, phase thresholds and attack timings follow the packaged mod.
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using static Terraria.ModLoader.ModContent;
using static Split.Content.Bosses.TheSpirit.SpiritArt;

namespace Split.Content.Bosses.TheSpirit;

internal static class SpiritArt
{
    public const string Art = "Split/Content/Bosses/TheSpirit/";
    public const string Weapons = "Split/Content/Weapons/";
    public const string Dialogue = "Mods.Split.NPCs.TheSpirit.";
    public static SoundStyle Sound(string name) => new SoundStyle("Split/Assets/Sounds/Spirit_" + name);
    public static void Say(string line)
    {
        string key = Dialogue + "Dialogues." + line;
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(key), Color.Violet);
        else if (Main.netMode == NetmodeID.SinglePlayer)
            Main.NewText(Language.GetTextValue(key), Color.Violet);
    }
    public static void Burst(Vector2 pos, int kind, int count)
    {
        if (Main.dedServ) return;
        for (int i = 0; i < count; i++)
            Dust.NewDustPerfect(pos, kind, Main.rand.NextVector2Circular(6, 6), 80, default, 1.45f).noGravity = true;
    }
    public static void DrawSpirit(SpriteBatch batch, NPC npc, int index, Vector2 screen, Color tint, bool glow)
    {
        // Nine columns of ten frames. The cape is animated independently.
        if (npc.IsABestiaryIconDummy) index = 40 + (int)(Main.GlobalTimeWrappedHourly * 8) % 4;
        var rect = new Rectangle(index / 10 * 220, index % 10 * 160, 220, 160);
        var cape = new Rectangle(0, (int)(Main.GlobalTimeWrappedHourly * 12) % 5 * 160, 220, 160);
        Vector2 center = npc.Center - screen, origin = new(110, 80);
        float opacity = npc.IsABestiaryIconDummy ? 1 : npc.Opacity;
        var body = TextureAssets.Npc[npc.type].Value;
        var hair = Request<Texture2D>(Art + "TheSpiritHair").Value;
        var cloth = Request<Texture2D>(Art + "TheSpiritCape").Value;
        var light = Request<Texture2D>(Art + "TheSpirit_Glow").Value;
        void Draw(Texture2D tex, Rectangle src, Vector2 at, Color color) =>
            batch.Draw(tex, at, src, color * opacity, npc.rotation, origin, npc.scale, SpriteEffects.None, 0);
        if (!npc.IsABestiaryIconDummy && glow)
        {
            Color aura = new(238, 130, 238, 0);
            for (int i = 1; i < npc.oldPos.Length; i += 2)
                if (npc.oldPos[i] != Vector2.Zero)
                    Draw(body, rect, npc.oldPos[i] + npc.Size * .5f - screen,
                        aura * ((1f - i / (float)npc.oldPos.Length) * Math.Min(npc.velocity.Length() / 6f, 1f)));
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = center + (i * MathHelper.PiOver2).ToRotationVector2() * 4;
                Draw(cloth, cape, p, aura * .25f);
                Draw(body, rect, p, aura * .25f);
            }
        }
        Draw(cloth, cape, center, tint);
        Draw(body, rect, center, tint);
        Draw(hair, rect, center, Color.SkyBlue * .5f);
        Draw(light, rect, center, Color.White);
    }
}

public sealed class SpiritWorld : ModSystem
{
    internal static bool Downed;
    public override void ClearWorld() => Downed = false;
    public override void SaveWorldData(TagCompound tag) { if (Downed) tag["downedSpirit"] = true; }
    public override void LoadWorldData(TagCompound tag) => Downed = tag.ContainsKey("downedSpirit");
}

// The mobile vendor Twilight Walker isn't in this desktop subset.
public sealed class SpiritShop : GlobalNPC
{
    public override void ModifyShop(NPCShop shop)
    {
        if (shop.NpcType == NPCID.Merchant)
            shop.Add(new Item(ItemType<ShadowLocket>()) { shopCustomPrice = Item.buyPrice(gold: 1) }, Condition.TimeNight);
    }
}

public sealed class ShadowLocket : ModItem
{
    public override string Texture => Art + "Drops/ShadowLocket";
    public override void SetStaticDefaults() => ItemID.Sets.SortingPriorityBossSpawns[Type] = 4;
    public override void SetDefaults()
    {
        Item.width = 24; Item.height = 16;
        Item.rare = ItemRarityID.Green;
        Item.useTime = Item.useAnimation = 45;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.UseSound = SoundID.Item108;
    }
    public override bool CanUseItem(Player player) => !Main.dayTime && !NPC.AnyNPCs(NPCType<TheSpirit>());
    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(Sound("Call") with { Volume = .8f });
            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                Say("Call");
                NPC.NewNPC(player.GetSource_ItemUse(Item), (int)player.Center.X, (int)player.Center.Y - 700,
                    NPCType<TheSpirit>(), Target: player.whoAmI);
            }
            else NetMessage.SendData(MessageID.SpawnBossUseLicenseStartEvent, number: player.whoAmI, number2: NPCType<TheSpirit>());
        }
        return true;
    }
}

[AutoloadBossHead]
public sealed class TheSpirit : ModNPC
{
    enum Attack { Appear, Float, Slash, Orb, Sneeze, Heal, Leave }
    Attack State => (Attack)(int)NPC.ai[0];
    ref float Timer => ref NPC.ai[1];
    int Phase => (int)NPC.ai[2];
    int frame;
    bool Server => Main.netMode != NetmodeID.MultiplayerClient;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 10;
        NPCID.Sets.TrailingMode[Type] = 1;
        NPCID.Sets.TrailCacheLength[Type] = 10;
        NPCID.Sets.MPAllowedEnemies[Type] = true;
        NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers
        {
            CustomTexturePath = "Split/Data/TheSpiritPortrait", Position = new Vector2(12, 26), PortraitPositionYOverride = 12
        };
    }
    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Times.NightTime);
        entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.Split.Bestiary.Bosses.Spirit"));
    }
    public override void SetDefaults()
    {
        NPC.width = 50; NPC.height = 90; NPC.lifeMax = 2400;
        NPC.damage = 24; NPC.defense = 13;
        NPC.value = Item.buyPrice(gold: 3, silver: 33);
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.noGravity = NPC.noTileCollide = NPC.dontTakeDamage = NPC.netAlways = NPC.boss = true;
        NPC.Opacity = 0;
        NPC.HitSound = SoundID.NPCHit11;
        NPC.DeathSound = new SoundStyle("Split/Assets/Sounds/Menace_Magic");
        if (!Main.dedServ) Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Spirit");
    }
    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)(NPC.lifeMax * .625f * balance);
        NPC.damage = (int)(NPC.damage * .6f);
    }
    public override void BossHeadSlot(ref int index)
    {
        if (State == Attack.Appear && Timer < 400) index = -1;
    }
    public override bool PreDraw(SpriteBatch batch, Vector2 screen, Color drawColor)
    {
        DrawSpirit(batch, NPC, frame, screen, drawColor, Phase > 0);
        return false;
    }
    void Change(Attack attack)
    {
        NPC.ai[0] = (int)attack;
        Timer = 0;
        if (Server) NPC.netUpdate = true;
    }
    void Transition(int next)
    {
        NPC.ai[2] = next;
        NPC.velocity = Vector2.Zero;
        Say("Treat_" + (next + 1));
        SoundEngine.PlaySound(Sound("TransmitterExplode") with { Pitch = .6f }, NPC.Center);
        Burst(NPC.Center, 27, 32);
        if (Server)
            foreach (Projectile p in Main.ActiveProjectiles)
                if (p.type == ProjectileType<SpiritMagicSphere>()) { p.ai[1] = -1; p.Kill(); }
        Change(Attack.Float);
    }
    public override void AI()
    {
        if (!NPC.HasValidTarget || NPC.Distance(Main.player[NPC.target].Center) > 3000) NPC.TargetClosest(false);
        if (State != Attack.Leave && (Main.dayTime || !NPC.HasValidTarget || NPC.Distance(Main.player[NPC.target].Center) > 3000))
        {
            if (Main.dayTime) Say("Escape");
            Change(Attack.Leave);
        }
        if (State == Attack.Leave)
        {
            NPC.dontTakeDamage = true; NPC.damage = 0;
            NPC.velocity.Y -= .5f;
            NPC.Opacity *= .8f;
            NPC.EncourageDespawn(20);
            return;
        }
        NPC.timeLeft = 900;
        var player = Main.player[NPC.target];
        NPC.rotation = NPC.velocity.X * .005f;
        NPC.dontTakeDamage = false;
        if (Phase == 0 && NPC.life < NPC.lifeMax * .5f) Transition(1);
        else if (Phase == 1 && NPC.life < NPC.lifeMax * .25f) Transition(2);
        int t = (int)Timer++;
        int offset = Phase > 0 ? 40 : 0;
        switch (State)
        {
            case Attack.Appear:
                NPC.damage = 0;
                NPC.dontTakeDamage = t < 410;
                NPC.Opacity = Utils.GetLerpValue(340, 410, t, true);
                if (t <= 400) NPC.Center = player.Center - Vector2.UnitY * 300;
                if (t == 410)
                {
                    SoundEngine.PlaySound(Sound("Appears"), NPC.Center);
                    Burst(NPC.Center, 27, 30);
                }
                frame = t / 9 % 4;
                if (t >= 480) { NPC.damage = NPC.defDamage; Say("Treat_1"); Change(Attack.Float); }
                break;
            case Attack.Float:
                int pause = Phase == 1 ? 300 : 60;
                NPC.dontTakeDamage = Phase == 1 && t < pause;
                NPC.velocity = Vector2.Lerp(NPC.velocity, (player.Center - Vector2.UnitY * 300 - NPC.Center) * .05f, .1f);
                if (t <= pause) frame = (Phase == 1 ? 84 : offset) + t / 9 % 4;
                else if (t < pause + 60) frame = offset + 4 + (t - pause) * 8 / 60;
                else Change(Attack.Slash);
                break;
            case Attack.Slash:
                Slash(player, t, offset);
                break;
            default:
                Orb(t, offset);
                break;
        }
    }
    void Slash(Player player, int t, int offset)
    {
        if (t <= 60)
        {
            frame = offset + 12 + t / 9 % 4;
            NPC.velocity = Vector2.Lerp(NPC.velocity, (player.Center - Vector2.UnitY * 250 - NPC.Center) * .1f, .16f);
            return;
        }
        if (t < 90)
        {
            frame = offset + 16 + 4 * (t - 60) / 30;
            NPC.velocity *= .95f;
            return;
        }
        int interval = 41 - Phase * 8, count = 5 + Phase * 2;
        int slash = (t - 90) / interval + 1, tick = (t - 90) % interval;
        if (slash > count)
        {
            if (Server)
            {
                bool heal = Phase > 0 && !NPC.AnyNPCs(NPCType<TheSpiritAnchor>());
                Change((Attack)((int)Attack.Orb + Main.rand.Next(heal ? 3 : 2)));
            }
            return;
        }
        float side = slash % 2 == 1 ? 1 : -1;
        Vector2 target = player.Center + new Vector2(-100 * side, -300);
        NPC.velocity = Vector2.Lerp(NPC.velocity, (target - NPC.Center) * .1f, .08f);
        frame = offset + (slash == count ? 19 : (side > 0 ? 7 : 25) + Math.Min(2, tick / 8));
        if (tick != 0) return;
        NPC.velocity.X += side * 10;
        SoundEngine.PlaySound(slash == count ? SoundID.Item66 : side > 0 ? SoundID.Item67 : SoundID.Item68, NPC.Center);
        if (!Server) return;
        if (slash == count)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center + new Vector2(48, -16),
                NPC.velocity + new Vector2(Main.rand.Next(5, 7), -Main.rand.Next(2, 5)), ProjectileType<SpiritScissors>(), 14, .5f, Main.myPlayer);
        else
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center,
                (player.Center + Main.rand.NextVector2Square(-16, 20) - NPC.Center).SafeNormalize(Vector2.UnitY),
                ProjectileType<BladewavePro>(), 10, .5f, Main.myPlayer);
    }
    void Orb(int t, int offset)
    {
        NPC.velocity *= .5f;
        frame = offset + (t <= 10 ? 20 : t <= 20 ? 21 : 22);
        Vector2 position = NPC.Center - Vector2.UnitY * 100;
        if (t == 21)
        {
            SoundEngine.PlaySound(Sound("Charge"), NPC.Center);
            if (Server)
            {
                if (State == Attack.Heal)
                    NPC.NewNPC(NPC.GetSource_FromAI(), (int)position.X, (int)position.Y, NPCType<TheSpiritAnchor>());
                else
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), position, Vector2.Zero, ProjectileType<SpiritMagicSphere>(),
                        11, .5f, Main.myPlayer, Main.rand.Next(3), State == Attack.Sneeze ? 1 : 0);
            }
        }
        if (State == Attack.Heal)
        {
            if (t == 40) SoundEngine.PlaySound(Sound("Heart"), NPC.Center);
            if (t > 80) frame = offset + (t > 90 ? 24 : 23);
            if (t > 100) Change(Attack.Slash);
        }
        else if (State == Attack.Sneeze)
        {
            if (t is 50 or 80 or 100)
                SoundEngine.PlaySound(Sound("Sneeze_" + (t == 50 ? 1 : t == 80 ? 2 : 3)) with { Pitch = -.44f }, NPC.Center);
            if (t is >= 45 and < 65 or >= 75 and < 95 or >= 100 and <= 120)
                frame = offset + (t is >= 50 and < 60 or >= 80 and < 90 or >= 105 ? 31 : 30);
            if (t == 120) Burst(NPC.Center, 197, 8);
            if (t > 120) frame = offset + 32 + t / 9 % 2;
            if (t > 220) Change(Attack.Slash);
        }
        else if (t > 200) Change(Attack.Slash);
    }
    public override void BossLoot(ref int potionType) => potionType = ItemID.StrangeBrew;
    internal static IItemDropRule Weapon() => ItemDropRule.OneFromOptions(1, ItemType<Messenger>(), ItemType<ShadowScepter>(), ItemType<EccentricScissors>());
    public override void ModifyNPCLoot(NPCLoot loot)
    {
        var normal = new LeadingConditionRule(new Conditions.NotExpert());
        normal.OnSuccess(ItemDropRule.Common(ItemType<TheSpiritMask>(), 6));
        normal.OnSuccess(ItemDropRule.Common(ItemType<SkullHeart>()));
        normal.OnSuccess(Weapon());
        loot.Add(normal);
        loot.Add(ItemDropRule.BossBag(ItemType<TheSpiritBag>()));
    }
    public override void OnKill()
    {
        NPC.SetEventFlagCleared(ref SpiritWorld.Downed, -1);
        if (Server) NPC.NewNPC(NPC.GetSource_Death(), (int)NPC.Center.X, (int)NPC.Center.Y, NPCType<TheSpiritFrend>());
    }
}

public sealed class TheSpiritFrend : ModNPC
{
    public override string Texture => Art + "TheSpirit";
    public override LocalizedText DisplayName => Language.GetText(Dialogue + "DisplayName");
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 10;
        NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true };
    }
    public override void SetDefaults()
    {
        NPC.width = 50; NPC.height = 90; NPC.lifeMax = 1000;
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.friendly = NPC.noGravity = NPC.noTileCollide = NPC.dontTakeDamage = true;
    }
    public override void AI()
    {
        int t = (int)NPC.ai[0]++;
        NPC.velocity.Y = MathF.Sin(t / 20f) * .6f;
        if (t == 185)
        {
            SoundEngine.PlaySound(Sound("Gasp"), NPC.Center);
            Burst(NPC.Center, 27, 35);
        }
        if (t > 900 && !Main.dayTime)
        {
            foreach (Player p in Main.ActivePlayers)
                if (p.talkNPC == NPC.whoAmI) return;
        }
        if (t > 900 || Main.dayTime)
        {
            NPC.Opacity = Math.Max(0, NPC.Opacity - .025f);
            NPC.velocity.Y = -3;
            NPC.EncourageDespawn(35);
        }
    }
    public override bool PreDraw(SpriteBatch batch, Vector2 screen, Color tint)
    {
        int t = (int)NPC.ai[0];
        DrawSpirit(batch, NPC, t < 100 ? 80 : t < 185 ? 81 + t / 5 % 2 : 84 + t / 8 % 4, screen, tint, false);
        return false;
    }
    public override bool CanChat() => NPC.ai[0] > 185;
    public override string GetChat() => Language.GetTextValue(Dialogue + "DefeatDialogues.Start");
    public override void SetChatButtons(ref string button, ref string button2) => button = Language.GetTextValue(Dialogue + "DefeatDialogues.StartConfirm");
    public override void OnChatButtonClicked(bool firstButton, ref string shopName) =>
        Main.npcChatText = Language.GetTextValue(Dialogue + "DefeatDialogues.Talk." + Main.rand.Next(5));
}

public sealed class TheSpiritAnchor : ModNPC
{
    public override void SetStaticDefaults() => NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true };
    public override void SetDefaults()
    {
        NPC.width = NPC.height = 36;
        NPC.damage = 30; NPC.defense = 16; NPC.lifeMax = 300;
        NPC.knockBackResist = .2f;
        NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.aiStyle = -1; NPC.npcSlots = 0;
        NPC.HitSound = SoundID.NPCHit53; NPC.DeathSound = SoundID.NPCDeath56;
    }
    public override void AI()
    {
        int id = NPC.FindFirstNPC(NPCType<TheSpirit>());
        if (id < 0 || Main.dayTime)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) NPC.StrikeInstantKill();
            return;
        }
        NPC.TargetClosest(false);
        if (NPC.ai[0]++ > 60 && NPC.HasValidTarget)
            NPC.velocity = (Main.player[NPC.target].Center - Vector2.UnitY * 90 - NPC.Center) * new Vector2(.001f, .01f);
        NPC.ai[2] = MathHelper.Lerp(NPC.ai[2], (float)NPC.life / NPC.lifeMax, .05f);
        NPC.scale = 1f + .09f * MathF.Sin(NPC.ai[0] / 8f);
        Lighting.AddLight(NPC.Center, .8f, .2f, .3f);
        NPC boss = Main.npc[id];
        if (NPC.Distance(boss.Center) > 200 + 200 * NPC.ai[2]) return;
        if (!Main.dedServ && Main.rand.NextBool(2))
            Dust.NewDustPerfect(Vector2.Lerp(NPC.Center, boss.Center, Main.rand.NextFloat()), 112, NPC.DirectionTo(boss.Center) * 3).noGravity = true;
        if (Main.netMode != NetmodeID.MultiplayerClient && boss.life < boss.lifeMax && boss.life > 0)
        {
            boss.life++;
            if (NPC.ai[0] % 20 == 0) boss.netUpdate = true;
        }
    }
}

public sealed class BladewavePro : ModProjectile
{
    public override string Texture => Art + "Projectiles/BladewavePro";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 72;
        Projectile.hostile = true; Projectile.tileCollide = false;
        Projectile.penetrate = -1; Projectile.timeLeft = 180;
        Projectile.alpha = 255;
    }
    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        Projectile.alpha = Math.Max(0, Projectile.alpha - 5);
        if (Projectile.ai[0] is > 20 and < 30) Projectile.velocity *= 1.5f;
        if (Projectile.ai[0]++ == 21) SoundEngine.PlaySound(Sound("BladeWave"), Projectile.Center);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D shine = Request<Texture2D>(Texture + "_Shine").Value;
        Main.EntitySpriteDraw(shine, Projectile.Center - Main.screenPosition, null,
            new Color(230, 105, 250, 0) * .5f, Projectile.rotation, shine.Size() * .5f, .75f, SpriteEffects.None);
        lightColor = Color.White;
        return true;
    }
}

public sealed class SpiritScissors : ModProjectile
{
    public override string Texture => Art + "Projectiles/SpiritScissors";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 44;
        Projectile.hostile = true; Projectile.tileCollide = false;
        Projectile.timeLeft = 240; Projectile.penetrate = -1;
        Projectile.aiStyle = 2; AIType = 21; Projectile.scale = 1.3f;
    }
    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (Main.expertMode || Main.rand.NextBool()) target.AddBuff(BuffID.BrokenArmor, 600);
    }
}

public sealed class SpiritMagicSphere : ModProjectile
{
    public override string Texture => Art + "Projectiles/SpiritFireSphere";
    bool Fragile => Projectile.ai[1] == 1;
    int Kind => (int)Projectile.ai[0];
    int Age => (int)Projectile.ai[2];
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 72;
        Projectile.hostile = true; Projectile.tileCollide = false;
        Projectile.penetrate = -1; Projectile.timeLeft = 200;
        Projectile.ignoreWater = true; Projectile.light = .7f;
    }
    public override bool? CanDamage() => Fragile && Age > 102;
    public override void AI()
    {
        if (!Fragile && Age == 0) Projectile.timeLeft = 180;
        Projectile.ai[2]++;
        Projectile.scale += .004f;
        Projectile.rotation -= .09f;
        Projectile.Opacity = Math.Min(1, Math.Min(Age, Projectile.timeLeft) / 20f);
        if (Fragile)
        {
            if (Age == 102)
            {
                int id = Player.FindClosest(Projectile.position, Projectile.width, Projectile.height);
                Projectile.velocity = (Main.player[id].Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 15;
            }
            if (Age >= 102) { Projectile.tileCollide = true; Projectile.velocity.Y += .2f; }
        }
        else if (Age % 38 == 0)
        {
            SoundEngine.PlaySound(Sound("SphereShoot"), Projectile.Center);
            Burst(Projectile.Center, 27, 8);
            if (Main.netMode == NetmodeID.MultiplayerClient) return;
            int count = Main.expertMode ? 12 : 8;
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = Vector2.UnitY.RotatedBy((i + (Age / 38 % 2) * .5f) * MathHelper.TwoPi / count);
                Shoot(Projectile.Center + dir * 32, dir * 6);
            }
        }
    }
    void Shoot(Vector2 position, Vector2 velocity)
    {
        int type = Kind == 0 ? ProjectileType<SpiritFire>() : Kind == 1 ? ProjectileType<SpiritIce>() : ProjectileType<SpiritKnife>();
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), position, velocity, type, Kind == 2 ? 9 : 8, 1, Main.myPlayer, Fragile ? 1 : 0);
    }
    public override void OnKill(int timeLeft)
    {
        if (!Fragile) return;
        SoundEngine.PlaySound(SoundID.Item62, Projectile.Center);
        Burst(Projectile.Center, 27, 25);
        if (Main.netMode != NetmodeID.MultiplayerClient && NPC.AnyNPCs(NPCType<TheSpirit>()))
            for (int i = 0; i < 13; i++)
                Shoot(Projectile.Center, (-Vector2.UnitY).RotatedBy((i / 13f - .5f) * MathHelper.Pi) * Main.rand.NextFloat(5, 13));
    }
    public override bool PreDraw(ref Color lightColor)
    {
        string name = Kind == 0 ? "SpiritFire" : Kind == 1 ? "SpiritIce" : "SpiritKnife";
        Texture2D tex = Request<Texture2D>(Art + "Projectiles/" + name + "Sphere").Value;
        Vector2 p = Projectile.Center - Main.screenPosition;
        Main.EntitySpriteDraw(tex, p, null, new Color(140, 90, 200, 0) * Projectile.Opacity, -Projectile.rotation,
            tex.Size() * .5f, Projectile.scale * 1.6f, SpriteEffects.None);
        Main.EntitySpriteDraw(tex, p, null, Color.White * Projectile.Opacity, Projectile.rotation,
            tex.Size() * .5f, Projectile.scale, SpriteEffects.None);
        return false;
    }
}

public abstract class SpiritShot : ModProjectile
{
    public override string Texture => Art + "Projectiles/" + Name;
    protected abstract int Debuff { get; }
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = this is SpiritKnife ? 26 : 18;
        Projectile.timeLeft = this is SpiritKnife ? 180 : 300;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
    }
    public override bool? CanDamage() => this is not SpiritKnife || Projectile.timeLeft > 40;
    public override void AI()
    {
        if (Projectile.ai[0] == 1)
        {
            if (Projectile.ai[1]++ == 0) Projectile.timeLeft = 240;
            if (Projectile.ai[1] > 5)
            {
                Projectile.velocity.Y = Math.Min(16, Projectile.velocity.Y + .35f);
                Projectile.velocity.X *= .98f;
            }
        }
        else if (this is SpiritKnife)
        {
            Projectile.velocity = Projectile.velocity.RotatedBy(.02);
            if (Projectile.timeLeft <= 40) Projectile.Opacity = Projectile.timeLeft / 40f;
        }
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        if (this is SpiritFire) Projectile.frame = Projectile.frameCounter++ / 4 % 6;
        if (!Main.dedServ && Main.rand.NextBool(2))
            Dust.NewDustPerfect(Projectile.Center, this is SpiritFire ? 6 : this is SpiritIce ? 132 : 27, -Projectile.velocity * .2f).noGravity = true;
    }
    public override Color? GetAlpha(Color lightColor) => Color.White * Projectile.Opacity;
    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (Main.expertMode || Main.rand.NextBool(3)) target.AddBuff(Debuff, 240);
    }
}
public sealed class SpiritIce : SpiritShot { protected override int Debuff => BuffID.Frostburn; }
public sealed class SpiritKnife : SpiritShot { protected override int Debuff => BuffID.Bleeding; }
public sealed class SpiritFire : SpiritShot
{
    protected override int Debuff => BuffID.OnFire;
    public override void SetStaticDefaults() => Main.projFrames[Type] = 6;
}

[AutoloadEquip(EquipType.Head)]
public sealed class TheSpiritMask : ModItem
{
    public override string Texture => Art + "Drops/TheSpiritMask";
    public override void SetDefaults()
    {
        Item.width = 20; Item.height = 24; Item.rare = ItemRarityID.Blue; Item.vanity = true;
    }
}

public sealed class TheSpiritBag : ModItem
{
    public override string Texture => Art + "Drops/TheSpiritBag";
    public override void SetStaticDefaults()
    {
        ItemID.Sets.BossBag[Type] = ItemID.Sets.PreHardmodeLikeBossBag[Type] = true;
        Item.ResearchUnlockCount = 3;
    }
    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = Item.expert = true; Item.rare = ItemRarityID.Cyan;
    }
    public override bool CanRightClick() => true;
    public override void ModifyItemLoot(ItemLoot loot)
    {
        loot.Add(TheSpirit.Weapon());
        loot.Add(ItemDropRule.NotScalingWithLuck(ItemType<TheSpiritMask>(), 6));
        loot.Add(ItemDropRule.Common(ItemType<SkullHeart>()));
        loot.Add(ItemDropRule.Common(ItemType<RedPatch>()));
        loot.Add(ItemDropRule.CoinsBasedOnNPCValue(NPCType<TheSpirit>()));
    }
}

public sealed class SkullHeart : ModItem
{
    public override string Texture => "Split/Content/Materials/SkullHeart";
    public override void SetDefaults()
    {
        Item.width = 30; Item.height = 24; Item.value = 12500; Item.rare = ItemRarityID.Blue;
    }
}

public sealed class RedPatch : ModItem
{
    public override string Texture => "Split/Content/Accessories/Damage/RedPatch";
    public override void SetDefaults()
    {
        Item.width = Item.height = 26; Item.value = Item.sellPrice(silver: 60);
        Item.rare = ItemRarityID.Cyan; Item.expert = Item.accessory = true;
    }
    public override void UpdateAccessory(Player player, bool hideVisual) => player.GetModPlayer<SpiritPlayer>().Patch = true;
}

public sealed class SpiritPlayer : ModPlayer
{
    internal bool Patch;
    internal int MarkCooldown, MagicCombo, MagicWindow, Parry, ParryCooldown, Swing, SwingWindow;
    int manaCooldown;
    public override void ResetEffects() => Patch = false;
    public override void PostUpdate()
    {
        if (MarkCooldown > 0) MarkCooldown--;
        if (manaCooldown > 0) manaCooldown--;
        if (MagicWindow > 0 && --MagicWindow == 0) MagicCombo = 0;
        if (Parry > 0) Parry--;
        if (ParryCooldown > 0) ParryCooldown--;
        if (SwingWindow > 0 && --SwingWindow == 0) Swing = 0;
    }
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Patch && target.life == target.lifeMax) modifiers.FinalDamage *= 2f;
        if (target.HasBuff(BuffType<MarkedDebuff>()) && !modifiers.DamageType.CountsAsClass(DamageClass.Summon))
            modifiers.FlatBonusDamage += 4;
    }
    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Player.whoAmI != Main.myPlayer || manaCooldown > 0 || !proj.CountsAsClass(DamageClass.Magic)
            || !Player.HasBuff(BuffType<ShadowScepterBuff>())) return;
        Player.statMana = Math.Min(Player.statManaMax2, Player.statMana + 10);
        Player.ManaEffect(10);
        manaCooldown = 60;
        Burst(target.Center, 27, 10);
    }
    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (Parry == 0 || Player.HeldItem.type != ItemType<EccentricScissors>()) return false;
        Parry = 0;
        Player.AddBuff(BuffType<EccentricBuff>(), 240);
        Player.immune = true; Player.immuneTime = 30;
        Burst(Player.Center, 27, 26);
        SoundEngine.PlaySound(SoundID.Item37, Player.Center);
        return true;
    }
}

public sealed class Messenger : ModItem
{
    public override string Texture => Weapons + "Ranged/Messenger/Messenger";
    public override void SetDefaults()
    {
        Item.damage = 13; Item.knockBack = 2f;
        Item.useAnimation = Item.useTime = 36; Item.shootSpeed = 14;
        Item.width = 50; Item.height = 18;
        Item.DamageType = DamageClass.Ranged;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.shoot = ProjectileID.WoodenArrowFriendly; Item.useAmmo = AmmoID.Arrow;
        Item.UseSound = SoundID.Item5;
        Item.value = Item.sellPrice(silver: 80); Item.rare = ItemRarityID.Orange;
        Item.noMelee = Item.autoReuse = true;
    }
    public override bool AltFunctionUse(Player player) => player.GetModPlayer<SpiritPlayer>().MarkCooldown == 0;
    public override Vector2? HoldoutOffset() => new Vector2(-6, 0);
    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
    {
        if (player.altFunctionUse != 2) return;
        type = ProjectileType<MarkedArrow>();
        player.GetModPlayer<SpiritPlayer>().MarkCooldown = 300;
    }
}

public sealed class MarkedArrow : ModProjectile
{
    public override string Texture => Weapons + "Ranged/Messenger/MarkedArrow";
    public override void SetDefaults()
    {
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.width = Projectile.height = 14;
        Projectile.timeLeft = 120; Projectile.aiStyle = 1;
        AIType = ProjectileID.WoodenArrowFriendly;
        Projectile.arrow = Projectile.friendly = true;
    }
    public override void AI() => Dust.NewDustPerfect(Projectile.Center, 214, Projectile.velocity * -.1f).noGravity = true;
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => target.AddBuff(BuffType<MarkedDebuff>(), hit.Crit ? 1200 : 600);
}
public sealed class MarkedDebuff : ModBuff
{
    public override string Texture => Weapons + "Ranged/Messenger/MarkedDebuff";
    public override void SetStaticDefaults() => Main.debuff[Type] = true;
    public override void Update(NPC npc, ref int buffIndex)
    {
        if (Main.rand.NextBool(3)) Dust.NewDust(npc.position, npc.width, npc.height, 214);
    }
}

public sealed class ShadowScepter : ModItem
{
    public override string Texture => Weapons + "Magic/ShadowScepter/ShadowScepter";
    public override void SetDefaults()
    {
        Item.damage = 21; Item.DamageType = DamageClass.Magic;
        Item.width = Item.height = 40; Item.useTime = Item.useAnimation = 31;
        Item.mana = 10; Item.useStyle = ItemUseStyleID.Swing;
        Item.shoot = ProjectileType<ShadowSpellshot>(); Item.shootSpeed = 20;
        Item.noMelee = Item.autoReuse = true;
        Item.knockBack = 4.5f; Item.value = 12500; Item.rare = ItemRarityID.Blue;
        Item.UseSound = SoundID.Item20; Item.crit = 2;
    }
    public override bool AltFunctionUse(Player player) => true;
    public override bool CanUseItem(Player player) => player.ownedProjectileCounts[ProjectileType<ShadowScepterTotem>()] == 0;
    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2) mult = 0;
        else if (player.GetModPlayer<SpiritPlayer>().MagicCombo >= 2) mult *= .2f;
    }
    public override float UseSpeedMultiplier(Player player) => player.altFunctionUse == 2 ? 3f : player.GetModPlayer<SpiritPlayer>().MagicCombo >= 2 ? 5f : 1f;
    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            Projectile.NewProjectile(source, player.Bottom - Vector2.UnitY * 22, Vector2.Zero, ProjectileType<ShadowScepterTotem>(), 0, 0, player.whoAmI);
            return false;
        }
        var stats = player.GetModPlayer<SpiritPlayer>();
        if (stats.MagicCombo >= 2) damage /= 2;
        velocity = velocity.RotatedByRandom(stats.MagicCombo > 2 ? .2 : .1);
        Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI);
        stats.MagicCombo = (stats.MagicCombo + 1) % 6;
        stats.MagicWindow = player.itemAnimationMax + 5;
        return false;
    }
}
public sealed class ShadowSpellshot : ModProjectile
{
    public override string Texture => Weapons + "Magic/ShadowScepter/ShadowSpellshot";
    public override void SetStaticDefaults() => Main.projFrames[Type] = 6;
    public override void SetDefaults()
    {
        Projectile.DamageType = DamageClass.Magic;
        Projectile.width = Projectile.height = 18;
        Projectile.timeLeft = 90; Projectile.friendly = true;
    }
    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        Projectile.frame = Projectile.frameCounter++ / 2 % 6;
        Projectile.scale = Math.Min(1, .5f + Projectile.timeLeft / 120f);
        Dust.NewDustPerfect(Projectile.Center, 27, -Projectile.velocity * .2f).noGravity = true;
    }
    public override void OnKill(int timeLeft) => Burst(Projectile.Center, 27, 12);
}
public sealed class ShadowScepterTotem : ModProjectile
{
    public override string Texture => Weapons + "Magic/ShadowScepter/ShadowScepter";
    public override void SetDefaults()
    {
        Projectile.width = 16; Projectile.height = 44;
        Projectile.timeLeft = 1200;
        Projectile.tileCollide = false; Projectile.friendly = true;
    }
    public override bool? CanDamage() => false;
    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || (Projectile.timeLeft < 1160 && owner.HeldItem.type == ItemType<ShadowScepter>()
            && owner.Distance(Projectile.Center) < 52)) { Projectile.Kill(); return; }
        Projectile.rotation = -MathHelper.PiOver4;
        if (Main.dedServ) return;
        Player p = Main.LocalPlayer;
        if (p.Distance(Projectile.Center) < 256 && (p == owner || !owner.hostile || (p.team != 0 && p.team == owner.team)))
            p.AddBuff(BuffType<ShadowScepterBuff>(), 5);
        Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2CircularEdge(256, 256), 27, -Vector2.UnitY).noGravity = true;
        Lighting.AddLight(Projectile.Center, .4f, .12f, .65f);
    }
}
public sealed class ShadowScepterBuff : ModBuff
{
    public override string Texture => Weapons + "Magic/ShadowScepter/ShadowScepterBuff";
    public override void SetStaticDefaults() => Main.buffNoTimeDisplay[Type] = true;
    public override void Update(Player player, ref int buffIndex) => player.manaRegen += 20;
}

public sealed class EccentricScissors : ModItem
{
    public override string Texture => Weapons + "HeavyMelee/EccentricScissors/EccentricScissors";
    public override void SetDefaults()
    {
        Item.damage = 30; Item.DamageType = DamageClass.Melee;
        Item.useTime = Item.useAnimation = 27;
        Item.knockBack = 4; Item.width = Item.height = 18;
        Item.rare = ItemRarityID.Blue; Item.value = Item.buyPrice(gold: 3, silver: 20);
        Item.defense = 2; Item.crit = 18;
        Item.noMelee = Item.noUseGraphic = Item.autoReuse = true;
        Item.useStyle = ItemUseStyleID.Shoot; Item.UseSound = SoundID.Item1;
        Item.shoot = ProjectileType<EccentricScissorsBlade>(); Item.shootSpeed = 1;
    }
    public override bool CanUseItem(Player player) => player.ownedProjectileCounts[Item.shoot] == 0;
    public override bool AltFunctionUse(Player player) => player.GetModPlayer<SpiritPlayer>().ParryCooldown == 0;
    public override float UseSpeedMultiplier(Player player) => player.altFunctionUse == 2 ? .5f : player.HasBuff(BuffType<EccentricBuff>()) ? 2 : 1;
    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        var stats = player.GetModPlayer<SpiritPlayer>();
        int swing = stats.Swing;
        if (player.altFunctionUse == 2)
        {
            stats.Parry = 20; stats.ParryCooldown = 180; swing = -1;
        }
        else
        {
            int buff = player.FindBuffIndex(BuffType<EccentricBuff>());
            if (buff >= 0)
            {
                swing = 2;
                if ((player.buffTime[buff] -= 60) <= 0) player.DelBuff(buff);
            }
            stats.Swing = (swing + 1) % 3;
            stats.SwingWindow = player.itemAnimationMax + 15;
        }
        Projectile.NewProjectile(source, player.Center, velocity.SafeNormalize(Vector2.UnitX * player.direction), type,
            swing == 2 ? damage * 3 / 2 : damage, knockback, player.whoAmI, swing, player.itemAnimationMax);
        return false;
    }
}
public sealed class EccentricBuff : ModBuff
{
    public override string Texture => Weapons + "HeavyMelee/EccentricScissors/EccentricBuff";
}
public sealed class EccentricScissorsBlade : ModProjectile
{
    public override string Texture => Weapons + "HeavyMelee/EccentricScissors/EccentricScissorsBlade";
    int Swing => (int)Projectile.ai[0];
    float Progress => Projectile.ai[2] / Math.Max(1f, Projectile.ai[1]);
    public override void SetDefaults()
    {
        Projectile.friendly = true; Projectile.tileCollide = false; Projectile.penetrate = -1;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.width = Projectile.height = 26;
        Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Swing >= 0 && (Swing != 2 || Progress is > .4f and < .6f);
    public override void AI()
    {
        Player p = Main.player[Projectile.owner];
        if (!p.active || p.dead || ++Projectile.ai[2] > Projectile.ai[1]) { Projectile.Kill(); return; }
        p.heldProj = Projectile.whoAmI;
        int dir = Projectile.velocity.X < 0 ? -1 : 1;
        p.ChangeDir(dir);
        float angle = Projectile.velocity.ToRotation();
        if (Swing is 0 or 1) angle += (Swing == 0 ? 1 : -1) * dir * MathHelper.Lerp(-1.55f, 1.55f, 1 - MathF.Pow(1 - Progress, 4));
        Projectile.rotation = angle + MathHelper.PiOver4;
        Projectile.scale = Swing == 2 ? 1.7f : 1.3f;
        Projectile.Center = p.MountedCenter + angle.ToRotationVector2() * (Swing == 2 ? 50 + 80 * MathF.Sin(Progress * MathHelper.Pi) : 55);
        if (Swing == 2) Dust.NewDustPerfect(Projectile.Center, 27, Vector2.Zero).noGravity = true;
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 start = Main.player[Projectile.owner].MountedCenter;
        Vector2 end = start + (Projectile.rotation - MathHelper.PiOver4).ToRotationVector2() * (Swing == 2 ? 200 : 100);
        float dist = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 24, ref dist);
    }
}
