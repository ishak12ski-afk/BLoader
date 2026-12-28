// Mobile-facing names with the native Windows Terraria contracts.
namespace Terraria.Graphics.CameraModifiers
{
    public interface IModCameraModifier : ICameraModifier { }
}

namespace Terraria.Graphics.Renderers
{
    public interface IModParticle : IParticle { }
}

// Adapted from Bunny Loader's Terraria/ModLoader/UI/UICommon.cs.
namespace Terraria.ModLoader.UI
{
    public static class UICommon
    {
        public static void TooltipMouseText(string text)
        {
            Terraria.Main.hoverItemName = text;
            Terraria.Main.LocalPlayer.mouseInterface = true;
        }
    }
}
