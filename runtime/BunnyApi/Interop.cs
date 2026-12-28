// Managed equivalents for BunnyLoader/Interop/GameTypes.cs. See BUNNY-LOADER-NOTICE.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BunnyLoader.Interop;

// A desktop reference is kept alive by the GC. There is no Android object address.
public interface IGameObject
{
    bool IsNull { get; }
    object ManagedValue { get; }
    nint Pointer => DesktopIdentity.Id(ManagedValue);
}

public readonly struct GameObject : IGameObject, IEquatable<GameObject>
{
    public object ManagedValue { get; }
    public GameObject(object value) => ManagedValue = GameInterop.Unwrap(value);
    public GameObject(nint id) => ManagedValue = DesktopIdentity.Resolve<object>(id);
    public nint Pointer => DesktopIdentity.Id(ManagedValue);
    public bool IsNull => ManagedValue == null;
    public string ClassName => GameInterop.ClassNameOf(ManagedValue);
    public bool Equals(GameObject other) => ReferenceEquals(ManagedValue, other.ManagedValue);
    public override bool Equals(object obj) => obj is GameObject other && Equals(other);
    public override int GetHashCode() => IsNull ? 0 : RuntimeHelpers.GetHashCode(ManagedValue);
    public static bool operator ==(GameObject a, GameObject b) => a.Equals(b);
    public static bool operator !=(GameObject a, GameObject b) => !a.Equals(b);
    public override string ToString() => ClassName;
}

public readonly struct GameString : IGameObject
{
    private readonly string value;
    public GameString(string value) => this.value = value;
    public GameString(nint id) : this(DesktopIdentity.Resolve<string>(id)) { }
    public nint Pointer => DesktopIdentity.Id(value);
    public static string Read(nint id) => DesktopIdentity.Resolve<string>(id);
    object IGameObject.ManagedValue => value;
    public bool IsNull => value == null;
    public int Length => value?.Length ?? 0;
    public override string ToString() => value;
    public static string Read(GameString s) => s.value;
    public static GameString From(string value) => new GameString(value);
    public static implicit operator string(GameString s) => s.value;
    public static implicit operator GameString(string value) => From(value);
}

[CollectionBuilder(typeof(GameArrayBuilder), nameof(GameArrayBuilder.Create))]
public readonly struct GameArray<T> : IGameObject, IEnumerable<T>
{
    private readonly T[] values;

    // This constructor is a live view. Bunny's implicit conversions copy the elements.
    public GameArray(T[] values) => this.values = values;
    object IGameObject.ManagedValue => values;
    public bool IsNull => values == null;
    public int Length => values?.Length ?? 0;
    public ref T this[int index] => ref values[index];
    public Span<T> AsSpan() => values.AsSpan();
    public Span<T>.Enumerator GetEnumerator() => AsSpan().GetEnumerator();
    IEnumerator<T> IEnumerable<T>.GetEnumerator() =>
        ((IEnumerable<T>)(values ?? Array.Empty<T>())).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => (values ?? Array.Empty<T>()).GetEnumerator();

    public static GameArray<T> New(GameClass element, int length)
    {
        if (element == null || !element.Matches(typeof(T)))
            throw new ArgumentException($"Expected an array of {typeof(T)}.", nameof(element));
        return new GameArray<T>(new T[length]);
    }

    public GameArray<T> Resized(int length)
    {
        var copy = new T[length];
        AsSpan().Slice(0, Math.Min(length, Length)).CopyTo(copy);
        return new GameArray<T>(copy);
    }

    public static implicit operator T[](GameArray<T> array) => array.AsSpan().ToArray();
    public static implicit operator GameArray<T>(T[] values) => GameArrayBuilder.Create<T>(values);
}

public static class GameArrayBuilder
{
    public static GameArray<T> Create<T>(ReadOnlySpan<T> items) => new GameArray<T>(items.ToArray());
}

public readonly struct GameArray2D<T> : IGameObject
{
    private readonly T[,] values;
    public GameArray2D(T[,] values) => this.values = values;
    object IGameObject.ManagedValue => values;
    public bool IsNull => values == null;
    public int GetLength(int dimension) => values.GetLength(dimension);
    public ref T this[int i, int j] => ref values[i, j];
    public static implicit operator GameArray2D<T>(T[,] values) => new GameArray2D<T>(values);
}

public readonly struct GameNullable<T> where T : struct
{
    private readonly T? value;
    public GameNullable(T value) => this.value = value;
    public bool HasValue => value.HasValue;
    public T Value => value.Value;
    public T GetValueOrDefault(T fallback = default) => value ?? fallback;
    public static implicit operator T?(GameNullable<T> v) => v.value;
    public static implicit operator GameNullable<T>(T? v) =>
        v.HasValue ? new GameNullable<T>(v.Value) : default;
    public static implicit operator GameNullable<T>(T v) => new GameNullable<T>(v);
    public override string ToString() => HasValue ? Value.ToString() : "null";
}

public sealed class GameHandle : IDisposable
{
    public GameObject Target { get; private set; }
    public GameHandle(object target) => Target = new GameObject(target);
    public void Dispose() => Target = default;
}
