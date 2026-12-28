using System;
using System.Collections.Generic;
using BunnyLoader.Interop;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terraria.GameContent.Items;

public static class DesktopWhipTags
{
    private static GameArray<UniqueTagEffect> effects;
    public static ref GameArray<UniqueTagEffect> UniqueTagEffects
    {
        get {
            if (effects.Length < ItemLoader.ItemCount) effects = effects.Resized(ItemLoader.ItemCount);
            return ref effects;
        }
    }
    internal static UniqueTagEffect Find(int type) => (uint)type < effects.Length ? effects[type] : default;
    internal static void Reset()
    {
        effects = default;
        On_WhipTagEffect.Reset();
        On_UniqueTagEffect.Reset();
    }

    // Source mods pass desktop objects, converted proxies pass managed addresses.
    public static ref TagEffectStack TagEffectStack(Player player) => ref player.GetModPlayer<BunnyTagPlayer>().Stack;
    public static ref int MaxTagEffects(Player player) => ref player.GetModPlayer<BunnyTagPlayer>().Limit;
    public static ref float TagEffectDuration(Player player) => ref player.GetModPlayer<BunnyTagPlayer>().Duration;
    public static ref int TagEffectType(Projectile shot) => ref shot.GetGlobalProjectile<BunnyTagProjectile>().ItemType;
    public static ref int BonusTagDamage(Projectile shot) => ref shot.GetGlobalProjectile<BunnyTagProjectile>().Bonus;
    public static ref int BonusTagDamage(Item item) => ref item.GetGlobalItem<BunnyTagItem>().Bonus;
    public static ref TagEffectStack TagEffectStack(ref Player player) => ref TagEffectStack(player);
    public static ref int MaxTagEffects(ref Player player) => ref MaxTagEffects(player);
    public static ref float TagEffectDuration(ref Player player) => ref TagEffectDuration(player);
    public static ref int TagEffectType(ref Projectile shot) => ref TagEffectType(shot);
    public static ref int BonusTagDamage(ref Projectile shot) => ref BonusTagDamage(shot);
    public static ref int BonusTagDamage(ref Item item) => ref BonusTagDamage(item);
}

public sealed class TagEffectStack
{
    public static readonly int MaxEffects = 5;
    private readonly Player owner;
    private readonly List<ActiveTag> active = new();
    private long tick;
    private sealed class ActiveTag
    {
        internal int Type;
        internal UniqueTagEffect Effect;
        // Deadlines are measured in player updates. An idle stack doesn't
        // need to visit every NPC slot every frame to decrement timers.
        internal readonly long[] Tags = new long[Main.maxNPCs], Procs = new long[Main.maxNPCs];
    }

    public TagEffectStack(Player owner) => this.owner = owner;
    public static TagEffectStack New(Player owner) => new(owner);
    private int Limit => Math.Clamp(DesktopWhipTags.MaxTagEffects(owner), 1, MaxEffects);
    private int Duration(ActiveTag tag) => (int)(tag.Effect.TagDuration * DesktopWhipTags.TagEffectDuration(owner));
    private ActiveTag Find(int type)
    {
        foreach (var tag in active) if (tag.Type == type) return tag;
        return null;
    }
    internal void LimitActiveEffects(int count)
    {
        while (active.Count > count) {
            var tag = active[^1];
            active.RemoveAt(active.Count - 1);
            tag.Effect.OnRemovedFromPlayer(owner);
        }
    }
    public void TrySetActiveEffect(int tagType)
    {
        var effect = DesktopWhipTags.Find(tagType);
        if (effect.IsNull) return;
        var tag = Find(tagType);
        if (tag != null) active.Remove(tag);
        LimitActiveEffects(Limit - 1);
        active.Insert(0, tag ?? new ActiveTag { Type = tagType, Effect = effect });
    }
    public bool IsNPCTagged(int tagType, int npcIndex) => (uint)npcIndex < Main.maxNPCs && Find(tagType)?.Tags[npcIndex] > tick;
    public bool CanProcOnNPC(int tagType, int npcIndex) => (uint)npcIndex < Main.maxNPCs && Find(tagType)?.Procs[npcIndex] > tick;
    public void TryApplyTagToNPC(int tagType, NPC npc)
    {
        if (npc == null || (uint)npc.whoAmI >= Main.maxNPCs) return;
        var effect = DesktopWhipTags.Find(tagType);
        if (effect.IsNull || !effect.CanApplyTagToNPC(npc.type)) return;
        TrySetActiveEffect(tagType);
        var tag = active[0];
        tag.Tags[npc.whoAmI] = tick + Duration(tag);
        tag.Effect.OnTagAppliedToNPC(owner, npc);
    }
    public void TryEnableProcOnNPC(int tagType, NPC npc)
    {
        if (npc != null && (uint)npc.whoAmI < Main.maxNPCs && Find(tagType) is {} tag)
            tag.Procs[npc.whoAmI] = tick + Duration(tag);
    }
    public void RemoveAllProcs(int tagType)
    {
        if (Find(tagType) is {} tag) Array.Clear(tag.Procs);
    }
    public void ResetNPCSlotData(int npcIndex)
    {
        if ((uint)npcIndex >= Main.maxNPCs) return;
        foreach (var tag in active) tag.Tags[npcIndex] = tag.Procs[npcIndex] = 0;
    }
    public void Update()
    {
        if (active.Count == 0) return;
        LimitActiveEffects(Limit);
        tick++;
    }
    public void ModifyHit(Projectile optionalProjectile, NPC npcHit, ref TagDamageChanges changes)
    {
        int slot = npcHit.whoAmI;
        if ((uint)slot >= Main.maxNPCs) return;
        for (int i = 0; i < active.Count; i++) {
            var tag = active[i];
            if (tag.Tags[slot] <= tick || !tag.Effect.CanRunHitEffects(owner, optionalProjectile, npcHit)) continue;
            tag.Effect.ModifyTaggedHit(owner, optionalProjectile, npcHit, ref changes);
            if (tag.Procs[slot] > tick) tag.Effect.ModifyProcHit(owner, optionalProjectile, npcHit, ref changes);
        }
    }
    public void OnHit(Projectile optionalProjectile, NPC npcHit, int calcDamage)
    {
        int slot = npcHit.whoAmI;
        if ((uint)slot >= Main.maxNPCs) return;
        for (int i = 0; i < active.Count; i++) {
            var tag = active[i];
            if (tag.Tags[slot] <= tick || !tag.Effect.CanRunHitEffects(owner, optionalProjectile, npcHit)) continue;
            tag.Effect.OnTaggedHit(owner, optionalProjectile, npcHit, calcDamage);
            if (tag.Procs[slot] > tick && tag.Effect.OnProcHit(owner, optionalProjectile, npcHit, calcDamage)) tag.Procs[slot] = 0;
        }
    }
}

