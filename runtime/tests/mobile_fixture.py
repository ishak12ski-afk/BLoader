"""Build a source-free Bunny v3 probe. The compile-time API stub stays outside the .bl."""
import json
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZIP_DEFLATED, ZipFile

from runtime.binary import compile_cs


STUB = '''using System;
using BunnyLoader.Interop;
using Microsoft.Xna.Framework.Graphics;
using Terraria.Audio;
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]
namespace log4net { public interface ILog { void Info(object message); } }
namespace Microsoft.Xna.Framework.Graphics { public struct Color {
    public byte R;
    public static ref Color Red => throw new NotSupportedException();
} }
namespace Terraria.Audio { public readonly struct LegacySoundStyle { public bool HasValue => false; } }
namespace Terraria.ID {
    public sealed class ContentBoolTable { public bool this[int id] { get => false; set { } } }
    public sealed class ContentIntTable { public int this[int id] { get => 0; set { } } }
    public sealed class ContentTable<T> where T : class { public T this[int id] => null; }
    public static class TileID {
        public static class Sets {
            public sealed class FallingBlockProjectileInfo { }
            public static readonly ContentTable<FallingBlockProjectileInfo> FallingBlockProjectile;
            public static readonly ContentBoolTable Infectable;
            public static readonly ContentIntTable PressurePlate;
        }
    }
    public static class BuffID {
        public static class Sets {
            public sealed class BuffTextHandlerTable { public bool ContainsKey(int type) => false; }
            public static BuffTextHandlerTable BuffTextHandlers => null;
        }
    }
    public static class AmmoID {
        public static class Sets {
            public sealed class LauncherAmmoMatches { public int Count => 0; }
            public static LauncherAmmoMatches SpecificLauncherAmmoProjectileMatches => null;
        }
    }
    public static class SoundID {
        public static ref LegacySoundStyle Item1 => throw new NotSupportedException();
    }
    public static class ContentSamples {
        public static ItemSamples ItemsByType => throw new NotSupportedException();
        public sealed class ItemSamples {
            public Item this[int type] => throw new NotSupportedException();
        }
    }
    public static class RecipeGroups {
        public static ref RecipeGroup Wood => throw new NotSupportedException();
    }
}
public struct Float_FixedArray_3 { public ref float this[int index] => throw new NotSupportedException(); }
namespace BunnyLoader.Interop {
    public readonly struct GameArray<T> where T : unmanaged {
        public ref T this[int i] { get { throw new NotSupportedException(); } }
    }
}
namespace Terraria {
    public readonly struct NPC {
        public readonly struct Spawner {
            public int GroundTileY => 0;
            public int SpawnTileY => 0;
            public int SpawnWallType => 0;
        }
    }
    public readonly struct Player {
        public ref bool hasJumpOption_Cloud => throw new NotSupportedException();
        public ref bool canJumpAgain_Cloud => throw new NotSupportedException();
    }
    public readonly struct RecipeGroup { public bool IsNull => true; }
    public readonly struct Projectile {
        public ref Float_FixedArray_3 ai => throw new NotSupportedException();
    }
    public readonly struct WorldItem {
        public ref int width { get { throw new NotSupportedException(); } }
    }
    public readonly struct Item {
        public ref int type => throw new NotSupportedException();
        public ref byte useStyle => throw new NotSupportedException();
        public ref int armorPenetration => throw new NotSupportedException();
        public ref LegacySoundStyle UseSound => throw new NotSupportedException();
        public bool IsNull => true;
        public ref int damage { get { throw new NotSupportedException(); } }
        public ref int width { get { throw new NotSupportedException(); } }
        public ref int height { get { throw new NotSupportedException(); } }
        public ref float knockBack { get { throw new NotSupportedException(); } }
    }
    public readonly struct Main {
        public static GameArray<Player> player => throw new NotSupportedException();
        public static ref int netMode { get { throw new NotSupportedException(); } }
        public static ref bool dayTime { get { throw new NotSupportedException(); } }
        public static ref GameArray<int> npcFrameCount { get { throw new NotSupportedException(); } }
    }
}
namespace Terraria.GameContent {
    public abstract class NPCInteraction { }
    public static class NPCInteractions {
        public static NPCInteraction Shop(string name = "Shop", string key = null) => throw new NotSupportedException();
    }
}
namespace Terraria.ModLoader {
    using Terraria.GameContent;
    public sealed class AutoloadAttribute : Attribute { public AutoloadAttribute(bool enable) { } }
    public abstract class ModNPC {
        public virtual float SpawnChance(NPC.Spawner spawner) => 0;
        public virtual void RegisterChatButtons(NPCInteractionList list) { }
        public virtual void OnChatButtonClicked(NPCInteraction action) { }
    }
    public sealed class NPCInteractionDatabase { public static NPCInteraction CloseButton; }
    public class NPCInteractionList {
        public NPCInteractionList(int type) { }
        public class Entry { public NPCInteraction NPCInteraction => throw new NotSupportedException(); }
        public Entry Append(NPCInteraction action) => throw new NotSupportedException();
        public Entry InsertBefore(NPCInteraction action, NPCInteraction before) => throw new NotSupportedException();
        public bool IsEnabled(NPCInteraction action) => throw new NotSupportedException();
    }
    public abstract class Mod { public log4net.ILog Logger => throw new NotSupportedException(); }
    public abstract class ModType { public Mod Mod => throw new NotSupportedException(); }
    public abstract class ModItem {
        public ref Item Item { get { throw new NotSupportedException(); } }
        public virtual string Texture => "";
        public virtual void SetDefaults() { }
        public virtual void PostUpdate(WorldItem item) { }
    }
    public abstract class ModProjectile {
        public ref Projectile Projectile => throw new NotSupportedException();
        public virtual string Texture => "";
        public virtual bool PreDraw(Player player, ref Color lightColor) => true;
    }
    public abstract class ModSystem : ModType { public virtual void PostSetupRecipes() { } }
    public static class ModContent {
        public static T GetInstance<T>() where T : class => throw new NotSupportedException();
    }
}
'''

