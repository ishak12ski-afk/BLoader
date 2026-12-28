// Bunny's wave API on desktop tML. World data lives with each owning mod and
// the server alone runs wave callbacks, awards progress and grants rewards.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.Chat;
using Terraria.GameContent;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader.IO;
using Terraria.UI;

namespace Terraria.ModLoader;

public readonly record struct InvasionEnemy(int Type, float Weight = 1, int Points = 1);
public sealed record InvasionWave(int Points, params InvasionEnemy[] Enemies);

public abstract class ModInvasion : ModType, ILocalizedModType
{
    public int Type { get; internal set; }
    public virtual string LocalizationCategory => "Invasions";
    public virtual LocalizedText DisplayName => this.GetLocalization(nameof(DisplayName),
        () => Regex.Replace(Name, "([a-z0-9])([A-Z])", "$1 $2"));
    public virtual string IconTexture => (GetType().Namespace + "." + Name).Replace('.', '/') + "_Icon";
    public virtual Color MessageColor => new(175, 75, 255);
    public virtual int Music => -1;
    public abstract IList<InvasionWave> Waves { get; }
    public virtual int SpawnRate => 60;
    public virtual int MaxSpawns => 8;
    public virtual bool CanStart() => true;
    public virtual bool CanSpawn(Player player) => player.ZoneOverworldHeight;
    public virtual bool ShouldFail() => false;

    public virtual int PointsFor(NPC npc, InvasionWave wave)
    {
        foreach (var enemy in wave.Enemies)
            if (enemy.Type == npc.type) return enemy.Points;
        return 0;
    }

    public virtual int ScalePoints(int points, int players) =>
        (int)Math.Clamp(Math.Round(points * (1 + .5 * Math.Max(0, players - 1))), 1, int.MaxValue);

    public virtual void OnStart() { }
    public virtual void OnWaveStart(int wave) { }
    public virtual void OnWaveComplete(int wave) { }
    public virtual void OnComplete() { }
    public virtual void OnFail() { }
    public virtual void Update() { }

    protected sealed override void Register()
    {
        ModTypeLookup<ModInvasion>.Register(this);
        InvasionLoader.Register(this);
    }

    public sealed override void SetupContent() => SetStaticDefaults();
}

public static class InvasionLoader
{
    private static readonly List<ModInvasion> invasions = new();
    private static readonly HashSet<Mod> owners = new();
    private static readonly HashSet<string> downed = new();
    private static readonly HashSet<string> reported = new();
    private static readonly Dictionary<int, uint> requests = new();
    private static readonly Dictionary<int, Asset<Texture2D>> icons = new();
    private static bool Client => Main.netMode == NetmodeID.MultiplayerClient;
    private static bool Blocked => Active != null || Main.invasionType > 0 || Main.pumpkinMoon || Main.snowMoon || DD2Event.Ongoing;
    public static IReadOnlyList<ModInvasion> All { get; } = invasions.AsReadOnly();
    public static ModInvasion Active { get; private set; }
    public static int Wave { get; private set; }
    public static int Progress { get; private set; }
    public static int ProgressMax { get; private set; } = 1;

    internal static void Register(ModInvasion invasion)
    {
        invasion.Type = invasions.Count;
        invasions.Add(invasion);
        if (invasions.Count == 1) {
            invasion.Mod.AddContent(new BunnyInvasionNPC());
            invasion.Mod.AddContent(new BunnyInvasionScene());
            On_Main.CanStartInvasion += CanStartVanilla;
            On_Main.StartInvasion += StartVanilla;
            On_Main.startPumpkinMoon += StartPumpkin;
            On_Main.startSnowMoon += StartSnow;
            On_DD2Event.StartInvasion += StartArmy;
        }
        if (owners.Add(invasion.Mod)) invasion.Mod.AddContent(new BunnyInvasionSystem());
    }

