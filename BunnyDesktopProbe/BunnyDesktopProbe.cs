using Terraria;
using Terraria.ModLoader;

namespace BunnyDesktopProbe;

public sealed class BunnyDesktopProbe : Mod
{
}

public sealed class DoubleDamage : GlobalItem
{
    public override void SetDefaults(Item item)
    {
        if (item.damage > 0)
            item.damage *= 2;
    }
}
