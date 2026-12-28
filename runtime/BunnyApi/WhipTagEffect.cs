// Managed equivalent of Bunny's mutable 1.4.5 whip effects and their hit callbacks.
using System;
using BunnyLoader.Interop;
using Terraria.ID;

namespace Terraria.GameContent.Items;

public struct TagDamageChanges
{
    public bool AddProjectileTagDamage;
    public int AddedBaseDamage, AddedFlatDamage;
    public float TotalDamageMultiplier;
    public bool? Crit;
    public static TagDamageChanges None => new() { TotalDamageMultiplier = 1 };
}

// Copies of either proxy, including those held by a mod's hook closures, must
// refer to the very same effect registered for the item.
internal sealed class WhipValues
{
    public int TagDuration = 240;
    public int PlayerBuffId, PlayerBuffTime, CritChance, TagDamage;
    public bool PlayerBuffAppliedManually;
}

public readonly struct WhipTagEffect : IGameObject, IEquatable<WhipTagEffect>
{
    public static readonly GameClass Class = new("Terraria.GameContent.Items", nameof(WhipTagEffect));
    internal readonly WhipValues Values;
    public WhipTagEffect() => Values = new();
    public WhipTagEffect(nint pointer) => Values = DesktopIdentity.Resolve<WhipValues>(pointer);
    public static WhipTagEffect New() => new();
    public nint Pointer => DesktopIdentity.Id(Values);
    object IGameObject.ManagedValue => Values;
    public bool IsNull => Values == null;
    public static bool Is(GameObject value) => value.ManagedValue is WhipValues;
    public static WhipTagEffect From(GameObject value) => new(value.Pointer);
    public static implicit operator GameObject(WhipTagEffect value) => new(value.Values);
    public static implicit operator UniqueTagEffect(WhipTagEffect value) => new(value);
    public static explicit operator WhipTagEffect(UniqueTagEffect value) => value.Whip;
    public bool Equals(WhipTagEffect other) => Values == other.Values;
    public override bool Equals(object obj) => obj is WhipTagEffect other && Equals(other);
    public override int GetHashCode() => Pointer.GetHashCode();
    public static bool operator ==(WhipTagEffect a, WhipTagEffect b) => a.Equals(b);
    public static bool operator !=(WhipTagEffect a, WhipTagEffect b) => !a.Equals(b);

    public ref int TagDuration => ref Values.TagDuration;
    public ref int PlayerBuffId => ref Values.PlayerBuffId;
    public ref int PlayerBuffTime => ref Values.PlayerBuffTime;
    public ref bool PlayerBuffAppliedManually => ref Values.PlayerBuffAppliedManually;
    public ref int CritChance => ref Values.CritChance;
    public ref int TagDamage => ref Values.TagDamage;

    // Bunny tags don't have a Terraria.BuffID. tML's blanket tag immunity is
    // separate from immunity to regular debuffs (including on many bosses).
    public bool CanApplyTagToNPC(int type) => (uint)type < NPCID.Sets.ImmuneToAllBuffs.Length &&
        !NPCID.Sets.ImmuneToAllBuffs[type];

    public bool CanRunHitEffects(Player owner, Projectile projectile, NPC target) =>
        projectile != null && !projectile.npcProj && !projectile.trap &&
        (uint)projectile.owner < Main.maxPlayers && (uint)projectile.type < ProjectileID.Sets.MinionShot.Length &&
        (projectile.minion || projectile.sentry || ProjectileID.Sets.MinionShot[projectile.type] ||
         ProjectileID.Sets.SentryShot[projectile.type]);

    public void OnRemovedFromPlayer(Player owner)
    {
        if (PlayerBuffId > 0 && owner == Main.LocalPlayer) owner.ClearBuff(PlayerBuffId);
    }

    public void OnTagAppliedToNPC(Player owner, NPC target)
    {
        if (PlayerBuffAppliedManually || PlayerBuffId <= 0 || owner != Main.LocalPlayer) return;
        owner.AddBuff(PlayerBuffId, (int)(PlayerBuffTime * DesktopWhipTags.TagEffectDuration(owner)), quiet: false);
    }

    public void ModifyTaggedHit(Player owner, Projectile projectile, NPC target, ref TagDamageChanges changes) =>
        On_WhipTagEffect.Modify(this, owner, projectile, target, ref changes);
}

public readonly struct UniqueTagEffect : IGameObject, IEquatable<UniqueTagEffect>
{
    public static readonly GameClass Class = new("Terraria.GameContent.Items", nameof(UniqueTagEffect));
    internal readonly WhipTagEffect Whip;
    internal UniqueTagEffect(WhipTagEffect whip) => Whip = whip;
    public UniqueTagEffect(nint pointer) => Whip = new(pointer);
    public nint Pointer => Whip.Pointer;
    object IGameObject.ManagedValue => Whip.Values;
    public bool IsNull => Whip.IsNull;
    public static bool Is(GameObject value) => WhipTagEffect.Is(value);
    public static UniqueTagEffect From(GameObject value) => new(value.Pointer);
    public static implicit operator GameObject(UniqueTagEffect value) => new(value.Whip.Values);
    public bool Equals(UniqueTagEffect other) => Whip == other.Whip;
    public override bool Equals(object obj) => obj is UniqueTagEffect other && Equals(other);
    public override int GetHashCode() => Whip.GetHashCode();
    public static bool operator ==(UniqueTagEffect a, UniqueTagEffect b) => a.Equals(b);
    public static bool operator !=(UniqueTagEffect a, UniqueTagEffect b) => !a.Equals(b);

    public ref int TagDuration => ref Whip.TagDuration;
    public bool CanApplyTagToNPC(int type) => Whip.CanApplyTagToNPC(type);
    public bool CanRunHitEffects(Player owner, Projectile projectile, NPC target) => Whip.CanRunHitEffects(owner, projectile, target);
    public void OnRemovedFromPlayer(Player owner) => Whip.OnRemovedFromPlayer(owner);
    public void OnTagAppliedToNPC(Player owner, NPC target) => Whip.OnTagAppliedToNPC(owner, target);
    public void ModifyTaggedHit(Player owner, Projectile projectile, NPC target, ref TagDamageChanges changes) =>
        Whip.ModifyTaggedHit(owner, projectile, target, ref changes);
    public void ModifyProcHit(Player owner, Projectile projectile, NPC target, ref TagDamageChanges changes) =>
        On_UniqueTagEffect.Modify(this, owner, projectile, target, ref changes);
    public void OnTaggedHit(Player owner, Projectile projectile, NPC target, int damage) =>
        On_UniqueTagEffect.Tagged(this, owner, projectile, target, damage);
    public bool OnProcHit(Player owner, Projectile projectile, NPC target, int damage) =>
        On_UniqueTagEffect.Proc(this, owner, projectile, target, damage);
}

