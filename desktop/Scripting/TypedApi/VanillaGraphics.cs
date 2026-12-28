namespace Terraria.Graphics.CameraModifiers
{
    public interface IModCameraModifier : ICameraModifier { }
}

namespace Terraria.Graphics.Renderers
{
    public interface IModParticle : IParticle { }
}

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
