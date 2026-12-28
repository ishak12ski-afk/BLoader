// Managed counterparts for Bunny's 1.4.5 loot wrappers. See BUNNY-LOADER-NOTICE.md.
using System;
using System.Collections.Generic;
using System.IO;
using BunnyLoader.Interop;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Terraria.GameContent.ItemDropRules;

// A mod may wrap a managed tML rule using a Bunny handle. Keep its actual
// chain list, so edits are visible to the normal tML drop resolver.
public class NativeDropRule : IItemDropRule
{
    private readonly IItemDropRule target;
    protected internal NativeDropRule(nint pointer, Type nativeType)
    {
        target = DesktopIdentity.Resolve<IItemDropRule>(pointer) ?? throw new ArgumentNullException(nameof(pointer));
        ChainedRules = target.ChainedRules;
    }
    private protected NativeDropRule() => ChainedRules = new();
    public List<IItemDropRuleChainAttempt> ChainedRules { get; }
    public virtual bool CanDrop(DropAttemptInfo info) => target.CanDrop(info);
    public virtual ItemDropAttemptResult TryDroppingItem(DropAttemptInfo info) => target.TryDroppingItem(info);
    public virtual void ReportDroprates(List<DropRateInfo> drops, DropRateInfoChainFeed ratesInfo) =>
        target.ReportDroprates(drops, ratesInfo);
}

public class NativeDropCondition : IItemDropRuleCondition
{
    private readonly IItemDropRuleCondition target;
    private readonly Func<bool> visible;
    protected internal NativeDropCondition(nint pointer, Type nativeType) =>
        target = DesktopIdentity.Resolve<IItemDropRuleCondition>(pointer) ?? throw new ArgumentNullException(nameof(pointer));
    private protected NativeDropCondition(Func<bool> visible) => this.visible = visible;
    public virtual bool CanDrop(DropAttemptInfo info) => target?.CanDrop(info) ?? visible();
    public virtual bool CanShowItemDropInUI() => target?.CanShowItemDropInUI() ?? visible();
    public virtual string GetConditionDescription() => target?.GetConditionDescription() ?? "";
}

public class CommonDropScalingWithOnlyBadLuck : CommonDrop
{
    public CommonDropScalingWithOnlyBadLuck(int itemId, int chanceDenominator, int amountDroppedMinimum = 1,
        int amountDroppedMaximum = 1, int chanceNumerator = 1)
        : base(itemId, chanceDenominator, amountDroppedMinimum, amountDroppedMaximum, chanceNumerator) { }
    public CommonDropScalingWithOnlyBadLuck(int itemId, int chanceDenominator, int amountDroppedMinimum,
        int amountDroppedMaximum) : this(itemId, chanceDenominator, amountDroppedMinimum, amountDroppedMaximum, 1) { }

    public override ItemDropAttemptResult TryDroppingItem(DropAttemptInfo info)
    {
        var random = Main.rand;
        float luck = info.player?.luck ?? 0;
        // Use the 1.4.5 RollOnlyBadLuck distribution. The 1.4.4 RollLuck
        // implementation also applies positive luck and has different bounds.
        int range = luck < 0 && random.NextFloat() < -luck
            ? random.Next(chanceDenominator / 2, chanceDenominator) : chanceDenominator;
        if (random.Next(range) >= chanceNumerator)
            return new() { State = ItemDropAttemptResultState.FailedRandomRoll };
        int quantity = info.rng.Next(amountDroppedMinimum, amountDroppedMaximum + 1);
        CommonCode.DropItem(info, itemId, quantity, false);
        return new() { State = ItemDropAttemptResultState.Success };
    }
}

