// Desktop views over tML storage used by the Bunny projectile and asset APIs.
// See BUNNY-LOADER-NOTICE.md. No native addresses or copied projectile state.
using System;
using BunnyLoader.Interop;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

// Bunny declares the projectile arrays in the global namespace. Its dynamic
// arrays expose Length as a field, including in compiled mod instructions.
public struct Float_FixedArray_3
{
    public const int Length = 3;
    private float[] values;
    public Float_FixedArray_3(float[] values) => this.values = values;
    public ref float this[int index]
    {
        get
        {
            if ((uint)index >= Length) throw new IndexOutOfRangeException();
            // A default fixed array is zero-initialized on mobile.
            values ??= new float[Length];
            return ref values[index];
        }
    }
}

public readonly struct Vector2_DynamicArray_120
{
    private readonly Vector2[] values;
    public readonly int Length;
    public Vector2_DynamicArray_120(Vector2[] values)
    {
        this.values = values;
        Length = Math.Min(120, values?.Length ?? 0);
    }
    public ref Vector2 this[int index] => ref values.AsSpan(0, Length)[index];
    public ReadOnlySpan<Vector2> AsReadOnlySpan(int length) => values.AsSpan(0, Length).Slice(0, length);
}

public readonly struct Float_DynamicArray_120
{
    private readonly float[] values;
    public readonly int Length;
    public Float_DynamicArray_120(float[] values)
    {
        this.values = values;
        Length = Math.Min(120, values?.Length ?? 0);
    }
    public ref float this[int index] => ref values.AsSpan(0, Length)[index];
    public ReadOnlySpan<float> AsReadOnlySpan(int length) => values.AsSpan(0, Length).Slice(0, length);
}

public readonly struct Int_DynamicArray_120
{
    private readonly int[] values;
    public readonly int Length;
    public Int_DynamicArray_120(int[] values)
    {
        this.values = values;
        Length = Math.Min(120, values?.Length ?? 0);
    }
    public ref int this[int index] => ref values.AsSpan(0, Length)[index];
    public ReadOnlySpan<int> AsReadOnlySpan(int length) => values.AsSpan(0, Length).Slice(0, length);
}

public readonly struct DictionaryIntArray
{
    private readonly int[] values;
    public DictionaryIntArray(int[] values) => this.values = values;
    public int this[int index]
    {
        get => values[index];
        set => values[index] = value;
    }
}

namespace ReLogic.Content
{
    public readonly struct AssetArray<T> : IGameObject where T : class
    {
        private readonly Asset<T>[] values;
        public AssetArray(Asset<T>[] values) => this.values = values;
        object IGameObject.ManagedValue => values;
        public bool IsNull => values == null;
        public int Length => values?.Length ?? 0;
        public Asset<T> this[int index]
        {
            get => values[index];
            set
            {
                value?.Wait?.Invoke();
                values[index] = value;
            }
        }
        public AssetArray<T> Resized(int length)
        {
            var copy = new Asset<T>[length];
            values.AsSpan(0, Math.Min(length, Length)).CopyTo(copy);
            return new AssetArray<T>(copy);
        }

        // In ReLogic, Wait is a completion delegate rather than a method.
        public static void WaitForAsset(Asset<T> asset) => asset.Wait?.Invoke();
    }
}

namespace Terraria.GameContent
{
    // tML can resize TextureAssets during a reload. Cache only the accessors.
    public sealed class TextureAssetArray
    {
        private readonly Func<Asset<Texture2D>[]> read;
        private readonly Action<int> load;

        private TextureAssetArray(Func<Asset<Texture2D>[]> read, Action<int> load = null)
        {
            this.read = read;
            this.load = load;
        }

        public int Length => read().Length;
        public Asset<Texture2D> this[int index]
        {
            get
            {
                var asset = read()[index];
                if (asset != null && !asset.IsLoaded && !Main.dedServ)
                {
                    if (asset.State == AssetState.NotLoaded && load != null && Main.instance != null)
                    {
                        load(index);
                        asset = read()[index];
                    }
                    asset?.Wait?.Invoke();
                }
                return asset;
            }
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                value.Wait?.Invoke();
                read()[index] = value;
            }
        }

        // These static fields avoid a collision with the indexer's Item name.
        public static readonly TextureAssetArray ForTile = new(() => TextureAssets.Tile, i => Main.instance.LoadTiles(i));
        public static readonly TextureAssetArray ForItem = new(() => TextureAssets.Item, i => Main.instance.LoadItem(i));
        public static readonly TextureAssetArray ForProjectile = new(() => TextureAssets.Projectile, i => Main.instance.LoadProjectile(i));
        public static readonly TextureAssetArray ForNpc = new(() => TextureAssets.Npc, i => Main.instance.LoadNPC(i));
        public static readonly TextureAssetArray ForGore = new(() => TextureAssets.Gore, i => Main.instance.LoadGore(i));
        public static readonly TextureAssetArray ForNpcHead = new(() => TextureAssets.NpcHead);
        public static readonly TextureAssetArray ForPlayerHair = new(() => TextureAssets.PlayerHair, i => Main.instance.LoadHair(i));
        public static readonly TextureAssetArray ForPlayerHairAlt = new(() => TextureAssets.PlayerHairAlt, i => Main.instance.LoadHair(i));
        public static readonly TextureAssetArray ForBackground = new(() => TextureAssets.Background, i => Main.instance.LoadBackground(i));
        public static readonly TextureAssetArray ForCloud = new(() => TextureAssets.Cloud);
    }
}
