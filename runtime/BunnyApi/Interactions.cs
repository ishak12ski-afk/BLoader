using System;
using System.Collections.Generic;
using System.Linq;
using BunnyLoader.Interop;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Terraria.GameContent
{
    public abstract class NPCInteraction
    {
        public Player LocalPlayer => Main.LocalPlayer;
        public DesktopOptional<NPC> TalkNPC => LocalPlayer?.TalkNPC is NPC npc ? new(npc) : default;
        public int TalkNPCType => LocalPlayer?.TalkNPC?.type ?? 0;
        public virtual bool ShowExclamation => false;
        public abstract bool Condition();
        public abstract string GetText();
        public abstract void Interact();
        public virtual bool TryAddCoins(ref Color textColor, out int coins) { coins = 0; return false; }
        public virtual void TextColor(ref Color normal, ref Color mouseOver, bool hovering) { }
    }

    public static class NPCInteractions
    {
        public static NPCInteraction Shop(string shopName = "Shop", string customTextKey = null) =>
            new Actions.OpenShop(shopName, customTextKey);

        public static class Actions
        {
            public sealed class CloseChat : NPCInteractionDatabase.DedicatedButton
            {
                public CloseChat() : base("CloseChat") { }
            }

            public abstract class VanillaOption(bool first) : NPCInteraction
            {
                public bool First => first;
                public override bool Condition() => true;
                public override string GetText() => DesktopInteractions.VanillaText(First);
                public override void Interact() => DesktopInteractions.VanillaClick(First);
            }

            public sealed class GuideTip() : VanillaOption(true);
            public sealed class GuideReverseCrafting() : VanillaOption(false);

            public class OpenShop(string shopName, string customTextKey = null) : NPCInteraction
            {
                public override bool Condition() => true;
                public override string GetText() => customTextKey == null || customTextKey == "Shop"
                    ? Lang.inter[28].Value : Language.GetTextValue(customTextKey);
                public override void Interact() => DesktopInteractions.OpenShop(shopName.Contains('/')
                    ? shopName : NPCShopDatabase.GetShopName(TalkNPCType, shopName));
            }
        }
    }
}

namespace Terraria.ModLoader
{
    public sealed class NPCInteractionDatabase
    {
        public static NPCInteraction CloseButton = new NPCInteractions.Actions.CloseChat();
        public static NPCInteraction HappinessButton = new DedicatedButton("ReportHappiness");
        public static NPCInteraction HousingButton = new DedicatedButton("RequestHome");
        public static NPCInteraction PetButton = new DedicatedButton("PetAnimal");

        public class DedicatedButton : NPCInteraction
        {
            private readonly string action;
            internal DedicatedButton(string name) => action = name;

            public override bool Condition() => LocalPlayer?.TalkNPC is { } npc && (action switch {
                "ReportHappiness" => !Main.remixWorld && !string.IsNullOrEmpty(LocalPlayer.currentShoppingSettings.HappinessReport),
                "RequestHome" => npc.townNPC && NPC.TypeToDefaultHeadIndex(npc.type) >= 0 && Main.mouseItem.IsAir,
                "PetAnimal" => NPCID.Sets.IsTownPet[npc.type],
                _ => true
            });

            public override string GetText() => action switch {
                "CloseChat" => Lang.inter[52].Value,
                "ReportHappiness" => Language.GetTextValue("UI.NPCCheckHappiness"),
                "RequestHome" => Lang.inter[80].Value,
                "PetAnimal" => Language.GetTextValue("UI.PetTheAnimal"),
                _ => throw new InvalidOperationException(action)
            };

            public override void Interact()
            {
                if (LocalPlayer?.TalkNPC is not NPC npc) return;
                switch (action) {
                    case "CloseChat":
                        Main.CloseNPCChatOrSign();
                        break;
                    case "ReportHappiness":
                        Main.npcChatCornerItem = 0;
                        Main.npcChatText = LocalPlayer.currentShoppingSettings.HappinessReport;
                        break;
                    case "RequestHome":
                        Main.CloseNPCChatOrSign();
                        Main.playerInventory = true;
                        Main.EquipPage = Main.EquipPageSelected = 1;
                        Main.instance.SetMouseNPC(npc.whoAmI, npc.type);
                        break;
                    case "PetAnimal":
                        LocalPlayer.PetAnimal(npc.whoAmI);
                        break;
                }
            }
        }
    }

    public class NPCInteractionList(int type)
    {
        public class Entry(NPCInteraction interaction, bool enabled = true)
        {
            public NPCInteraction NPCInteraction { get; internal set; } = interaction;
            public bool Enabled { get; internal set; } = enabled;
            public override string ToString() => $"(NPCInteraction: {NPCInteraction}, Enabled: {Enabled})";
        }

        private readonly List<Entry> entries = new();
        public int Type => type;
        public IReadOnlyList<Entry> Entries => entries;
        public IEnumerable<NPCInteraction> Interactions => entries.Select(e => e.NPCInteraction);

