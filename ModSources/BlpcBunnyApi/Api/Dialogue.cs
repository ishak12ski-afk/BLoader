using System;
using System.Runtime.CompilerServices;
using BunnyLoader.Interop;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Personalities;
using Terraria.ModLoader;

namespace BunnyLoader.Interop
{
    public static class DesktopDialogue
    {
        // ShopHelper is a struct wrapper on mobile. Its converted receiver is a ref
        // to the desktop instance. Keep the mutable report on that same instance.
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_currentHappiness")]
        private static extern ref string Happiness(ShopHelper self);
        public static string GetHappiness(ref ShopHelper self) => Happiness(self);
        public static void SetHappiness(ref ShopHelper self, string text) => Happiness(self) = text;

        public delegate void orig_LoveNPC(ShopHelper self, int npcType);
        public delegate void hook_LoveNPC(orig_LoveNPC orig, ShopHelper self, int npcType);
        public static event hook_LoveNPC LoveNPC;
        public delegate void orig_LikeNPC(ShopHelper self, int npcType);
        public delegate void hook_LikeNPC(orig_LikeNPC orig, ShopHelper self, int npcType);
        public static event hook_LikeNPC LikeNPC;
        public delegate void orig_DislikeNPC(ShopHelper self, int npcType);
        public delegate void hook_DislikeNPC(orig_DislikeNPC orig, ShopHelper self, int npcType);
        public static event hook_DislikeNPC DislikeNPC;
        public delegate void orig_HateNPC(ShopHelper self, int npcType);
        public delegate void hook_HateNPC(orig_HateNPC orig, ShopHelper self, int npcType);
        public static event hook_HateNPC HateNPC;
        public delegate void orig_LoveBiome(ShopHelper self, string biome);
        public delegate void hook_LoveBiome(orig_LoveBiome orig, ShopHelper self, string biome);
        public static event hook_LoveBiome LoveBiome;
        public delegate void orig_LikeBiome(ShopHelper self, string biome);
        public delegate void hook_LikeBiome(orig_LikeBiome orig, ShopHelper self, string biome);
        public static event hook_LikeBiome LikeBiome;
        public delegate void orig_DislikeBiome(ShopHelper self, string biome);
        public delegate void hook_DislikeBiome(orig_DislikeBiome orig, ShopHelper self, string biome);
        public static event hook_DislikeBiome DislikeBiome;
        public delegate void orig_HateBiome(ShopHelper self, string biome);
        public delegate void hook_HateBiome(orig_HateBiome orig, ShopHelper self, string biome);
        public static event hook_HateBiome HateBiome;

        // Every subscriber receives its own continuation, including the original
        // AffectionLevel. A multicast invocation with the same orig would apply prices twice.
        internal static TOrig Chain<TOrig, THook>(TOrig original, THook hooks, Func<THook, TOrig, TOrig> wrap)
            where TOrig : Delegate where THook : Delegate
        {
            if (hooks != null)
                foreach (THook hook in hooks.GetInvocationList()) original = wrap(hook, original);
            return original;
        }

        internal static void ApplyNPC(On_ShopHelper.orig_ApplyNpcRelationshipEffect orig,
            ShopHelper self, int target, AffectionLevel level)
        {
            void Original(ShopHelper helper, int value) => orig(helper, value, level);
            switch (level) {
                case AffectionLevel.Love when LoveNPC != null:
                    Chain<orig_LoveNPC, hook_LoveNPC>(Original, LoveNPC,
                        (hook, next) => (h, value) => hook(next, h, value))(self, target);
                    break;
                case AffectionLevel.Like when LikeNPC != null:
                    Chain<orig_LikeNPC, hook_LikeNPC>(Original, LikeNPC,
                        (hook, next) => (h, value) => hook(next, h, value))(self, target);
                    break;
                case AffectionLevel.Dislike when DislikeNPC != null:
                    Chain<orig_DislikeNPC, hook_DislikeNPC>(Original, DislikeNPC,
                        (hook, next) => (h, value) => hook(next, h, value))(self, target);
                    break;
                case AffectionLevel.Hate when HateNPC != null:
                    Chain<orig_HateNPC, hook_HateNPC>(Original, HateNPC,
                        (hook, next) => (h, value) => hook(next, h, value))(self, target);
                    break;
                default:
                    orig(self, target, level);
                    break;
            }
        }

        internal static void ApplyBiome(On_ShopHelper.orig_ApplyBiomeRelationshipEffect orig,
            ShopHelper self, string target, AffectionLevel level)
        {
            void Original(ShopHelper helper, string value) => orig(helper, value, level);
            switch (level) {
                case AffectionLevel.Love when LoveBiome != null:
                    Chain<orig_LoveBiome, hook_LoveBiome>(Original, LoveBiome,
                        (hook, next) => (h, value) => hook(next, h, value))(self, target);
                    break;
                case AffectionLevel.Like when LikeBiome != null:
                    Chain<orig_LikeBiome, hook_LikeBiome>(Original, LikeBiome,
                        (hook, next) => (h, value) => hook(next, h, value))(self, target);
                    break;
                case AffectionLevel.Dislike when DislikeBiome != null:
                    Chain<orig_DislikeBiome, hook_DislikeBiome>(Original, DislikeBiome,
                        (hook, next) => (h, value) => hook(next, h, value))(self, target);
                    break;
                case AffectionLevel.Hate when HateBiome != null:
                    Chain<orig_HateBiome, hook_HateBiome>(Original, HateBiome,
                        (hook, next) => (h, value) => hook(next, h, value))(self, target);
                    break;
                default:
                    orig(self, target, level);
                    break;
            }
        }

