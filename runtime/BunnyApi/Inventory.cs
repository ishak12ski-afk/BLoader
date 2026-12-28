using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terraria
{
    // The converter currently accepts only unreserved drops.
    public enum NewItemOwnership
    {
        None = 0,
        ReserveForLocalPlayer = 1,
        GrabDelayForLocalPlayer = 2,
        GrabDelayForAllPlayers = 3
    }
}

namespace Terraria.GameContent
{
    public readonly record struct PlayerNPCHitSource
    {
        public readonly int ItemType;
        public readonly int ProjType;
        public readonly string Other;

        public PlayerNPCHitSource(int itemType, int projType, string other) =>
            (ItemType, ProjType, Other) = (itemType, projType, other);
        public static PlayerNPCHitSource FromItem(int type) => new(type, 0, null);
        public static PlayerNPCHitSource FromProjectile(int type) => new(0, type, null);
        public static PlayerNPCHitSource FromOther(string other) => new(0, 0, other);
        public string Name => ItemType > 0 ? Lang.GetItemNameValue(ItemType) :
            ProjType > 0 ? Lang.GetProjectileName(ProjType).Value : Other;

        internal DamageClass DamageType =>
            ItemType > 0 && ContentSamples.ItemsByType.TryGetValue(ItemType, out var item) ? item.DamageType :
            ProjType > 0 && ContentSamples.ProjectilesByType.TryGetValue(ProjType, out var proj) ? proj.DamageType : null;
    }
}

namespace BunnyLoader.Interop
{
    public readonly struct NewItemModifier
    {
        private readonly Action<Item> modify;
        public NewItemModifier(Action<Item> modify) => this.modify = modify;
        public bool IsNull => modify == null;
        public void Invoke(Item item) => (modify ?? throw new NullReferenceException(nameof(NewItemModifier)))(item);
    }

    public static partial class DesktopEntities
    {
        // A chest slot is a value on mobile. A move followed by TurnToAir on
        // the old slot must leave the destination item and mod data intact.
        public static Item ReadChestSlot(ref Item slot) => slot?.Clone() ?? new Item();
        public static void WriteChestSlot(ref Item slot, Item value) => slot = value?.Clone() ?? new Item();
        public static short ReadChestType(ref Item slot) => unchecked((short)(slot?.type ?? 0));
        public static short ReadChestStack(ref Item slot) => unchecked((short)(slot?.stack ?? 0));
        public static void WriteChestType(ref Item slot, short type) => (slot ??= new Item()).type = type;
        public static void WriteChestStack(ref Item slot, short stack) => (slot ??= new Item()).stack = stack;

        private sealed class ChestAddress
        {
            internal readonly int Index;
            internal ChestAddress(int index) => Index = index;
        }

        private static readonly ConditionalWeakTable<Chest, ChestAddress> chestIndices = new();

        public static Chest ChestNew(int index, int x, int y, bool bank, int size)
        {
            if (size != Chest.maxItems) throw new ArgumentOutOfRangeException(nameof(size));
            if (!bank && ((uint)index >= Main.chest.Length || Main.chest[index] != null))
                throw new ArgumentOutOfRangeException(nameof(index));
            var chest = new Chest(bank) { x = x, y = y };
            for (int i = 0; i < chest.item.Length; i++) chest.item[i] ??= new Item();
            if (!bank) chestIndices.Add(chest, new ChestAddress(index));
            return chest;
        }

        public static void ChestAssign(Chest chest)
        {
            ArgumentNullException.ThrowIfNull(chest);
            // An existing chest is already the live object in Main.chest.
            if (Array.IndexOf(Main.chest, chest) >= 0) return;
            if (!chestIndices.TryGetValue(chest, out var address) || (uint)address.Index >= Main.chest.Length ||
                Main.chest[address.Index] != null) throw new InvalidOperationException("No free chest slot for this chest");
            Main.chest[address.Index] = chest;
        }

        public static void ChestSetupShop(ref Chest chest, int type)
        {
            if (type < NPCID.Count) {
                chest.SetupShop(type);
                return;
            }
            string name = NPCShopDatabase.GetShopName(type);
            int index = Main.LocalPlayer.talkNPC;
            var npc = (uint)index < Main.maxNPCs ? Main.npc[index] : null;
            chest.SetupShop(name, npc?.type == type ? npc : null);
        }

        public static int ItemNewItem(IEntitySource source, Rectangle rectangle, int type, int stack,
            int prefix, NewItemOwnership ownership) => ItemNewItem(source,
                new Vector2(rectangle.X + rectangle.Width / 2f, rectangle.Y + rectangle.Height / 2f),
                type, stack, prefix, ownership, null, default, false);

        public static int ItemNewItem(IEntitySource source, Vector2 center, int type, int stack, int prefix,
            NewItemOwnership ownership, Vector2? velocity, NewItemModifier modifier, bool noBroadcast)
        {
            if (ownership != NewItemOwnership.None) throw new ArgumentOutOfRangeException(nameof(ownership));
            bool customize = velocity.HasValue || !modifier.IsNull;
            int index = Item.NewItem(source, center, type, stack, noBroadcast || customize, prefix);
            if (customize && (uint)index < Main.maxItems && Main.item[index] is { active: true } item) {
                if (velocity.HasValue) item.velocity = velocity.Value;
                if (!modifier.IsNull) modifier.Invoke(item);
                if (!noBroadcast && Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncItem, number: index);
            }
            return index;
        }

        public static void ItemDefaultToMusicBox(ref Item item, int tileID) => item.DefaultToMusicBox(tileID, 0);

        public static int PopupTextNewText(PopupTextContext context, Item item, Vector2 position, int stack,
            bool noStack, bool longText)
        {
            int index = PopupText.NewText(context, item, stack, noStack, longText);
            if ((uint)index < Main.popupText.Length && Main.popupText[index] is {} popup) popup.position = position;
            return index;
        }

        public static void PlayerApplyDamageToNPC(ref Player player, NPC npc, int damage, float knockback,
            int direction, bool crit, PlayerNPCHitSource source) =>
            player.ApplyDamageToNPC(npc, damage, knockback, direction, crit, source.DamageType);

        public static int NPCStrikeNPC(ref NPC npc, int damage, float knockback, int direction, bool crit,
            bool fromNet, int owner)
        {
            var hit = npc.CalculateHitInfo(damage, direction, crit, knockback);
            bool explicitOwner = (uint)owner < Main.maxPlayers;
            if (explicitOwner) npc.PlayerInteraction(owner);
            return npc.StrikeNPC(hit, fromNet, explicitOwner);
        }

        public static void ProjectileFillWhipControlPoints(Projectile projectile, List<Vector2> points,
            Player owner, bool collisionPoints, int frameOffset) => Projectile.FillWhipControlPoints(projectile, points);

        public static int ReadDayRate() => (int)Main.dayRate;
        public static int ReadRainTime() => (int)Main.rainTime;
        public static void WriteDayRate(int value) => Main.dayRate = value;
        public static void WriteRainTime(int value) => Main.rainTime = value;
    }
}
