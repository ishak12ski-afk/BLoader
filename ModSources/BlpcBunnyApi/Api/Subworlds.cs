// The optional desktop backend owns all world I/O. Never swap Main's active
// files, invoke save/load hooks or copy the mobile world's companion files.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BlpcBunnyApi;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using Terraria.GameContent.Generation;
using Terraria.Localization;
using Terraria.ModLoader.IO;
using Terraria.UI;
using Terraria.WorldBuilding;

namespace Terraria.ModLoader;

public abstract class ModSubworld : ModType, ILocalizedModType
{
    public virtual string LocalizationCategory => "Subworlds";
    public virtual LocalizedText DisplayName => this.GetLocalization(nameof(DisplayName), PrettyPrintName);
    public virtual int Width => 0;
    public virtual int Height => 0;
    public virtual List<GenPass> GenerationTasks => new();
    public virtual string WorldFile => null;
    public virtual bool Persistent => false;
    public virtual bool SavePlayerChanges => true;
    public virtual bool RandomTileUpdates => false;
    public virtual bool HideUnderworld => true;
    public virtual bool HideOcean => true;
    public virtual string LoadingText => SubworldLoader.Russian ? "Загрузка измерения…" : "Loading dimension...";
    public virtual bool ShowLoadingScreen => true;
    public virtual float TransitionOutSeconds => 0f;
    public virtual float TransitionInSeconds => 0f;
    public string FileName => Mod.Name + "_" + Name;

    protected sealed override void Register()
    {
        ModTypeLookup<ModSubworld>.Register(this);
        SubworldLoader.Register(this);
    }

    public sealed override void SetupContent() => SetStaticDefaults();
    public virtual void OnEnter() { }
    public virtual void OnExit() { }
    public virtual void PostWorldReady() { }
    public virtual void Update() { }
    public virtual void SaveCarriedData(TagCompound tag) { }
    public virtual void LoadCarriedData(TagCompound tag) { }
    public virtual void DrawTransition(SpriteBatch spriteBatch, float progress) =>
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.Black * progress);
}

public static class SubworldLoader
{
    private static readonly List<ModSubworld> worlds = new();
    private static readonly Dictionary<ModSubworld, List<GenPass>> registered = new();
    private static readonly Dictionary<ModSubworld, TagCompound> carried = new();
    private static readonly HashSet<string> reported = new();
    private static Mod library;
    private static SubworldProfile profile;
    private static Guid mainId;
    private static string mainPath, playerPath;
    private static ModSubworld destination, transition;
    private static long started;
    private static float duration;
    private enum Phase { Idle, Leaving, Loading, Arriving }
    private static Phase phase;
    internal static bool Russian => Language.ActiveCulture.CultureInfo.TwoLetterISOLanguageName == "ru";
    public static IReadOnlyList<ModSubworld> Subworlds { get; } = worlds.AsReadOnly();
    public static ModSubworld Current { get; private set; }
    public static bool InSubworld => Current != null;
    public static bool Traveling => phase != Phase.Idle;
    public static bool IsActive<T>() where T : ModSubworld => Current is T;
    public static bool Enter<T>() where T : ModSubworld => Enter(ModContent.GetInstance<T>());
    public static bool Enter(ModSubworld subworld) => subworld != null && Begin(subworld);
    public static bool Exit() => Current != null && Begin(null);

    private static void Invoke(ModSubworld world, string hook, Action callback)
    {
        try { callback(); }
        catch (Exception e) {
            string key = world.FullName + "." + hook;
            if (reported.Add(key)) Console.Error.WriteLine($"[BLPC] {key} failed: {e}");
        }
    }

    internal static void Register(ModSubworld world)
    {
        worlds.Add(world);
        if (worlds.Count == 1 && !Main.dedServ) {
            profile = SubworldProfile.Open(Environment.GetCommandLineArgs(), Main.SavePath, Main.WorldPath, Main.PlayerPath);
            if (profile != null && ModLoader.TryGetMod("SubworldLibrary", out var backend) &&
                backend.Version.Major == 2 && backend.Version.Minor == 3) {
                library = backend;
                world.Mod.AddContent(new BunnyTravelSystem());
            }
        }
        if (library == null) return;
        Invoke(world, "Register", () => {
            if (!string.IsNullOrEmpty(world.WorldFile) || world.Width is < 200 or > 8400 || world.Height is < 160 or > 2400 ||
                !SubworldProfile.ValidName(world.FileName)) return;
            // SubworldLibrary 2.3's cross-mod registration stores the list by
            // reference. Build its passes at travel time, once all tile IDs exist.
            var tasks = new List<GenPass>();
            var name = library.Call("Register", world.Mod, world.Name, world.Width, world.Height, tasks,
                null, -1, world.Persistent, !world.SavePlayerChanges, world.RandomTileUpdates, false,
                (Action)(() => { Current = world; Invoke(world, nameof(world.OnEnter), world.OnEnter); }),
                (Action)(() => { Invoke(world, nameof(world.OnExit), world.OnExit); Current = null; }),
                (Action)(() => Invoke(world, nameof(world.Update), world.Update)));
            if (name is string id && id == world.Name) registered.Add(world, tasks);
        });
    }

    private static bool Refuse(string reason, string russian)
    {
        if (!Main.dedServ && !Main.gameMenu) Main.NewText(Russian ? russian : reason, 255, 200, 100);
        return false;
    }

