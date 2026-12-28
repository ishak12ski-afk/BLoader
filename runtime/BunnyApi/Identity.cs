using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BunnyLoader.Interop;

// Opaque IDs preserve identity across mobile handles. No native address is ever
// exposed or dereferenced, and handles don't keep old worlds or assets alive.
public static class DesktopIdentity
{
    private sealed record Handle(nint Value);
    private static readonly ConditionalWeakTable<object, Handle> handles = new();
    private static readonly Dictionary<nint, WeakReference<object>> objects = new();
    private static nint counter;
    public static nint Id(object value)
    {
        value = GameInterop.Unwrap(value);
        if (value == null) return 0;
        if (handles.TryGetValue(value, out var key)) return key.Value;
        lock (objects) {
            if (handles.TryGetValue(value, out key)) return key.Value;
            var id = checked(++counter);
            if ((id & 1023) == 0)
                foreach (var pair in objects)
                    if (!pair.Value.TryGetTarget(out _)) objects.Remove(pair.Key);
            objects.Add(id, new(value));
            handles.Add(value, new(id));
            return id;
        }
    }
    public static T Resolve<T>(nint id) where T : class
    {
        if (id == 0) return null;
        lock (objects) {
            if (objects.TryGetValue(id, out var weak) && weak.TryGetTarget(out var value)) return (T)value;
        }
        throw new InvalidOperationException("Unknown or expired Bunny object ID");
    }
    public static void Assign<T>(ref T target, nint id) where T : class => target = Resolve<T>(id);
}

// System.Nullable cannot close over an Item or NPC once it becomes a PC class.
public readonly struct DesktopOptional<T>
{
    private readonly T value;
    public bool HasValue { get; }
    public DesktopOptional(T value) { this.value = value; HasValue = true; }
    public T Value => HasValue ? value : throw new InvalidOperationException("Nullable object must have a value");
    public T GetValueOrDefault() => value;
    public T GetValueOrDefault(T fallback) => HasValue ? value : fallback;
    public static implicit operator DesktopOptional<T>(T value) => new(value);
    public static explicit operator T(DesktopOptional<T> item) => item.Value;
    public override string ToString() => HasValue ? value?.ToString() ?? "" : "";
}
