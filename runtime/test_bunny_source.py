"""Source adapter unit tests. Never execute code taken from Bunny archives."""
from pathlib import Path
import sys
import unittest
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from runtime.bunny_source import adapt_source


class BunnySourceTests(unittest.TestCase):
    def adapted(self, source):
        result = adapt_source(source)
        self.assertEqual(result, adapt_source(result), 'Conversion must be idempotent')
        return result

    def test_literals_and_directives(self):
        source = r'''using Terraria;
// Main.IsJourneyMode
/* Main.IsJourneyMode */
    #region Main.IsJourneyMode
var a = "Main.IsJourneyMode";
var b = @"Main.IsJourneyMode ""more""";
var c = $"Main.IsJourneyMode {Foo("Main.IsJourneyMode")}";
var d = """Main.IsJourneyMode""";
var e = 'x';
var f = $@"{x + 1} {{Main.IsJourneyMode}}";
#endregion
return Main.IsJourneyMode;
'''
        self.assertEqual(self.adapted(source), source.replace(
            'return Main.IsJourneyMode;', 'return Main.GameModeInfo.IsJourneyMode;'))

    def test_color_namespace(self):
        source = 'using Microsoft.Xna.Framework.Graphics;\nclass X { Color value; }'
        self.assertIn('using Color = Microsoft.Xna.Framework.Color;', self.adapted(source))
        self.assertEqual(self.adapted('using Microsoft.Xna.Framework;\n' + source),
                         'using Microsoft.Xna.Framework;\n' + source)
        self.assertEqual(self.adapted('using MyColor = Microsoft.Xna.Framework.Graphics.Color;'),
                         'using MyColor = Microsoft.Xna.Framework.Color;')

    def test_draw_hooks(self):
        source = '''using Terraria;
class Flail : ModProjectile {
    public override bool PreDraw(Player player, ref Color c) {
        return base.PreDraw(player, ref c);
    }
    public override bool PreDrawExtras(Player player) {
        return base.PreDrawExtras(player);
    }
}
class G : GlobalProjectile {
    public override void PostDraw(Projectile shot, Player player, Color c) => base.PostDraw(shot, player, c);
}'''
        result = self.adapted(source)
        self.assertIn('PreDraw(ref Color c)', result)
        self.assertIn('base.PreDraw(ref c)', result)
        self.assertIn('base.PreDrawExtras()', result)
        self.assertIn('PostDraw(Projectile shot, Color c) => base.PostDraw(shot, c)', result)

    def test_default_draw(self):
        source = '''using Terraria;
class Bullet : ModProjectile {
 public override bool PreDraw(Player player, ref Color lightColor) {
   var data = Projectile.GetDefaultDrawData(player, lightColor);
   return true;
 }
}'''
        self.assertIn('BunnyMovement.DefaultDraw(Projectile, lightColor)', self.adapted(source))

    def test_item_hooks(self):
        source = '''using Terraria;
class A : ModItem {
 public override void PostUpdate(WorldItem item) { Draw(item.Center); }
 public override bool CanPickup(WorldItem item, Player player) => item.active;
 class Nested : GlobalItem {
  public override void PostUpdate(WorldItem item) { Draw(item.Center); }
 }
}'''
        result = self.adapted(source)
        self.assertIn('PostUpdate() { var item = this.Item;', result)
        self.assertIn('PostUpdate(Item item)', result)
        self.assertIn('CanPickup(Player player) => this.Item.active;', result)

    def test_spawn_ground(self):
        source = '''using Terraria;
class A : ModNPC {
 public override float SpawnChance(NPC.Spawner s) => s.GroundTileY;
}'''
        self.assertIn('SpawnChance(NPCSpawnInfo s) => global::BunnyLoader.Interop.DesktopCatalog.GroundTileY(s)', self.adapted(source))

    def test_damage_scoped_to_player(self):
        source = '''using Terraria;
class A : ModItem {
 public override void UpdateAccessory(Player p, bool hidden) { p.meleeDamage += 1f; }
 public override void OtherHook(Other p) { p.meleeDamage += 1f; }
}'''
        result = self.adapted(source)
        self.assertEqual(result.count('p.meleeDamage += 1f;'), 1)
        self.assertIn('p.GetDamage(global::Terraria.ModLoader.DamageClass.Melee) += 1f;', result)

    def test_chat_buttons(self):
        source = '''using Terraria;
class A : Terraria.ModLoader.ModNPC {
 public override void RegisterChatButtons(NPCInteractionList actions) { actions.Append(NPCInteractions.Shop()); }
 public override void OnChatButtonClicked(NPCInteraction clicked) => NPCShopDatabase.OpenShop("shop");
 class B : global::Terraria.ModLoader.GlobalNPC {
  public override bool PreChatButtonClicked(NPC npc, NPCInteraction clicked) => base.PreChatButtonClicked(npc, clicked);
 }
}
class Normal : ModNPC {
 public override void OnChatButtonClicked(bool first, ref string shop) { }
}'''
        result = self.adapted(source)
        self.assertIn('class A : global::BunnyLoader.Interop.DialogueNPC', result)
        self.assertIn('class B : global::BunnyLoader.Interop.DialogueGlobalNPC', result)
        self.assertIn('global::BunnyLoader.Interop.DesktopInteractions.OpenShop("shop")', result)
        self.assertIn('class Normal : ModNPC', result)

    def test_parent_entity(self):
        source = '''using Terraria;
if (EntitySource_Parent.Is(source) && NPC.Is(new EntitySource_Parent(source.Pointer).Entity)) {
    var npc = new NPC(new EntitySource_Parent(source.Pointer).Entity.Pointer);
}'''
        result = self.adapted(source)
        self.assertIn('(source is EntitySource_Parent)', result)
        self.assertIn('((EntitySource_Parent)source).Entity is NPC', result)
        self.assertIn('((NPC)((EntitySource_Parent)source).Entity)', result)
        self.assertNotIn('.Pointer', result)

    def test_spawn_and_bug_net(self):
        source = '''using Terraria;
class Capture : GlobalItem {
 private static Player catcher;
 public override void OnSpawn(WorldItem item, IEntitySource source) {
    if (catcher.IsNull || !BunnyLoader.Interop.GameInterop.IsInstance(source.Pointer, EntitySource_Parent.Class)) return;
    var parent = new EntitySource_Parent(source.Pointer);
    if (parent.Entity.Pointer != catcher.Pointer) return;
    if (EntitySource_SpawnNPC.Is(new GameObject(source.Pointer))) return;
 }
}'''
        result = self.adapted(source)
        self.assertIn('(catcher is null) || !(source is EntitySource_Parent)', result)
        self.assertIn('parent.Entity != catcher', result)
        self.assertIn('(source is EntitySource_SpawnNPC)', result)
        self.assertNotIn('.Pointer', result)
        self.assertNotIn('WorldItem', result)

    def test_archive(self):
        path = ROOT / 'mods/ExampleMod.bl'
        if not path.exists():
            self.skipTest('ExampleMod.bl is not installed')
        examples = {
            'ExampleShield.cs': 'GetDamage(global::Terraria.ModLoader.DamageClass.Melee)',
            'ExampleWorkbench.cs': 'AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTable)',
            'ExampleCameraModifier.cs': 'Terraria.Graphics.CameraModifiers.ICameraModifier',
            'ExampleBoneMerchant.cs': 'SpawnChance(NPCSpawnInfo spawner)',
            'ExampleFlailProjectile.cs': 'base.PreDraw(ref lightColor)',
            'ActiveSoundShowcaseProjectile.cs': 'new ProjectileAudioTracker(Projectile)',
            'StatueWorldGen.cs': 'GenVars.StatuesWithTraps.Add(arrayIndex)',
            'ExampleBugNet.cs': '(source is EntitySource_Parent)',
            'ExamplePerson.cs': '(source is EntitySource_SpawnNPC)',
            'ExampleWorm.cs': 'NPCID.Sets.RespawnEnemyID[Type] = ModContent.NPCType<ExampleWormHead>()',
        }
        with ZipFile(path) as archive:
            for filename, marker in examples.items():
                with self.subTest(filename=filename):
                    files = [n for n in archive.namelist() if Path(n).name == filename]
                    self.assertTrue(files)
                    results = [self.adapted(archive.read(n).decode('utf-8-sig')) for n in files]
                    self.assertTrue(any(marker in result for result in results), marker)

    def test_upstream(self):
        root = ROOT / 'upstream-bunny-loader/samples/ExampleModCSharp'
        if not root.exists():
            self.skipTest('Upstream checkout is not installed')
        changed = 0
        for path in root.rglob('*.cs'):
            with self.subTest(path=path.relative_to(root)):
                source = path.read_text('utf-8-sig')
                changed += source != self.adapted(source)
        self.assertGreater(changed, 10)


if __name__ == '__main__':
    unittest.main(verbosity=2)
