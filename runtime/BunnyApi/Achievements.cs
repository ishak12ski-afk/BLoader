using System.Linq;

namespace Terraria.ModLoader;

// Desktop ModAchievement already owns registration, progress and notifications.
// Query tML directly so that this count also follows mod reloads.
public static class AchievementLoader
{
    public static int AchievementCount => ModContent.GetContent<ModAchievement>().Count();
}