    private static bool CanStartVanilla(On_Main.orig_CanStartInvasion orig, int type, bool ignoreDelay) =>
        Active == null && orig(type, ignoreDelay);
    private static void StartVanilla(On_Main.orig_StartInvasion orig, int type) { if (Active == null) orig(type); }
    private static void StartPumpkin(On_Main.orig_startPumpkinMoon orig) { if (Active == null) orig(); }
    private static void StartSnow(On_Main.orig_startSnowMoon orig) { if (Active == null) orig(); }
    private static void StartArmy(On_DD2Event.orig_StartInvasion orig, int difficulty) { if (Active == null) orig(difficulty); }

    private static void ClearWorld()
    {
        Active = null;
        Wave = Progress = 0;
        ProgressMax = 1;
        downed.Clear();
        requests.Clear();
    }

    internal static void Reset()
    {
        if (invasions.Count > 0) {
            On_Main.CanStartInvasion -= CanStartVanilla;
            On_Main.StartInvasion -= StartVanilla;
            On_Main.startPumpkinMoon -= StartPumpkin;
            On_Main.startSnowMoon -= StartSnow;
            On_DD2Event.StartInvasion -= StartArmy;
        }
        ClearWorld();
        invasions.Clear();
        owners.Clear();
        icons.Clear();
        reported.Clear();
    }

    private static void Report(ModInvasion invasion, string hook, Exception error)
    {
        string key = invasion.FullName + "." + hook;
        if (reported.Add(key)) Console.Error.WriteLine($"[BLPC] {key} failed: {error}");
    }

    private static void Run(ModInvasion invasion, string hook, Action callback)
    {
        try { callback(); }
        catch (Exception e) { Report(invasion, hook, e); }
    }

    public static bool IsDowned(ModInvasion invasion) => invasion != null && downed.Contains(invasion.FullName);

    public static bool CanStart(ModInvasion invasion)
    {
        if (Blocked || invasion == null || !invasions.Contains(invasion)) return false;
        try {
            var waves = invasion.Waves;
            return waves is { Count: > 0 } && waves.All(w => w?.Enemies != null) && invasion.CanStart();
        } catch (Exception e) { Report(invasion, nameof(invasion.CanStart), e); return false; }
    }

    public static bool Start(ModInvasion invasion)
    {
        if (Blocked && Main.netMode == NetmodeID.SinglePlayer) {
            Main.NewText(Russian ? "Вторжение уже идёт." : "An invasion is already happening.", 255, 240, 20);
            return false;
        }
        if (!CanStart(invasion)) return false;
        if (Client) {
            var request = Packet(Request);
            request.Write(invasion.FullName);
            request.Send();
            return true;
        }
        Active = invasion;
        BeginWave(invasion, 0);
        if (Active == invasion) Run(invasion, nameof(invasion.OnStart), invasion.OnStart);
        Sync();
        return true;
    }

    private static void BeginWave(ModInvasion invasion, int index)
    {
        Wave = index;
        Progress = 0;
        int points = invasion.Waves[index].Points;
        int players = Math.Max(1, Main.player.Take(Main.maxPlayers).Count(p => p is { active: true }));
        try { ProgressMax = Math.Max(1, invasion.ScalePoints(points, players)); }
        catch (Exception e) { Report(invasion, nameof(invasion.ScalePoints), e); ProgressMax = Math.Max(1, points); }
        if (index == 0) Announce(invasion, "Start");
        if (invasion.Waves.Count > 1) Announce(invasion, "Wave");
        Run(invasion, nameof(invasion.OnWaveStart), () => invasion.OnWaveStart(index));
    }

