"""Offline SDK discovery tests. The source adapter test runs the actual compilers."""
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from runtime import binary


class DotnetTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.enterContext(patch.object(binary, '_dotnet', return_value=self.root))
        (self.root / 'dotnet.exe').touch()

    def sdk(self, version, runtime, minimum):
        major = version.split('.')[0]
        sdk = self.root / 'sdk' / version
        roslyn = sdk / 'Roslyn/bincore'
        roslyn.mkdir(parents=True)
        for name in ('csc.dll', 'Microsoft.CodeAnalysis.dll', 'Microsoft.CodeAnalysis.CSharp.dll'):
            (roslyn / name).touch()
        config = {'runtimeOptions': {'framework': {'version': minimum}}}
        (roslyn / 'csc.runtimeconfig.json').write_text(json.dumps(config), encoding='utf-8')
        refs = self.root / 'packs/Microsoft.NETCore.App.Ref' / runtime / 'ref' / f'net{major}.0'
        refs.mkdir(parents=True, exist_ok=True)
        for name in ('System.Runtime.dll', 'netstandard.dll'):
            (refs / name).touch()
        host = self.root / 'shared/Microsoft.NETCore.App' / runtime
        host.mkdir(parents=True, exist_ok=True)
        (host / 'System.Private.CoreLib.dll').touch()
        return sdk

    def test_stable_order_and_incomplete_installations(self):
        old = self.sdk('8.0.411', '8.0.31', '8.0.17')
        middle = self.sdk('9.0.100', '9.0.10', '9.0.1')
        new = self.sdk('10.0.401', '10.0.12', '10.0.12')
        self.sdk('11.0.100-preview.1', '11.0.1', '11.0.1')
        self.assertEqual(binary.select_sdk(), new)
        (new / 'Roslyn/bincore/csc.dll').unlink()
        self.assertEqual(binary.select_sdk(), middle)
        (middle / 'Roslyn/bincore/csc.runtimeconfig.json').write_text('{}')
        self.assertEqual(binary.select_sdk(), old)
        with self.assertRaisesRegex(ValueError, 'SDK 10'):
            binary.select_sdk(10)

    def test_older_patch_cannot_run_newer_compiler(self):
        self.sdk('10.0.401', '10.0.9', '10.0.12')
        with self.assertRaisesRegex(ValueError, 'No complete'):
            binary.select_sdk()

    def test_game_fallback_uses_only_managed_dlls(self):
        self.sdk('10.0.401', '10.0.12', '10.0.12')
        install = self.root / 'tModLoader'
        rt = install / 'dotnet/shared/Microsoft.NETCore.App/8.0.0'
        rt.mkdir(parents=True)
        managed = {'System.Runtime.dll', 'netstandard.dll', 'System.Private.CoreLib.dll'}
        for name in managed | {'coreclr.dll'}:
            (rt / name).touch()
        package = {'runtime': {name: {} for name in managed}, 'native': {'coreclr.dll': {}}}
        deps = {'runtimeTarget': {'name': 'win-x64'}, 'targets': {'win-x64': {'core': package}}}
        (rt / 'Microsoft.NETCore.App.deps.json').write_text(json.dumps(deps))
        self.assertEqual({p.name for p in binary.framework_refs(8, install)}, managed)
        (rt / 'System.Runtime.dll').unlink()
        with self.assertRaisesRegex(ValueError, 'Missing .NET 8'):
            binary.framework_refs(8, install)


if __name__ == '__main__':
    unittest.main(verbosity=2)
