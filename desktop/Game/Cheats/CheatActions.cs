using System;
using System.Collections.Generic;
using System.Reflection;

internal sealed class CheatActions
{
    private readonly FieldInfo netMode, gameMenu, playerIndex, players, day, time;
    private readonly Assembly game;

    internal CheatActions(Assembly game)
    {
        this.game = game;
        Type main = game.GetType("Terraria.Main", true);
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        netMode = Require(main, "netMode", flags);
        gameMenu = Require(main, "gameMenu", flags);
        playerIndex = Require(main, "myPlayer", flags);
        players = Require(main, "player", flags);
        day = Require(main, "dayTime", flags);
        time = Require(main, "time", flags);
    }

    internal bool Available
    {
        get { return (int)netMode.GetValue(null) == 0 && !(bool)gameMenu.GetValue(null); }
    }

    internal void RestoreHealth()
    {
        Restore("statLife", "statLifeMax2");
    }

    internal void RestoreMana()
    {
        Restore("statMana", "statManaMax2");
    }

    internal void SetTime(bool daytime, double ticks)
    {
        EnsureWorld();
        day.SetValue(null, daytime);
        time.SetValue(null, ticks);
    }

    private void Restore(string current, string maximum)
    {
        object player = GetPlayer();
        Type type = player.GetType();
        Require(type, current, BindingFlags.Instance | BindingFlags.Public)
            .SetValue(player, Require(type, maximum, BindingFlags.Instance | BindingFlags.Public).GetValue(player));
    }

    internal void GiveItem(int id, int amount)
    {
        ValidateId("ItemID", id);
        object player = GetPlayer();
        Type sourceType = game.GetType("Terraria.DataStructures.EntitySource_DebugCommand", true);
        Type sourceInterface = game.GetType("Terraria.DataStructures.IEntitySource", true);
        Invoke(player, "QuickSpawnItem", new[] { sourceInterface, typeof(int), typeof(int) },
            new[] { Activator.CreateInstance(sourceType), (object)id, amount });
    }

    internal void SpawnNpc(int id, int amount)
    {
        ValidateId("NPCID", id);
        object player = GetPlayer();
        object center = player.GetType().GetProperty("Center").GetValue(player, null);
        Type vector = center.GetType();
        int x = (int)(float)vector.GetField("X").GetValue(center);
        int y = (int)(float)vector.GetField("Y").GetValue(center);
        Type sourceType = game.GetType("Terraria.DataStructures.EntitySource_DebugCommand", true);
        Type sourceInterface = game.GetType("Terraria.DataStructures.IEntitySource", true);
        var signature = new[] { sourceInterface, typeof(int), typeof(int), typeof(int), typeof(int),
            typeof(float), typeof(float), typeof(float), typeof(float), typeof(int) };
        MethodInfo spawn = game.GetType("Terraria.NPC", true).GetMethod("NewNPC", signature);
        if (spawn == null)
            throw new MissingMethodException("Terraria.NPC", "NewNPC");
        object[] arguments = { Activator.CreateInstance(sourceType), x + 32, y, id,
            Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing };
        for (int index = 0; index < amount; index++)
            spawn.Invoke(null, arguments);
    }

    internal void ApplyBuff(int id, int minutes)
    {
        ValidateId("BuffID", id);
        Invoke(GetPlayer(), "AddBuff", new[] { typeof(int), typeof(int), typeof(bool) },
            new object[] { id, minutes * 3600, false });
    }

    private void ValidateId(string catalog, int id)
    {
        int count = CatalogSize(catalog);
        if (id <= 0 || id >= count)
            throw new ArgumentOutOfRangeException("id", "Введи ID от 1 до " + (count - 1) + ".");
    }

    private int CatalogSize(string catalog)
    {
        Type type = game.GetType("Terraria.ID." + catalog, true);
        return Convert.ToInt32(Require(type, "Count", BindingFlags.Public | BindingFlags.Static).GetValue(null));
    }

    internal List<CatalogEntry> Catalog(string catalog, string nameMethod)
    {
        EnsureWorld();
        MethodInfo name = game.GetType("Terraria.Lang", true).GetMethod(nameMethod, new[] { typeof(int) });
        if (name == null)
            throw new MissingMethodException("Terraria.Lang", nameMethod);
        var getName = (Func<int, string>)Delegate.CreateDelegate(typeof(Func<int, string>), name);
        int count = CatalogSize(catalog);
        var entries = new List<CatalogEntry>(count);
        for (int id = 1; id < count; id++)
        {
            string label = getName(id);
            if (!string.IsNullOrWhiteSpace(label))
                entries.Add(new CatalogEntry(id, label));
        }
        return entries;
    }

    private static void Invoke(object player, string name, Type[] types, object[] args)
    {
        MethodInfo method = player.GetType().GetMethod(name, types);
        if (method == null)
            throw new MissingMethodException(player.GetType().FullName, name);
        method.Invoke(player, args);
    }

    internal object GetPlayer()
    {
        EnsureWorld();
        var population = players.GetValue(null) as Array;
        int index = (int)playerIndex.GetValue(null);
        object player = population != null && index >= 0 && index < population.Length
            ? population.GetValue(index) : null;
        if (player == null)
            throw new InvalidOperationException("Персонаж ещё не загружен.");
        return player;
    }

    private void EnsureWorld()
    {
        if (!Available)
            throw new InvalidOperationException("Открой одиночный мир Terraria.");
    }

    private static FieldInfo Require(Type type, string name, BindingFlags flags)
    {
        FieldInfo field = type.GetField(name, flags);
        if (field == null)
            throw new MissingFieldException(type.FullName, name);
        return field;
    }
}

internal sealed class CatalogEntry
{
    internal readonly int Id;
    internal readonly string Name;

    internal CatalogEntry(int id, string name)
    {
        Id = id;
        Name = name;
    }

    public override string ToString()
    {
        return Id + " · " + Name;
    }
}
