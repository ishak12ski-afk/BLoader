using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Terraria;

public static class BunnyMovement
{
    // The tML state exposes Enabled and Active as read-only. Mobile mods also
    // assign them directly, including chained assignments before a jump starts.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_enabled")]
    private static extern ref bool Enabled(ref ExtraJumpState state);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_active")]
    private static extern ref bool Active(ref ExtraJumpState state);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_available")]
    private static extern ref bool Available(ref ExtraJumpState state);

    public static ref bool BunnyJumpEnabled(this Player player, ExtraJump jump) => ref Enabled(ref player.GetJumpState(jump));
    public static ref bool BunnyJumpActive(this Player player, ExtraJump jump) => ref Active(ref player.GetJumpState(jump));
    public static ref bool BunnyJumpAvailable(this Player player, ExtraJump jump) => ref Available(ref player.GetJumpState(jump));

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "DoUpdate_WhilePaused")]
    private static extern void Paused(Main instance);
    public static void UpdatePaused() => Paused(null);

    public static DrawData DefaultDraw(Projectile shot, Color light, Player owner = null)
    {
        owner ??= (uint)shot.owner < Main.maxPlayers ? Main.player[shot.owner] : null;
        var tex = TextureAssets.Projectile[shot.type].Value;
        var mod = shot.ModProjectile;
        float x = tex.Width * .5f + (mod?.DrawOriginOffsetX ?? 0f);
        int y = shot.height / 2;
        var pos = shot.position - Main.screenPosition + new Vector2(x + (mod?.DrawOffsetX ?? 0), y + shot.gfxOffY);
        var origin = new Vector2(x, y - (mod?.DrawOriginOffsetY ?? 0));
        int frames = Main.projFrames[shot.type];
        bool flip = shot.spriteDirection == -1;
        Rectangle source = tex.Bounds;
        if (frames > 1) {
            int h = tex.Height / frames;
            source = new Rectangle(0, h * shot.frame, tex.Width, h - 1);
        } else if (shot.ownerHitCheck && owner?.gravDir == -1f) {
            flip = owner.direction == 1;
        }
        return new DrawData(tex, pos, source, shot.GetAlpha(light), shot.rotation, origin, shot.scale,
            flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
    }
}
