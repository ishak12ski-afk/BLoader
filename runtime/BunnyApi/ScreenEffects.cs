using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace BunnyLoader;

[Autoload(Side = ModSide.Client)]
public abstract class ModScreenEffect : ModType
{
    internal Mod Owner;
    public new Mod Mod => Owner ?? base.Mod;
    public ScreenGraphics.Shader Shader { get; set; }
    public ScreenEffects.Layer Layer { get; set; }
    public Vector2? Center { get; set; }
    public float Radius { get; set; } = 64;
    public float Intensity { get; set; } = 1;
    public Color? Color { get; set; }
    public float Duration { get; set; }
    public float FadeIn { get; set; }
    public float FadeOut { get; set; }
    public string Key { get; set; }
    public int Order { get; set; }
    public bool Fullscreen { get; set; }
    public Dictionary<string, object> Uniforms { get; } = new();
    public float Age { get; set; }
    public bool Active { get; private set; } = true;
    public float Progress => Duration > 0 ? Math.Min(1, Age / Duration) : 0;
    public float TimeLeft => Duration > 0 ? Math.Max(0, Duration - Age) : float.PositiveInfinity;
    public float Opacity => (FadeIn > 0 ? Math.Min(1, Age / FadeIn) : 1) *
        (FadeOut > 0 ? Math.Min(1, TimeLeft / FadeOut) : 1);
    public virtual string ShaderPath => GetType().FullName.Replace('.', '/');
    protected sealed override void Register() => ModTypeLookup<ModScreenEffect>.Register(this);
    public sealed override void SetupContent() => SetStaticDefaults();
    public virtual void SetDefaults() { }
    public virtual void OnSpawn() { }
    public virtual void Update() { }
    public virtual bool ShouldDraw() => true;
    public virtual void Draw(ScreenCommands commands) => commands.DrawShader();
    public virtual void OnKill() { }
    public void Kill() { if (Active) { Active = false; OnKill(); } }
}

public static class ScreenEffects
{
    public enum Layer { World, Screen }
    private static readonly List<ModScreenEffect> effects = new();
    public static bool Enabled { get; set; } = true;
    public static IReadOnlyList<ModScreenEffect> Active => effects.Where(e => e.Active).ToArray();
    public static T Spawn<T>(Action<T> setup = null) where T : ModScreenEffect {
        var fx = Activator.CreateInstance<T>();
        fx.Owner = ModContent.GetInstance<T>().Mod;
        fx.Shader = new ScreenGraphics.Shader(fx.ShaderPath);
        fx.SetDefaults();
        setup?.Invoke(fx);
        fx.OnSpawn();
        effects.Add(fx);
        return fx;
    }
    public static T Spawn<T>(Vector2 center, Action<T> setup = null) where T : ModScreenEffect =>
        Spawn<T>(fx => { fx.Center = center; setup?.Invoke(fx); });
    public static ModScreenEffect Find(string key) => effects.FirstOrDefault(e => e.Active && e.Key == key);
    public static bool Kill(string key) { var fx = Find(key); fx?.Kill(); return fx != null; }
    public static void KillAll() {
        foreach (var fx in effects.ToArray()) fx.Kill();
        effects.Clear();
    }
    internal static void Tick() {
        if (effects.Count == 0) return;
        foreach (var fx in effects.ToArray()) {
            if (!fx.Active) continue;
            fx.Age += 1f / 60;
            fx.Update();
            if (fx.TimeLeft <= 0) fx.Kill();
        }
        effects.RemoveAll(e => !e.Active);
    }
    internal static void Render(Layer layer) {
        if (!Enabled || effects.Count == 0) return;
        foreach (var fx in effects.Where(e => e.Layer == layer).OrderBy(e => e.Order).ToArray())
            if (fx.Active && fx.ShouldDraw()) fx.Draw(new ScreenCommands(fx));
    }
}

