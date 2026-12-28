"""Build and load the Bunny source and binary probes together in a fresh tML profile.

Run on Windows with python.exe -I -B -X utf8 runtime/test_api.py <tML folder> [--examples | --preview].
"""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from example.check_load import check_server
from example_basic import PACKAGE_SHA256 as EXAMPLE_SHA256
from runtime import binary, split, sync
from runtime.tests import drop_fixture, mobile_fixture, source_fixture


def stage_examples(inbox):
    # Keep unrelated mods out of the server process. The same Split archive
    # supplies either the converted DLL or the legacy preview assets.
    for name, expected in (('ExampleMod.bl', EXAMPLE_SHA256), ('Split.bl', split.PACKAGE_SHA256)):
        archive = ROOT / 'mods' / name
        if not archive.is_file() or archive.is_symlink():
            raise ValueError(f'Expected a local archive at {archive}')
        staged = inbox / name
        try:
            staged.hardlink_to(archive)  # sync only reads packages
        except OSError:
            shutil.copyfile(archive, staged)  # temporary folder on another volume
        if sync.digest(staged) != expected:
            raise ValueError(f'{name} does not match the expected test archive.')


def stage_movement(inbox):
    """Package the upstream C# fixtures without their mobile build outputs."""
    names = []
    for case in ('cscollide', 'csjump', 'csplayerhurt', 'csplayerupdate', 'csprojectile'):
        folder = ROOT / 'upstream-bunny-loader/tools/tests' / case
        manifest = json.loads((folder / 'manifest.json').read_text('utf-8-sig'))
        names.append(manifest['id'])
        with ZipFile(inbox / (case + '.bl'), 'w') as archive:
            for file in sorted(folder.rglob('*')):
                rel = file.relative_to(folder)
                if not file.is_file() or {'bin', 'obj'} & set(rel.parts):
                    continue
                if file.suffix in ('.cs', '.png', '.json', '.hjson'):
                    archive.write(file, rel.relative_to('src') if rel.parts[0] == 'src' else rel)
    return names


def run(install, temp, examples, preview=False, movement=False):
    inbox = temp / 'inbox'
    profile = temp / 'profile'
    inbox.mkdir()
    names = ['BlpcMenu', binary.API, 'BunnySourceProbe', 'BunnyBinaryProbe', 'BunnyDropProbe']
    markers = ['Bunny source API passed', 'Bunny binary API passed', 'Bunny drop API passed']
    if movement:
        names.extend(stage_movement(inbox))
    if examples or preview:
        stage_examples(inbox)
        names.extend(['BLPCExample', 'Split'])
    # check_server also verifies the Basic recipes and starter items. Require
    # distinct markers so a preview build cannot pass the full DLL test.
    if examples:
        markers.extend(['build 041b152', 'Split DLL checks passed: 8 bosses,'])
    elif preview:
        markers.extend([
            'Stranded Ship: both 131x91 maps ready.',
            'Split bosses: TheSpirit, OneShot',
            'Split starter: ShadowLocket, SnowBeacon, AmplifierItem, FrostbiteWood, MoonDust, GlacialZircon, DiscourteosNewMoon, Klobbe',
            'Missing Split textures: []',
        ])
    source_fixture.make_package(inbox, full_split=examples)
    mobile_fixture.make_package(inbox)
    drop_fixture.make_package(inbox)

    failures = []

    def report(line, skipped=False):
        print(line, flush=True)
        if skipped:
            failures.append(line)

    sync.sync(install, profile, inbox, scanner=None, report=report, split_preview=preview)
    if failures:
        raise RuntimeError('Import skipped one or more test packages.')
    mods = profile / 'Mods'
    enabled = json.loads((mods / 'enabled.json').read_text('utf-8-sig'))
    if not isinstance(enabled, list) or sorted(enabled) != sorted(names):
        raise RuntimeError(f'Expected {names}, got {enabled!r}')
    for name in names:
        package = mods / (name + '.tmod')
        if not package.is_file() or package.stat().st_size == 0:
            raise RuntimeError(f'Missing or empty package: {package}')
    print('Testing together:', ', '.join(names), flush=True)
    return check_server(install, profile, names, markers)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('install', type=Path, help='Folder containing tModLoader.dll')
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument('--examples', action='store_true', help='Require ExampleMod Basic and the converted Split DLL')
    modes.add_argument('--preview', action='store_true', help='Expect the legacy Split preview and ExampleMod Basic')
    parser.add_argument('--movement', action='store_true', help='Load five upstream movement and combat mods')
    args = parser.parse_args()
    try:
        install = args.install.resolve()
        if not (install / 'tModLoader.dll').is_file():
            raise ValueError(f'No tModLoader.dll in {install}')
        with tempfile.TemporaryDirectory(prefix='blpc-api-') as folder:
            return run(install, Path(folder).resolve(), args.examples, args.preview, args.movement)
    except subprocess.CalledProcessError as error:
        parser.exit(1, f'BLPC build: {sync.compiler_message(error)}\n')
    except (OSError, ValueError, RuntimeError, subprocess.TimeoutExpired) as error:
        parser.exit(1, f'BLPC API test: {error}\n')


if __name__ == '__main__':
    sys.exit(main())
