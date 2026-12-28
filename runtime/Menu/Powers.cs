// Single-player adaptation of Bunny Loader's app/src/main/cpp/menu/Powers.cpp.
// See BUNNY-LOADER-NOTICE.md for attribution and licensing.
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace BlpcMenu;

public sealed class Powers : ModPlayer
{
    private enum Power
    {
        God, FastRespawn, Mana, Fly, NoFall, Vision, Light, Damage,
        Speed, Jump, InfiniteJump, FastMining, Minions, Ammo
    }

    public static IReadOnlyList<string> Labels { get; } = Array.AsReadOnly(new[]
    {
        "Бессмертие", "Быстрый респаун", "Бесконечная мана", "Полёт",
        "Без урона от падений", "Полное зрение", "Фонарь", "Урон ×2",
        "Скорость ×2", "Высокий прыжок", "Прыжки в воздухе", "Быстрая добыча",
        "999 миньонов", "Без расхода патронов"
    });

    private static readonly bool[] flags = new bool[Labels.Count];
    private static bool InWorld => !Main.gameMenu && Main.netMode == NetmodeID.SinglePlayer;
    private bool Local => InWorld && Player.whoAmI == Main.myPlayer;
    private static bool On(Power power) => flags[(int)power];
    private int landingGrace;

    public static bool Enabled(int index) => InWorld && (uint)index < flags.Length && flags[index];

    public static void Toggle(int index)
    {
        if (InWorld && (uint)index < flags.Length)
            flags[index] = !flags[index];
    }

    public static void ResetAll() => Array.Clear(flags, 0, flags.Length);

    public override void OnEnterWorld()
    {
        ResetAll();
        landingGrace = 0;
    }

    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) =>
        Local && On(Power.God);

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound,
        ref bool genDust, ref PlayerDeathReason damageSource)
    {
        if (!Local || !On(Power.God))
            return true;
        Player.statLife = Player.statLifeMax2;
        return false;
    }

    public override void UpdateDead()
    {
        landingGrace = 0;
        if (Local && On(Power.FastRespawn) && Player.respawnTimer > 1)
            Player.respawnTimer = 1;
    }

    public override bool CanConsumeAmmo(Item weapon, Item ammo) => !Local || !On(Power.Ammo);

    public override void PostUpdateEquips()
    {
        if (!Local)
            return;

        if (On(Power.God))
        {
            Player.statLife = Math.Max(Player.statLife, Player.statLifeMax2);
            Player.breath = Player.breathMax;
        }
        if (On(Power.Mana))
        {
            Player.manaCost = 0f;
            Player.statMana = Math.Max(Player.statMana, Player.statManaMax2);
        }
        if (On(Power.Vision))
        {
            Player.nightVision = true;
            Player.findTreasure = true;
            Player.detectCreature = true;
            Player.dangerSense = true;
        }
        if (On(Power.Light))
            Lighting.AddLight(Player.Center, 1.4f, 1.4f, 1.4f);
        if (On(Power.Damage))
            Player.GetDamage(DamageClass.Generic) *= 2f;
        if (On(Power.Jump))
            Player.jumpSpeedBoost += 5f;
        if (On(Power.InfiniteJump))
        {
            ref var jump = ref Player.GetJumpState(ExtraJump.CloudInABottle);
            jump.Enable();
            jump.Available = true;
        }
        if (On(Power.FastMining))
            Player.pickSpeed *= 0.25f;
        if (On(Power.Minions))
        {
            Player.maxMinions = Math.Max(999, Player.maxMinions);
            Player.maxTurrets = Math.Max(999, Player.maxTurrets);
        }

        // Like Bunny, protect the first landing if flight is switched off in midair.
        if (On(Power.Fly))
            landingGrace = 10;
        if (On(Power.NoFall) || On(Power.Jump) || landingGrace > 0)
            Player.noFallDmg = true;
        if (landingGrace > 0 && !On(Power.Fly))
            landingGrace = Player.velocity.Y == 0f ? landingGrace - 1 : 10;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!Local || !On(Power.Speed) || Player.mount.Active)
            return;
        Player.maxRunSpeed *= 2f;
        Player.accRunSpeed *= 2f;
        Player.runAcceleration *= 2f;
        Player.runSlowdown *= 2f;
    }

    public override void PreUpdateMovement()
    {
        if (!Local || !On(Power.Fly) || Player.dead || Player.mount.Active)
            return;
        // Leave tile collision, world bounds and teleports to Terraria.
        int x = (Player.controlRight ? 1 : 0) - (Player.controlLeft ? 1 : 0);
        int y = (Player.controlDown ? 1 : 0) - (Player.controlUp || Player.controlJump ? 1 : 0);
        Player.velocity.X = x * 10f;
        Player.velocity.Y = y * 10f;
    }
}

public sealed class PowerLifetime : ModSystem
{
    public override void OnWorldUnload() => Powers.ResetAll();
}