public sealed class BunnyTagPlayer : ModPlayer
{
    internal int Limit = 1;
    internal float Duration = 1;
    internal TagEffectStack Stack;
    public override void Initialize() => Stack = new(Player);
    public override void ResetEffects() { Limit = 1; Duration = 1; }
    public override void PostUpdate() => Stack.Update();
    public override void OnEnterWorld() => Stack.LimitActiveEffects(0);
    public override void UpdateDead() => Stack.LimitActiveEffects(0);
    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) =>
        Stack.TryApplyTagToNPC(item.type, target);
    public override void Unload() => DesktopWhipTags.Reset();
}

public sealed class BunnyTagNpc : GlobalNPC
{
    public override void SetDefaults(NPC npc)
    {
        // Also runs on multiplayer clients, where OnSpawn is not called.
        if ((uint)npc.whoAmI >= Main.maxNPCs || Main.npc?[npc.whoAmI] != npc || Main.player == null) return;
        foreach (var player in Main.player)
            if (player is { active: true } && player.TryGetModPlayer<BunnyTagPlayer>(out var tags))
                tags.Stack?.ResetNPCSlotData(npc.whoAmI);
    }
}

public sealed class BunnyTagItem : GlobalItem
{
    public override bool InstancePerEntity => true;
    internal int Bonus;
}

public sealed class BunnyTagProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    internal int ItemType, Bonus;
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (source is EntitySource_ItemUse use) {
            if (!DesktopWhipTags.Find(use.Item.type).IsNull) ItemType = use.Item.type;
            if (use.Item.TryGetGlobalItem<BunnyTagItem>(out var item)) Bonus += item.Bonus;
        } else if (source is EntitySource_Parent { Entity: Projectile parent } &&
                   parent.TryGetGlobalProjectile<BunnyTagProjectile>(out var shot)) Bonus += shot.Bonus;
    }
    public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
    {
        if ((uint)projectile.owner >= Main.maxPlayers || projectile.npcProj || projectile.trap) return;
        var stack = DesktopWhipTags.TagEffectStack(Main.player[projectile.owner]);
        var changes = TagDamageChanges.None;
        stack.ModifyHit(projectile, target, ref changes);
        if (changes.AddProjectileTagDamage) {
            float scale = ProjectileID.Sets.SummonTagDamageMultiplier[projectile.type];
            modifiers.FlatBonusDamage += (int)((changes.AddedBaseDamage + Bonus) * scale) + changes.AddedFlatDamage;
            modifiers.FinalDamage *= changes.TotalDamageMultiplier;
            if (changes.Crit == true) modifiers.SetCrit();
            else if (changes.Crit == false) modifiers.DisableCrit();
        }
        // tML dispatches ModProjectile.OnHitNPC before GlobalProjectile.OnHitNPC.
        // The mod must already see its tag there to enable a first-hit proc.
        if (ItemType > 0) stack.TryApplyTagToNPC(ItemType, target);
    }
    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if ((uint)projectile.owner < Main.maxPlayers && !projectile.npcProj && !projectile.trap)
            DesktopWhipTags.TagEffectStack(Main.player[projectile.owner]).OnHit(projectile, target, damageDone);
    }
}
