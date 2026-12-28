// Managed views over tML's current registries. The dictionaries are replaced on reload.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using DrawModifiers = Terraria.ID.NPCID.Sets.NPCBestiaryDrawModifiers;

namespace BunnyLoader.Interop
{
    public sealed class ItemSamples
    {
        public Item this[int type] => ContentSamples.ItemsByType[type];
        public bool ContainsKey(int type) => ContentSamples.ItemsByType.ContainsKey(type);
        public bool TryGetValue(int type, out Item sample) => ContentSamples.ItemsByType.TryGetValue(type, out sample);
    }

    public sealed class ProjectileSamples
    {
        public Projectile this[int type] => ContentSamples.ProjectilesByType[type];
        public bool ContainsKey(int type) => ContentSamples.ProjectilesByType.ContainsKey(type);
        public bool TryGetValue(int type, out Projectile sample) => ContentSamples.ProjectilesByType.TryGetValue(type, out sample);
    }

    public sealed class BestiaryRarityStars
    {
        public int this[int type] {
            get => ContentSamples.NpcBestiaryRarityStars[type];
            set => ContentSamples.NpcBestiaryRarityStars[type] = value;
        }
        public bool ContainsKey(int type) => ContentSamples.NpcBestiaryRarityStars.ContainsKey(type);
        public bool TryGetValue(int type, out int stars) => ContentSamples.NpcBestiaryRarityStars.TryGetValue(type, out stars);
    }

    public sealed class DrawHeadSet
    {
        public bool this[int head] {
            get => ArmorIDs.Head.Sets.DrawHead[head];
            set => ArmorIDs.Head.Sets.DrawHead[head] = value;
        }
    }

    public sealed class BestiaryDrawOffsets
    {
        public DrawModifiers this[int type] {
            get => NPCID.Sets.NPCBestiaryDrawOffset[type];
            set => NPCID.Sets.NPCBestiaryDrawOffset[type] = value;
        }
        public bool ContainsKey(int type) => NPCID.Sets.NPCBestiaryDrawOffset.ContainsKey(type);
        public bool TryGetValue(int type, out DrawModifiers value) => NPCID.Sets.NPCBestiaryDrawOffset.TryGetValue(type, out value);
        public void Add(int type, DrawModifiers value) => NPCID.Sets.NPCBestiaryDrawOffset.Add(type, value);
        public bool Remove(int type) => NPCID.Sets.NPCBestiaryDrawOffset.Remove(type);
    }

    public readonly struct BestiaryInfoList : IEnumerable<IBestiaryInfoElement>
    {
        private readonly List<IBestiaryInfoElement> info;
        public BestiaryInfoList(List<IBestiaryInfoElement> info) => this.info = info;
        public int Count => info.Count;
        public IBestiaryInfoElement this[int index] => info[index];
        public void Add(IBestiaryInfoElement element) => info.Add(element ?? throw new ArgumentNullException(nameof(element)));
        public void AddRange(IEnumerable<IBestiaryInfoElement> elements)
        {
            foreach (var element in elements) Add(element);
        }
        public void RemoveAt(int index) => info.RemoveAt(index);
        public int RemoveAll(Predicate<IBestiaryInfoElement> match) => info.RemoveAll(match);
        public IEnumerator<IBestiaryInfoElement> GetEnumerator() => info.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    // Bunny uses mutable, shared portrait objects. Keep that behavior when copied or cast.
    public sealed class BasicNPCPortrait
    {
        internal string Path { get; }
        internal BasicNPCPortrait(string path) => Path = path;
        public int HorizontalFrames = 1, VerticalFrames = 1, FrameX, FrameY, PaddingX, PaddingY;
        public static implicit operator NPCPortraitProvider(BasicNPCPortrait portrait) => new(portrait);
    }

    public readonly struct NPCPortraitProvider
    {
        internal BasicNPCPortrait Portrait { get; }
        public bool IsNull => Portrait == null;
        internal NPCPortraitProvider(BasicNPCPortrait portrait) => Portrait = portrait;
    }

    public sealed class PortraitTable
    {
        private readonly Dictionary<int, NPCPortraitProvider> portraits = new();
        public NPCPortraitProvider this[int type] {
            get => portraits[type];
            set => portraits[type] = value;
        }
        public int Count => portraits.Count;
        public bool ContainsKey(int type) => portraits.ContainsKey(type);
        public bool TryGetValue(int type, out NPCPortraitProvider value) => portraits.TryGetValue(type, out value);
        public void Add(int type, NPCPortraitProvider value) => portraits.Add(type, value);
        public bool Remove(int type) => portraits.Remove(type);
        internal void Clear() => portraits.Clear();
    }

    public static partial class DesktopCatalog
    {
        public static ItemSamples ItemsByType { get; } = new();
        public static ProjectileSamples ProjectilesByType { get; } = new();
        public static BestiaryRarityStars NpcBestiaryRarityStars { get; } = new();
        public static GameObject NpcsByNetId => new(ContentSamples.NpcsByNetId);
        public static DrawHeadSet DrawHead { get; } = new();
        public static BestiaryDrawOffsets NPCBestiaryDrawOffset { get; } = new();
        public static PortraitTable NPCPortraits { get; } = new();
        public static BasicNPCPortrait BasicPortrait(string path) => new(path);
        public static BestiaryInfoList Info(ref BestiaryEntry entry) => new(entry.Info);
        public static void SetTexture(ref DrawModifiers modifiers, GameString texture) => modifiers.CustomTexturePath = texture;

        // Bunny exposes the spawn condition tags as static properties. tML publishes
        // the same tags as fields. Keep the original property walk for hybrid types.
        public static PropertyInfo[] TagProperties(Type type, BindingFlags flags, Dictionary<string, IBestiaryInfoElement> names)
        {
            if (type.DeclaringType == typeof(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions)) {
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static)) {
                    if (!typeof(IBestiaryInfoElement).IsAssignableFrom(field.FieldType) ||
                        field.GetValue(null) is not IBestiaryInfoElement value) continue;
                    if (!names.TryAdd(field.Name, value)) names.TryAdd(type.Name + "." + field.Name, value);
                }
            }
            return type.GetProperties(flags);
        }
    }

    public static class RecipeGroups
    {
        public static RecipeGroup Wood => RecipeGroup.recipeGroups[RecipeGroupID.Wood];
        public static RecipeGroup IronBar => RecipeGroup.recipeGroups[RecipeGroupID.IronBar];
        public static RecipeGroup Sand => RecipeGroup.recipeGroups[RecipeGroupID.Sand];
        public static RecipeGroup Fragment => RecipeGroup.recipeGroups[RecipeGroupID.Fragment];
        public static RecipeGroup PressurePlate => RecipeGroup.recipeGroups[RecipeGroupID.PressurePlate];
    }
}

