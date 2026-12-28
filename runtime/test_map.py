"""Check map entry labels and Split texture cleanup in a disposable tML server process."""
import argparse
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from blpc import build_mod
from example.check_load import check_server
from runtime.check_load import stage
from runtime.sync import atomic_json, compiler_message


def run(install, profile):
    with tempfile.TemporaryDirectory(prefix='blpc-map-') as tmp:
        temp = Path(tmp).resolve()
        names = stage(profile, temp, [])
        source = temp / 'source/BlpcMapCheck'
        source.mkdir(parents=True)
        shutil.copyfile(ROOT / 'runtime/tests/MapCheck.cs', source / 'MapCheck.cs')
        (source / 'build.txt').write_text('''displayName = BLPC map and texture check
version = 1.0
modReferences = BlpcBunnyApi, Split
''', 'utf-8')
        build_mod(install, source, temp, capture=True)
        names.append(source.name)
        atomic_json(temp / 'Mods/enabled.json', names)
        return check_server(install, temp, names, ['BLPC map and texture checks passed'], timeout=180)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('install', type=Path)
    parser.add_argument('--profile', type=Path, default=ROOT / 'BLPC-Profile')
    args = parser.parse_args()
    try:
        sys.exit(run(args.install.resolve(), args.profile.resolve()))
    except subprocess.CalledProcessError as error:
        parser.exit(1, compiler_message(error) + chr(10))
