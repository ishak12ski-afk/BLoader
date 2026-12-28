"""Test all enabled BLPC mods together, or a subset of IDs including their dependencies."""
import argparse
import json
from pathlib import Path
import re
import shutil
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from example.check_load import check_server


def stage(profile, temp, selected):
    source = profile / 'Mods'
    enabled = json.loads((source / 'enabled.json').read_text('utf-8-sig'))
    if not isinstance(enabled, list) or not enabled:
        raise ValueError('The profile has no enabled mods.')
    available = {}
    for name in enabled:
        if (not isinstance(name, str) or not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]{0,63}', name)
                or Path(name).is_reserved() or name.casefold() in available):
            raise ValueError(f'Invalid or duplicate mod ID in enabled.json: {name!r}')
        available[name.casefold()] = name
    names = []
    for requested in selected or enabled:
        name = available.get(requested.casefold())
        if name is None:
            raise ValueError(f'Mod {requested!r} is not enabled. Available: {", ".join(enabled)}')
        if name not in names:
            names.append(name)
    mods = temp / 'Mods'
    mods.mkdir()
    for name in names:
        package = source / (name + '.tmod')
        if not package.is_file() or package.is_symlink() or package.resolve().parent != source.resolve():
            raise ValueError(f'Expected a regular mod file at {package}')
        shutil.copyfile(package, mods / package.name)
    (mods / 'enabled.json').write_text(json.dumps(names), encoding='utf-8')
    return names


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('install', type=Path, help='Folder containing tModLoader.dll')
    parser.add_argument('ids', nargs='*', help='Optional subset of enabled IDs. List dependencies too.')
    parser.add_argument('--profile', type=Path, default=ROOT / 'BLPC-Profile')
    parser.add_argument('--expect', action='append', default=[], help='Require this additional server.log marker')
    args = parser.parse_args()
    try:
        with tempfile.TemporaryDirectory(prefix='blpc-load-') as folder:
            temp = Path(folder).resolve()
            names = stage(args.profile.resolve(), temp, args.ids)
            print('Testing together:', ', '.join(names), flush=True)
            return check_server(args.install.resolve(), temp, names, args.expect)
    except (OSError, ValueError, RuntimeError) as error:
        parser.exit(1, f'BLPC test: {error}\n')


if __name__ == '__main__':
    sys.exit(main())