public class StatueMimicItemDropRule : NativeDropRule
{
    private static int Statue(DropAttemptInfo info)
    {
        if (info.npc?.ai is not { Length: > 1 } ai || !(ai[1] > 0 && ai[1] < ItemID.Count)) return 0;
        return TileLoader.GetItemDropFromTypeAndStyle(TileID.Statues, (int)ai[1]);
    }
    public override bool CanDrop(DropAttemptInfo info) => Statue(info) > 0;
    public override ItemDropAttemptResult TryDroppingItem(DropAttemptInfo info)
    {
        int item = Statue(info);
        if (item <= 0) return new() { State = ItemDropAttemptResultState.DoesntFillConditions };
        CommonCode.DropItem(info, item, 1, false);
        return new() { State = ItemDropAttemptResultState.Success };
    }
    public override void ReportDroprates(List<DropRateInfo> drops, DropRateInfoChainFeed ratesInfo) =>
        Chains.ReportDroprates(ChainedRules, 1f, drops, ratesInfo);
}

public class DropBasedOnExtraGel : NativeDropRule, INestedItemDropRule
{
    public IItemDropRule ruleForNormal { get; set; }
    public IItemDropRule ruleForExtraGel { get; set; }
    public DropBasedOnExtraGel(IItemDropRule ruleForNormal, IItemDropRule ruleForExtraGel)
    {
        this.ruleForNormal = ruleForNormal;
        this.ruleForExtraGel = ruleForExtraGel;
    }
    private IItemDropRule Selected => DesktopDropConditions.ExtraGel ? ruleForExtraGel : ruleForNormal;
    public override bool CanDrop(DropAttemptInfo info) => Selected.CanDrop(info);
    // tML calls the nested overload so the selected rule's own chains still run.
    public override ItemDropAttemptResult TryDroppingItem(DropAttemptInfo info) =>
        new() { State = ItemDropAttemptResultState.DidNotRunCode };
    public ItemDropAttemptResult TryDroppingItem(DropAttemptInfo info, ItemDropRuleResolveAction resolveAction) =>
        resolveAction(Selected, info);
    public override void ReportDroprates(List<DropRateInfo> drops, DropRateInfoChainFeed ratesInfo)
    {
        var extra = ratesInfo.With(1f);
        extra.AddCondition(new DesktopDropConditions.DropExtraGel());
        ruleForExtraGel.ReportDroprates(drops, extra);
        var normal = ratesInfo.With(1f);
        normal.AddCondition(new DesktopDropConditions.NotDropExtraGel());
        ruleForNormal.ReportDroprates(drops, normal);
        Chains.ReportDroprates(ChainedRules, 1f, drops, ratesInfo);
    }
}

public static class DesktopDropFactories
{
    public static IItemDropRule Gel(int chanceDenominator = 1, int minimumDropped = 1, int maximumDropped = 1) =>
        new DropBasedOnExtraGel(ItemDropRule.Common(ItemID.Gel, chanceDenominator, minimumDropped, maximumDropped),
            ItemDropRule.Common(ItemID.Gel, chanceDenominator, 2 * minimumDropped, 2 * maximumDropped));
    public static IItemDropRule ScalingWithOnlyBadLuck(int itemId, int chanceDenominator = 1,
        int minimumDropped = 1, int maximumDropped = 1) =>
        new CommonDropScalingWithOnlyBadLuck(itemId, chanceDenominator, minimumDropped, maximumDropped);
}