PROBE = '''using System;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
namespace BunnyBinaryProbe;
public sealed class BunnyBinaryProbe : Mod { }
public sealed class ProbeItem : ModItem {
    internal static bool Updated;
    public override string Texture => "Terraria/Images/Item_1";
    public override void PostUpdate(WorldItem item) => Updated = item.width == 23;
    public override void SetDefaults() {
        Item.damage = 37;
        Item.width = 23;
        Item.height = 21;
        Item.knockBack = 2.5f;
        Item.useStyle = 1;
        Item.armorPenetration = 3;
        Item.UseSound = Terraria.ID.SoundID.Item1;
    }
}
public sealed class ProbeProjectile : ModProjectile {
    public override string Texture => "Terraria/Images/Projectile_1";
    public override bool PreDraw(Player player, ref Color lightColor) {
        lightColor = Color.Red;
        Projectile.ai[1] = 7f;
        return !base.PreDraw(player, ref lightColor);
    }
}
public abstract class VendorBase : ModNPC { }
[Autoload(false)]
public sealed class Vendor : VendorBase {
    public override float SpawnChance(NPC.Spawner s) => s.GroundTileY == s.SpawnTileY ? 1f : 0f;
    public NPCInteraction LastClick, Buy;
    public override void RegisterChatButtons(NPCInteractionList list) {
        base.RegisterChatButtons(list);
        Buy = list.InsertBefore(NPCInteractions.Shop(), NPCInteractionDatabase.CloseButton).NPCInteraction;
    }
    public override void OnChatButtonClicked(NPCInteraction action) => LastClick = action;
}
public sealed class ProbeSystem : ModSystem {
    public override void PostSetupRecipes() {
        var player = Main.player[0];
        bool enabled = player.hasJumpOption_Cloud;
        bool available = player.canJumpAgain_Cloud;
        try {
            player.hasJumpOption_Cloud = player.canJumpAgain_Cloud = true;
            if (!Main.player[0].hasJumpOption_Cloud || !Main.player[0].canJumpAgain_Cloud)
                throw new InvalidOperationException("BunnyBinaryProbe: jump flags failed");
        } finally {
            player.hasJumpOption_Cloud = enabled;
            player.canJumpAgain_Cloud = available;
        }
        var vendor = new Vendor();
        ModNPC mobileBase = vendor;
        var table = Terraria.ID.TileID.Sets.Infectable;
        bool old = table[1];
        try {
            table[1] = !old;
            if (Terraria.ID.TileID.Sets.Infectable[1] == old ||
                Terraria.ID.TileID.Sets.PressurePlate[-1] != -1 ||
                Terraria.ID.TileID.Sets.FallingBlockProjectile[53] == null ||
                Terraria.ID.AmmoID.Sets.SpecificLauncherAmmoProjectileMatches.Count == 0 ||
                Terraria.ID.BuffID.Sets.BuffTextHandlers.ContainsKey(-1) ||
                mobileBase.SpawnChance(default) != 1f)
                throw new InvalidOperationException("BunnyBinaryProbe: content tables or spawn dispatch failed");
        } finally { table[1] = old; }
        var options = new NPCInteractionList(17);
        options.Append(NPCInteractionDatabase.CloseButton);
        mobileBase.RegisterChatButtons(options);
        mobileBase.OnChatButtonClicked(vendor.Buy);
        if (vendor.Buy == null || vendor.LastClick != vendor.Buy || !options.IsEnabled(vendor.Buy))
            throw new InvalidOperationException("BunnyBinaryProbe: NPC interaction dispatch failed");
        var probe = ModContent.GetInstance<ProbeItem>();
        probe.SetDefaults();
        if (probe.Item.damage != 37 || probe.Item.width != 23 ||
            probe.Item.height != 21 || probe.Item.knockBack != 2.5f)
            throw new InvalidOperationException("BunnyBinaryProbe: item fields failed");
        if (Main.netMode < 0 || Main.netMode > 2 || Main.npcFrameCount[1] < 1)
            throw new InvalidOperationException("BunnyBinaryProbe: static fields failed");
        var sound = probe.Item.UseSound;
        if (probe.Item.IsNull || probe.Item.useStyle != 1 || probe.Item.armorPenetration != 3 || !sound.HasValue)
            throw new InvalidOperationException("BunnyBinaryProbe: item properties failed");
        // Use the loader's virtual slots so both calls pass through the desktop overrides.
        ((ModItem)probe).PostUpdate(default);
        ModProjectile shot = ModContent.GetInstance<ProbeProjectile>();
        Color light = default;
        if (!ProbeItem.Updated || shot.PreDraw(default, ref light) || light.R != 255 || shot.Projectile.ai[1] != 7f)
            throw new InvalidOperationException("BunnyBinaryProbe: hook dispatch failed");
        var sample = Terraria.ID.ContentSamples.ItemsByType[9];
        var wood = Terraria.ID.RecipeGroups.Wood;
        if (sample.IsNull || sample.type != 9 || wood.IsNull)
            throw new InvalidOperationException("BunnyBinaryProbe: item samples or recipe groups failed");
        Mod.Logger.Info(Main.dayTime ? "Bunny binary API passed (day)" : "Bunny binary API passed (night)");
    }
}
'''


def make_package(folder: Path) -> Path:
    folder.mkdir(parents=True, exist_ok=True)
    package = folder / 'BunnyBinaryProbe.bl'
    manifest = dict(blVersion=3, id=package.stem, name='Bunny binary probe', version='1.0',
                    uid='692955d7-65fd-4ab9-9ea0-9452bc6cc955')
    with TemporaryDirectory(prefix='blpc-mobile-') as tmp:
        stub = Path(tmp).resolve() / 'BunnyLoader.cs'
        probe = stub.with_name('BunnyBinaryProbe.cs')
        stub.write_text(STUB, encoding='utf-8')
        probe.write_text(PROBE, encoding='utf-8')
        compile_cs(stub.with_suffix('.dll'), [stub], [])
        compile_cs(probe.with_suffix('.dll'), [probe], [stub.with_suffix('.dll')])
        with ZipFile(package, 'x', compression=ZIP_DEFLATED) as archive:
            archive.writestr('manifest.json', json.dumps(manifest))
            archive.write(probe.with_suffix('.dll'), 'BunnyBinaryProbe.dll')
    return package
