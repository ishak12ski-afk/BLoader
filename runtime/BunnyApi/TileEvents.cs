using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Terraria;
using Terraria.ObjectData;

namespace BunnyLoader.Interop;

public static class DesktopTileEvents
{
    private static readonly Lazy<Action<int,int>> wire = new(() =>
        typeof(Wiring).GetMethod("HitWireSingle", BindingFlags.Static | BindingFlags.NonPublic,
            null, new [] { typeof(int), typeof(int) }, null).CreateDelegate<Action<int,int>>());
    public static void HitWireSingle(int x, int y) => wire.Value(x, y);

    [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "readOnlyData")]
    private static extern ref bool Locked(TileObjectData unused);
    public static bool ReadOnly => Locked(null);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "UpdateWorld_OvergroundTile")]
    public static extern void UpdateWorld_OvergroundTile(WorldGen unused, int x, int y, bool check, int type);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "KillTile_DropItems")]
    public static extern void KillTile_DropItems(WorldGen unused, int x, int y, Tile tile, bool large, bool all = false);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "TileInteractionsMouseOver")]
    public static extern void TileInteractionsMouseOver(Player player, int x, int y);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "TileInteractionsUse")]
    public static extern void TileInteractionsUse(Player player, int x, int y);
}
