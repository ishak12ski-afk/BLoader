"""Check disposable subworld paths with local .NET only. Does not load tML or any mods."""
from pathlib import Path
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from runtime import binary


CHECKS = r'''using System;
using System.IO;
using BlpcBunnyApi;

string root = args[0];
string worlds = Path.Combine(root, "Worlds"), players = Path.Combine(root, "Players");
string[] options = { "-blpc-subworld-test", "-tmlsavedirectory", root };
var id = Guid.NewGuid();
static void Check(bool result, string message) {
    if (!result) throw new InvalidOperationException(message);
}
Check(SubworldProfile.Open(options[1..], root, worlds, players) == null, "implicit activation");
Check(SubworldProfile.Open(options, root, players, worlds) == null, "redirected folders");
Check(SubworldProfile.Open(options, Path.GetTempPath(), worlds, players) == null, "wrong save root");
var profile = SubworldProfile.Open(options, root, worlds, players);
Check(profile != null, "fresh isolated profile");
Directory.CreateDirectory(worlds);
Directory.CreateDirectory(players);
string world = Path.Combine(worlds, "Demo.wld"), player = Path.Combine(players, "Demo.plr");
File.WriteAllText(world, "empty test world");
File.WriteAllText(player, "empty test player");
Check(SubworldProfile.Open(options, root, worlds, players) == null, "existing saves");
const string name = "Probe_Subworld";
string subworld = Path.Combine(worlds, id.ToString(), name + ".wld");
Check(profile.Allows(worlds, players, world, player, false, true, id, name), "local entry");
Check(profile.Allows(worlds, players, subworld, player, false, false, id, name), "nonpersistent exit");
Directory.CreateDirectory(Path.GetDirectoryName(subworld));
File.WriteAllText(subworld, "empty test subworld");
Check(profile.Allows(worlds, players, subworld, player, false, false, id, name), "persistent exit");
Check(!profile.Allows(worlds, players, subworld, player, false, false, Guid.NewGuid(), name), "foreign subworld");
Check(!profile.Allows(worlds, players, world, player, true, true, id, name), "cloud save");
Check(!profile.Allows(worlds, players, world, player, false, true, id, "../escape"), "invalid name");
Check(!profile.Allows(worlds, players, world, player, false, true, Guid.Empty, name), "invalid world ID");
Check(!profile.Allows(worlds, players, world, Path.Combine(root, "Demo.plr"), false, true, id, name), "foreign player");
Check(!profile.Allows(worlds, players, Path.Combine(root, "Demo.wld"), player, false, true, id, name), "foreign world");
Check(!profile.Allows(players, worlds, world, player, false, true, id, name), "changed folders");
Check(File.ReadAllText(world) == "empty test world" && File.ReadAllText(player) == "empty test player" &&
      File.ReadAllText(subworld) == "empty test subworld", "guard edited files");
Console.WriteLine("Subworld profile checks passed");
'''


class SubworldTests(unittest.TestCase):
    def test_disposable_profile(self):
        with tempfile.TemporaryDirectory(prefix='blpc-subworld-') as folder:
            temp = Path(folder).resolve()
            checks = temp / 'Checks.cs'
            checks.write_text(CHECKS, 'utf-8')
            program = temp / 'Checks.dll'
            binary.compile_cs(program, [ROOT / 'runtime/BunnyApi/SubworldProfile.cs', checks], [], executable=True)
            result = binary.run([binary._dotnet() / 'dotnet.exe', program, temp], temp)
            self.assertIn('Subworld profile checks passed', result)


if __name__ == '__main__':
    unittest.main()
