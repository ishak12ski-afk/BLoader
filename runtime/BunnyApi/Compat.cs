// Managed equivalents for Bunny's GameInterop, GameList and GameDictionary APIs.
// See BUNNY-LOADER-NOTICE.md.
using System;
using System.Collections;
using System.Collections.Generic;

namespace BunnyLoader.Interop;

public sealed class GameClass
{
    public string FullName { get; }
    private readonly string desktopName;

    public GameClass(string ns, string name, string nested = "")
    {
        FullName = (string.IsNullOrEmpty(ns) ? "" : ns + ".") + name +
            (string.IsNullOrEmpty(nested) ? "" : "/" + nested);
        desktopName = FullName switch
        {
            "Microsoft.Xna.Framework.Graphics.Color" => "Microsoft.Xna.Framework.Color",
            "Terraria.BlockType" => "Terraria.ID.BlockType",
            "Terraria.SlopeType" => "Terraria.ID.SlopeType",
            _ => FullName.Replace('/', '+')
        };
    }

    internal bool Matches(Type type) => type.FullName == desktopName ||
        (type.IsConstructedGenericType && type.GetGenericTypeDefinition().FullName == desktopName);
}

public static class GameInterop
{
    internal static object Unwrap(object obj) => obj is IGameObject wrapper ? wrapper.ManagedValue : obj;

    public static bool IsInstance(object obj, GameClass cls)
    {
        obj = Unwrap(obj);
        if (obj == null || cls == null) return false;
        for (var t = obj.GetType(); t != null; t = t.BaseType)
            if (cls.Matches(t)) return true;
        foreach (var t in obj.GetType().GetInterfaces())
            if (cls.Matches(t)) return true;
        return false;
    }

    public static string ClassNameOf(object obj) => Unwrap(obj)?.GetType().Name ?? "null";
}

// Wrap, never copy, desktop lists and dictionaries. Mutations must reach Terraria.
public readonly struct GameList
{
    private readonly IList list;
    public GameList(IList list) => this.list = list;
    public GameList(GameObject list) : this((IList)list.ManagedValue) { }
    public bool IsNull => list == null;
    public int Count => list.Count;
    public object this[int index]
    {
        get => list[index];
        set => list[index] = value;
    }
    public T Get<T>(int index) => (T)list[index];
    public bool Contains<T>(T value) => list.Contains(value);
    public void Add<T>(T item) => list.Add(item);
    public void Insert(int index, object item) => list.Insert(index, item);
    public int IndexOf(object item) => list.IndexOf(item);
    public void RemoveAt(int index) => list.RemoveAt(index);
}

public readonly struct GameDictionary
{
    private readonly IDictionary dictionary;
    public GameDictionary(IDictionary dictionary) => this.dictionary = dictionary;
    public GameDictionary(GameObject dictionary) : this((IDictionary)dictionary.ManagedValue) { }
    public bool IsNull => dictionary == null;
    public int Count => dictionary.Count;
    public bool ContainsKey<TKey>(TKey key) => dictionary.Contains(key);

    public bool TryGetValue<TKey, TValue>(TKey key, out TValue value)
    {
        if (dictionary is IDictionary<TKey, TValue> typed)
            return typed.TryGetValue(key, out value);
        if (dictionary.Contains(key))
        {
            object entry = dictionary[key];
            if (typeof(TValue) == typeof(nint) && entry is not nint && (entry == null || !entry.GetType().IsValueType))
                entry = DesktopIdentity.Id(entry);
            value = (TValue)entry;
            return true;
        }
        value = default;
        return false;
    }

    public void Set<TKey, TValue>(TKey key, TValue value) => dictionary[key] = value;
    public bool Remove<TKey>(TKey key)
    {
        if (!dictionary.Contains(key)) return false;
        dictionary.Remove(key);
        return true;
    }

    public KeyValuePair<int, int>[] IntEntries()
    {
        var result = new List<KeyValuePair<int, int>>(dictionary.Count);
        foreach (DictionaryEntry pair in dictionary)
            result.Add(new KeyValuePair<int, int>((int)pair.Key, (int)pair.Value));
        return result.ToArray();
    }
}

public sealed class GameException : Exception
{
    public GameException(string message) : base(message) { }
}
