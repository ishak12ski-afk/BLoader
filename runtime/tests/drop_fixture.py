"""Build a mobile-only loot probe against compile-time contracts in a temporary folder."""
import json
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZIP_DEFLATED, ZipFile

from runtime.binary import compile_cs
from runtime.tests import whip_fixture


_CONDITIONS = ('DropExtraGel', 'NotDropExtraGel', 'Easymode', 'NotRemixSeedEasymode',
               'NotRemixSeedHardmode', 'RedHatSkeletron', 'SkyblockIsNotUp', 'SkyblockIsUp',
               'SkyblockIsUpNoSickle', 'EyeOfCthulhuDefeatedAndNoAltarsInWorld')

_STUB = '''using System;
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]
namespace log4net { public interface ILog { void Info(object message); } }
namespace Terraria.ModLoader {
    public abstract class Mod { public log4net.ILog Logger => throw new NotSupportedException(); }
    public abstract class ModType { public Mod Mod => throw new NotSupportedException(); }
    public abstract class ModSystem : ModType { public virtual void PostSetupRecipes() { } }
}
namespace Terraria.GameContent.ItemDropRules {
    public struct DropAttemptInfo { }
    public interface IItemDropRule { }
    public class NativeDropCondition {
        public virtual bool CanDrop(DropAttemptInfo info) => throw new NotSupportedException();
        public virtual bool CanShowItemDropInUI() => throw new NotSupportedException();
        public virtual string GetConditionDescription() => throw new NotSupportedException();
    }
    public class NativeDropRule : IItemDropRule {
        public virtual bool CanDrop(DropAttemptInfo info) => throw new NotSupportedException();
    }
    public class CommonDrop : NativeDropRule {
        public ref int itemId => throw new NotSupportedException();
        public ref int amountDroppedMinimum => throw new NotSupportedException();
        public ref int amountDroppedMaximum => throw new NotSupportedException();
        public ref int chanceDenominator => throw new NotSupportedException();
        public ref int chanceNumerator => throw new NotSupportedException();
    }
    public class CommonDropScalingWithOnlyBadLuck : CommonDrop {
        public CommonDropScalingWithOnlyBadLuck(int a, int b, int c, int d, int e) { }
        public CommonDropScalingWithOnlyBadLuck(int a, int b, int c, int d) { }
    }
    public class StatueMimicItemDropRule : NativeDropRule { }
    public class DropBasedOnExtraGel : NativeDropRule {
        public DropBasedOnExtraGel(IItemDropRule normal, IItemDropRule extra) { }
        public IItemDropRule ruleForNormal { get; set; }
        public IItemDropRule ruleForExtraGel { get; set; }
    }
    public static class ItemDropRule {
        public static IItemDropRule Gel(int d, int min, int max) => throw new NotSupportedException();
        public static IItemDropRule ScalingWithOnlyBadLuck(int id, int d, int min, int max) => throw new NotSupportedException();
    }
    public static class Conditions { @conditions }
}
'''.replace('@conditions', ' '.join('public class ' + name + ' : NativeDropCondition { }' for name in _CONDITIONS))

_PROBE = '''using System;
using Terraria.ModLoader;
using Terraria.GameContent.ItemDropRules;
namespace BunnyDropProbe;
public sealed class BunnyDropProbe : Mod { }
public sealed class CheckLoot : ModSystem {
    public override void PostSetupRecipes() {
        var conditions = new NativeDropCondition[] { @conditions };
        var context = default(DropAttemptInfo);
        foreach (var c in conditions) {
            c.CanShowItemDropInUI();
            c.GetConditionDescription();
        }
        if (conditions[0].CanDrop(context) == conditions[1].CanDrop(context) ||
            conditions[6].CanDrop(context) == conditions[7].CanDrop(context) ||
            conditions[3].CanDrop(context) && conditions[4].CanDrop(context))
            throw new InvalidOperationException("Inconsistent drop conditions");
        var gel = (DropBasedOnExtraGel)ItemDropRule.Gel(3, 2, 4);
        var extra = (CommonDrop)gel.ruleForExtraGel;
        var normal = (CommonDrop)gel.ruleForNormal;
        if (normal.itemId != 23 || normal.amountDroppedMinimum != 2 || normal.amountDroppedMaximum != 4 ||
            extra.itemId != 23 || extra.amountDroppedMinimum != 4 || extra.amountDroppedMaximum != 8 ||
            normal.chanceDenominator != 3 || extra.chanceDenominator != 3 || !gel.CanDrop(context))
            throw new InvalidOperationException("Incorrect gel rule");
        var original = new CommonDropScalingWithOnlyBadLuck(9, 5, 2, 4, 3);
        var single = new CommonDropScalingWithOnlyBadLuck(9, 5, 2, 4);
        var scaling = (CommonDropScalingWithOnlyBadLuck)ItemDropRule.ScalingWithOnlyBadLuck(9, 5, 2, 4);
        var branch = new DropBasedOnExtraGel(original, single);
        branch.ruleForNormal = scaling;
        if (!original.CanDrop(context) || original.chanceNumerator != 3 || single.chanceNumerator != 1 ||
            scaling.chanceDenominator != 5 || branch.ruleForNormal != scaling ||
            new StatueMimicItemDropRule().CanDrop(context))
            throw new InvalidOperationException("Incorrect chance or statue rule");
        WhipCheck.Run();
        Mod.Logger.Info("Bunny whip API passed");
        Mod.Logger.Info("Bunny drop API passed");
    }
}
'''.replace('@conditions', ', '.join('new Conditions.' + name + '()' for name in _CONDITIONS))


def make_package(folder: Path) -> Path:
    folder.mkdir(parents=True, exist_ok=True)
    path = folder / 'BunnyDropProbe.bl'
    manifest = dict(blVersion=3, id=path.stem, version='1.0', uid='c40fe749-2764-4c65-b81b-c242ffd3436d')
    with TemporaryDirectory(prefix='blpc-drop-') as tmp:
        stub = Path(tmp).resolve() / 'BunnyLoader.cs'
        probe = stub.with_name(path.stem + '.cs')
        stub.write_text(_STUB, encoding='utf-8')
        probe.write_text(_PROBE, encoding='utf-8')
        whip_stub = stub.with_name('WhipStub.cs')
        whip_probe = stub.with_name('WhipProbe.cs')
        whip_stub.write_text(whip_fixture.STUB, encoding='utf-8')
        whip_probe.write_text(whip_fixture.PROBE, encoding='utf-8')
        compile_cs(stub.with_suffix('.dll'), [stub, whip_stub], [])
        compile_cs(probe.with_suffix('.dll'), [probe, whip_probe], [stub.with_suffix('.dll')])
        with ZipFile(path, 'x', compression=ZIP_DEFLATED) as archive:
            archive.writestr('manifest.json', json.dumps(manifest))
            archive.write(probe.with_suffix('.dll'), path.stem + '.dll')
    return path
