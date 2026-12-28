using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI.Chat;
using Terraria.UI.Gamepad;

namespace BunnyLoader.Interop;

public static partial class DesktopInteractions
{
    private sealed class DesktopOption(bool first) : NPCInteractions.Actions.VanillaOption(first);
    private static readonly List<(NPCInteraction Action, string Text, Color Color)> visible = new();
    private static NPC speaker;
    private static ModNPC owner;
    private static NPCInteractionList buttons;
    private static int page, hovered = -1;
    private static string firstText, secondText;
    private static (NPC Speaker, NPCInteraction Action) pending;

    internal static void Reset()
    {
        speaker = null;
        owner = null;
        buttons = null;
        firstText = secondText = null;
        page = 0;
        hovered = -1;
        visible.Clear();
    }

    private static bool HasMobileActions(NPC npc)
    {
        if (npc.ModNPC is DialogueNPC) return true;
        foreach (var global in npc.Globals) if (global is DialogueGlobalNPC) return true;
        return false;
    }

    private static void BeginConversation(NPC npc, string first, string second)
    {
        Reset();
        speaker = npc;
        owner = npc.ModNPC;
        firstText = first;
        secondText = second;
        buttons = new NPCInteractionList(npc.type);
        if (npc.type == NPCID.Guide) {
            buttons.Append(new NPCInteractions.Actions.GuideTip());
            buttons.Append(new NPCInteractions.Actions.GuideReverseCrafting());
        } else if (NPCID.Sets.IsTownPet[npc.type]) {
            buttons.Append(NPCInteractionDatabase.PetButton);
        } else if (owner == null || owner.GetType().GetMethod(nameof(ModNPC.SetChatButtons),
            new[] { typeof(string).MakeByRefType(), typeof(string).MakeByRefType() })?.DeclaringType != typeof(ModNPC)) {
            // tML also passes the two legacy labels from a mod's SetChatButtons.
            // Keep both slots, since either can appear or disappear during chat.
            buttons.Append(new DesktopOption(true));
            buttons.Append(new DesktopOption(false));
        }
        buttons.Append(NPCInteractionDatabase.CloseButton);
        buttons.Append(NPCInteractionDatabase.HappinessButton);
        buttons.Append(NPCInteractionDatabase.HousingButton);
        RegisterChatButtons(npc, buttons);
    }

    internal static string VanillaText(bool first) => (first ? firstText : secondText) ?? string.Empty;

    // GUIChatDrawInner reads these flags immediately after DrawNPCChatButtons.
    // A reordered vanilla option must still invoke its original slot. This also
    // preserves native prices, healing and other per-frame local variables.
    internal static void VanillaClick(bool first)
    {
        Main.npcChatFocus2 = first;
        Main.npcChatFocus3 = !first;
    }

    internal static void FinishDraw()
    {
        var click = pending;
        pending = default;
        if (click.Action != null) Notify(click.Speaker, click.Action);
    }

    private static void ConsumeClick()
    {
        Main.mouseLeftRelease = false;
        Main.LocalPlayer.releaseUseItem = false;
        Main.LocalPlayer.mouseInterface = true;
    }

    internal static void Draw(On_Main.orig_DrawNPCChatButtons orig, int superColor, Color color, int lines,
        string first, string second)
    {
        if (Main.editChest || Main.LocalPlayer.sign >= 0 || Main.LocalPlayer.TalkNPC is not NPC npc || !HasMobileActions(npc)) {
            if (speaker != null) Reset();
            orig(superColor, color, lines, first, second);
            return;
        }

        if (speaker != npc || owner != npc.ModNPC || buttons.Type != npc.type) BeginConversation(npc, first, second);
        else (firstText, secondText) = (first, second);
        Main.npcChatFocus1 = Main.npcChatFocus2 = Main.npcChatFocus3 = Main.npcChatFocus4 = false;
        visible.Clear();
        foreach (var entry in buttons.Entries) {
            var action = entry.NPCInteraction;
            if (!entry.Enabled || !action.Condition()) continue;
            string label = action.GetText();
            if (string.IsNullOrWhiteSpace(label)) continue;
            Color normal = color;
            if (action.TryAddCoins(ref normal, out int cost)) label += " (" + Main.ValueToCoins(cost) + ")";
            if (action.ShowExclamation) label += " !";
            visible.Add((action, label, normal));
        }

        // Desktop chat has four controller link points. Reserve the last for
        // cycling pages only when all enabled actions cannot fit on one row.
        bool paged = visible.Count > 4;
        int pages = paged ? (visible.Count + 2) / 3 : 1;
        if (page >= pages) page = 0;
        int start = page * 3;
        int count = paged ? Math.Min(3, visible.Count - start) : visible.Count;
        int slots = paged ? count + 1 : count;
        UILinkPointNavigator.Shortcuts.NPCCHAT_ButtonsLeft = slots >= 1;
        UILinkPointNavigator.Shortcuts.NPCCHAT_ButtonsMiddle = slots >= 2;
        UILinkPointNavigator.Shortcuts.NPCCHAT_ButtonsRight = slots >= 3;
        UILinkPointNavigator.Shortcuts.NPCCHAT_ButtonsRight2 = slots >= 4;
        if (slots == 0) return;
        int y = 130 + lines * 30;
        int width = 440 / slots;
        int hover = -1;
        for (int slot = 0; slot < slots; slot++) {
            var bounds = new Rectangle(Main.screenWidth / 2 - 220 + slot * width, y, width, 26);
            bool over = !PlayerInput.IgnoreMouseInterface && bounds.Contains(Main.mouseX, Main.mouseY);
            if (over) {
                hover = slot;
                Main.LocalPlayer.mouseInterface = true;
            }
            var button = slot < count ? visible[start + slot] : (Action: (NPCInteraction)null, Text: $"{page + 1}/{pages} >", Color: color);
            var normal = button.Color;
            var focus = Color.Gold;
            button.Action?.TextColor(ref normal, ref focus, over);
            var center = bounds.Center.ToVector2();
            var font = FontAssets.MouseText.Value;
            var size = ChatManager.GetStringSize(font, button.Text, Vector2.One);
            float scale = Math.Min(over ? 1f : .9f, (width - 8f) / Math.Max(1f, size.X));
            ChatManager.DrawColorCodedStringWithShadow(Main.spriteBatch, font, button.Text, center,
                over ? focus : normal, Color.Black, 0f, size * .5f, new Vector2(scale), -1f, 2f);
            UILinkPointNavigator.SetPosition(2500 + slot, center);
        }
        if (hover >= 0 && hovered != hover) SoundEngine.PlaySound(SoundID.MenuTick);
        hovered = hover;
        if (hover < 0 || !Main.mouseLeft || !Main.mouseLeftRelease) return;
        if (hover == count) {
            ConsumeClick();
            page = (page + 1) % pages;
            return;
        }
        var chosen = visible[start + hover].Action;
        if (!PreChatButtonClicked(chosen)) { ConsumeClick(); return; }
        if (chosen == NPCInteractionDatabase.CloseButton) {
            // Mobile close handlers can still read TalkNPC during notification.
            ConsumeClick();
            Notify(npc, chosen);
            chosen.Interact();
            return;
        }
        if (chosen is NPCInteractions.Actions.VanillaOption) {
            chosen.Interact();
            if (Main.npcChatFocus2 || Main.npcChatFocus3) {
                pending = (npc, chosen);
                return;
            }
            ConsumeClick();
        } else {
            ConsumeClick();
            chosen.Interact();
        }
        Notify(npc, chosen);
    }
}
