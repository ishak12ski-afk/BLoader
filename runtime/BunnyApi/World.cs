using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace BunnyLoader.Interop;

public static class DesktopWorld
{
    public static string Folder(Mod mod) => Path.Combine(ModLoader.ModPath, mod.Name);
    public static GameArray<int> CoinsSplit(long count) => new(Utils.CoinsSplit(count));
    public static GameArray<LocalizedText> FindAll(LanguageSearchFilter filter) => new(Language.FindAll(filter));
    public static RecipeGroup Register(string name, Func<string> display, int[] items)
    {
        var group = new RecipeGroup(display, items);
        RecipeGroup.RegisterGroup(name, group);
        return group;
    }
    // The storage list may be resized by recipe hooks. Enumerate a fresh array of
    // the same Item instances so changing an ingredient still affects the recipe.
    public static GameArray<Item> Ingredients(ref Recipe recipe) => new(recipe.requiredItem.ToArray());
    public static Utils.TileActionAttempt CutTiles() => DelegateMethods.CutTiles;
    public static void Map(ModTile tile, Color color, DesktopOptional<LocalizedText> label,
        Func<string, int, int, string> format)
    {
        // Only tML's two-argument overload supplies defaults for omitted names.
        var name = label.GetValueOrDefault() ?? LocalizedText.Empty;
        if (format == null) tile.AddMapEntry(color, name);
        else tile.AddMapEntry(color, name, format);
    }
    public static void Map(ModTile tile, Color color, DesktopOptional<LocalizedText> label) =>
        tile.AddMapEntry(color, label.GetValueOrDefault());
    public static void Map(ModWall wall, Color color, DesktopOptional<LocalizedText> label) =>
        wall.AddMapEntry(color, label.GetValueOrDefault());
    public static void Map(ModWall wall, Color color, DesktopOptional<LocalizedText> label,
        Func<string, int, int, string> format)
    {
        var name = label.GetValueOrDefault() ?? LocalizedText.Empty;
        if (format == null) wall.AddMapEntry(color, name);
        else wall.AddMapEntry(color, name, format);
    }
    public static void AnchorAlternateTiles(ref TileObjectData data, GameArray<int> ids) => data.AnchorAlternateTiles = ids;
    public static void AnchorInvalidTiles(ref TileObjectData data, GameArray<int> ids) => data.AnchorInvalidTiles = ids;
    public static void AnchorValidTiles(ref TileObjectData data, GameArray<int> ids) => data.AnchorValidTiles = ids;
    public static SettingsForCharacterPreview WithCode(ref SettingsForCharacterPreview settings, Action<Projectile, bool> action) =>
        settings.WithCode(action.Invoke);

    public static void SetRoomTile(ref int[] tiles, int id, bool belongs)
    {
        if ((uint)id >= TileLoader.TileCount) throw new ArgumentOutOfRangeException(nameof(id));
        int index = Array.IndexOf(tiles, id);
        if (belongs && index < 0) {
            Array.Resize(ref tiles, tiles.Length + 1);
            tiles[^1] = id;
        } else if (!belongs && index >= 0) {
            tiles = Array.FindAll(tiles, t => t != id);
        }
    }
    public static bool IsRoomTile(ref int[] tiles, int id) => Array.IndexOf(tiles, id) >= 0;
    public static int Defense(ref Player player) => player.statDefense;
    public static void SetDefense(ref Player player, int value) => player.statDefense += value - (int)player.statDefense;
    public static float Arrows(ref Player player) => player.arrowDamage.Additive;
    public static void SetArrows(ref Player player, float value) => player.arrowDamage += value - player.arrowDamage.Additive;
    public static bool Flipper(ref Player player) => player.accFlipper;
    public static void SetFlipper(ref Player player, bool value) => player.accFlipper = value;
}