// Construct the hook chain only on subscription changes. As in Bunny, each
// hook can forward, modify the arguments, or suppress the original behavior.
public static class On_WhipTagEffect
{
    public delegate void orig_ModifyTaggedHit(WhipTagEffect self, Player owner, Projectile projectile, NPC target, ref TagDamageChanges changes);
    public delegate void hook_ModifyTaggedHit(orig_ModifyTaggedHit orig, WhipTagEffect self, Player owner, Projectile projectile, NPC target, ref TagDamageChanges changes);
    private static hook_ModifyTaggedHit modifiers;
    internal static orig_ModifyTaggedHit Modify = Apply;
    public static event hook_ModifyTaggedHit ModifyTaggedHit
    {
        add { modifiers += value; Refresh(); }
        remove { modifiers -= value; Refresh(); }
    }
    internal static void Reset() { modifiers = null; Modify = Apply; }
    private static void Apply(WhipTagEffect self, Player owner, Projectile projectile, NPC target, ref TagDamageChanges changes)
    {
        changes.AddProjectileTagDamage = true;
        changes.AddedBaseDamage += self.TagDamage;
        if (Main.rand.Next(100) < self.CritChance) changes.Crit = true;
    }
    private static void Refresh()
    {
        Modify = Apply;
        if (modifiers == null) return;
        foreach (hook_ModifyTaggedHit hook in modifiers.GetInvocationList()) {
            var next = Modify;
            Modify = (WhipTagEffect s, Player p, Projectile shot, NPC n, ref TagDamageChanges c) => hook(next, s, p, shot, n, ref c);
        }
    }
}

public static class On_UniqueTagEffect
{
    public delegate void orig_ModifyProcHit(UniqueTagEffect self, Player owner, Projectile projectile, NPC target, ref TagDamageChanges changes);
    public delegate void hook_ModifyProcHit(orig_ModifyProcHit orig, UniqueTagEffect self, Player owner, Projectile projectile, NPC target, ref TagDamageChanges changes);
    public delegate void orig_OnTaggedHit(UniqueTagEffect self, Player owner, Projectile projectile, NPC target, int damage);
    public delegate void hook_OnTaggedHit(orig_OnTaggedHit orig, UniqueTagEffect self, Player owner, Projectile projectile, NPC target, int damage);
    public delegate bool orig_OnProcHit(UniqueTagEffect self, Player owner, Projectile projectile, NPC target, int damage);
    public delegate bool hook_OnProcHit(orig_OnProcHit orig, UniqueTagEffect self, Player owner, Projectile projectile, NPC target, int damage);
    private static hook_ModifyProcHit modifiers;
    private static hook_OnTaggedHit tagged;
    private static hook_OnProcHit procs;
    internal static orig_ModifyProcHit Modify;
    internal static orig_OnTaggedHit Tagged;
    internal static orig_OnProcHit Proc;
    static On_UniqueTagEffect() => Refresh();
    public static event hook_ModifyProcHit ModifyProcHit
    {
        add { modifiers += value; Refresh(); }
        remove { modifiers -= value; Refresh(); }
    }
    public static event hook_OnTaggedHit OnTaggedHit
    {
        add { tagged += value; Refresh(); }
        remove { tagged -= value; Refresh(); }
    }
    public static event hook_OnProcHit OnProcHit
    {
        add { procs += value; Refresh(); }
        remove { procs -= value; Refresh(); }
    }
    internal static void Reset() { modifiers = null; tagged = null; procs = null; Refresh(); }
    private static void Refresh()
    {
        // The base effect has no proc or post-hit behavior until a mod adds it.
        Modify = (UniqueTagEffect s, Player p, Projectile shot, NPC n, ref TagDamageChanges c) => { };
        Tagged = (s, p, shot, n, d) => { };
        Proc = (s, p, shot, n, d) => false;
        if (modifiers != null) foreach (hook_ModifyProcHit hook in modifiers.GetInvocationList()) {
            var next = Modify;
            Modify = (UniqueTagEffect s, Player p, Projectile shot, NPC n, ref TagDamageChanges c) => hook(next, s, p, shot, n, ref c);
        }
        if (tagged != null) foreach (hook_OnTaggedHit hook in tagged.GetInvocationList()) {
            var next = Tagged;
            Tagged = (s, p, shot, n, d) => hook(next, s, p, shot, n, d);
        }
        if (procs != null) foreach (hook_OnProcHit hook in procs.GetInvocationList()) {
            var next = Proc;
            Proc = (s, p, shot, n, d) => hook(next, s, p, shot, n, d);
        }
    }
}
