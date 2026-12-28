"""Check staging of mobile assets without loading the game or executing mod code."""
from io import BytesIO
import json
from pathlib import Path
import sys
import tempfile
import unittest
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from blpc import unpack_package


class ResourceTests(unittest.TestCase):
    def stage(self, files, *, binary=True):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        package = BytesIO()
        with ZipFile(package, 'w') as archive:
            archive.writestr('pack/manifest.json', json.dumps(dict(blVersion=3, id='Demo', version='1.0')))
            archive.writestr('pack/Demo.dll' if binary else 'pack/Demo.cs', b'')
            for name, contents in files.items():
                archive.writestr('pack/Localization/' + name, contents)
        source = unpack_package(package, Path(work.name), references=[], convert=lambda source, data: None)
        return source / 'Localization'

    def test_touch_labels(self):
        labels = {
            'ru-RU/Mods.Demo.TouchButtons.hjson': 'ArmorAction: { DisplayName: "Способность брони" }',
            'en-US_Mods.Demo.TouchButtons.hjson': 'ArmorAction: { DisplayName: "Armor action" }',
        }
        for binary in (True, False):
            with self.subTest(binary=binary):
                localization = self.stage(labels, binary=binary)
                for name, value in labels.items():
                    for file in (name, name.replace('TouchButtons', 'Keybinds')):
                        self.assertEqual((localization / file).read_bytes(), value.encode('utf-8'))

    def test_keep_desktop_translation_and_other_mods(self):
        labels = {'ru-RU/Mods.Demo.TouchButtons.hjson': 'mobile',
                  'ru-RU/Mods.Other.TouchButtons.hjson': 'other',
                  'ru-RU/Mods.Demo.Keybinds.hjson': 'desktop'}
        localization = self.stage(labels)
        self.assertEqual({path.relative_to(localization).as_posix(): path.read_text('utf-8')
                          for path in localization.rglob('*.hjson')}, labels)


if __name__ == '__main__':
    unittest.main()