    public static void AddPoints(int points)
    {
        var invasion = Active;
        if (Client || invasion == null || points <= 0 || Progress >= ProgressMax) return;
        Progress += Math.Min(points, ProgressMax - Progress);
        if (Progress == ProgressMax) {
            int finished = Wave;
            Run(invasion, nameof(invasion.OnWaveComplete), () => invasion.OnWaveComplete(finished));
            if (Active != invasion || Wave != finished || Progress != ProgressMax) return;
            if (finished + 1 >= invasion.Waves.Count) {
                Stop(true);
                return;
            }
            BeginWave(invasion, finished + 1);
        }
        Sync();
    }

    public static void Stop(bool success)
    {
        var invasion = Active;
        if (Client || invasion == null) return;
        Active = null;
        if (success) {
            downed.Add(invasion.FullName);
            Announce(invasion, "Complete");
            Run(invasion, nameof(invasion.OnComplete), invasion.OnComplete);
        } else {
            Announce(invasion, "Fail");
            Run(invasion, nameof(invasion.OnFail), invasion.OnFail);
        }
        Sync();
    }

    private static bool Russian => Language.ActiveCulture.CultureInfo.TwoLetterISOLanguageName == "ru";
    private static void Announce(ModInvasion invasion, string kind)
    {
        try {
            string key = invasion.GetLocalizationKey(kind);
            object[] args = { NetworkText.FromKey(invasion.DisplayName.Key), Wave + 1, invasion.Waves.Count };
            string format = kind switch {
                "Start" => Russian ? "{0} приближается!" : "{0} is approaching!",
                "Wave" => Russian ? "{0}: волна {1} из {2}!" : "{0}: wave {1} of {2}!",
                "Complete" => Russian ? "{0} повержен!" : "{0} has been defeated!",
                _ => Russian ? "{0} отступает." : "{0} has retreated."
            };
            var text = Language.Exists(key) ? NetworkText.FromKey(key, args) : NetworkText.FromFormattable(format, args);
            var color = invasion.MessageColor;
            if (Main.netMode == NetmodeID.Server) ChatHelper.BroadcastChatMessage(text, color);
            else Main.NewText(text.ToString(), color.R, color.G, color.B);
        } catch (Exception e) { Report(invasion, kind, e); }
    }

    // Full names survive different load orders. Never accept client-supplied
    // progress. Initial world sync and incremental packets use the same format.
    private const byte Request = 0, State = 1;
    private static ModPacket Packet(byte kind)
    {
        var packet = ModContent.GetInstance<global::BlpcBunnyApi.BlpcBunnyApi>().GetPacket();
        packet.Write(kind);
        return packet;
    }

    private static void Sync()
    {
        if (Main.netMode != NetmodeID.Server) return;
        var packet = Packet(State);
        WriteState(packet);
        packet.Send();
    }

    private static void WriteState(BinaryWriter writer)
    {
        writer.Write(Active?.FullName ?? "");
        writer.Write(Wave);
        writer.Write(Progress);
        writer.Write(ProgressMax);
        writer.Write(downed.Count);
        foreach (string name in downed) writer.Write(name);
    }

    private static string ReadName(BinaryReader reader)
    {
        int length = reader.Read7BitEncodedInt();
        if ((uint)length > 4096) throw new InvalidDataException("Invalid invasion name length");
        var bytes = reader.ReadBytes(length);
        if (bytes.Length != length) throw new EndOfStreamException();
        return Encoding.UTF8.GetString(bytes);
    }

    private static bool ValidState(ModInvasion invasion, int wave, int progress, int max) =>
        wave >= 0 && progress >= 0 && max > 0 && progress <= max &&
        (invasion == null || (invasion.Waves is { } waves && wave < waves.Count && waves[wave]?.Enemies != null));

