using Terraria;
using Terraria.ModLoader;

namespace BunnyLoader.Interop;

public static class DesktopMining
{
    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.Method, Name = "GetPickaxeDamage")]
    public static extern int GetPickaxeDamage(Player player, int x, int y, int power, int buffer, Tile tile);

    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.StaticMethod, Name = "KillWall_GetItemDrops")]
    public static extern int WallDrops(WorldGen instance, Tile tile);

    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.StaticMethod, Name = "KillTile_GetItemDrops")]
    public static extern void TileDrops(WorldGen instance, int x, int y, Tile tile, out int type, out int count,
        out int extra, out int extraCount, bool large);
}

// Slot indices and network identity can both be reused in single-player.
public sealed class ShotGeneration : GlobalProjectile
{
    private static uint generation;
    public override bool InstancePerEntity => true;
    public uint Key { get; private set; }
    public override void OnSpawn(Projectile projectile, Terraria.DataStructures.IEntitySource source) =>
        Key = unchecked(++generation);
}
