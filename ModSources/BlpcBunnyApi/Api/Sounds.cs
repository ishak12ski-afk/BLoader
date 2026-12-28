// Managed audio for Bunny packages. All playback goes through the desktop sound engine.
using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using ReLogic.Utilities;
using Terraria.Audio;
using Terraria.ID;

namespace BunnyLoader.Interop;

public readonly struct LegacySoundStyle
{
    internal readonly SoundStyle? Style;
    internal LegacySoundStyle(SoundStyle? style) => Style = style;
    public bool IsNull => !Style.HasValue;
    public bool HasValue => Style.HasValue;
    public LegacySoundStyle Value => this;
    public static implicit operator SoundStyle(LegacySoundStyle legacy) => legacy.Style.GetValueOrDefault();
    public static implicit operator LegacySoundStyle(SoundStyle style) => new(style);
}

public static class DesktopSound
{
    // The converter verifies this exact tML signature before accepting numeric calls.
    // Use the game's table for variant-specific IDs, including numbered zombie sounds.
    private static class Numbers
    {
        internal static readonly Func<int, int, SoundStyle?> Resolve = typeof(SoundID)
            .GetMethod("GetLegacyStyle", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                       null, new[] { typeof(int), typeof(int) }, null)
            .CreateDelegate<Func<int, int, SoundStyle?>>();
    }

    public static SoundStyle FromType(int type) => Numbers.Resolve(type, 1)
        ?? throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown Terraria sound ID");
    public static LegacySoundStyle FromStyle(SoundStyle style) => new(style);
    public static LegacySoundStyle ReadStyle(ref SoundStyle? field) => new(field);
    public static void WriteStyle(ref SoundStyle? field, LegacySoundStyle value) => field = value.Style;
    public static void WritePosition(ref Vector2? field, Vector2 position) => field = position;

    public static SlotId PlaySound(in SoundStyle style, Vector2? position) =>
        SoundEngine.PlaySound(in style, position, null);

    public static SoundEffectInstance PlaySound(LegacySoundStyle style, Vector2 position, float volumeScale, float pitchOffset) =>
        Play(style.Style, position, volumeScale, pitchOffset);

    public static SoundEffectInstance PlaySound(LegacySoundStyle style, int x, int y, float volumeScale, float pitchOffset) =>
        Play(style.Style, Position(x, y), volumeScale, pitchOffset);

    public static SoundEffectInstance PlaySound(int type, int x, int y, int style, float volumeScale, float pitchOffset) =>
        Play(Numbers.Resolve(type, style), Position(x, y), volumeScale, pitchOffset);

    public static void PlaySound(int type, Vector2 position, int style, float pitchOffset) =>
        Play(Numbers.Resolve(type, style), position, 1f, pitchOffset);

    private static Vector2? Position(int x, int y) => x == -1 && y == -1 ? null : new Vector2(x, y);

    private static SoundEffectInstance Play(SoundStyle? style, Vector2? position, float volumeScale, float pitchOffset)
    {
        if (!style.HasValue) return null;
        var sound = style.Value.WithVolumeScale(volumeScale).WithPitchOffset(pitchOffset);
        var slot = SoundEngine.PlaySound(in sound, position, null);
        return slot.IsValid && SoundEngine.TryGetActiveSound(slot, out var active) ? active.Sound : null;
    }
}
