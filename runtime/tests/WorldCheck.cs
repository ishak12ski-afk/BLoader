using System;
using System.Linq;
using Terraria;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;
using Terraria.WorldBuilding;

namespace BlpcWorldCheck;

// Only compiled in an isolated -testservermodloading process. No network
// listener, cloud access, user saves or permanent worlds are involved.
public sealed class WorldCheck : ModSystem
{
    public override void PostSetupRecipes()
    {
        if (!Main.dedServ || !Environment.GetCommandLineArgs().Contains("-testservermodloading") ||
            !ModLoader.TryGetMod("Split", out var split)) throw new InvalidOperationException("Test profile required");
        var world = split.Find<ModSystem>("SplitWorld");
        Main.maxTilesX = 4200;
        Main.maxTilesY = 1200;
        Main.GameMode = 0;
        Main.worldName = "BLPC World Test";
        Main.ActiveWorldFileData = WorldFile.CreateMetadata(Main.worldName, false, 0);
        Main.ActiveWorldFileData.SetSeed("3193844");
        Main.rand = new UnifiedRandom(Main.ActiveWorldFileData.Seed);
        WorldGen.generatingWorld = WorldGen.gen = true;
        Mod.Logger.Info("Starting in-memory world generation");
        try {
            WorldGen.clearWorld();
            WorldGen.GenerateWorld(Main.ActiveWorldFileData.Seed, new GenerationProgress());
        } finally { WorldGen.generatingWorld = WorldGen.gen = false; }
        var data = new TagCompound();
        world.SaveWorldData(data);
        var ship = data.GetIntArray("StrandedShipRegion");
        Mod.Logger.Info("Split features: " + string.Join(", ", data.GetList<string>("generatedFeatures")) +
                        ". Ship: " + string.Join(",", ship));
        if (ship.Length != 4 || ship[2] < 1 || ship[3] < 1 || ship[0] < 0 || ship[1] < 0 ||
            ship[0] + ship[2] > Main.maxTilesX || ship[1] + ship[3] > Main.maxTilesY)
            throw new InvalidOperationException("Missing or invalid ship region");
        world.OnWorldUnload();
        world.OnWorldLoad();
        world.LoadWorldData(data);
        world.PostUpdateWorld();
        var reloaded = new TagCompound();
        world.SaveWorldData(reloaded);
        if (!ship.SequenceEqual(reloaded.GetIntArray("StrandedShipRegion")))
            throw new InvalidOperationException("Ship region changed on reload");
        Mod.Logger.Info("Split world checks passed");
    }
}
