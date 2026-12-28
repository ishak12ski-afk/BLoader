using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using BunnyLoader.Interop;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace Terraria.DataStructures
{
    // Mobile projects see both the counter and its interface as value-type
    // handles. Copies of either handle refer to the same live counter.
    internal sealed class ProjectileTextCounter
    {
        private readonly int[] types;
        private int previous = -1;
        private string text;
        internal ProjectileTextCounter(ReadOnlySpan<int> projectileTypes) => types = projectileTypes.ToArray();
        internal string Format(int[] counts)
        {
            int total = 0;
            if (counts != null)
                foreach (int type in types)
                    if ((uint)type < counts.Length) total += counts[type];
            if (total != previous) {
                previous = total;
                text = total.ToString(CultureInfo.CurrentCulture);
            }
            return text;
        }
    }

    public readonly record struct CachedProjectileCounterBuffTextHandler : IGameObject
    {
        private readonly ProjectileTextCounter counter;
        public CachedProjectileCounterBuffTextHandler(params int[] projectileTypesToCount) =>
            counter = new(projectileTypesToCount ?? throw new ArgumentNullException(nameof(projectileTypesToCount)));
        public CachedProjectileCounterBuffTextHandler(int projectileType) : this(new[] { projectileType }) { }
        public CachedProjectileCounterBuffTextHandler(nint pointer) => counter = DesktopIdentity.Resolve<ProjectileTextCounter>(pointer);
        private CachedProjectileCounterBuffTextHandler(ProjectileTextCounter value) => counter = value;
        public static CachedProjectileCounterBuffTextHandler New(GameArray<int> types) => new(new ProjectileTextCounter(types.AsSpan()));
        public bool IsNull => counter == null;
        public nint Pointer => DesktopIdentity.Id(counter);
        object IGameObject.ManagedValue => counter;
        public string HandleBuffText() => counter?.Format(Main.LocalPlayer?.ownedProjectileCounts);
        public static implicit operator IBuffTextHandler(CachedProjectileCounterBuffTextHandler value) => new(value.counter);
        public static explicit operator CachedProjectileCounterBuffTextHandler(IBuffTextHandler value) => new(value.Counter);
        public static implicit operator GameObject(CachedProjectileCounterBuffTextHandler value) => new(value.counter);
    }

    public readonly record struct IBuffTextHandler : IGameObject
    {
        internal readonly ProjectileTextCounter Counter;
        internal IBuffTextHandler(ProjectileTextCounter value) => Counter = value;
        public IBuffTextHandler(nint pointer) => Counter = DesktopIdentity.Resolve<ProjectileTextCounter>(pointer);
        public bool IsNull => Counter == null;
        public nint Pointer => DesktopIdentity.Id(Counter);
        object IGameObject.ManagedValue => Counter;
        public string HandleBuffText() => Counter?.Format(Main.LocalPlayer?.ownedProjectileCounts);
        public static implicit operator GameObject(IBuffTextHandler value) => new(value.Counter);
    }
}

namespace BunnyLoader.Interop
{
    public static class DesktopUI
    {
        public delegate void DrawEvent(UIElement affectedElement, SpriteBatch sb);
        private sealed class Listeners { internal DrawEvent Draw; }
        private static readonly ConditionalWeakTable<UIElement, Listeners> listeners = new();

        public static void AddDraw(UIElement element, DrawEvent handler) => listeners.GetOrCreateValue(element).Draw += handler;
        public static void RemoveDraw(UIElement element, DrawEvent handler)
        {
            if (listeners.TryGetValue(element, out var callbacks)) callbacks.Draw -= handler;
        }
        internal static void Draw(On_UIElement.orig_Draw orig, UIElement element, SpriteBatch batch)
        {
            // tML's OnDraw event drops the batch. Intercept Draw at the same
            // point, before clipping and DrawSelf, keeping the caller's batch.
            if (listeners.TryGetValue(element, out var callbacks)) callbacks.Draw?.Invoke(element, batch);
            orig(element, batch);
        }

        public static BuffTextHandlerTable BuffTextHandlers { get; } = new();
        public sealed class BuffTextHandlerTable
        {
            private readonly Dictionary<int, IBuffTextHandler> handlers = new();
            public IBuffTextHandler this[int buffType] {
                get => TryGetValue(buffType, out var handler) ? handler : throw new KeyNotFoundException($"No handler for buff {buffType}.");
                set => handlers[buffType] = value;
            }
            public void Add(int buffType, IBuffTextHandler handler) => handlers.Add(buffType, handler);
            public bool ContainsKey(int buffType) => handlers.ContainsKey(buffType);
            public bool TryGetValue(int buffType, out IBuffTextHandler handler) =>
                handlers.TryGetValue(buffType, out handler) && !handler.IsNull;
            public bool Remove(int buffType) => handlers.Remove(buffType);
            internal void Clear() => handlers.Clear();
        }

        internal static void Unload()
        {
            listeners.Clear();
            BuffTextHandlers.Clear();
        }
    }
}

namespace BlpcBunnyApi
{
    public sealed class BunnyBuffText : GlobalBuff
    {
        // Suppress the vanilla duration only inside the icon draw that already
        // received replacement text. Other consumers retain the real duration.
        [ThreadStatic] private static int currentSlot;
        [ThreadStatic] private static bool replaced;

        public override void Load()
        {
            if (Main.dedServ) return;
            On_UIElement.Draw += DesktopUI.Draw;
            On_Main.DrawBuffIcon += DrawIcon;
            On_Main.TryGetBuffTime += Timer;
        }

        public override void Unload()
        {
            if (!Main.dedServ) {
                On_UIElement.Draw -= DesktopUI.Draw;
                On_Main.DrawBuffIcon -= DrawIcon;
                On_Main.TryGetBuffTime -= Timer;
            }
            DesktopUI.Unload();
        }

        private static int DrawIcon(On_Main.orig_DrawBuffIcon orig, int text, int slot, int x, int y)
        {
            var previous = (currentSlot, replaced);
            currentSlot = slot + 1;
            replaced = false;
            try { return orig(text, slot, x, y); }
            finally { (currentSlot, replaced) = previous; }
        }

        private static bool Timer(On_Main.orig_TryGetBuffTime orig, int slot, out int time)
        {
            if (!replaced || currentSlot != slot + 1) return orig(slot, out time);
            time = 0;
            return false;
        }

        public override void PostDraw(SpriteBatch spriteBatch, int type, int buffIndex, BuffDrawParams drawParams)
        {
            if (!DesktopUI.BuffTextHandlers.TryGetValue(type, out var handler)) return;
            string text = handler.HandleBuffText();
            if (string.IsNullOrEmpty(text)) return;
            spriteBatch.DrawString(FontAssets.ItemStack.Value, text, drawParams.TextPosition,
                drawParams.DrawColor, 0f, Vector2.Zero, .8f, SpriteEffects.None, 0f);
            if (currentSlot == buffIndex + 1) replaced = true;
        }
    }
}
