"""Sync trusted Bunny packages to BLPC's own tModLoader profile before playing."""
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from blpc import unpack_package, build_mod
from runtime.packages import digest, fingerprint, atomic_json, discover_packages, ordered, compiler_message, Package
from example_basic import prepare_example, PACKAGE_SHA256
from runtime import binary, split


class ScanError(RuntimeError):
    pass


class Scanner:
    def __init__(self):
        base = Path(os.environ['ProgramFiles(x86)']) / 'Kaspersky Lab'
        candidates = list(base.glob('Kaspersky [0-9]*/avp.com'))
        if not candidates:
            raise ScanError('Kaspersky avp.com was not found. Launch cancelled.')
        self.exe = max(candidates, key=lambda path: path.stat().st_mtime_ns)
        shell = Path(os.environ['WINDIR']) / 'System32/WindowsPowerShell/v1.0/powershell.exe'
        result = subprocess.run([str(shell), '-NoProfile', '-NonInteractive', '-Command',
            '$s = Get-AuthenticodeSignature -LiteralPath $env:BLPC_AVP; '
            'if ($s.Status -ne "Valid" -or $s.SignerCertificate.Subject -notmatch "Kaspersky") { exit 1 }'],
            env=dict(os.environ, BLPC_AVP=str(self.exe)), creationflags=subprocess.CREATE_NO_WINDOW, timeout=30)
        if result.returncode:
            raise ScanError('Could not verify the Kaspersky signature.')

    def __call__(self, *paths):
        for start in range(0, len(paths), 24):
            args = [str(p) for p in paths[start:start+24]]
            result = subprocess.run([str(self.exe), 'SCAN', '/i0', '/fa', *args], timeout=240,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                    creationflags=subprocess.CREATE_NO_WINDOW)
            fields = dict(re.findall(rb'(Processed objects|Total OK|Total detected|Suspicions|Total skipped|Errors):\s*(\d+)', result.stdout))
            if (result.returncode or len(fields) != 6 or int(fields[b'Processed objects']) < len(args)
                    or fields[b'Processed objects'] != fields[b'Total OK']
                    or any(int(fields[k]) for k in (b'Total detected', b'Suspicions', b'Total skipped', b'Errors'))):
                raise ScanError(f'Kaspersky did not confirm a clean scan ({result.returncode}). Check the antivirus report.')


def discover(folder, report, *, split_preview=False):
    aliases = {PACKAGE_SHA256: 'BLPCExample'}
    if split_preview:
        aliases[split.PACKAGE_SHA256] = 'Split'
    return discover_packages(folder, report, aliases)


def input_stamp(install, folder):
    # Use metadata on the normal launch path. Only changed installations need
    # to open packages and compute content hashes for the build cache.
    files = [install / 'tModLoader.dll', ROOT / 'blpc.py', ROOT / 'example_basic.py',
             ROOT / 'example/Starter.cs', ROOT / 'ModSources/BlpcBunnyApi' / 'BUNNY-LOADER-NOTICE.md']
    files += [p for p in (ROOT / 'runtime').rglob('*')
              if p.suffix in ('.cs', '.py', '.assets', '.hjson') or p.name == 'build.txt']
    files += [p for p in folder.iterdir() if p.name.lower() == 'disabled.json'
              or p.suffix.lower() in ('.bl', '.bmod')]
    return fingerprint(file_stamps(files))


def file_stamps(paths):
    stamps = {}
    for path in paths:
        s = path.stat()
        stamps[str(path.resolve())] = [path.name, s.st_size, s.st_mtime_ns, s.st_ino]
    return stamps


def up_to_date(cache, stamp, mods, previous):
    if not previous or not cache.exists():
        return False
    try:
        data = json.loads(cache.read_text('utf-8'))
        enabled = json.loads((mods / 'enabled.json').read_text('utf-8-sig'))
        return (data['inputs'] == stamp and data['state'] == fingerprint(previous)
                and sorted(enabled) == sorted(previous)
                and data['outputs'] == file_stamps(mods / (name + '.tmod') for name in previous))
    except (OSError, ValueError, TypeError, KeyError):
        return False


