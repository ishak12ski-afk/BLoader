// Desktop catalog for the item, NPC and buff sections of Bunny's CheatBridge.
// See BUNNY-LOADER-NOTICE.md for attribution and licensing.
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace BlpcMenu;

internal static class Catalog
{
    private const int Items = 1, Npcs = 2, Buffs = 3;

    private static int Count(int tab) => tab switch
    {
        Items => ItemLoader.ItemCount,
        Npcs => NPCLoader.NPCCount,
        Buffs => BuffLoader.BuffCount,
        _ => 0
    };

    private static string Key(int tab, int id) => tab switch
    {
        Items => ContentSamples.ItemPersistentIdsByNetIds.GetValueOrDefault(id),
        Npcs => ContentSamples.NpcPersistentIdsByNetIds.GetValueOrDefault(id),
        Buffs => BuffLoader.GetBuff(id)?.FullName ?? BuffID.Search.GetName(id),
        _ => string.Empty
    } ?? string.Empty;

    internal static string Name(int tab, int id)
    {
        if (id <= 0 || id >= Count(tab))
            return string.Empty;
        return tab switch
        {
            Items => Lang.GetItemNameValue(id),
            Npcs => Lang.GetNPCNameValue(id),
            Buffs => Lang.GetBuffName(id),
            _ => string.Empty
        };
    }

    private static bool Available(int tab, int id)
    {
        if (id <= 0 || id >= Count(tab))
            return false;
        if (tab == Items)
            return ContentSamples.ItemsByType.TryGetValue(id, out var item) && !item.IsAir
                && item.maxStack > 0 && item.ModItem?.Mod.Name != "ModLoader";
        if (tab == Buffs)
            return BuffLoader.GetBuff(id)?.Mod.Name != "ModLoader";

        // A segment depends on a parent and AI data which manual spawning cannot supply.
        if (!ContentSamples.NpcsByNetId.TryGetValue(id, out var npc) || npc.realLife >= 0
            || npc.ModNPC?.Mod.Name == "ModLoader" || id == NPCID.TargetDummy
            || (NPCID.Sets.NPCBestiaryDrawOffset.TryGetValue(id, out var draw) && draw.Hide))
            return false;
        string key = npc.ModNPC?.Name ?? Key(Npcs, id);
        return !key.Contains("Body", StringComparison.OrdinalIgnoreCase)
            && !key.Contains("Tail", StringComparison.OrdinalIgnoreCase)
            && !key.Contains("Segment", StringComparison.OrdinalIgnoreCase)
            && key is not ("SkeletronHand" or "WallofFleshEye" or "MoonLordHand" or "MoonLordHead"
                or "PrimeCannon" or "PrimeSaw" or "PrimeVice" or "PrimeLaser" or "GolemFistLeft"
                or "GolemFistRight" or "GolemHead" or "GolemHeadFree" or "PlanterasHook" or "PlanterasTentacle");
    }

    internal static List<int> Find(int tab, string query, bool modOnly)
    {
        int start = !modOnly ? 1 : tab switch
        {
            Items => ItemID.Count,
            Npcs => NPCID.Count,
            Buffs => BuffID.Count,
            _ => 1
        };
        int end = Count(tab);
        query = (query ?? string.Empty).Trim();
        var result = new List<int>();
        if (int.TryParse(query.TrimStart('#'), out int number))
        {
            if (number >= start && Available(tab, number))
                result.Add(number);
            return result;
        }
        string internalQuery = query.Replace(" ", string.Empty);
        for (int id = start; id < end; ++id)
        {
            if (!Available(tab, id))
                continue;
            string label = Name(tab, id);
            if (!string.IsNullOrWhiteSpace(label) && (query.Length == 0
                || label.Contains(query, StringComparison.OrdinalIgnoreCase)
                || Key(tab, id).Contains(internalQuery, StringComparison.OrdinalIgnoreCase)))
                result.Add(id);
        }
        return result;
    }

    internal static string Give(int tab, int id, int amount)
    {
        if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer)
            return "Доступно только в одиночном мире";
        var player = Main.LocalPlayer;
        if (!player.active || player.dead || player.ghost)
            return "Дождись возрождения персонажа";
        if (!Available(tab, id) || amount <= 0)
            return "Выбери доступный объект и количество";
        string label = Name(tab, id);
        if (tab == Items)
        {
            int stack = Math.Min(amount, ContentSamples.ItemsByType[id].maxStack);
            player.QuickSpawnItem(player.GetSource_GiftOrReward(), id, stack);
            return $"Выдано ×{stack}  {label}";
        }
        if (tab == Buffs)
        {
            int minutes = Math.Min(amount, 60);
            player.AddBuff(id, minutes * 60 * 60);
            return player.HasBuff(id) ? $"{label} · {minutes} мин" : "Эффект не применился";
        }

        NPC sample = ContentSamples.NpcsByNetId[id];
        bool unique = sample.boss || sample.townNPC || NPCID.Sets.ShouldBeCountedAsBoss[id];
        if (unique && NPC.AnyNPCs(id))
            return "Этот NPC уже в мире";
        int wanted = unique ? 1 : Math.Min(amount, 50);
        int spawned = 0;
        var source = player.GetSource_GiftOrReward();
        // Alternate sides, checking the whole hitbox and leaving space around the player.
        for (int i = 0; i < 80 && spawned < wanted; ++i)
        {
            int side = (i % 2 == 0 ? 1 : -1) * player.direction;
            int x = (int)player.Center.X + side * (144 + sample.width / 2 + i / 2 % 8 * 48);
            int y = (int)player.Bottom.Y - i / 16 * 64;
            int left = x - sample.width / 2;
            int top = y - sample.height;
            if (!WorldGen.InWorld(left / 16, top / 16, 10)
                || !WorldGen.InWorld((left + sample.width) / 16, y / 16, 10)
                || Collision.SolidCollision(new Vector2(left, top), sample.width, sample.height))
                continue;
            int slot = NPC.NewNPC(source, x, y, id);
            if ((uint)slot >= Main.maxNPCs)
                break;
            ++spawned;
        }
        return spawned == 0 ? "Нет места для NPC рядом" : $"Призвано ×{spawned}  {label}";
    }

    internal static void DrawIcon(int tab, int id, Rectangle area)
    {
        if (Main.dedServ || id <= 0 || id >= Count(tab) || area.Width <= 0 || area.Height <= 0)
            return;
        var assets = tab switch
        {
            Items => TextureAssets.Item,
            Npcs => TextureAssets.Npc,
            _ => TextureAssets.Buff
        };
        if (assets == null || id >= assets.Length)
            return;
        if (tab == Items && id < ItemID.Count)
            Main.instance.LoadItem(id);
        if (tab == Npcs && id < NPCID.Count)
            Main.instance.LoadNPC(id);
        if (assets[id]?.IsLoaded != true)
            return;
        Texture2D texture = assets[id].Value;
        if (texture == null || texture.IsDisposed)
            return;
        Rectangle frame = texture.Bounds;
        if (tab == Items && Main.itemAnimations[id] != null)
            frame = Main.itemAnimations[id].GetFrame(texture);
        if (tab == Npcs)
            frame.Height /= Math.Max(1, Main.npcFrameCount[id]);
        if (frame.Width <= 0 || frame.Height <= 0)
            return;
        float scale = Math.Min((float)area.Width / frame.Width, (float)area.Height / frame.Height);
        Main.spriteBatch.Draw(texture, area.Center.ToVector2(), frame, Color.White, 0f,
            new Vector2(frame.Width, frame.Height) * 0.5f, scale, SpriteEffects.None, 0f);
    }
}
