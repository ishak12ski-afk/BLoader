using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.UI.ResourceSets;
using Terraria.Graphics;
using Terraria.ModLoader;
using Terraria.UI.Chat;

public readonly struct GUIInstance
{
    private static GUIInstance current;
    private static GUIMana mana;
    public bool IsNull => Main.dedServ;
    public GUIVirtualInputController GUIVirtualInputController => default;
    public static ref GUIInstance Active => ref current;
    public ref GUIMana GUIMana => ref mana;
}

public readonly struct GUIVirtualInputController
{
    public bool IsNull => Main.dedServ;
    public bool ControllerActive => Terraria.GameInput.PlayerInput.UsingGamepad;
    public Vector2 movementAxis {
        get {
            var p = Main.LocalPlayer;
            return new Vector2((p.controlRight ? 1 : 0) - (p.controlLeft ? 1 : 0),
                (p.controlUp ? 1 : 0) - (p.controlDown ? 1 : 0));
        }
    }
    public bool movementAxisActive => movementAxis != Vector2.Zero;
    public bool JumpTapPressed => Main.LocalPlayer.controlJump && Main.LocalPlayer.releaseJump;
}

public readonly struct GUIMana
{
    internal static Rectangle Region;
    public ref Rectangle StarsRegion => ref Region;
}

namespace Terraria.DataStructures
{
    // Bunny's PlayerDrawSet exposes a mutable list with a by-ref indexer.
    public readonly struct DrawDataList : IEnumerable<DrawData>
    {
        private readonly List<DrawData> items;
        public DrawDataList(List<DrawData> items) => this.items = items;
        public int Count => items.Count;
        public ref DrawData this[int index] => ref CollectionsMarshal.AsSpan(items)[index];
        public void Add(DrawData item) => items.Add(item);
        public void Insert(int index, DrawData item) => items.Insert(index, item);
        public void RemoveAt(int index) => items.RemoveAt(index);
        public int RemoveAll(Predicate<DrawData> match) => items.RemoveAll(match);
        public int FindIndex(Predicate<DrawData> match) => items.FindIndex(match);
        public void Clear() => items.Clear();
        public IEnumerator<DrawData> GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

namespace BunnyLoader.Interop
{
    // Capture the star centres independently of the fill animation. With bars,
    // custom layouts or no visible stars the client uses its own fallback.
    public sealed class ManaStarRegion : ModResourceOverlay
    {
        private Vector2 first, last;
        private int count;
        public override bool PreDrawResourceDisplay(PlayerStatsSnapshot snapshot, IPlayerResourcesDisplaySet displaySet,
            bool drawingLife, ref Color textColor, out bool drawText)
        {
            if (!drawingLife) {
                count = 0;
                GUIMana.Region = Rectangle.Empty;
            }
            return base.PreDrawResourceDisplay(snapshot, displaySet, drawingLife, ref textColor, out drawText);
        }

        public override void PostDrawResource(ResourceOverlayDrawContext context)
        {
            if (context.texture == null || !(context.texture == TextureAssets.Mana ||
                context.DisplaySet is FancyClassicPlayerResourcesDisplaySet &&
                context.texture.Name.EndsWith("Star_Fill", StringComparison.Ordinal))) return;
            var centre = Vector2.Transform(context.position, Main.UIScaleMatrix);
            if (count++ == 0) first = centre;
            last = centre;
        }

        public override void PostDrawResourceDisplay(PlayerStatsSnapshot snapshot, IPlayerResourcesDisplaySet displaySet,
            bool drawingLife, Color textColor, bool drawText)
        {
            if (drawingLife || count < 2 || count != snapshot.AmountOfManaStars) return;
            var delta = last - first;
            if (delta.X != 0 && delta.Y != 0) return;
            float pitch = delta.Length() / (count - 1);
            if (pitch <= 0) return;
            var corner = Vector2.Min(first, last) - new Vector2(pitch / 2);
            GUIMana.Region = new Rectangle((int)MathF.Round(corner.X), (int)MathF.Round(corner.Y),
                (int)MathF.Round(MathF.Abs(delta.X) + pitch), (int)MathF.Round(MathF.Abs(delta.Y) + pitch));
        }
    }

    // A tML Projectile slot can be reused. Key the layer by its ModProjectile
    // instance so that the next occupant cannot inherit a previous draw order.
    public sealed class MobileProjectileLayers : GlobalProjectile
    {
        private sealed class Placement { public int Layer; }
        private static readonly ConditionalWeakTable<ModProjectile, Placement> placements = new();

        public static void SetLayer(ref Projectile projectile, int layer)
        {
            var modProjectile = projectile.ModProjectile;
            if (layer is >= 1 and <= 5) placements.GetOrCreateValue(modProjectile).Layer = layer;
            else if (layer is 7 or 8) {
                // Player.heldProj is already set by the weapon AI or Terraria's whip AI.
                placements.Remove(modProjectile);
                modProjectile.DrawHeldProjInFrontOfHeldItemAndArms = layer == 8;
            } else throw new ArgumentOutOfRangeException(nameof(layer));
            projectile.hide = true;
        }

        public override void DrawBehind(Projectile projectile, int index, List<int> behindNPCsAndTiles,
            List<int> behindNPCs, List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
        {
            if (projectile.ModProjectile == null || !placements.TryGetValue(projectile.ModProjectile, out var placement)) return;
            var list = placement.Layer switch {
                1 => behindNPCsAndTiles, 2 => behindNPCs, 3 => behindProjectiles,
                4 => overPlayers, 5 => overWiresUI, _ => null
            };
            if (list != null && !list.Contains(index)) list.Add(index);
        }
    }

    public sealed class GradientBuffer : ModSystem
    {
        private static SpriteDrawBuffer buffer;

        internal static SpriteDrawBuffer ForDevice(GraphicsDevice device)
        {
            buffer ??= new SpriteDrawBuffer(device, 2);
            buffer.CheckGraphicsDevice(device);
            return buffer;
        }

        // SpriteDrawBuffer owns two resources but exposes no Dispose method.
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "vertexBuffer")]
        private static extern ref DynamicVertexBuffer Vertices(SpriteDrawBuffer value);
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "indexBuffer")]
        private static extern ref IndexBuffer Indices(SpriteDrawBuffer value);