    private static void ReadState(BinaryReader reader)
    {
        if (!Client) return;
        string name = ReadName(reader);
        int wave = reader.ReadInt32(), progress = reader.ReadInt32(), max = reader.ReadInt32();
        int count = reader.ReadInt32();
        if ((uint)count > invasions.Count) return;
        var completed = new HashSet<string>();
        for (int i = 0; i < count; i++) {
            string key = ReadName(reader);
            if (!ModContent.TryFind<ModInvasion>(key, out _) || !completed.Add(key)) return;
        }
        ModInvasion invasion = null;
        if (name.Length > 0 && !ModContent.TryFind(name, out invasion)) return;
        if (!ValidState(invasion, wave, progress, max)) return;
        (Active, Wave, Progress, ProgressMax) = (invasion, wave, progress, max);
        downed.Clear();
        downed.UnionWith(completed);
    }

    internal static void Receive(BinaryReader reader, int sender)
    {
        try {
            byte kind = reader.ReadByte();
            // tML's last message buffer is the server (256), distinct from
            // Main.maxPlayers (255) and all actual player indices.
            if (Client && kind == State && sender == NetMessage.buffer.Length - 1) {
                ReadState(reader);
                return;
            }
            if (Main.netMode != NetmodeID.Server || kind != Request) return;
            string name = ReadName(reader);
            if ((uint)sender >= Main.maxPlayers || Main.player[sender] is not { active: true, dead: false } || Blocked) return;
            uint now = Main.GameUpdateCount;
            if (requests.TryGetValue(sender, out uint last) && now - last < 30) return;
            requests[sender] = now;
            if (ModContent.TryFind(name, out ModInvasion invasion)) Start(invasion);
        } catch (Exception e) when (e is IOException or InvalidDataException or FormatException) {
            // Discard incomplete/malformed packets before committing any state.
        }
    }

    [Autoload(false)]
    private sealed class BunnyInvasionNPC : GlobalNPC
    {
        private static bool CanSpawn(ModInvasion invasion, Player player)
        {
            if (invasion == null || Client) return false;
            try { return invasion.CanSpawn(player); }
            catch (Exception e) { Report(invasion, nameof(invasion.CanSpawn), e); return false; }
        }

        public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
        {
            var invasion = Active;
            if (!CanSpawn(invasion, player)) return;
            spawnRate = Math.Max(1, invasion.SpawnRate);
            maxSpawns = Math.Clamp(invasion.MaxSpawns, 0, Main.maxNPCs);
        }

        public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
        {
            var invasion = Active;
            if (!CanSpawn(invasion, spawnInfo.Player) || Wave >= invasion.Waves.Count) return;
            bool replaced = false;
            foreach (var enemy in invasion.Waves[Wave].Enemies) {
                if (enemy.Type <= 0 || enemy.Type >= NPCLoader.NPCCount || !float.IsFinite(enemy.Weight) || enemy.Weight <= 0) continue;
                if (!replaced) pool.Clear();
                pool[enemy.Type] = enemy.Weight;
                replaced = true;
            }
        }

        public override void OnKill(NPC npc)
        {
            var invasion = Active;
            if (Client || invasion == null || npc.SpawnedFromStatue || npc.friendly || Wave >= invasion.Waves.Count) return;
            int points;
            try { points = invasion.PointsFor(npc, invasion.Waves[Wave]); }
            catch (Exception e) { Report(invasion, nameof(invasion.PointsFor), e); return; }
            if (Active == invasion) AddPoints(points);
        }
    }

    [Autoload(false)]
    private sealed class BunnyInvasionScene : ModSceneEffect
    {
        public override int Music => Active?.Music ?? -1;
        public override SceneEffectPriority Priority => SceneEffectPriority.Event;
        public override bool IsSceneEffectActive(Player player) => Music >= 0;
    }

    [Autoload(false)]
    private sealed class BunnyInvasionSystem : ModSystem
    {
        private bool First => invasions.Count > 0 && invasions[0].Mod == Mod;

        public override void ClearWorld() { if (First) InvasionLoader.ClearWorld(); }
        public override void OnWorldUnload() { if (First) InvasionLoader.ClearWorld(); }
        public override void NetSend(BinaryWriter writer) { if (First) WriteState(writer); }
        public override void NetReceive(BinaryReader reader) { if (First) ReadState(reader); }

