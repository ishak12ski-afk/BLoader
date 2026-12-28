using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;

namespace BunnyLoader.Interop
{
    public class DesktopKeybind
    {
        internal readonly ModKeybind Binding;
        public Mod Mod { get; }
        public string Name { get; }
        public string FullName => Mod.Name + "/" + Name;
        internal DesktopKeybind(Mod mod, string name, string key)
        {
            Mod = mod;
            Name = name;
            Binding = KeybindLoader.RegisterKeybind(mod, name, key);
        }
        public LocalizedText DisplayName => Binding.DisplayName;
        public List<string> GetAssignedKeys(InputMode mode = InputMode.Keyboard) => Binding.GetAssignedKeys(mode);
        public virtual bool Current => Binding.Current;
        public virtual bool Old => Binding.Old;
        public virtual bool JustPressed => Binding.JustPressed;
        public virtual bool JustReleased => Binding.JustReleased;
        public bool RetroCurrent => Binding.RetroCurrent && Current;
        public override string ToString() => FullName;
    }

    public static class DesktopKeybindLoader
    {
        public static DesktopKeybind RegisterKeybind(Mod mod, string name, string key) => new(mod, name, key);
        public static DesktopKeybind RegisterKeybind(Mod mod, string name, Keys key) => new(mod, name, key.ToString());
    }
}

namespace Terraria.ModLoader
{
    public class ModTouchButton : BunnyLoader.Interop.DesktopKeybind
    {
        // A touch action has no default key on Android. tML needs a nonempty
        // binding even on a dedicated server. All of these are remappable.
        internal ModTouchButton(Mod mod, string name) : base(mod, name, name switch {
            "SecondaryAction" => "Mouse2",
            "ArmorAction" => nameof(Keys.V),
            "VampireRage" => nameof(Keys.B),
            _ => nameof(Keys.None)
        }) { }
        public string Icon { get; set; }
        public DrawAnimation Animation { get; set; }
        public Func<string> Label { get; set; }
        public Func<bool> Visible { get; set; }
        public Func<bool> Enabled { get; set; }
        public Action<Player> OnPress { get; set; }
        public bool IsBound => !Main.dedServ && (GetAssignedKeys().Count != 0 || GetAssignedKeys(InputMode.XBoxGamepad).Count != 0);
        public override bool Current => held;
        public override bool Old => previous;
        public override bool JustPressed => held && !previous;
        public override bool JustReleased => !held && previous;
        private bool held, previous;
        internal virtual void Poll(Player player)
        {
            previous = held;
            held = Binding.Current && !Main.drawingPlayerChat && !Main.gameMenu &&
                (Visible?.Invoke() ?? true) && (Enabled?.Invoke() ?? true);
            if (JustPressed) OnPress?.Invoke(player);
        }
    }

    public sealed class ModTouchJoystick : ModTouchButton
    {
        internal ModTouchJoystick(Mod mod, string name) : base(mod, name) { }
        public Vector2 Direction { get; private set; }
        public bool Aiming => Current;
        public Action<Player, Vector2> OnRelease { get; set; }
        internal override void Poll(Player player)
        {
            base.Poll(player);
            if (Current) Direction = (Main.MouseWorld - player.Center).SafeNormalize(Vector2.Zero);
            if (JustReleased) OnRelease?.Invoke(player, Direction);
        }
    }

    public static class TouchButtonLoader
    {
        private static readonly List<ModTouchButton> buttons = new();
        public static int Count => buttons.Count;
        public static IReadOnlyList<ModTouchButton> Buttons { get; } = buttons.AsReadOnly();
        public static ModTouchButton RegisterButton(Mod mod, string name) => Register(mod, name, false);
        public static ModTouchJoystick RegisterJoystick(Mod mod, string name) => (ModTouchJoystick)Register(mod, name, true);
        private static ModTouchButton Register(Mod mod, string name, bool stick)
        {
            ArgumentNullException.ThrowIfNull(mod);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            name = name.Trim();
            foreach (var button in buttons)
                if (button.Mod == mod && button.Name == name) return button;
            ModTouchButton result = stick ? new ModTouchJoystick(mod, name) : new ModTouchButton(mod, name);
            buttons.Add(result);
            return result;
        }
        internal static void Reset() => buttons.Clear();
    }
}

namespace BlpcBunnyApi
{
    public sealed class DesktopInput : ModPlayer
    {
        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            if (Main.dedServ || Player.whoAmI != Main.myPlayer) return;
            foreach (var button in TouchButtonLoader.Buttons) button.Poll(Player);
        }
    }
}
