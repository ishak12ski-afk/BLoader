using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Split.Content.Materials;

namespace Split;

public sealed class ManaOverloadPlayer : ModPlayer
{
    internal float Bonus;
    internal bool Crystal, NewMoon;
    private int oldMana, timer;
    private float overflow, visual;
    private bool charged;
    private int Cap => Math.Max(1, Player.statManaMax2 / 2);

    public override void ResetEffects()
    {
        NewMoon = false;
        Bonus = Crystal ? .1f : 0;
        if (oldMana != Player.statMana) timer = 0;
        oldMana = Player.statMana;
    }
    public override void SaveData(TagCompound tag) { if (Crystal) tag["usedOverloadingCrystal"] = true; }
    public override void LoadData(TagCompound tag) => Crystal = tag.ContainsKey("usedOverloadingCrystal");
    public override void OnEnterWorld() => (overflow,visual,timer,charged) = (0,0,0,false);
    public override void UpdateDead() => (overflow,visual,timer,charged) = (0,0,0,false);
    internal void Charge(int amount)
    {
        if (charged || amount <= 0 || Player.whoAmI != Main.myPlayer || Main.netMode != NetmodeID.SinglePlayer) return;
        timer = 0;
        overflow = Math.Min(Cap, overflow + amount * (1 + Bonus));
        charged = overflow >= Cap;
        var sound = new SoundStyle(charged ? "Split/Assets/Sounds/ManaOverload" : "Split/Assets/Sounds/ManaOverflow");
        SoundEngine.PlaySound(sound with { Volume = .55f }, Player.Center);
        CombatText.NewText(Player.Hitbox, new Color(128, 217, 255), $"{(int)overflow}/{Cap}");
    }
    public override void PostUpdateEquips()
    {
        if (Player.whoAmI != Main.myPlayer || Main.netMode != NetmodeID.SinglePlayer) return;
        if (overflow > 0 && ++timer > 600) overflow = Math.Max(0, overflow - 1);
        if (charged && Player.statMana < Player.statManaMax2)
        {
            int amount = Math.Min(Player.statManaMax2 - Player.statMana, (int)overflow);
            overflow -= amount;
            Player.statMana += amount;
        }
        if (overflow < 1) { overflow = 0; charged = false; }
        visual = MathHelper.Lerp(visual, overflow, .15f);
    }
    internal void Draw()
    {
        if (visual < .15f || Main.playerInventory || Main.mapFullscreen) return;
        var star = ModContent.Request<Texture2D>("Split/Assets/Textures/Icons/ManaOverloadStar").Value;
        int count = Math.Min(20, (Cap + 19) / 20);
        var pos = new Vector2(Main.screenWidth / Main.UIScale - 57, 117);
        for (int i = 0; i < count; i++)
        {
            float fill = MathHelper.Clamp(visual / Cap * count - i, 0f, 1f);
            if (fill <= 0) break;
            Main.spriteBatch.Draw(star, pos + new Vector2(0, i * 18), null,
                (charged ? Color.White : Color.LightSkyBlue) * (.35f + .65f * fill), 0, star.Size()/2, .36f, SpriteEffects.None, 0f);
        }
    }
}

public sealed class OverloadDisplay : ModSystem
{
    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (!Main.gameMenu && Main.netMode == NetmodeID.SinglePlayer)
            Main.LocalPlayer.GetModPlayer<ManaOverloadPlayer>().Draw();
    }
}

public sealed class ManaPickup : GlobalItem
{
    public override bool OnPickup(Item item, Player player)
    {
        var state = player.GetModPlayer<ManaOverloadPlayer>();
        if (item.type == ItemID.Star && state.NewMoon) state.Charge(20);
        return true;
    }
}

public sealed class DiscourteosNewMoon : ModItem
{
    public override string Texture => "Split/Content/Accessories/Magic/DiscourteosNewMoon";
    public override LocalizedText Tooltip => base.Tooltip.WithFormatArgs("5%", 20);
    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.accessory = true;
        Item.rare = 1;
        Item.value = Item.sellPrice(silver: 66);
    }
    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        var state = player.GetModPlayer<ManaOverloadPlayer>();
        state.NewMoon = true;
        state.Bonus += .05f;
    }
}

public sealed class OverloadingCrystal : ModItem
{
    public override string Texture => "Split/Content/Consumables/OverloadingCrystal";
    public override void SetStaticDefaults() => ItemID.Sets.ShimmerTransformToItem[ModContent.ItemType<GlassBlossom>()] = Type;
    public override void SetDefaults()
    {
        Item.width = 38;
        Item.height = 32;
        Item.rare = 3;
        Item.useAnimation = Item.useTime = 20;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.consumable = true;
        Item.UseSound = SoundID.Item4;
    }
    public override bool CanUseItem(Player player) => !player.GetModPlayer<ManaOverloadPlayer>().Crystal;
    public override bool? UseItem(Player player)
    {
        player.GetModPlayer<ManaOverloadPlayer>().Crystal = true;
        return true;
    }
}
