using System;
using Terraria;

namespace BunnyLoader.Interop;

// On this desktop build both legacy NPC overloads forward to the HitInfo
// overloads. Hooking just those endpoints keeps each hit visible exactly once.
public static class DesktopCombat
{
    public delegate int orig_StrikeNPC(NPC npc, int damage, float knockback, int direction, bool crit, bool fromNet, int owner);
    public delegate int hook_StrikeNPC(orig_StrikeNPC orig, NPC npc, int damage, float knockback, int direction, bool crit, bool fromNet, int owner);
    public delegate int orig_StrikeNPC_Inner(NPC npc, int damage, float knockback, int direction, bool crit, bool fromNet, int owner);
    public delegate int hook_StrikeNPC_Inner(orig_StrikeNPC_Inner orig, NPC npc, int damage, float knockback, int direction, bool crit, bool fromNet, int owner);
    public delegate void orig_HitEffect(NPC npc, int direction, double damage);
    public delegate void hook_HitEffect(orig_HitEffect orig, NPC npc, int direction, double damage);

    private static hook_StrikeNPC strikes;
    private static hook_StrikeNPC_Inner innerStrikes;
    private static hook_HitEffect effects;
    private static bool strikeAttached, effectAttached;

    public static event hook_StrikeNPC StrikeNPC
    {
        add { strikes += value; UpdateSubscriptions(); }
        remove { strikes -= value; UpdateSubscriptions(); }
    }

    public static event hook_StrikeNPC_Inner StrikeNPC_Inner
    {
        add { innerStrikes += value; UpdateSubscriptions(); }
        remove { innerStrikes -= value; UpdateSubscriptions(); }
    }

    public static event hook_HitEffect HitEffect
    {
        add { effects += value; UpdateSubscriptions(); }
        remove { effects -= value; UpdateSubscriptions(); }
    }

    internal static void Reset()
    {
        strikes = null;
        innerStrikes = null;
        effects = null;
        UpdateSubscriptions();
    }

    private static void UpdateSubscriptions()
    {
        bool strike = strikes != null || innerStrikes != null;
        if (strikeAttached != strike) {
            if (strike) On_NPC.StrikeNPC_HitInfo_bool_bool += DispatchStrike;
            else On_NPC.StrikeNPC_HitInfo_bool_bool -= DispatchStrike;
            strikeAttached = strike;
        }
        bool effect = effects != null;
        if (effectAttached != effect) {
            if (effect) On_NPC.HitEffect_HitInfo += DispatchEffect;
            else On_NPC.HitEffect_HitInfo -= DispatchEffect;
            effectAttached = effect;
        }
    }

    private static int DispatchStrike(On_NPC.orig_StrikeNPC_HitInfo_bool_bool orig, NPC npc,
        NPC.HitInfo hit, bool fromNet, bool noPlayerInteraction)
    {
        // HitInfo already contains final damage. Keep SourceDamage, DamageType,
        // InstantKill and other desktop data intact when a hook forwards a hit.
        int Forward(NPC target, int damage, float knockback, int direction, bool crit, bool network, int owner)
        {
            var adjusted = hit;
            if (damage != hit.Damage) adjusted.Damage = damage;
            adjusted.Knockback = knockback;
            adjusted.HitDirection = direction;
            adjusted.Crit = crit;
            bool explicitOwner = (uint)owner < Main.maxPlayers;
            if (explicitOwner) target.PlayerInteraction(owner);
            return orig(target, adjusted, network, noPlayerInteraction || explicitOwner);
        }

        // tML has no separate StrikeNPC_Inner. Nest those callbacks immediately
        // around orig, inside the outer chain. A hook may omit orig entirely.
        orig_StrikeNPC_Inner inner = Forward;
        if (innerStrikes is {} inside)
            foreach (hook_StrikeNPC_Inner hook in inside.GetInvocationList()) {
                var next = inner;
                inner = (n, d, k, dir, c, net, p) => hook(next, n, d, k, dir, c, net, p);
            }
        orig_StrikeNPC outer = inner.Invoke;
        if (strikes is {} outside)
            foreach (hook_StrikeNPC hook in outside.GetInvocationList()) {
                var next = outer;
                outer = (n, d, k, dir, c, net, p) => hook(next, n, d, k, dir, c, net, p);
            }
        // The desktop endpoint has no attacker id. Preserve its interaction
        // policy unless a hook provides an explicit player index.
        return outer(npc, hit.Damage, hit.Knockback, hit.HitDirection, hit.Crit, fromNet, -1);
    }

    private static void DispatchEffect(On_NPC.orig_HitEffect_HitInfo orig, NPC npc, NPC.HitInfo hit)
    {
        orig_HitEffect dispatch = (target, direction, damage) => {
            var adjusted = hit;
            adjusted.HitDirection = direction;
            if (damage != hit.Damage) adjusted.Damage = (int)damage;
            orig(target, adjusted);
        };
        if (effects is {} handlers)
            foreach (hook_HitEffect hook in handlers.GetInvocationList()) {
                var next = dispatch;
                dispatch = (n, dir, d) => hook(next, n, dir, d);
            }
        dispatch(npc, hit.HitDirection, hit.Damage);
    }
}
