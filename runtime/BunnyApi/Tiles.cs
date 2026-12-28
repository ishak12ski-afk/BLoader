using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace BunnyLoader.Interop;

public static class DesktopTiles
{
    // Bunny exposes a ref indexer backed by 32 reusable handles per thread.
    // A tML Tile is itself a handle. Its properties still write to the live map.
    [ThreadStatic] private static Tile[] slots;
    [ThreadStatic] private static int slot;

    public static ref Tile At(ref Tilemap map, int x, int y)
    {
        // Preserve the desktop bounds check. default(Tile) aliases the origin,
        // so returning it as a writable out-of-world tile would corrupt (0, 0).
        return ref Writable(map[x, y]);
    }

    public static ref Tile Writable(Tile tile)
    {
        var ring = slots ??= new Tile[32];
        slot = (slot + 1) & 31;
        ring[slot] = tile;
        return ref ring[slot];
    }

    public static ref Tile At(ref Tilemap map, Point position) => ref At(ref map, position.X, position.Y);

    // Desktop getters return managed references. Bunny passes these properties by value.
    public static ushort ReadType(ref Tile tile) => tile.TileType;
    public static void WriteType(ref Tile tile, ushort type) => tile.TileType = type;
    public static ushort ReadWall(ref Tile tile) => tile.WallType;
    public static void WriteWall(ref Tile tile, ushort type) => tile.WallType = type;
    public static short ReadFrameX(ref Tile tile) => tile.TileFrameX;
    public static void WriteFrameX(ref Tile tile, short frame) => tile.TileFrameX = frame;
    public static short ReadFrameY(ref Tile tile) => tile.TileFrameY;
    public static void WriteFrameY(ref Tile tile, short frame) => tile.TileFrameY = frame;
    public static byte ReadLiquid(ref Tile tile) => tile.LiquidAmount;
    public static void WriteLiquid(ref Tile tile, byte amount) => tile.LiquidAmount = amount;
    public static byte ReadLiquidType(ref Tile tile) => checked((byte)tile.LiquidType);

    public static int DustAmount(bool fail, Tile tile)
    {
        // In this tML build Tile.GetHashCode() returns TileId, x * height + y.
        // Verify identity before passing coordinates to modded NumDust hooks.
        var map = Main.tile;
        uint id = unchecked((uint)tile.GetHashCode());
        if (map.Height == 0 || id >= (uint)map.Width * map.Height)
            throw new ArgumentOutOfRangeException(nameof(tile));
        int x = (int)(id / map.Height), y = (int)(id % map.Height);
        if (map[x, y] != tile) throw new NotSupportedException("Unknown desktop tile coordinate layout");
        return WorldGen.KillTile_GetTileDustAmount(fail, tile, x, y);
    }
}
