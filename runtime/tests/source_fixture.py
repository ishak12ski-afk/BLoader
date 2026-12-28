"""Create a small Bunny v3 source mod in a caller-owned temporary inbox."""
import json
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile


_SOURCE = r'''using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BunnyLoader.Interop;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.ModLoader;
using Color = Microsoft.Xna.Framework.Graphics.Color;

namespace BunnySourceProbe;

public sealed class BunnySourceProbe : Mod { }

public sealed class ProbeItem : ModItem
{
    public override string Texture => "Terraria/Images/Item_1";
    internal static bool SawOwnItem;

    public override void SetDefaults()
    {
        Item.width = Item.height = 16;
        Item.accessory = true;
    }

    public override void PostUpdate(WorldItem item)
    {
        SawOwnItem = item != null && ReferenceEquals(item, Item);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.meleeDamage += 0.05f;
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Wood, 3).Register();
}

public sealed class ProbeBolt : ModProjectile
{
    public override string Texture => "Terraria/Images/Projectile_1";
    public override bool PreDraw(Player player, ref Color lightColor)
    {
        lightColor = Color.Red;
        return false;
    }
}

[Autoload(false)]
public sealed class GuideButtons : GlobalNPC
{
    public NPCInteraction LastClick;
    public override void RegisterChatButtons(NPC npc, NPCInteractionList list)
    {
        base.RegisterChatButtons(npc, list);
        list.Disable(list.Interactions.OfType<NPCInteractions.Actions.GuideTip>().Single());
        var shop = list.InsertBefore(NPCInteractions.Shop("Terraria/BestiaryGirl/Shop"), NPCInteractionDatabase.CloseButton);
        list.InsertAfter(NPCInteractionDatabase.HappinessButton, shop);
    }
    public override bool PreChatButtonClicked(NPC npc, NPCInteraction button) =>
        button is not NPCInteractions.Actions.CloseChat && base.PreChatButtonClicked(npc, button);
    public override void OnChatButtonClicked(NPC npc, NPCInteraction button) => LastClick = button;
}

public sealed class ProbeChecks : ModSystem
{
    private static void Check(bool passed, string condition)
    {
        if (!passed) throw new InvalidOperationException("Bunny source API failed: " + condition);
    }

    private static void CheckCatalog(int itemType, int projectileType)
    {
        Check(DesktopCatalog.ItemsByType.TryGetValue(itemType, out Item item) &&
              ReferenceEquals(item, ContentSamples.ItemsByType[itemType]) && item.type == itemType,
              "mod item sample");
        Check(DesktopCatalog.ProjectilesByType.ContainsKey(projectileType) &&
              ReferenceEquals(DesktopCatalog.ProjectilesByType[projectileType], ContentSamples.ProjectilesByType[projectileType]),
              "mod projectile sample");
        var npcs = new GameDictionary(DesktopCatalog.NpcsByNetId);
        int guide = NPCID.Guide;
        Check(npcs.TryGetValue(guide, out NPC sample) && ReferenceEquals(sample, ContentSamples.NpcsByNetId[guide]) &&
              npcs.TryGetValue(guide, out IntPtr id) && id != IntPtr.Zero &&
              ReferenceEquals(DesktopIdentity.Resolve<NPC>(id), sample) && new GameObject(sample).Pointer == id &&
              !npcs.TryGetValue(int.MaxValue, out IntPtr missing) && missing == IntPtr.Zero,
              "NPC sample and handle lookup");
        Check(ReferenceEquals(RecipeGroups.Wood, RecipeGroup.recipeGroups[RecipeGroupID.Wood]) &&
              RecipeGroups.Wood.ValidItems.Contains(ItemID.Wood) &&
              RecipeGroups.IronBar.ValidItems.Contains(ItemID.IronBar) && RecipeGroups.IronBar.ValidItems.Contains(ItemID.LeadBar),
              "registered recipe groups");

        var names = new Dictionary<string, IBestiaryInfoElement>();
        DesktopCatalog.TagProperties(typeof(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes),
            BindingFlags.Public | BindingFlags.Static, names);
        Check(names.TryGetValue("Surface", out var surface) &&
              ReferenceEquals(surface, BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface),
              "named bestiary tags");
        var entry = new BestiaryEntry();
        var info = DesktopCatalog.Info(ref entry);
        info.Add(surface);
        info.AddRange(new[] { names["Desert"] });
        info.RemoveAt(0);
        Check(entry.Info.Count == 1 && ReferenceEquals(entry.Info[0], names["Desert"]) &&
              info.RemoveAll(tag => ReferenceEquals(tag, names["Desert"])) == 1 && entry.Info.Count == 0,
              "live bestiary list");
        var jumper = new Player();
        jumper.hasJumpOption_Cloud = jumper.canJumpAgain_Cloud = true;
        ref var state = ref jumper.GetJumpState(ExtraJump.CloudInABottle);
        Check(state.Enabled && state.Available, "live jump flags");
        jumper.isPerformingJump_Cloud = true;
        Check(state.Active, "active jump");
        jumper.isPerformingJump_Cloud = false;
        Check(!state.Active, "stop jump");
        var ids = new List<int>();
        new GameObject(ids).Add(42);
        Check(ids.Single() == 42, "list extension");
        var offsets = NPCID.Sets.NPCPortraitsCloseUpOffsets;
        offsets.Add(-10000, Microsoft.Xna.Framework.Vector2.One);
        Check(offsets[-10000].X == 1 && offsets.Remove(-10000), "portrait offsets");
        bool original = TileID.Sets.Infectable[1];
        try {
            DesktopCatalog.Infectable[1] = !original;
            Check(TileID.Sets.Infectable[1] != original, "live tile table");
        } finally { TileID.Sets.Infectable[1] = original; }
        var modifiers = new NPCID.Sets.NPCBestiaryDrawModifiers();
        DesktopCatalog.SetTexture(ref modifiers, "BunnySourceProbe/Portrait");
        Check(modifiers.CustomTexturePath == "BunnySourceProbe/Portrait", "bestiary texture path");
    }

    private static void CheckDialogue()
    {
        var guide = ContentSamples.NpcsByNetId[NPCID.Guide];
        GlobalNPC changes = new GuideButtons();
        var buttons = new NPCInteractionList(NPCID.Guide);
        var tip = buttons.Prepend(new NPCInteractions.Actions.GuideTip());
        buttons.Append(new NPCInteractions.Actions.GuideReverseCrafting());
        buttons.Append(NPCInteractionDatabase.CloseButton);
        DesktopInteractions.RegisterChatButtons(changes, guide, buttons);
        var shopAction = buttons.Entries[2].NPCInteraction;
        Check(!buttons.IsEnabled(tip) && buttons.IsEnabled(shopAction) &&
              shopAction is NPCInteractions.Actions.OpenShop && buttons.Entries.Count == 5 &&
              buttons.Entries[3].NPCInteraction == NPCInteractionDatabase.HappinessButton,
              "dialogue action order and enabled state");
        Check(DesktopInteractions.PreChatButtonClicked(changes, guide, shopAction) &&
              !DesktopInteractions.PreChatButtonClicked(changes, guide, NPCInteractionDatabase.CloseButton),
              "dialogue cancellation");
        DesktopInteractions.OnChatButtonClicked(changes, guide, shopAction);
        Check(((GuideButtons)changes).LastClick == shopAction, "dialogue action identity");
        string shopName = NPCShopDatabase.GetShopName(NPCID.Merchant);
        Check(DesktopInteractions.TryGetNPCShop(shopName, out var shop) &&
              NPCShopDatabase.GetShop(shopName) == shop, "desktop shop lookup");

        var helper = new ShopHelper();
        DesktopDialogue.SetHappiness(ref helper, "test");
        Check(DesktopDialogue.GetHappiness(ref helper) == "test", "shop report");
        var dispatch = typeof(DesktopDialogue).GetMethod("ApplyNPC", BindingFlags.NonPublic | BindingFlags.Static)
            .CreateDelegate<On_ShopHelper.hook_ApplyNpcRelationshipEffect>();
        int calls = 0, observed = 0;
        On_ShopHelper.orig_ApplyNpcRelationshipEffect original = (self, target, level) => {
            Check(ReferenceEquals(helper, self) && level == AffectionLevel.Love, "relationship context");
            calls++;
            observed = target;
        };
        DesktopDialogue.hook_LoveNPC add = (next, self, target) => next(self, target + 1);
        DesktopDialogue.hook_LoveNPC twice = (next, self, target) => next(self, target * 2);
        DesktopDialogue.LoveNPC += add;
        DesktopDialogue.LoveNPC += twice;
        try {
            dispatch(original, helper, 4, AffectionLevel.Love);
            Check(calls == 1 && observed == 9, "relationship event order");
        } finally {
            DesktopDialogue.LoveNPC -= twice;
            DesktopDialogue.LoveNPC -= add;
        }
        dispatch(original, helper, 4, AffectionLevel.Love);
        Check(calls == 2 && observed == 4, "relationship event removal");
    }

    public override void PostSetupRecipes()
    {
        var original = new[] { 1, 2, 3 };
        var view = new GameArray<int>(original);
        ref int slot = ref view[1];
        slot = 9;
        var resized = view.Resized(4);
        resized[1] = 8;
        Check(original[1] == 9 && resized[1] == 8 && resized[3] == 0, "array view and resize");
        var numbers = GameArray<int>.New(new GameClass("System", "Int32"), 2);
        Check(numbers.Length == 2 && !numbers.IsNull, "array construction");
        var cells = new int[2, 3];
        GameArray2D<int> grid = cells;
        grid[1, 2] = 17;
        Check(cells[1, 2] == 17 && grid.GetLength(1) == 3, "2D array");

        var items = new List<int>();
        var list = new GameList(items);
        list.Add(42);
        list.Insert(0, 11);
        list.RemoveAt(0);
        Check(list.Count == 1 && list.Get<int>(0) == 42 && items[0] == 42, "list");
        var store = new Dictionary<int, int>();
        var map = new GameDictionary(new GameObject(store));
        map.Set(7, 9);
        Check(store[7] == 9 && map.TryGetValue(7, out int value) && value == 9 &&
              map.IntEntries().Single().Key == 7 && map.Remove(7) && store.Count == 0, "dictionary");

        GameNullable<int> empty = (int?)null;
        GameNullable<int> present = 15;
        Check(!empty.HasValue && empty.GetValueOrDefault(6) == 6 && present.Value == 15, "nullable");
        GameString word = "луна";
        Check(word.Length == 4 && GameString.Read(word) == "луна" && !word.IsNull, "UTF-8 text");

        ModItem item = Mod.Find<ModItem>(nameof(ProbeItem));
        var wrapped = new GameObject(item);
        Check(GameInterop.IsInstance(wrapped, new GameClass("Terraria.ModLoader", "ModItem")) &&
              !GameInterop.IsInstance(wrapped, new GameClass("Terraria", "Player")) &&
              wrapped.ClassName == nameof(ProbeItem), "class identity");
        item.PostUpdate();
        Check(ProbeItem.SawOwnItem, "WorldItem hook");
        ModProjectile shot = Mod.Find<ModProjectile>(nameof(ProbeBolt));
        Color color = Color.White;
        Check(!shot.PreDraw(ref color) && color == Color.Red, "projectile draw hook");
        Check(Main.recipe.Take(Recipe.numRecipes).Any(recipe => recipe.Mod == Mod &&
              recipe.createItem.type == item.Type && recipe.requiredItem.Any(ingredient =>
              ingredient.type == ItemID.Wood && ingredient.stack == 3)), "registered recipe");
        CheckCatalog(item.Type, shot.Type);
        CheckDialogue();
        Mod.Logger.Info("Bunny source API passed");
    }
}
'''


