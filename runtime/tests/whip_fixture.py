"""Bunny whip contracts and tests built into the isolated drop probe."""

STUB = '''using System;
using Terraria.GameContent.Items;
namespace BunnyLoader.Interop {
    public readonly struct GameArray<T> where T : unmanaged {
        public ref T this[int i] => throw new NotSupportedException();
    }
}
namespace Terraria.ID {
    public static class ItemID {
        public static class Sets {
            public static ref BunnyLoader.Interop.GameArray<UniqueTagEffect> UniqueTagEffects => throw new NotSupportedException();
        }
    }
}
namespace Terraria {
    public readonly struct NPC {
        public static NPC New() => throw new NotSupportedException();
        public ref int type => throw new NotSupportedException();
        public ref int whoAmI => throw new NotSupportedException();
    }
    public readonly struct Projectile {
        public static Projectile New() => throw new NotSupportedException();
        public ref int owner => throw new NotSupportedException();
        public ref bool minion => throw new NotSupportedException();
        public ref bool trap => throw new NotSupportedException();
        public ref int tagEffectType => throw new NotSupportedException();
        public ref int bonusTagDamage => throw new NotSupportedException();
        public bool IsNull => true;
    }
    public readonly struct Player {
        public static Player New() => throw new NotSupportedException();
        public ref int maxTagEffects => throw new NotSupportedException();
        public ref float tagEffectDuration => throw new NotSupportedException();
        public ref TagEffectStack TagEffectStack => throw new NotSupportedException();
    }
}
namespace Terraria.GameContent.Items {
    public readonly struct UniqueTagEffect {
        public readonly nint Pointer;
        public ref int TagDuration => throw new NotSupportedException();
    }
    public readonly struct WhipTagEffect {
        public readonly nint Pointer;
        public WhipTagEffect() => throw new NotSupportedException();
        public WhipTagEffect(nint pointer) => throw new NotSupportedException();
        public ref int CritChance => throw new NotSupportedException();
        public ref int TagDamage => throw new NotSupportedException();
        public static implicit operator UniqueTagEffect(WhipTagEffect value) => throw new NotSupportedException();
    }
    public struct TagDamageChanges {
        public int AddedBaseDamage;
        public float TotalDamageMultiplier;
        public bool AddProjectileTagDamage;
        public static TagDamageChanges None => throw new NotSupportedException();
    }
    public readonly struct TagEffectStack {
        public void TryApplyTagToNPC(int type, NPC target) { }
        public void TryEnableProcOnNPC(int type, NPC target) { }
        public bool IsNPCTagged(int type, int index) => false;
        public bool CanProcOnNPC(int type, int index) => false;
        public void ResetNPCSlotData(int index) { }
        public void Update() { }
        public void ModifyHit(Projectile shot, NPC npc, ref TagDamageChanges changes) { }
        public void OnHit(Projectile shot, NPC npc, int damage) { }
    }
    public static class On_WhipTagEffect {
        public delegate void orig_ModifyTaggedHit(WhipTagEffect self, Player p, Projectile shot, NPC n, ref TagDamageChanges c);
        public delegate void hook_ModifyTaggedHit(orig_ModifyTaggedHit orig, WhipTagEffect self, Player p, Projectile shot, NPC n, ref TagDamageChanges c);
        public static event hook_ModifyTaggedHit ModifyTaggedHit;
    }
    public static class On_UniqueTagEffect {
        public delegate bool orig_OnProcHit(UniqueTagEffect self, Player p, Projectile shot, NPC n, int damage);
        public delegate bool hook_OnProcHit(orig_OnProcHit orig, UniqueTagEffect self, Player p, Projectile shot, NPC n, int damage);
        public static event hook_OnProcHit OnProcHit;
    }
}
'''

PROBE = '''using System;
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Items;
namespace BunnyDropProbe;
internal static class WhipCheck {
    // Compile-check field access on live projectiles without spawning anything.
    internal static void SetBonus(Projectile projectile, int type) {
        projectile.bonusTagDamage += 1;
        projectile.tagEffectType = type;
    }
    internal static void Run() {
        var effect = new WhipTagEffect { TagDamage = 5, CritChance = 100 };
        var table = ItemID.Sets.UniqueTagEffects;
        var saved = table[1];
        var other = table[2];
        int procs = 0;
        On_WhipTagEffect.hook_ModifyTaggedHit modify = (On_WhipTagEffect.orig_ModifyTaggedHit orig, WhipTagEffect self,
            Player p, Projectile shot, NPC npc, ref TagDamageChanges changes) => {
            orig(self, p, shot, npc, ref changes);
            if (self.Pointer == effect.Pointer && !shot.IsNull) changes.TotalDamageMultiplier += 0.5f;
        };
        On_UniqueTagEffect.hook_OnProcHit proc = (orig, self, p, shot, npc, damage) => {
            if (self.Pointer != effect.Pointer) return orig(self, p, shot, npc, damage);
            procs++;
            return true;
        };
        On_WhipTagEffect.ModifyTaggedHit += modify;
        On_UniqueTagEffect.OnProcHit += proc;
        try {
            ItemID.Sets.UniqueTagEffects[1] = effect;
            table[2] = new WhipTagEffect { TagDamage = 7 };
            var tag = table[1];
            if (tag.Pointer == 0 || new WhipTagEffect(tag.Pointer).TagDamage != 5 || tag.TagDuration != 240)
                throw new InvalidOperationException("Whip proxy identity failed");
            tag.TagDuration = 1;
            var owner = Player.New();
            owner.maxTagEffects = 1;
            owner.tagEffectDuration = 2f;
            var npc = NPC.New();
            npc.type = 1;
            npc.whoAmI = 3;
            var shot = Projectile.New();
            shot.owner = 0;
            shot.minion = true;
            owner.TagEffectStack.TryApplyTagToNPC(1, npc);
            var stack = owner.TagEffectStack;
            stack.TryEnableProcOnNPC(1, npc);
            var hit = TagDamageChanges.None;
            stack.ModifyHit(shot, npc, ref hit);
            stack.OnHit(shot, npc, 10);
            stack.OnHit(shot, npc, 10);
            if (procs != 1 || stack.CanProcOnNPC(1, 3) || !hit.AddProjectileTagDamage ||
                hit.AddedBaseDamage != 5 || hit.TotalDamageMultiplier != 1.5f)
                throw new InvalidOperationException("Whip proc dispatch failed");
            shot.trap = true;
            hit = TagDamageChanges.None;
            stack.ModifyHit(shot, npc, ref hit);
            if (hit.AddProjectileTagDamage) throw new InvalidOperationException("Whip accepted a trap");
            stack.Update();
            if (!stack.IsNPCTagged(1, 3)) throw new InvalidOperationException("Whip duration too short");
            stack.Update();
            if (stack.IsNPCTagged(1, 3)) throw new InvalidOperationException("Whip duration too long");
            stack.TryApplyTagToNPC(1, npc);
            stack.TryApplyTagToNPC(2, npc);
            if (stack.IsNPCTagged(1, 3) || !stack.IsNPCTagged(2, 3))
                throw new InvalidOperationException("Whip replacement failed");
            stack.TryEnableProcOnNPC(2, npc);
            stack.ResetNPCSlotData(3);
            if (stack.IsNPCTagged(2, 3) || stack.CanProcOnNPC(2, 3))
                throw new InvalidOperationException("Whip tag leaked into a reused NPC slot");
        } finally {
            table[1] = saved;
            table[2] = other;
            On_WhipTagEffect.ModifyTaggedHit -= modify;
            On_UniqueTagEffect.OnProcHit -= proc;
        }
    }
}
'''