        public override void PostUpdateEverything()
        {
            var invasion = Active;
            if (!First || Client || invasion == null) return;
            bool fail;
            try { fail = Wave >= invasion.Waves.Count || invasion.ShouldFail(); }
            catch (Exception e) { Report(invasion, nameof(invasion.ShouldFail), e); fail = false; }
            if (Active != invasion) return;
            if (fail) Stop(false);
            else Run(invasion, nameof(invasion.Update), invasion.Update);
        }

        public override void SaveWorldData(TagCompound tag)
        {
            if (Active?.Mod == Mod) tag["active"] = new TagCompound {
                ["name"] = Active.Name, ["wave"] = Wave, ["progress"] = Progress, ["max"] = ProgressMax
            };
            var completed = invasions.Where(i => i.Mod == Mod && IsDowned(i)).Select(i => i.Name).ToList();
            if (completed.Count != 0) tag["downed"] = completed;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            foreach (string name in tag.GetList<string>("downed"))
                if (Mod.TryFind(name, out ModInvasion known)) downed.Add(known.FullName);
            if (Active != null || !tag.TryGet("active", out TagCompound saved) ||
                !Mod.TryFind(saved.GetString("name"), out ModInvasion invasion)) return;
            int wave = saved.GetInt("wave"), progress = saved.GetInt("progress"), max = saved.GetInt("max");
            if (progress < max && ValidState(invasion, wave, progress, max))
                (Active, Wave, Progress, ProgressMax) = (invasion, wave, progress, max);
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            if (!First || Active == null) return;
            int i = layers.FindIndex(layer => layer.Name == "Vanilla: Invasion Progress Bars");
            layers.Insert(i < 0 ? layers.Count : i, new LegacyGameInterfaceLayer("BLPC: Invasion", DrawBar, InterfaceScaleType.UI));
        }
    }

    private static bool DrawBar()
    {
        var invasion = Active;
        if (invasion == null || Main.gameMenu || Main.mapFullscreen) return true;
        if (!icons.TryGetValue(invasion.Type, out var asset)) {
            try { ModContent.RequestIfExists(invasion.IconTexture, out asset, AssetRequestMode.AsyncLoad); }
            catch (Exception e) { Report(invasion, nameof(invasion.IconTexture), e); }
            icons[invasion.Type] = asset;
        }
        var batch = Main.spriteBatch;
        int x = Math.Max(0, Main.screenWidth - 308), y = Math.Max(0, Main.screenHeight - 122);
        Utils.DrawInvBG(batch, x, y, 280, 78, new Color(40, 53, 96, 220));
        int left = x + 12;
        if (asset?.IsLoaded == true) {
            var icon = asset.Value;
            float size = 34f / Math.Max(icon.Width, icon.Height);
            batch.Draw(icon, new Vector2(x + 29, y + 31), null, Color.White, 0f, icon.Size() / 2, size, SpriteEffects.None, 0f);
            left += 42;
        }
        string title = invasion.DisplayName.Value;
        float width = Math.Max(1, FontAssets.MouseText.Value.MeasureString(title).X);
        Utils.DrawBorderString(batch, title, new Vector2(left, y + 8), Color.White, Math.Min(.9f, (x + 268 - left) / width));
        string status = $"{Progress} / {ProgressMax}";
        if (invasion.Waves.Count > 1) status = (Russian ? "Волна " : "Wave ") + $"{Wave + 1}/{invasion.Waves.Count}   " + status;
        Utils.DrawBorderString(batch, status, new Vector2(left, y + 32), Color.White, .78f);
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x + 12, y + 59, 256, 7), Color.Black * .6f);
        int length = (int)(256d * Progress / ProgressMax);
        if (length > 0) batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x + 12, y + 59, length, 7), invasion.MessageColor);
        return true;
    }
}
