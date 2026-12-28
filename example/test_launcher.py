"""Check the built launcher using temporary copies. No game process is started."""
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[1]


class LauncherChecks(unittest.TestCase):
    def test_profile_integrity(self):
        with tempfile.TemporaryDirectory(dir=ROOT, prefix='blpc-test-') as temp:
            base = Path(temp).resolve()
            self.assertEqual(base.parent, ROOT)
            exe = base / 'BLPC-Example.exe'
            shutil.copyfile(ROOT / exe.name, exe)
            mods = base / 'ExampleMod-PC' / 'Mods'
            mods.mkdir(parents=True)
            enabled = mods / 'enabled.json'
            mod = mods / 'BLPCExample.tmod'
            for file in (enabled, mod):
                shutil.copyfile(ROOT / 'ExampleMod-PC' / 'Mods' / file.name, file)

            def status():
                return subprocess.run([str(exe), '--check'], cwd=base, timeout=10).returncode

            self.assertEqual(status(), 0)
            enabled.write_text('["BLPCExample", "OtherMod"]', encoding='utf-8')
            self.assertEqual(status(), 1)
            enabled.write_text('["BLPCExample"]', encoding='utf-8')
            self.assertEqual(status(), 0)
            mod.write_bytes(b'invalid mod')
            self.assertEqual(status(), 1)
            mod.unlink()
            self.assertEqual(status(), 1)


if __name__ == '__main__':
    unittest.main(verbosity=2)
