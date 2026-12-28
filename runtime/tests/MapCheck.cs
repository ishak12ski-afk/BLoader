using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;
using Terraria.Localization;

namespace BlpcMapCheck;

public sealed class MapCheck : ModSystem
{
    public override void PostSetupRecipes()
    {
        if (!Main.dedServ || !Environment.GetCommandLineArgs().Contains("-testservermodloading"))
            throw new InvalidOperationException("Temporary test server only");
        var loader = typeof(Mod).Assembly.GetType("Terraria.ModLoader.MapLoader", true);
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic;
        int missing = 0, count = 0;
        foreach (var key in new[] {"tileEntries", "wallEntries"}) {
            var entries = (IDictionary)loader.GetField(key, all | BindingFlags.Static).GetValue(null);
            foreach (DictionaryEntry pair in entries) {
                foreach (object entry in (IEnumerable)pair.Value) {
                    count++;
                    if (entry.GetType().GetField("name", all | BindingFlags.Instance).GetValue(entry) is LocalizedText) continue;
                    if (++missing <= 5) {
                        int id = (ushort)pair.Key;
                        string owner = key == "tileEntries" ? TileLoader.GetTile(id)?.FullName : WallLoader.GetWall(id)?.FullName;
                        Mod.Logger.Error("Missing map name " + owner);
                    }
                }
            }
        }
        Mod.Logger.Info($"Map entries checked {count}, missing {missing}");
        // Dedicated servers skip FinishSetup. Exercise its client branch in
        // this disposable process with an in-memory legend and no graphics.
        var legend = typeof(Lang).GetField("_mapLegendCache", all | BindingFlags.Static);
        var previous = legend.GetValue(null);
        if (previous == null)
            legend.SetValue(null, Activator.CreateInstance(legend.FieldType, all | BindingFlags.Instance, null, new object[] { 0 }, null));
        try {
            Main.dedServ = false;
            loader.GetMethod("FinishSetup", all | BindingFlags.Static).Invoke(null, null);
        } finally {
            Main.dedServ = true;
            legend.SetValue(null, previous);
        }
        Mod.Logger.Info("MapLoader.FinishSetup passed");
        var split = ModLoader.GetMod("Split");
        var textures = split.Code.GetType("Split.SplitTextures", true);
        var instance = (ILoadable)Activator.CreateInstance(textures, true);
        instance.Unload();
        if (count == 0 || missing > 0) throw new InvalidOperationException("Invalid map entries");
        Mod.Logger.Info("BLPC map and texture checks passed");
    }
}