public static class ScreenGraphics
{
    public sealed record Shader(string Path);
    public abstract class Target { }
    public sealed class Texture : Target {
        public ReLogic.Content.Asset<Texture2D> Asset { get; private init; }
        public static Texture Load(Mod mod, string path, bool nearest = false, bool repeat = false) =>
            new() { Asset = mod.Assets.Request<Texture2D>(System.IO.Path.ChangeExtension(path, null)) };
    }
}

public sealed class ScreenDrawOptions
{
    public bool? Fullscreen { get; set; }
    public Vector2? Center { get; set; }
    public float? Radius { get; set; }
    public Dictionary<string, object> Uniforms { get; } = new();
    public Dictionary<string, ScreenGraphics.Target> Textures { get; } = new();
}

public sealed class ScreenCommands(ModScreenEffect effect)
{
    private static readonly HashSet<string> reported = new();
    public void DrawShader(ScreenDrawOptions options = null) => DrawShader(effect.Shader, options);
    public void DrawShader(ScreenGraphics.Shader shader, ScreenDrawOptions options = null)
    {
        // GLES fragment programs cannot be executed by FNA. Render beam
        // uniforms in screen coordinates and report unknown effects once.
        var u = options?.Uniforms ?? effect.Uniforms;
        if (DesktopShader.Draw(effect, shader?.Path, u, options?.Textures)) return;
        if (u.GetValueOrDefault("uBeam") is not float[] { Length: >= 4 } beam) {
            if (reported.Add(effect.GetType().FullName + shader?.Path))
                effect.Mod.Logger.Warn($"BLPC: unsupported screen shader {shader?.Path}");
            return;
        }
        var batch = Main.spriteBatch;
        var start = new Vector2(beam[0], beam[1]);
        var end = new Vector2(beam[2], beam[3]);
        var staff = u.GetValueOrDefault("uStaff") as float[];
        var time = (Main.GameUpdateCount % 216000) / 60f;
        void Line(Vector2 a, Vector2 b, float width, Color tint) {
            var v = b - a;
            batch.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0,0,1,1), tint * effect.Opacity,
                MathF.Atan2(v.Y,v.X), new Vector2(0,.5f), new Vector2(v.Length(),width), SpriteEffects.None, 0);
        }
        if (start != end) {
            var delta = end - start;
            Vector2 side = new Vector2(-delta.Y, delta.X) / Math.Max(1f, delta.Length());
            Line(start, end, 12 + MathF.Sin(time*9), new Color(0, 40, 76, 0));
            Line(start, end, 3, new Color(64, 202, 255, 40));
            for (int j = -1; j <= 1; j += 2) {
                Vector2 prev = start;
                for (int i = 1; i <= 32; ++i) {
                    float t = i / 32f;
                    Vector2 next = start + delta*t + side*(j*6*MathF.Sin(t*19-time*10)*MathF.Sin(t*MathF.PI));
                    Line(prev, next, 1.6f, new Color(60, 170, 246, 30));
                    prev = next;
                }
            }
        }
        for (int i=0; i<10; i++) {
            float angle = (staff is { Length: > 1 } ? staff[1] : time) + MathF.PI * i / 5;
            Line(start, start + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 6,
                2f, new Color(64, 189, 255, 50));
        }
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class DesktopScreens : ModSystem
{
    public override void PostUpdateEverything() => ScreenEffects.Tick();
    public override void OnWorldUnload() => ScreenEffects.KillAll();
    public override void Unload() { ScreenEffects.KillAll(); DesktopShader.Unload(); }
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
        if (ScreenEffects.Active.Count == 0) return;
        layers.Insert(0, new LegacyGameInterfaceLayer("BLPC: world effects", () => {
            ScreenEffects.Render(ScreenEffects.Layer.World); return true;
        }, InterfaceScaleType.None));
        layers.Add(new LegacyGameInterfaceLayer("BLPC: screen effects", () => {
            ScreenEffects.Render(ScreenEffects.Layer.Screen); return true;
        }, InterfaceScaleType.None));
    }
}