namespace BlpcBunnyApi
{
    using BunnyLoader.Interop;

    // Terraria 1.4.4 has no NPCPortraits registry. Render the registered frame
    // next to the desktop dialog, respecting UI scale and existing interface layers.
    public sealed class BunnyChatPortraits : ModSystem
    {
        private readonly Dictionary<string, Asset<Texture2D>> portraits = new();

        public override void Unload()
        {
            DesktopCatalog.NPCPortraits.Clear();
            DesktopCatalog.NPCPortraitsCloseUpOffsets.Clear();
            DesktopCatalog.NPCPortraitsFullBodyRetroOffsets.Clear();
            portraits.Clear();
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            if (DesktopCatalog.NPCPortraits.Count == 0 || string.IsNullOrEmpty(Main.npcChatText) || Main.editChest) return;
            var npc = Main.LocalPlayer.TalkNPC;
            if (npc == null || !DesktopCatalog.NPCPortraits.TryGetValue(npc.type, out var provider) || provider.IsNull) return;
            int index = layers.FindIndex(layer => layer.Name == "Vanilla: NPC / Sign Dialog");
            if (index < 0) return;
            var dialog = layers[index];
            layers.Insert(index + 1, new LegacyGameInterfaceLayer("BLPC: NPC portrait", () => {
                if (dialog.Active && Main.LocalPlayer.TalkNPC == npc && !string.IsNullOrEmpty(Main.npcChatText))
                    Draw(provider.Portrait, npc.type);
                return true;
            }, InterfaceScaleType.UI));
        }

        private void Draw(BasicNPCPortrait portrait, int type)
        {
            string path = portrait.Path;
            if (string.IsNullOrEmpty(path)) return;
            if (!portraits.TryGetValue(path, out var asset)) {
                string texture = path.StartsWith("Images/", StringComparison.Ordinal) ? "Terraria/" + path : path;
                ModContent.RequestIfExists<Texture2D>(texture, out asset, AssetRequestMode.AsyncLoad);
                portraits[path] = asset;
            }
            if (asset == null || !asset.IsLoaded) return;
            var image = asset.Value;
            int columns = portrait.HorizontalFrames, rows = portrait.VerticalFrames;
            if (columns < 1 || rows < 1 || (uint)portrait.FrameX >= columns || (uint)portrait.FrameY >= rows ||
                portrait.PaddingX < 0 || portrait.PaddingY < 0) return;
            int width = (image.Width + portrait.PaddingX) / columns - portrait.PaddingX;
            int height = (image.Height + portrait.PaddingY) / rows - portrait.PaddingY;
            int limit = Math.Min(120, Main.screenWidth / 2 - 284);
            if (width < 1 || height < 1 || limit < 24) return;
            var frame = new Rectangle(portrait.FrameX * (width + portrait.PaddingX),
                portrait.FrameY * (height + portrait.PaddingY), width, height);
            float scale = Math.Min(2f, (float)limit / Math.Max(width, height));
            int w = Math.Max(1, (int)(width * scale)), h = Math.Max(1, (int)(height * scale));
            var destination = new Rectangle(Main.screenWidth / 2 - 274 - w, 100, w, h);
            if (!DesktopCatalog.NPCPortraitsCloseUpOffsets.TryGetValue(type, out var offset))
                DesktopCatalog.NPCPortraitsFullBodyRetroOffsets.TryGetValue(type, out offset);
            destination.Offset((int)offset.X, (int)offset.Y);
            Main.spriteBatch.Draw(image, destination, frame, Color.White);
        }
    }
}
