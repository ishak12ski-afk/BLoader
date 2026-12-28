using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Items;
using Terraria.GameContent.UI.ResourceSets;
using Terraria.ModLoader;

namespace BunnyLoader.Interop;

// A Bunny struct receiver arrives as a managed reference to its desktop object.
// The converter accepts extra mobile options only when their defaults are known.
public static partial class DesktopEntities
{
    public static Item ItemNew(int type, ItemVariant variant)
    {
        var item = new Item();
        ItemSetDefaults(ref item, type, variant);
        return item;
    }

    public static void ItemSetDefaults(ref Item item, int type, ItemVariant variant) =>
        item.SetDefaults(type, noMatCheck: false, variant: variant);
    public static void ItemTurnToAir(ref Item item) => item.TurnToAir();

    public static void NPCSetDefaults(ref NPC npc, int type) => npc.SetDefaults(type);
    public static bool NPCCanBeChasedBy(ref NPC npc, GameObject attacker, bool ignoreDontTakeDamage) =>
        npc.CanBeChasedBy(attacker.ManagedValue, ignoreDontTakeDamage);
    public static void NPCSetBossBar(ref NPC npc, ModBossBar bar) => npc.BossBar = bar;

    public static void PlayerAddBuff(ref Player player, int type, int duration, bool quiet) =>
        player.AddBuff(type, duration, quiet);
    public static void PlayerQuickSpawnItem(ref Player player, IEntitySource source, int type, int stack) =>
        player.QuickSpawnItem(source, type, stack);
    public static void PlayerQuickSpawnItem(ref Player player, IEntitySource source, Item item) =>
        player.QuickSpawnClonedItem(source, item, item.stack);
    public static void PlayerSetTalkNPC(ref Player player, int npcIndex) => player.SetTalkNPC(npcIndex);
    public static void PlayerCloseSign(ref Player player, bool option) => player.CloseSign();
    public static int PlayerFindItem(ref Player player, int type, GameArray<Item> items) =>
        player.FindItem(type, (Item[])((IGameObject)items).ManagedValue);
    public static Vector2 PlayerRotatedRelativePoint(ref Player player, Vector2 pos, bool reverse,
        bool addGfxOffY, int option) => player.RotatedRelativePoint(pos, reverse, addGfxOffY);

    public static void MainNewText(string text, Color color, bool option) => Main.NewText(text, color);
    public static void MainNewText(string text, byte red, byte green, byte blue, bool option) =>
        Main.NewText(text, red, green, blue);
    public static void MainEntitySpriteDraw(Texture2D texture, Vector2 position, Rectangle source,
        Color color, float rotation, Vector2 origin, Vector2 scale, SpriteEffects effects, float layer) =>
        Main.EntitySpriteDraw(texture, position, source, color, rotation, origin, scale, effects, layer);
    public static void MainEntitySpriteDraw(Texture2D texture, Vector2 position, Rectangle source,
        Color color, float rotation, Vector2 origin, float scale, SpriteEffects effects, float layer) =>
        Main.EntitySpriteDraw(texture, position, source, color, rotation, origin, scale, effects, layer);
    public static void MainPrepareDrawnEntityDrawing(ref Main main, Entity entity, int shader) =>
        main.PrepareDrawnEntityDrawing(entity, shader, null);
    public static IPlayerResourcesDisplaySet MainActivePlayerResourcesSet() => Main.ResourceSetsManager?.ActiveSet;

    // Terraria's desktop iterators are ref structs. Bunny exposes lazy IEnumerable<T>.
    public static IEnumerable<Item> MainActiveItems()
    {
        var items = Main.item;
        for (int i = 0; i < Main.maxItems && i < items.Length; i++)
            if (items[i] is { active: true, type: not 0 }) yield return items[i];
    }

    public static IEnumerable<Player> MainActivePlayers()
    {
        var players = Main.player;
        for (int i = 0; i < Main.maxPlayers && i < players.Length; i++)
            if (players[i] is { active: true }) yield return players[i];
    }

    public static IEnumerable<NPC> MainActiveNPCs()
    {
        var npcs = Main.npc;
        for (int i = 0; i < Main.maxNPCs && i < npcs.Length; i++)
            if (npcs[i] is { active: true }) yield return npcs[i];
    }

    public static IEnumerable<Projectile> MainActiveProjectiles()
    {
        var shots = Main.projectile;
        for (int i = 0; i < Main.maxProjectiles && i < shots.Length; i++)
            if (shots[i] is { active: true }) yield return shots[i];
    }

    public static void ProjectileExplodeTiles(ref Projectile projectile, Vector2 center, int radius,
        int minX, int maxX, int minY, int maxY, bool walls, bool option) =>
        projectile.ExplodeTiles(center, radius, minX, maxX, minY, maxY, walls);

    // Method groups passed as delegates also need actual managed methods.
    public static bool Is<T>(GameObject obj) where T : class => obj.ManagedValue is T;
    public static T From<T>(GameObject obj) where T : class => (T)obj.ManagedValue;
}

public static partial class DesktopEntities
{
    public static double MainCalculateDamagePlayersTake(int damage, int defense) =>
        System.Math.Max(1d, damage - defense * (Main.masterMode ? 1d : Main.expertMode ? .75d : .5d));
    public static void MainDoUpdate_WhilePaused() => BunnyMovement.UpdatePaused();
    public static void PlayerRefreshDoubleJumps(ref Player player) => player.RefreshExtraJumps();
    public static void PlayerCancelAllJumpVisualEffects(ref Player player, bool option) => player.StopExtraJumpInProgress();
    public static DrawData ProjectileGetDefaultDrawData(ref Projectile shot, Player player, Color light) =>
        BunnyMovement.DefaultDraw(shot, light, player);
}