public static class DesktopDropConditions
{
    internal static bool ExtraGel => Main.tenthAnniversaryWorld && Main.drunkWorld && !Main.remixWorld && !Main.notTheBeesWorld;
    public class DropExtraGel : NativeDropCondition { public DropExtraGel() : base(() => ExtraGel) { } }
    public class NotDropExtraGel : NativeDropCondition { public NotDropExtraGel() : base(() => !ExtraGel) { } }
    public class Easymode : NativeDropCondition { public Easymode() : base(() => !Main.hardMode) { } }
    public class NotRemixSeedEasymode : NativeDropCondition
    {
        public NotRemixSeedEasymode() : base(() => !Main.remixWorld && !Main.hardMode) { }
    }
    public class NotRemixSeedHardmode : NativeDropCondition
    {
        public NotRemixSeedHardmode() : base(() => !Main.remixWorld && Main.hardMode) { }
    }
    public class RedHatSkeletron : NativeDropCondition
    {
        public RedHatSkeletron() : base(() => Main.masterMode && Main.getGoodWorld) { }
        public override bool CanDrop(DropAttemptInfo info) => info.npc?.type switch {
            NPCID.SkeletronHead or NPCID.WaterSphere => info.npc.ai[3] == 1f,
            NPCID.SkeletronHand or NPCID.DarkCaster => info.npc.localAI[3] == 1f,
            _ => false
        };
        public override string GetConditionDescription()
        {
            const string key = "Bestiary_ItemDropConditions.RedHatSkeletron";
            if (Language.Exists(key)) return Language.GetTextValue(key);
            return Language.ActiveCulture.Name == "ru-RU" ? "Скелетрон в красной шляпе" : "Red Hat Skeletron";
        }
    }
    public class EyeOfCthulhuDefeatedAndNoAltarsInWorld : NativeDropCondition
    {
        public EyeOfCthulhuDefeatedAndNoAltarsInWorld() : base(() => false) => DropWorld.Requested = true;
        public override bool CanDrop(DropAttemptInfo info) => NPC.downedBoss1 && DropWorld.NoAltars;
    }
    public class SkyblockIsUp : NativeDropCondition
    {
        public SkyblockIsUp() : base(() => DropWorld.LowTiles) => DropWorld.Requested = true;
    }
    public class SkyblockIsNotUp : NativeDropCondition
    {
        public SkyblockIsNotUp() : base(() => !DropWorld.LowTiles) => DropWorld.Requested = true;
    }
    public class SkyblockIsUpNoSickle : NativeDropCondition
    {
        public SkyblockIsUpNoSickle() : base(() => false) => DropWorld.Requested = true;
        public override bool CanDrop(DropAttemptInfo info) => DropWorld.LowTiles && info.player != null &&
            !info.player.HasItemInInventoryOrOpenVoidBag(ItemID.Sickle);
    }
}

// tML 1.4.4 has no Skyblock seed flag. Infer Skyblock maps by the 1.4.5
// occupancy cutoff, checking altars in the same pass. No work is done for mods
// that never request these rules. Only the server reads tiles in multiplayer.
internal sealed class DropWorld : ModSystem
{
    internal static bool Requested, NoAltars, LowTiles;
    private int column = 40, active;
    private bool foundAltar;
    private void ResetScan() { column = 40; active = 0; foundAltar = false; }
    public override void ClearWorld() { ResetScan(); NoAltars = LowTiles = false; }
    public override void OnWorldUnload() => ClearWorld();
    public override void PostWorldLoad()
    {
        if (Requested && Main.netMode != NetmodeID.MultiplayerClient) Scan(Main.maxTilesX);
    }
    public override void PostUpdateWorld()
    {
        if (Requested && Main.netMode != NetmodeID.MultiplayerClient) Scan(1);
    }
    private void Scan(int count)
    {
        if (Main.maxTilesX <= 80 || Main.maxTilesY <= 80) return;
        int stop = Math.Min(Main.maxTilesX - 40, column + count);
        for (; column < stop; column++) {
            for (int y = 40; y < Main.maxTilesY - 40; y++) {
                var tile = Main.tile[column, y];
                if (!tile.HasTile) continue;
                active++;
                if (tile.TileType == TileID.DemonAltar) foundAltar = true;
            }
        }
        if (column < Main.maxTilesX - 40) return;
        LowTiles = active < 0.1f * Main.maxTilesX * Main.maxTilesY;
        NoAltars = !foundAltar;
        ResetScan();
    }
    public override void NetSend(BinaryWriter writer) { writer.Write(NoAltars); writer.Write(LowTiles); }
    public override void NetReceive(BinaryReader reader) { NoAltars = reader.ReadBoolean(); LowTiles = reader.ReadBoolean(); }
}
