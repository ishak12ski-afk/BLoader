using System.Linq;

namespace Terraria.ModLoader;

public static class AchievementLoader
{
    public static int AchievementCount => ModContent.GetContent<ModAchievement>().Count();
}
