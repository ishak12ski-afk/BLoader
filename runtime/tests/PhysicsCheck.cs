using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using PhysicsOverhaul.Core;
using PhysicsOverhaul.Content;

namespace BlpcPhysicsCheck;

public sealed class PhysicsCheck : ModSystem
{
    public override void PostSetupRecipes()
    {
        if (!Main.dedServ || !Environment.GetCommandLineArgs().Contains("-testservermodloading"))
            throw new InvalidOperationException("Temporary test server only");
        var mod = ModContent.GetInstance<PhysicsGun>().Mod;
        var items = mod.GetContent<ModItem>().ToArray();
        int gun = ModContent.ItemType<PhysicsGun>();
        if (gun < ItemID.Count || !Main.recipe.Take(Recipe.numRecipes).Any(r => r.createItem.type == gun))
            throw new InvalidOperationException("Missing physics gun recipe");
        if (mod.GetFileBytes("Content/Effects/GrabBeam.blfx") is not {Length: > 1000})
            throw new InvalidOperationException("Missing desktop shader");
        var sim = new BlockPhysics();
        var body = Body.Block(100, 40, TileID.Stone);
        var terrain = new[] { Body.Rect(100, 120, 100, 8) };
        sim.Blocks.Add(body);
        sim.Step((b, p) => terrain);
        if (!(body.y > 40 && body.vy > 0)) throw new InvalidOperationException("Gravity");
        for (int i = 1; i < 180; i++) sim.Step((b, p) => terrain);
        Mod.Logger.Info($"Physics collision y={body.y}, vy={body.vy}, items={items.Length}");
        if (!(Math.Abs(body.y - 104) < 1 && Math.Abs(body.vy) < 1))
            throw new InvalidOperationException("Floor collision");
        // Exercise the non-public desktop mining overloads with a disposable tile.
        Main.maxTilesX = 4200;
        Main.maxTilesY = 1200;
        WorldGen.clearWorld();
        Main.myPlayer = 0;
        Main.player[0] = new Player();
        var tile = Main.tile[200, 200];
        tile.HasTile = true;
        tile.TileType = TileID.Stone;
        tile.WallType = WallID.Stone;
        var bridge = typeof(BunnyLoader.Interop.DesktopMining);
        object Call(string method, params object[] args) =>
            bridge.GetMethod(method, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Invoke(null, args);
        object[] drops = { null, 200, 200, tile, 0, 0, 0, 0, false };
        Call("TileDrops", drops);
        if ((int)drops[4] != ItemID.StoneBlock || (int)drops[5] != 1 ||
            (int)Call("WallDrops", null, tile) != ItemID.StoneWall ||
            (int)Call("GetPickaxeDamage", Main.player[0], 200, 200, 250, 0, tile) <= 0)
            throw new InvalidOperationException("Mining drops or pickaxe damage");
        Mod.Logger.Info("BLPC physics checks passed");
    }
}
