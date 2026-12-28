"""Build the desktop subset from a supplied Split 1.3.8 archive. Never load Split.dll."""
import hashlib
from pathlib import Path, PurePosixPath
import shutil
from zipfile import ZipFile

from blpc import read_manifest

UID = 'f7c355cb-8b92-4b31-9a92-5e3fbb23f4db'
PACKAGE_SHA256 = 'badd36a2f73c22a5d754d372ea1347964f9f65178228c286486ca059593ef5b1'
PORT = Path(__file__).with_name('Split')


def port_files():
    return sorted(p for p in PORT.iterdir() if p.suffix in ('.cs', '.assets', '.hjson'))


def prepare_split(package, staging):
    source = staging / 'source' / 'Split'
    source.mkdir(parents=True)
    assets = {'icon.png', 'license.md'}
    for file in port_files():
        if file.suffix == '.assets':
            assets.update(line.strip() for line in file.read_text('utf-8-sig').splitlines() if line.strip())
        else:
            output = source / ('Localization' if file.suffix == '.hjson' else '') / file.name
            output.parent.mkdir(exist_ok=True)
            shutil.copyfile(file, output)
    with package.open('rb') as stream:
        if hashlib.file_digest(stream, 'sha256').hexdigest() != PACKAGE_SHA256:
            raise ValueError('This build of Split requires a different desktop adapter.')
        stream.seek(0)
        with ZipFile(stream) as archive:
            manifest, _, _ = read_manifest(archive)
            if (manifest['id'], manifest.get('uid'), manifest['version']) != ('Split', UID, '1.3.8'):
                raise ValueError('The Split package ID or version does not match Split 1.3.8.')
            for lang in ('ru-RU', 'en-US'):
                for category in ('', '.Items', '.Projectiles', '.Buffs', '.Tiles', '.NPCs', '.Bestiary', '.Conditions'):
                    assets.add(f'Localization/{lang}/Mods.Split{category}.hjson')
            for name in sorted(assets):
                path = PurePosixPath(name)
                if name not in archive.NameToInfo or path.suffix not in ('.png', '.ogg', '.mp3', '.csv', '.md', '.hjson'):
                    raise ValueError(f'The Split asset {name} is missing or has an unsupported format.')
                dest = source.joinpath(*path.parts)
                dest.parent.mkdir(parents=True, exist_ok=True)
                with archive.open(name) as data, dest.open('xb') as output:
                    shutil.copyfileobj(data, output)
    (source / 'build.txt').write_text(
        'displayName = Split (BLPC Preview)\nversion = 1.3.8\nauthor = Split Team, Mantovani, BLPC\n', 'utf-8')
    (source / 'description.txt').write_text(
        'Partial single-player PC adaptation of the supplied Split package. '
        'Original content by Split Team. Bunny port by Mantovani. See license.md.\n', 'utf-8')
    return source
