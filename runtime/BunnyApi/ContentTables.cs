using System;
using System.Collections;
using System.Collections.Generic;
using BunnyLoader.Interop;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terraria
{
    public static class GameListExtensions
    {
        public static void Add(this GameObject list, int value) => new GameList(list).Add(value);
    }
}

namespace Terraria.ModLoader
{
    public abstract class GlobalType : ModType
    {
        public short StaticIndex { get; internal set; } = -1;
        public virtual bool InstancePerEntity => false;
    }
}

namespace Terraria.ID
{
    // Resolve arrays on every access. tML resizes them when registering content.
    public sealed class ContentTable<T> where T : class
    {
        private readonly Func<T[]> data;
        internal ContentTable(Func<T[]> data) => this.data = data;
        public T this[int type] {
            get { var a = data(); return (uint)type < a.Length ? a[type] : null; }
            set => data()[type] = value;
        }
    }

    public sealed class ContentIntTable
    {
        private readonly Func<int[]> data;
        internal ContentIntTable(Func<int[]> data) => this.data = data;
        public int this[int type] {
            get { var a = data(); return (uint)type < a.Length ? a[type] : -1; }
            set => data()[type] = value;
        }
    }

    public sealed class ContentBoolTable : IEnumerable<int>
    {
        private readonly Func<bool[]> data;
        private readonly HashSet<int> local;
        public ContentBoolTable() => local = new();
        internal ContentBoolTable(Func<bool[]> data) => this.data = data;
        public bool this[int type] {
            get {
                if (local != null) return local.Contains(type);
                var a = data();
                return (uint)type < a.Length && a[type];
            }
            set {
                if (local == null) data()[type] = value;
                else if (value) local.Add(type);
                else local.Remove(type);
            }
        }
        public void Add(int type) => this[type] = true;
        public IEnumerator<int> GetEnumerator() {
            if (local != null) {
                foreach (int i in local) yield return i;
            } else {
                var a = data();
                for (int i = 0; i < a.Length; ++i) if (a[i]) yield return i;
            }
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

namespace BunnyLoader.Interop
{
    public sealed class PortraitOffsetTable
    {
        private readonly Dictionary<int, Vector2> data = new();
        public Vector2 this[int type] { get => data[type]; set => data[type] = value; }
        public bool ContainsKey(int type) => data.ContainsKey(type);
        public bool TryGetValue(int type, out Vector2 value) => data.TryGetValue(type, out value);
        public void Add(int type, Vector2 value) => data.Add(type, value);
        public bool Remove(int type) => data.Remove(type);
        internal void Clear() => data.Clear();
    }

    public sealed class LauncherAmmoMatches
    {
        private static Dictionary<int, Dictionary<int, int>> Data => AmmoID.Sets.SpecificLauncherAmmoProjectileMatches;
        public int Count => Data.Count;
        public Dictionary<int,int> this[int launcher] {
            get => Data[launcher];
            set => Data[launcher] = value ?? throw new ArgumentNullException(nameof(value));
        }
        public void Add(int launcher, Dictionary<int,int> matches) =>
            Data.Add(launcher, matches ?? throw new ArgumentNullException(nameof(matches)));
        public bool ContainsKey(int launcher) => Data.ContainsKey(launcher);
        public bool TryGetValue(int launcher, out Dictionary<int,int> matches) => Data.TryGetValue(launcher, out matches);
        public bool Remove(int launcher) => Data.Remove(launcher);
    }

    public static partial class DesktopCatalog
    {
        public static ContentBoolTable Infectable { get; } = new(() => TileID.Sets.Infectable);
        public static ContentBoolTable IsInteractable { get; } = new(() => ProjectileID.Sets.IsInteractable);
        public static ContentIntTable PressurePlate { get; } = new(() => TileID.Sets.PressurePlate);
        public static ContentTable<TileID.Sets.FallingBlockProjectileInfo> FallingBlockProjectile { get; } = new(() => TileID.Sets.FallingBlockProjectile);
        public static ContentTable<ProjectileID.Sets.FallingBlockTileItemInfo> FallingBlockTileItem { get; } = new(() => ProjectileID.Sets.FallingBlockTileItem);
        public static ContentTable<ItemID.Sets.SandgunAmmoInfo> SandgunAmmoProjectileData { get; } = new(() => ItemID.Sets.SandgunAmmoProjectileData);
        public static LauncherAmmoMatches SpecificLauncherAmmoProjectileMatches { get; } = new();
        public static PortraitOffsetTable NPCPortraitsCloseUpOffsets { get; } = new();
        public static PortraitOffsetTable NPCPortraitsFullBodyRetroOffsets { get; } = new();

        // Desktop SpawnTileY is the selected surface tile.
        public static int GroundTileY(in NPCSpawnInfo info) => info.SpawnTileY;
        public static int SpawnWallType(in NPCSpawnInfo info) =>
            WorldGen.InWorld(info.SpawnTileX, info.SpawnTileY, 0) ? Main.tile[info.SpawnTileX, info.SpawnTileY].WallType : -1;
    }
}
