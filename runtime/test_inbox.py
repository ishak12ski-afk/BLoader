"""Run with python -I -B runtime/test_inbox.py."""
from pathlib import Path
import json
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from runtime import inbox
from runtime.packages import Package, digest


class PendingImportTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory())) / 'ModSources' / 'BlpcBunnyApi'
        (self.root / 'Tools').mkdir(parents=True)
        self.mods = self.root / 'Mods'
        self.mods.mkdir()
        self.dest = self.mods / 'Split.tmod'
        self.dest.write_bytes(b'old mod')
        self.built = self.root / 'built.tmod'
        self.built.write_bytes(b'new compiled mod')
        self.old_sha = digest(self.dest)
        self.key = 'build-key'
        self.package_sha = 'source-sha'

    def test_release_filename_requires_compatible_internal_id(self):
        path = self.mods / 'BLoader.tmod'
        header = b'TMOD\x031.0' + bytes(280)
        path.write_bytes(header + b'\x07BLoader')
        with self.assertRaisesRegex(ValueError, 'Install BLoader'):
            inbox.find_api(self.mods)
        path.write_bytes(header + b'\x0cBlpcBunnyApi')
        self.assertEqual(inbox.find_api(self.mods), path)
        canonical = self.mods / 'BlpcBunnyApi.tmod'
        canonical.write_bytes(b'local build')
        self.assertEqual(inbox.find_api(self.mods), canonical)

    def test_locked_destination_keeps_candidate_for_retry(self):
        candidate, metadata = inbox.save_pending(
            self.root, 'Split', self.built, self.key, self.package_sha, self.old_sha)
        original_replace = Path.replace

        def fail_for_candidate(path, target):
            if path == candidate:
                raise PermissionError('simulated open game lock')
            return original_replace(path, target)

        with patch.object(Path, 'replace', fail_for_candidate):
            with self.assertRaises(PermissionError):
                inbox.install_candidate(candidate, self.dest, self.old_sha)

        self.assertEqual(self.dest.read_bytes(), b'old mod')
        self.assertEqual(candidate.read_bytes(), b'new compiled mod')
        pending = inbox.load_pending(
            self.root, 'Split', self.key, self.package_sha, self.dest)
        self.assertEqual(pending['candidate'], candidate)

        inbox.install_candidate(pending['candidate'], self.dest, self.old_sha)
        self.assertEqual(self.dest.read_bytes(), b'new compiled mod')
        self.assertFalse(candidate.exists())
        self.assertTrue(metadata.exists())

    def test_stale_candidate_is_discarded(self):
        candidate, metadata = inbox.save_pending(
            self.root, 'Split', self.built, self.key, self.package_sha, self.old_sha)
        pending = inbox.load_pending(
            self.root, 'Split', 'changed-key', self.package_sha, self.dest)
        self.assertIsNone(pending)
        self.assertFalse(candidate.exists())
        self.assertFalse(metadata.exists())
        self.assertEqual(self.dest.read_bytes(), b'old mod')

    def test_already_replaced_candidate_is_recognized_after_restart(self):
        candidate, _ = inbox.save_pending(
            self.root, 'Split', self.built, self.key, self.package_sha, self.old_sha)
        inbox.install_candidate(candidate, self.dest, self.old_sha)
        pending = inbox.load_pending(
            self.root, 'Split', self.key, self.package_sha, self.dest)
        self.assertIsNone(pending['candidate'])
        self.assertEqual(pending['sha'], digest(self.dest))

    def test_importer_retries_saved_build_without_recompiling(self):
        project = self.root / 'project'
        tools = project / 'Tools'
        tools.mkdir(parents=True)
        inbox_dir = project / 'mods'
        inbox_dir.mkdir()
        install = self.root / 'tModLoader'
        install.mkdir()
        (install / 'tModLoader.dll').write_bytes(b'game assembly')
        (self.mods / (inbox.binary.API + '.tmod')).write_bytes(b'api mod')
        package_path = inbox_dir / 'Split.bl'
        package_path.write_bytes(b'fake package input')
        package = Package(package_path, {'id': 'Split', 'blVersion': 2}, '', digest(package_path))
        state = project / 'import-state.json'
        state.write_text(json.dumps({'Split': {'key': 'previous', 'sha': self.old_sha}}), encoding='utf-8')
        source = self.root / 'source'
        source.mkdir()
        builds = []

        def fake_build(_install, _source, profile, capture):
            builds.append('Split')
            result = profile / 'Mods' / 'Split.tmod'
            result.write_bytes(b'new compiled mod')
            return result

        def fake_unpack(_package, _work, references, convert):
            return source

        candidate, _ = inbox.pending_paths(project, 'Split')
        original_replace = Path.replace

        def fail_first_install(path, target):
            if path == candidate and target == self.dest:
                raise PermissionError('simulated open game lock')
            return original_replace(path, target)

        messages = []
        with (patch.object(inbox, 'TOOLS', tools),
              patch.object(inbox, 'discover_packages', return_value=[package]),
              patch.object(inbox, 'unpack_package', side_effect=fake_unpack),
              patch.object(inbox, 'build_mod', side_effect=fake_build),
              patch.object(Path, 'replace', fail_first_install)):
            inbox.run(install, project, self.mods, lambda message, error=False: messages.append((message, error)))

        self.assertEqual(self.dest.read_bytes(), b'old mod')
        self.assertEqual(builds, ['Split'])
        self.assertTrue(candidate.is_file())
        self.assertTrue(any(error and 'Candidate retained' in message for message, error in messages))

        with (patch.object(inbox, 'TOOLS', tools),
              patch.object(inbox, 'discover_packages', return_value=[package]),
              patch.object(inbox, 'unpack_package', side_effect=fake_unpack),
              patch.object(inbox, 'build_mod', side_effect=fake_build)):
            inbox.run(install, project, self.mods, lambda message, error=False: messages.append((message, error)))

        self.assertEqual(self.dest.read_bytes(), b'new compiled mod')
        self.assertEqual(builds, ['Split'])
        self.assertFalse(candidate.exists())
        self.assertFalse(inbox.pending_paths(project, 'Split')[1].exists())


if __name__ == '__main__':
    unittest.main(verbosity=2)