        internal static void Unload()
        {
            LoveNPC = null;
            LikeNPC = null;
            DislikeNPC = null;
            HateNPC = null;
            LoveBiome = null;
            LikeBiome = null;
            DislikeBiome = null;
            HateBiome = null;
        }
    }
}

// Mobile carries the displayed text on a GUI instance. Keep it separate from
// Main.npcChatText so a display-only hook doesn't mutate the next input string.
public readonly struct GUINPCDialogue
{
    internal sealed class State
    {
        internal NPC Speaker;
        internal string Source, Text;
    }

    internal readonly State Current;
    internal GUINPCDialogue(NPC speaker) => Current = new State { Speaker = speaker };
    public bool IsNull => Current == null;
    public string DisplayString => On_GUINPCDialogue.Display(this);
    public void UpdateText(string text) => On_GUINPCDialogue.Update(this, text);
}

public static class On_GUINPCDialogue
{
    public delegate void orig_UpdateText(GUINPCDialogue self, string text);
    public delegate void hook_UpdateText(orig_UpdateText orig, GUINPCDialogue self, string text);
    public delegate string orig_get_DisplayString(GUINPCDialogue self);
    public delegate string hook_get_DisplayString(orig_get_DisplayString orig, GUINPCDialogue self);

    private static GUINPCDialogue active;
    private static hook_UpdateText updates;
    private static hook_get_DisplayString displays;
    private static void SetText(GUINPCDialogue self, string text) => self.Current.Text = text;
    private static string GetText(GUINPCDialogue self) => self.Current.Text;
    internal static orig_UpdateText Update = SetText;
    internal static orig_get_DisplayString Display = GetText;

    public static event hook_UpdateText UpdateText
    {
        add { updates += value; Refresh(); }
        remove { updates -= value; Refresh(); }
    }

    public static event hook_get_DisplayString get_DisplayString
    {
        add { displays += value; Refresh(); }
        remove { displays -= value; Refresh(); }
    }

    private static void Refresh()
    {
        active = default;
        Update = DesktopDialogue.Chain<orig_UpdateText, hook_UpdateText>(SetText, updates,
            (hook, next) => (self, text) => hook(next, self, text));
        Display = DesktopDialogue.Chain<orig_get_DisplayString, hook_get_DisplayString>(GetText, displays,
            (hook, next) => self => hook(next, self));
    }

    internal static void DrawChat(On_Main.orig_GUIChatDrawInner orig, Main game)
    {
        try { DrawText(orig, game); }
        finally { DesktopInteractions.FinishDraw(); }
    }

    private static void DrawText(On_Main.orig_GUIChatDrawInner orig, Main game)
    {
        if ((updates == null && displays == null) || Main.editChest || Main.LocalPlayer.sign >= 0 ||
            Main.LocalPlayer.TalkNPC is not NPC npc || string.IsNullOrEmpty(Main.npcChatText)) {
            active = default;
            orig(game);
            return;
        }

        if (active.Current?.Speaker != npc) active = new GUINPCDialogue(npc);
        var dialogue = active;
        if (dialogue.Current.Source != Main.npcChatText) {
            dialogue.Current.Source = Main.npcChatText;
            dialogue.UpdateText(dialogue.Current.Source);
        }
        string visible = dialogue.DisplayString ?? string.Empty;
        string source = Main.npcChatText;
        Main.npcChatText = visible;
        try {
            orig(game);
        } finally {
            // Vanilla processes the chat buttons inside the draw call. Never undo
            // a new message, a closed conversation or a shop opened there.
            if (ReferenceEquals(Main.npcChatText, visible)) Main.npcChatText = source;
        }
    }

    internal static void CloseChat(On_Main.orig_CloseNPCChatOrSign orig)
    {
        active = default;
        DesktopInteractions.Reset();
        orig();
    }

    internal static void Unload()
    {
        updates = null;
        displays = null;
        Refresh();
    }
}

namespace BlpcBunnyApi
{
    public sealed class BunnyDialogueSystem : ModSystem
    {
        public override void Load()
        {
            On_ShopHelper.ApplyNpcRelationshipEffect += DesktopDialogue.ApplyNPC;
            On_ShopHelper.ApplyBiomeRelationshipEffect += DesktopDialogue.ApplyBiome;
            if (Main.dedServ) return;
            On_Main.GUIChatDrawInner += On_GUINPCDialogue.DrawChat;
            On_Main.DrawNPCChatButtons += DesktopInteractions.Draw;
            On_Main.CloseNPCChatOrSign += On_GUINPCDialogue.CloseChat;
        }

        public override void Unload()
        {
            On_ShopHelper.ApplyNpcRelationshipEffect -= DesktopDialogue.ApplyNPC;
            On_ShopHelper.ApplyBiomeRelationshipEffect -= DesktopDialogue.ApplyBiome;
            if (!Main.dedServ) {
                On_Main.GUIChatDrawInner -= On_GUINPCDialogue.DrawChat;
                On_Main.DrawNPCChatButtons -= DesktopInteractions.Draw;
                On_Main.CloseNPCChatOrSign -= On_GUINPCDialogue.CloseChat;
            }
            DesktopDialogue.Unload();
            DesktopInteractions.Reset();
            On_GUINPCDialogue.Unload();
        }
    }
}