        private Entry Insert(NPCInteraction interaction, int index)
        {
            var entry = new Entry(interaction);
            entries.Insert(index, entry);
            return entry;
        }
        private int Find(NPCInteraction button) => entries.FindIndex(e => Equals(e.NPCInteraction, button));
        public Entry Prepend(NPCInteraction interaction) => Insert(interaction, 0);
        public Entry Append(NPCInteraction interaction) => Insert(interaction, entries.Count);
        public Entry InsertAfter(NPCInteraction interactionToRegister, NPCInteraction interactionAfter)
        {
            int index = Find(interactionAfter);
            return Insert(interactionToRegister, index < 0 ? entries.Count : index + 1);
        }
        public Entry InsertBefore(NPCInteraction interactionToRegister, NPCInteraction interactionBefore)
        {
            int index = Find(interactionBefore);
            return Insert(interactionToRegister, index < 0 ? entries.Count : index);
        }
        public Entry InsertBefore(NPCInteraction interactionToRegister, Entry interactionBefore) =>
            InsertBefore(interactionToRegister, interactionBefore.NPCInteraction);
        public Entry InsertAfter(NPCInteraction interactionToRegister, Entry interactionAfter) =>
            InsertAfter(interactionToRegister, interactionAfter.NPCInteraction);
        public void Disable(Entry interaction) { if (interaction != null) interaction.Enabled = false; }
        public void Disable(NPCInteraction interaction)
        {
            int index = Find(interaction);
            if (index >= 0) entries[index].Enabled = false;
        }
        public bool IsEnabled(Entry interaction) => interaction?.Enabled ?? false;
        public bool IsEnabled(NPCInteraction interaction)
        {
            int index = Find(interaction);
            return index >= 0 && entries[index].Enabled;
        }
    }

    public static class BunnyShopExtensions
    {
        public static void Open(this NPCShop shop) => DesktopInteractions.Open(shop);
    }
}

namespace BunnyLoader.Interop
{
    // Preserve the mobile virtual slots, including calls to base, alongside the
    // desktop SetChatButtons / OnChatButtonClicked(bool, ref string) overloads.
    public abstract class DialogueNPC : ModNPC
    {
        public virtual void RegisterChatButtons(NPCInteractionList interactions) { }
        public virtual void OnChatButtonClicked(NPCInteraction interaction) { }
    }

    public abstract class DialogueGlobalNPC : GlobalNPC
    {
        public virtual void RegisterChatButtons(NPC npc, NPCInteractionList interactions) { }
        public virtual bool PreChatButtonClicked(NPC npc, NPCInteraction interaction) => true;
        public virtual void OnChatButtonClicked(NPC npc, NPCInteraction interaction) { }
    }

    public static partial class DesktopInteractions
    {
        public static AbstractNPCShop GetShop(string fullName) => NPCShopDatabase.TryGetNPCShop(fullName, out var shop)
            ? shop : throw new KeyNotFoundException($"Unknown shop '{fullName}'.");
        public static bool TryGetNPCShop(string fullName, out NPCShop shop)
        {
            NPCShopDatabase.TryGetNPCShop(fullName, out var value);
            shop = value as NPCShop;
            return shop != null;
        }
        public static void Open(NPCShop shop) => OpenShop(shop.FullName);
        public static void OpenShop(string fullName)
        {
            var shop = GetShop(fullName);
            if (Main.dedServ) return;
            // Match NPCLoader.OnChatButtonClicked, but accept an absolute shop
            // name (e.g. a Guide button opening the Zoologist's inventory).
            Main.playerInventory = true;
            Main.stackSplit = 9999;
            Main.npcChatText = string.Empty;
            Main.SetNPCShopIndex(1);
            Main.instance.shop[Main.npcShop].SetupShop(shop.FullName, Main.LocalPlayer.TalkNPC);
        }

        public static void RegisterChatButtons(ModNPC owner, NPCInteractionList list) =>
            (owner as DialogueNPC)?.RegisterChatButtons(list);
        public static void RegisterChatButtons(GlobalNPC owner, NPC npc, NPCInteractionList list) =>
            (owner as DialogueGlobalNPC)?.RegisterChatButtons(npc, list);
        public static bool PreChatButtonClicked(GlobalNPC owner, NPC npc, NPCInteraction button) =>
            (owner as DialogueGlobalNPC)?.PreChatButtonClicked(npc, button) ?? true;
        public static void OnChatButtonClicked(ModNPC owner, NPCInteraction button) =>
            (owner as DialogueNPC)?.OnChatButtonClicked(button);
        public static void OnChatButtonClicked(GlobalNPC owner, NPC npc, NPCInteraction button) =>
            (owner as DialogueGlobalNPC)?.OnChatButtonClicked(npc, button);

        public static void RegisterChatButtons(NPC npc, NPCInteractionList interactions)
        {
            RegisterChatButtons(npc.ModNPC, interactions);
            foreach (var global in npc.Globals) RegisterChatButtons(global, npc, interactions);
        }
        public static bool PreChatButtonClicked(NPCInteraction interaction)
        {
            if (!interaction.TalkNPC.HasValue) return true;
            var npc = interaction.TalkNPC.Value;
            bool accepted = true;
            foreach (var global in npc.Globals) accepted &= PreChatButtonClicked(global, npc, interaction);
            return accepted;
        }
        public static void OnChatButtonClicked(NPCInteraction interaction)
        {
            if (interaction.TalkNPC.HasValue) Notify(interaction.TalkNPC.Value, interaction);
        }
        private static void Notify(NPC npc, NPCInteraction interaction)
        {
            OnChatButtonClicked(npc.ModNPC, interaction);
            foreach (var global in npc.Globals) OnChatButtonClicked(global, npc, interaction);
        }
    }
}
