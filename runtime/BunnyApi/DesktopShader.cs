using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace BunnyLoader;

internal sealed class DesktopShader : IDisposable
{
    private static readonly Dictionary<string, DesktopShader> shaders = new();
    private readonly Effect effect;
    private readonly string[] samplers;
    private readonly SpriteBatch batch;
    private readonly Texture[] previous = new Texture[4];
    private readonly SamplerState[] states = new SamplerState[4];

    private DesktopShader(byte[] bytes)
    {
        int split = Array.IndexOf(bytes, (byte)10);
        if (split < 0 || split > 4096) throw new InvalidDataException("Invalid BLPC effect header");
        samplers = Encoding.UTF8.GetString(bytes, 0, split).Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (samplers.Length > 3) throw new InvalidDataException("Too many shader textures");
        effect = new Effect(Main.instance.GraphicsDevice, bytes[(split+1)..]);
        batch = new SpriteBatch(Main.instance.GraphicsDevice);
    }

    public static bool Draw(ModScreenEffect owner, string path, Dictionary<string,object> uniforms,
        Dictionary<string,ScreenGraphics.Target> textures)
    {
        if (string.IsNullOrEmpty(path) || Main.dedServ) return false;
        string asset = Path.ChangeExtension(path, ".blfx").Replace('\\','/');
        string key = owner.Mod.Name + "/" + asset;
        try {
            if (!shaders.TryGetValue(key, out var shader)) {
                if (!owner.Mod.FileExists(asset)) { shaders[key] = null; return false; }
                shader = shaders[key] = new DesktopShader(owner.Mod.GetFileBytes(asset));
            }
            return shader != null && shader.Render(uniforms, textures);
        } catch (Exception ex) {
            if (shaders.TryGetValue(key, out var failed)) failed?.Dispose();
            shaders[key] = null;
            owner.Mod.Logger.Warn($"BLPC: failed to draw {asset}, using fallback", ex);
            return false;
        }
    }

    private bool Render(Dictionary<string,object> uniforms, Dictionary<string,ScreenGraphics.Target> textures)
    {
        var device = batch.GraphicsDevice;
        for (int i=0; i<samplers.Length; i++)
            if (textures?.GetValueOrDefault(samplers[i]) is not ScreenGraphics.Texture tex || !tex.Asset.IsLoaded) return false;
        int w = Main.screenWidth, h = Main.screenHeight;
        var area = new Rectangle(0,0,w,h);
        if (uniforms.GetValueOrDefault("uBeam") is float[] {Length: >=4} b) {
            float margin = 41 * (uniforms.GetValueOrDefault("uMotion") is float[] {Length: >0} t ? Math.Max(1,t[0]) : 1);
            area = Rectangle.Intersect(area, new Rectangle((int)(Math.Min(b[0],b[2])-margin), (int)(Math.Min(b[1],b[3])-margin),
                (int)(Math.Abs(b[0]-b[2])+2*margin+2),(int)(Math.Abs(b[1]-b[3])+2*margin+2)));
            if (area.Width <= 0 || area.Height <= 0) return true;
        }
        foreach (var (name,value) in uniforms) {
            var param = effect.Parameters[name];
            if (param == null) continue;
            switch (value) {
                case float[] a when a.Length == 2: param.SetValue(new Vector2(a[0],a[1])); break;
                case float[] a when a.Length == 3: param.SetValue(new Vector3(a[0],a[1],a[2])); break;
                case float[] a when a.Length == 4: param.SetValue(new Vector4(a[0],a[1],a[2],a[3])); break;
                case float[] a: param.SetValue(a); break;
                case float f: param.SetValue(f); break;
                case int i: param.SetValue(i); break;
                case Vector2 v: param.SetValue(v); break;
                case Vector3 v: param.SetValue(v); break;
                case Vector4 v: param.SetValue(v); break;
            }
        }
        effect.Parameters["blRect"]?.SetValue(new Vector4((float)area.X/w,(float)area.Y/h,(float)area.Width/w,(float)area.Height/h));
        var blend = device.BlendState;
        var rasterizer = device.RasterizerState;
        var depth = device.DepthStencilState;
        for (int i=0; i<=samplers.Length; i++) { previous[i]=device.Textures[i]; states[i]=device.SamplerStates[i]; }
        try {
            for (int i=0; i<samplers.Length; i++) {
                device.Textures[i+1] = ((ScreenGraphics.Texture)textures[samplers[i]]).Asset.Value;
                device.SamplerStates[i+1] = SamplerState.LinearWrap;
            }
            batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null, effect);
            try { batch.Draw(TextureAssets.MagicPixel.Value, area, Color.White); }
            finally { batch.End(); }
        } finally {
            device.BlendState = blend;
            device.RasterizerState = rasterizer;
            device.DepthStencilState = depth;
            for (int i=0; i<=samplers.Length; i++) {
                device.Textures[i]=previous[i]; device.SamplerStates[i]=states[i]; previous[i]=null;
            }
        }
        return true;
    }

    public void Dispose() { effect.Dispose(); batch.Dispose(); }
    internal static void Unload() {
        var old = new List<DesktopShader>(shaders.Values);
        shaders.Clear();
        Main.QueueMainThreadAction(() => { foreach (var shader in old) shader?.Dispose(); });
    }
}
