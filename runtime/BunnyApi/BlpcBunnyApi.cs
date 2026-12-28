using Terraria.ModLoader;

namespace BlpcBunnyApi;

public sealed class BlpcBunnyApi : Mod
{
    public override void HandlePacket(System.IO.BinaryReader reader, int whoAmI) =>
        InvasionLoader.Receive(reader, whoAmI);

    public override void Unload()
    {
        InvasionLoader.Reset();
        SubworldLoader.Reset();
        TouchButtonLoader.Reset();
        BunnyLoader.Interop.DesktopFrameHooks.Reset();
        BunnyLoader.Interop.DesktopCombat.Reset();
    }
}