_SPLIT_CHECK = r'''using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BunnySourceProbe;

public sealed class SplitChecks : ModSystem
{
    public override void PostSetupRecipes()
    {
        if (!ModLoader.TryGetMod("Split", out var split) ||
            split.Code.GetType("Split.Bosses.SplitBoss") == null ||
            !split.Code.GetReferencedAssemblies().Any(name => name.Name == "BlpcBunnyApi"))
            throw new InvalidOperationException("Expected the converted Split assembly.");

        var bosses = new[] { "TheSpirit", "OneShot", "Seth", "Paraffin", "Mirage", "Menace", "Insurgent", "CommandoBoss" };
        foreach (string name in bosses) {
            var boss = split.Find<ModNPC>(name);
            if (!ContentSamples.NpcsByNetId.TryGetValue(boss.Type, out var sample) || !sample.boss)
                throw new InvalidOperationException("Missing Split boss sample: " + name);
        }
        var recipes = Main.recipe.Take(Recipe.numRecipes).Where(recipe => recipe.Mod == split).ToArray();
        var racquet = split.Find<ModItem>("WoodenRacquet");
        if (!recipes.Any(recipe => recipe.createItem.type == racquet.Type &&
                recipe.acceptedGroups.Contains(RecipeGroupID.Wood) && recipe.acceptedGroups.Contains(RecipeGroupID.IronBar) &&
                recipe.requiredTile.Contains(TileID.WorkBenches)))
            throw new InvalidOperationException("Missing Split WoodenRacquet recipe groups or station.");
        Mod.Logger.Info($"Split DLL checks passed: {bosses.Length} bosses, {split.GetContent<ModItem>().Count()} items, " +
            $"{split.GetContent<ModNPC>().Count()} NPCs, {split.GetContent<ModProjectile>().Count()} projectiles, " +
            $"{recipes.Length} recipes.");
    }
}
'''


def make_package(folder: Path, *, full_split=False) -> Path:
    """Return a fresh .bl archive. Refuse to replace an existing package."""
    folder.mkdir(parents=True, exist_ok=True)
    path = folder / 'BunnySourceProbe.bl'
    manifest = dict(blVersion=3, id=path.stem, version='1.0.0',
                    uid='7c453848-8f80-4489-99d2-ba33b37dd428', type='mod')
    with ZipFile(path, 'x', compression=ZIP_DEFLATED) as archive:
        archive.writestr('manifest.json', json.dumps(manifest))
        archive.writestr(path.stem + '.cs', _SOURCE.encode('utf-8-sig'))
        if full_split:
            archive.writestr('SplitChecks.cs', _SPLIT_CHECK.encode('utf-8-sig'))
    return path
