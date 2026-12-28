// Desktop adaptation of the player powers in Bunny Loader's Powers.cpp.
using System;
using System.Collections.Generic;
using System.Reflection;

internal enum PlayerPower
{
    Invincibility,
    FastRespawn,
    InfiniteMana,
    NoFallDamage,
    FullVision
}

internal sealed class PlayerPowers : IDisposable
{
    private readonly CheatActions actions;
    private readonly HashSet<PlayerPower> enabled = new HashSet<PlayerPower>();
    private readonly Dictionary<string, FieldInfo> fields = new Dictionary<string, FieldInfo>();
    private readonly Dictionary<string, Override> active = new Dictionary<string, Override>();
    private object player;

    internal PlayerPowers(CheatActions actions) { this.actions = actions; }
    internal event Action Changed;

    internal bool IsEnabled(PlayerPower power) { return enabled.Contains(power); }

    internal void Toggle(PlayerPower power)
    {
        if (!actions.Available)
            throw new InvalidOperationException("Открой одиночный мир Terraria.");
        if (!enabled.Remove(power))
            enabled.Add(power);
        Notify();
    }

    internal void Tick()
    {
        if (enabled.Count == 0 && active.Count == 0)
            return;
        object current = actions.Available ? actions.GetPlayer() : null;
        if (!ReferenceEquals(current, player))
        {
            RestoreOverrides();
            if (player != null)
                DisableAll();
            player = current;
            fields.Clear();
            if (player == null)
                return;
        }

        SetOverride("creativeGodMode", true, IsEnabled(PlayerPower.Invincibility));
        if (IsEnabled(PlayerPower.Invincibility))
        {
            Refill("statLife", "statLifeMax2");
            Refill("breath", "breathMax");
        }

        SetOverride("manaCost", 0f, IsEnabled(PlayerPower.InfiniteMana));
        if (IsEnabled(PlayerPower.InfiniteMana))
            Refill("statMana", "statManaMax2");

        SetOverride("noFallDmg", true, IsEnabled(PlayerPower.NoFallDamage));
        bool vision = IsEnabled(PlayerPower.FullVision);
        SetOverride("nightVision", true, vision);
        SetOverride("findTreasure", true, vision);
        SetOverride("detectCreature", true, vision);
        SetOverride("dangerSense", true, vision);

        if (IsEnabled(PlayerPower.FastRespawn) && (bool)Field("dead").GetValue(player) &&
            (int)Field("respawnTimer").GetValue(player) > 0)
            Field("respawnTimer").SetValue(player, 0);
    }

    internal void DisableAll()
    {
        RestoreOverrides();
        enabled.Clear();
        Notify();
    }

    private void Notify()
    {
        if (Changed != null)
            Changed();
    }

    private void Refill(string current, string maximum)
    {
        FieldInfo field = Field(current);
        int max = (int)Field(maximum).GetValue(player);
        if ((int)field.GetValue(player) < max)
            field.SetValue(player, max);
    }

    private FieldInfo Field(string name)
    {
        FieldInfo field;
        if (!fields.TryGetValue(name, out field))
        {
            field = player.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public);
            if (field == null)
                throw new MissingFieldException(player.GetType().FullName, name);
            fields.Add(name, field);
        }
        return field;
    }

    private void SetOverride(string name, object value, bool apply)
    {
        Override state;
        if (!apply)
        {
            if (active.TryGetValue(name, out state))
            {
                state.Restore(player);
                active.Remove(name);
            }
            return;
        }

        FieldInfo field = Field(name);
        object current = field.GetValue(player);
        if (!active.TryGetValue(name, out state) || !Equals(current, state.Applied))
            active[name] = new Override { Field = field, Previous = current, Applied = value };
        field.SetValue(player, value);
    }

    private void RestoreOverrides()
    {
        foreach (Override state in active.Values)
            state.Restore(player);
        active.Clear();
    }

    public void Dispose() { DisableAll(); }

    private sealed class Override
    {
        internal FieldInfo Field;
        internal object Previous;
        internal object Applied;

        internal void Restore(object target)
        {
            if (Equals(Field.GetValue(target), Applied))
                Field.SetValue(target, Previous);
        }
    }
}
