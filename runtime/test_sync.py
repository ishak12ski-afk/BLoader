"""Run with python -I -B runtime/test_sync.py. Uses a temporary BLPC installation."""
from contextlib import redirect_stdout
from io import StringIO
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch
from zipfile import ZipFile

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from runtime import sync, packages


class SyncTests(unittest.TestCase):
    uid = 'b297609d-8f94-4871-b577-8cf64be61d9b'

    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.install = self.root / 'tML'
        self.inbox = self.root / 'mods'
        self.profile = self.root / 'BLPC-Profile'
        self.mods = self.profile / 'Mods'
        self.cache = self.profile / 'last-sync.json'
        self.inbox.mkdir()
        for file in ('tML/tModLoader.dll', 'blpc.py', 'example_basic.py', 'example/Starter.cs',
                     'ModSources/BlpcBunnyApi/BUNNY-LOADER-NOTICE.md', 'runtime/legacy.py', 'runtime/Menu/build.txt', 'runtime/Menu/Menu.cs'):
            path = self.root / file
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(file, encoding='utf-8')
        self.enterContext(patch.object(sync, 'ROOT', self.root))
        self.enterContext(patch.object(sync, 'build_mod', self.build))
        self.scanner = self.enterContext(patch.object(sync, 'Scanner'))
        self.run_process = self.enterContext(patch.object(subprocess, 'run'))
        self.builds = []
        self.failed_builds = set()

    def package(self, name, version='1.0', suffix='.bl', **fields):
        path = self.inbox / (name + suffix)
        manifest = dict(id=name, version=version, blVersion=3, **fields)
        with ZipFile(path, 'w') as archive:
            archive.writestr('manifest.json', json.dumps(manifest))
            archive.writestr(name + '.cs', f'namespace {name} {{ }}')
        return path

    def build(self, install, source, profile, capture):
        self.builds.append(source.name)
        if source.name in self.failed_builds:
            raise subprocess.CalledProcessError(1, 'compiler', output=b'error CS0001: fake error')
        target = profile / 'Mods' / (source.name + '.tmod')
        target.write_bytes((source / 'build.txt').read_bytes())
        return target

    def launch(self, expected_builds, enabled, code=0, scan=False):
        self.builds.clear()
        self.scanner.reset_mock()
        args = ['sync.py', str(self.install)] + (['--scan'] if scan else [])
        with patch.object(sys, 'argv', args), redirect_stdout(StringIO()) as log:
            result = sync.main()
        self.run_process.assert_not_called()
        if not scan:
            self.scanner.assert_not_called()
        self.assertEqual(result, code, log.getvalue())
        self.assertEqual(self.builds, expected_builds, log.getvalue())
        self.assertEqual(json.loads((self.mods / 'enabled.json').read_text('utf-8')),
                         ['BlpcMenu', *enabled])
        self.assertEqual(self.cache.exists(), code == 0)
        return log.getvalue()

    def test_relaunch_skips_archives_hashes_and_scanner(self):
        package = self.package('Demo')
        self.launch(['BlpcMenu', 'Demo'], ['Demo'])
        with (patch.object(packages, 'ZipFile') as archive, patch.object(sync, 'digest') as digest,
              patch.object(packages, 'digest') as package_digest):
            self.launch([], ['Demo'])
            archive.assert_not_called()
            digest.assert_not_called()
            package_digest.assert_not_called()
        self.launch([], ['Demo'], scan=True)
        self.scanner.return_value.assert_any_call(package)

    def test_add_update_remove(self):
        self.launch(['BlpcMenu'], [])
        path = self.package('Demo', suffix='.bmod')
        self.launch(['Demo'], ['Demo'])
        self.package('Demo', version='1.12', suffix='.bmod')
        self.launch(['Demo'], ['Demo'])
        target = self.mods / 'Demo.tmod'
        self.assertIn('version = 1.12', target.read_text('utf-8'))
        extra = self.mods / 'Unrelated.tmod'
        extra.write_bytes(b'untouched')
        path.unlink()
        self.launch([], [])
        self.assertFalse(target.exists())
        self.assertEqual(extra.read_bytes(), b'untouched')

    def test_uid_disable_and_enable(self):
        package = self.package('Demo', uid=self.uid)
        self.launch(['BlpcMenu', 'Demo'], ['Demo'])
        disabled = self.inbox / 'disabled.json'
        disabled.write_text(json.dumps([self.uid.upper()]), encoding='utf-8')
        self.launch([], [])
        self.assertTrue(package.is_file())
        disabled.unlink()
        self.launch(['Demo'], ['Demo'])

    def test_dependency_order_and_rebuild(self):
        self.package('Addon', dependencies=['Pack'])
        self.package('Pack', dependencies=[self.uid])
        self.package('Shared', uid=self.uid)
        order = ['Shared', 'Pack', 'Addon']
        self.launch(['BlpcMenu', *order], order)
        self.assertIn('modReferences = Shared', (self.mods / 'Pack.tmod').read_text('utf-8'))
        self.package('Shared', version='1.0.1', uid=self.uid)
        self.launch(order, order)

    def test_missing_dependency_retries_until_available(self):
        self.package('Addon', dependencies=['Library'])
        self.launch(['BlpcMenu'], [], code=2)
        self.launch([], [], code=2)
        self.package('Library')
        self.launch(['Library', 'Addon'], ['Library', 'Addon'])

    def test_unsupported_script_explains_why_it_was_skipped(self):
        with ZipFile(self.inbox / 'Unknown.bl', 'w') as archive:
            archive.writestr('manifest.json', json.dumps(dict(id='Unknown', blVersion=2, version='1.0')))
            archive.writestr('content/main.js', '// no desktop adapter')
        log = self.launch(['BlpcMenu'], [], code=2)
        message = 'BLPC has no desktop adapter for this Bunny Loader 2 JavaScript mod yet.'
        self.assertIn(message, log)
        self.assertIn(message, (self.profile / 'blpc.log').read_text('utf-8'))

    def test_compiler_failure_does_not_cache_partial_success(self):
        self.package('Broken')
        self.package('Dependent', dependencies=['Broken'])
        self.package('Working')
        self.failed_builds.add('Broken')
        log = self.launch(['BlpcMenu', 'Broken', 'Working'], ['Working'], code=2)
        self.assertIn('error CS0001', log)
        self.launch(['Broken'], ['Working'], code=2)
        self.failed_builds.clear()
        self.launch(['Broken', 'Dependent'], ['Broken', 'Dependent', 'Working'])
        self.launch([], ['Broken', 'Dependent', 'Working'])

    def test_missing_output_invalidates_cache(self):
        self.package('Demo')
        self.launch(['BlpcMenu', 'Demo'], ['Demo'])
        (self.mods / 'Demo.tmod').unlink()
        self.launch(['Demo'], ['Demo'])
        (self.mods / 'enabled.json').write_text('[]', encoding='utf-8')
        self.launch([], ['Demo'])


if __name__ == '__main__':
    unittest.main(verbosity=2)