        public override void Unload()
        {
            var old = buffer;
            buffer = null;
            if (old == null) return;
            Main.QueueMainThreadAction(() => {
                Vertices(old)?.Dispose();
                Indices(old)?.Dispose();
            });
        }
    }

    public static partial class DesktopGraphics
    {
        public static DrawDataList DrawDataCache(ref PlayerDrawSet info) => new(info.DrawDataCache);
        public static GameArray<TextSnippet> ParseMessage(string text, Color color) =>
            new(ChatManager.ParseMessage(text, color).ToArray());

        public static void Begin(ref SpriteBatch batch, SpriteSortMode sort, bool deferred) =>
            InvokeBegin(batch, sort, deferred);
        public static void Begin(ref SpriteBatch batch, SpriteSortMode sort, BlendState blend, SamplerState sampler,
            DepthStencilState depth, RasterizerState raster, Effect effect, Matrix? transform, bool deferred) =>
            InvokeBegin(batch, sort, blend, sampler, depth, raster, effect, transform, deferred);
        public static void End(ref SpriteBatch batch) => InvokeEnd(batch);

        // The mobile renderer carries an extra flag independently of SpriteSortMode.
        // Preserve it across a mod's End/Begin restart, including calls through hooks.
        private sealed class BatchState { public bool Deferred = true; }
        private static readonly ConditionalWeakTable<SpriteBatch, BatchState> batches = new();
        public static bool BatchDeffered(ref SpriteBatch batch) => batches.GetOrCreateValue(batch).Deferred;

        // Checked against the installed FNA field by the converter. This also observes
        // batches opened by Terraria outside of the mobile event chain.
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "beginCalled")]
        private static extern ref bool BeginCalledField(SpriteBatch batch);
        public static bool IsDrawing(SpriteBatch batch) => BeginCalledField(batch);
        public static bool BeginCalled(ref SpriteBatch batch) => BeginCalledField(batch);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "FlushBatch")]
        private static extern void Flush(SpriteBatch batch);
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "sortMode")]
        private static extern ref SpriteSortMode SortMode(SpriteBatch batch);
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "customEffect")]
        private static extern ref Effect CustomEffect(SpriteBatch batch);

        public static void DrawGradient(ref SpriteBatch batch, Texture2D texture, Vector2 position,
            Rectangle? source, ref VertexColors colors, float rotation, Vector2 origin, Vector2 scale,
            SpriteEffects effects, float depth)
        {
            if (colors.TopLeftColor == colors.TopRightColor && colors.TopLeftColor == colors.BottomLeftColor &&
                colors.TopLeftColor == colors.BottomRightColor) {
                batch.Draw(texture, position, source, colors.TopLeftColor, rotation, origin, scale, effects, depth);
                return;
            }
            if (!BeginCalledField(batch)) throw new InvalidOperationException("SpriteBatch.Begin is required before Draw.");
            int width = source?.Width ?? texture.Width, height = source?.Height ?? texture.Height;
            if (width == 0 || height == 0) return;
            // FNA's deferred path applies its transform and blend state on flush.
            // Immediate batches already have the active shader and render states.
            if (SortMode(batch) != SpriteSortMode.Immediate) Flush(batch);
            var destination = new Vector4(position.X, position.Y, width * scale.X, height * scale.Y);
            var buffer = GradientBuffer.ForDevice(batch.GraphicsDevice);
            buffer.Draw(texture, destination, source, colors, rotation, origin, effects, depth);
            buffer.UploadAndBind();
            try {
                var effect = CustomEffect(batch);
                if (effect == null) buffer.DrawSingle(0);
                else foreach (var pass in effect.CurrentTechnique.Passes) {
                    pass.Apply();
                    buffer.DrawSingle(0);
                }
            } finally {
                buffer.Unbind();
            }
        }

        internal static void EndOriginal(SpriteBatch batch) => batch.End();
        internal static void BeginOriginal(SpriteBatch batch, SpriteSortMode sort, bool deferred) =>
            BeginOriginal(batch, sort, null, null, null, null, null, null, deferred);
        internal static void BeginOriginal(SpriteBatch batch, SpriteSortMode sort, BlendState blend, SamplerState sampler,
            DepthStencilState depth, RasterizerState raster, Effect effect, Matrix? transform, bool deferred)
        {
            batch.Begin(sort, blend, sampler, depth, raster, effect, transform ?? Matrix.Identity);
            batches.GetOrCreateValue(batch).Deferred = deferred;
        }
    }
}