    private static bool CanTravel(ModSubworld target)
    {
        var player = Main.ActivePlayerFileData;
        var world = Main.ActiveWorldFileData;
        if (profile == null || library == null || world == null || player == null || Main.gameMenu ||
            Main.netMode != ID.NetmodeID.SinglePlayer || Main.LocalPlayer is not { active: true, dead: false } ||
            (library.Call("Current") as string) != Current?.FullName) return false;
        if (target == null && (player.Path != playerPath || !profile.Allows(Main.WorldPath, Main.PlayerPath,
            mainPath, playerPath, world.IsCloudSave || player.IsCloudSave, true, mainId, Current.FileName))) return false;
        return profile.Allows(Main.WorldPath, Main.PlayerPath, world.Path, player.Path,
            world.IsCloudSave || player.IsCloudSave, target != null, target == null ? mainId : world.UniqueId,
            (target ?? Current).FileName);
    }

    private static bool Begin(ModSubworld target)
    {
        if (Traveling || Main.gameMenu || Main.dedServ || (target != null && InSubworld)) return false;
        if (profile == null || library == null)
            return Refuse("Subworlds require a fresh test profile and SubworldLibrary 2.3.",
                "Для подмиров нужен отдельный пустой тестовый профиль и SubworldLibrary 2.3.");
        if (target != null && !registered.ContainsKey(target))
            return Refuse("Only generated subworlds are supported.", "Доступны только генерируемые подмиры.");
        if (!CanTravel(target)) return Refuse("Travel requires local test saves in single player.",
            "Переход доступен только в одиночной игре с локальными тестовыми сохранениями.");
        if (target != null) {
            var tasks = registered[target];
            tasks.Clear();
            Invoke(target, nameof(target.GenerationTasks), () => {
                var passes = target.GenerationTasks?.Where(p => p is { Enabled: true }).ToList();
                if (passes == null || passes.Count == 0) return;
                tasks.Add(new PassLegacy(target.LoadingText, (_, _) => {
                    Main.spawnTileX = Main.maxTilesX / 2;
                    Main.spawnTileY = (int)Main.worldSurface;
                    Main.dungeonX = Main.dungeonY = -1;
                }));
                tasks.AddRange(passes);
            });
            if (tasks.Count == 0) return false;
            mainId = Main.ActiveWorldFileData.UniqueId;
            mainPath = Main.ActiveWorldFileData.Path;
            playerPath = Main.ActivePlayerFileData.Path;
        }
        destination = target;
        transition = target ?? Current;
        Fade(Phase.Leaving, transition.TransitionOutSeconds);
        return duration > 0 || Switch();
    }

    private static bool Switch()
    {
        if (!CanTravel(destination) || (destination != null && (Main.ActivePlayerFileData.Path != playerPath ||
            Main.ActiveWorldFileData.Path != mainPath || Main.ActiveWorldFileData.UniqueId != mainId))) {
            Finish();
            return false;
        }
        phase = Phase.Loading;
        foreach (var world in worlds) {
            var tag = new TagCompound();
            Invoke(world, nameof(world.SaveCarriedData), () => world.SaveCarriedData(tag));
            carried[world] = tag;
        }
        bool accepted = false;
        Invoke(transition, "Travel", () => accepted = (destination == null
            ? library.Call("Exit") : library.Call("Enter", destination.FullName)) is true);
        if (!accepted) Finish();
        return accepted;
    }

    private static void Fade(Phase next, float seconds)
    {
        phase = next;
        started = Stopwatch.GetTimestamp();
        duration = float.IsFinite(seconds) ? Math.Max(0, seconds) : 0;
    }

    private static float Elapsed => duration <= 0 ? 1 : Math.Min(1, (float)Stopwatch.GetElapsedTime(started).TotalSeconds / duration);

    private static void Finish()
    {
        phase = Phase.Idle;
        destination = transition = null;
        carried.Clear();
        if (Current == null) {
            mainId = Guid.Empty;
            mainPath = playerPath = null;
        }
    }

    internal static void Reset()
    {
        Current = null;
        Finish();
        library = null;
        profile = null;
        registered.Clear();
        reported.Clear();
        worlds.Clear();
    }

    [Autoload(false)]
    private sealed class BunnyTravelSystem : ModSystem
    {
        public override void PreSaveAndQuit()
        {
            Current = null;
            Finish();
        }

        public override void PostUpdateEverything()
        {
            if (!Traveling || Main.gameMenu) return;
            if (phase == Phase.Leaving) {
                if (Elapsed >= 1) Switch();
                return;
            }
            if (phase == Phase.Loading) {
                if ((library.Call("Current") as string) != destination?.FullName) {
                    Finish();
                    return;
                }
                Current = destination;
                foreach (var (world, tag) in carried)
                    Invoke(world, nameof(world.LoadCarriedData), () => world.LoadCarriedData(tag));
                if (Current != null) Invoke(Current, nameof(Current.PostWorldReady), Current.PostWorldReady);
                Fade(Phase.Arriving, transition.TransitionInSeconds);
            }
            if (phase == Phase.Arriving && Elapsed >= 1) Finish();
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            if (!Traveling) return;
            layers.Add(new LegacyGameInterfaceLayer("BLPC: Subworld transition", () => {
                if (transition == null || Main.gameMenu) return true;
                float amount = phase == Phase.Leaving ? Elapsed : phase == Phase.Arriving ? 1 - Elapsed : 1;
                Invoke(transition, nameof(transition.DrawTransition), () => transition.DrawTransition(Main.spriteBatch, amount));
                return true;
            }, InterfaceScaleType.UI));
        }
    }
}