def sync(install, profile, folder, scanner, report, *, split_preview=False):
    profile.mkdir(exist_ok=True)
    mods = profile / 'Mods'
    mods.mkdir(exist_ok=True)
    (profile / 'Workshop').mkdir(exist_ok=True)
    folder.mkdir(exist_ok=True)
    if mods.resolve() != profile.resolve() / 'Mods' or mods.resolve() == folder.resolve():
        raise ValueError('tModLoader needs a separate BLPC-Profile/Mods directory.')
    state = profile / 'build-state.json'
    previous = json.loads(state.read_text('utf-8')) if state.exists() else {}
    cache = profile / 'last-sync.json'
    stamp = fingerprint(input_stamp(install, folder), split_preview)
    if scanner is None and up_to_date(cache, stamp, mods, previous):
        report('Enabled mods: ' + ', '.join(previous))
        return
    cache.unlink(missing_ok=True)
    skipped_any = False
    write_line = report

    def report(line, skipped=False):
        nonlocal skipped_any
        skipped_any |= skipped
        write_line(line, skipped)

    ready = {}
    packages = list(discover(folder, report, split_preview=split_preview))
    if scanner is not None:
        report('Running Kaspersky...')
        scanner(*(p.path for p in packages))
    menu = ROOT / 'runtime/Menu'
    common = fingerprint(digest(install / 'tModLoader.dll'), digest(ROOT / 'blpc.py'), digest(Path(__file__)))
    with tempfile.TemporaryDirectory(prefix='blpc-sync-') as temp:
        work = Path(temp)
        build_profile = work / 'profile'
        staged = build_profile / 'Mods'
        staged.mkdir(parents=True)

        def ensure(name, key, prepare, label):
            target = mods / (name + '.tmod')
            previous_entry = previous.get(name, {})
            if target.exists() and not previous_entry:
                raise ValueError(f'An unmanaged file named {target.name} already exists in {mods}.')
            cached = previous_entry.get('key') == key and target.is_file() and digest(target) == previous_entry['sha']
            if cached:
                built = staged / target.name
                shutil.copyfile(target, built)
                report(f'{label} - ready')
            else:
                report(f'{label} - building...')
                source = prepare()
                if source.name != name:
                    raise ValueError('The package ID changed.')
                if scanner is not None:
                    scanner(source)
                built = build_mod(install, source, build_profile, capture=True)
            if scanner is not None:
                scanner(built)
            ready[name] = {'key': key, 'sha': digest(built)}

        menu_files = sorted(p for p in menu.iterdir() if p.suffix == '.cs' or p.name == 'build.txt')
        def prepare_menu():
            source = work / 'source/BlpcMenu'
            source.mkdir(parents=True)
            for file in menu_files:
                shutil.copyfile(file, source / file.name)
            shutil.copyfile(ROOT / 'ModSources/BlpcBunnyApi' / 'BUNNY-LOADER-NOTICE.md', source / 'BUNNY-LOADER-NOTICE.md')
            return source

        ensure('BlpcMenu', fingerprint(common, [(p.name, digest(p)) for p in menu_files],
                                       digest(ROOT / 'ModSources/BlpcBunnyApi' / 'BUNNY-LOADER-NOTICE.md')), prepare_menu, 'Bunny menu (Ctrl + L)')
        api_key = fingerprint(common, [(f.name, digest(f)) for f in binary.API_FILES],
                              digest(Path(binary.__file__)), digest(ROOT / 'ModSources/BlpcBunnyApi' / 'BUNNY-LOADER-NOTICE.md'))
        for p, refs in ordered(packages, report):
            try:
                for ref in refs:
                    if ref not in ready:
                        raise ValueError(f'Failed to load dependency {ref}')
                if digest(p.path) != p.sha:
                    raise ValueError('The package changed during import.')
                adapter = ''
                label = p.path.name
                if p.sha == PACKAGE_SHA256:
                    label += ' (Basic, 22 items)'
                    adapter = fingerprint(digest(ROOT / 'example_basic.py'), digest(ROOT / 'example/Starter.cs'))
                elif split_preview and p.sha == split.PACKAGE_SHA256:
                    label += ' (Split 1.3.8, legacy preview)'
                    adapter = fingerprint(digest(ROOT / 'runtime/split.py'),
                                          [(f.name, digest(f)) for f in split.port_files()])
                elif str(p.manifest['blVersion']) == '2':
                    adapter = digest(ROOT / 'runtime/legacy.py')
                else:
                    if p.sha == split.PACKAGE_SHA256:
                        label += ' (Split 1.3.8, converted DLL)'
                    adapter = fingerprint(digest(Path(binary.__file__).with_name('bunny_source.py')),
                                          [(f.name, digest(f)) for f in binary.CONVERTER])
                    if p.api:
                        adapter = fingerprint(adapter, digest(binary.SOURCE_ADAPTER), digest(Path(binary.__file__).with_name('shaders.py')))
                        if binary.API not in ready:
                            ensure(binary.API, api_key, lambda: binary.prepare_api(install, work), 'Bunny API')
                        refs.append(binary.API)
                key = fingerprint(common, p.sha, adapter, [ready[r]['key'] for r in refs])

                def prepare():
                    if p.sha == PACKAGE_SHA256:
                        return prepare_example(p.path, work)
                    if split_preview and p.sha == split.PACKAGE_SHA256:
                        return split.prepare_split(p.path, work)
                    source = unpack_package(p.path, work, references=refs,
                        convert=lambda source, data: binary.convert(install, work, source, data, report))
                    if p.api:
                        binary.adapt_package(install, work, source, report)
                    if digest(p.path) != p.sha:
                        raise ValueError('The package changed during extraction.')
                    return source

                ensure(p.target, key, prepare, label)
            except ScanError:
                raise
            except subprocess.CalledProcessError as error:
                report(f'{p.path.name} - needs a PC compatibility update.\n{compiler_message(error)}', True)
            except Exception as error:
                report(f'{p.path.name} - {error}', True)

        if not any(p.api and p.target in ready for p in packages):
            ready.pop(binary.API, None)
        # Never publish a mix of two different sets of packages.
        if stamp != fingerprint(input_stamp(install, folder), split_preview):
            raise ValueError('Files changed during import. Please retry.')
        for name, info in ready.items():
            target = mods / (name + '.tmod')
            if target.exists() and digest(target) == info['sha']:
                continue
            candidate = staged / target.name
            if digest(candidate) != info['sha']:
                raise ValueError(f'The output for {name} changed during the build.')
            with tempfile.NamedTemporaryFile(dir=mods, delete=False) as tmp:
                with candidate.open('rb') as data:
                    shutil.copyfileobj(data, tmp)
            Path(tmp.name).replace(target)
        atomic_json(mods / 'enabled.json', list(ready))
        for name in previous.keys() - ready.keys():
            if not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]{0,63}', name):
                continue
            unused = mods / (name + '.tmod')
            if unused.is_file() and not unused.is_symlink() and digest(unused) == previous[name]['sha']:
                unused.unlink()
                report(f'{name} - removed from profile')
        atomic_json(state, ready)
        if not skipped_any:
            atomic_json(cache, {'inputs': stamp, 'state': fingerprint(ready),
                                'outputs': file_stamps(mods / (name + '.tmod') for name in ready)})
    report('Enabled mods: ' + ', '.join(ready))


def main():
    profile = ROOT / 'BLPC-Profile'
    profile.mkdir(exist_ok=True)
    failed = False
    with (profile / 'blpc.log').open('w', encoding='utf-8') as log:
        def report(line, skipped=False):
            nonlocal failed
            failed |= skipped
            line = ('Skipped: ' if skipped else '') + line
            print(line, flush=True)
            print(line, file=log, flush=True)
        try:
            if len(sys.argv) != 2 and sys.argv[2:] != ['--scan']:
                raise ValueError('sync.py <tModLoader directory> [--scan]')
            scanner = Scanner() if sys.argv[2:] == ['--scan'] else None
            sync(Path(sys.argv[1]).resolve(), profile, ROOT / 'mods', scanner, report,
                 split_preview=os.environ.get('BLPC_SPLIT_PREVIEW') == '1')
        except subprocess.CalledProcessError as error:
            report(compiler_message(error))
            return 1
        except Exception as error:
            report(str(error))
            return 1
    return 2 if failed else 0


if __name__ == '__main__':
    sys.exit(main())
