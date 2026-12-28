"""Build .bl packages in a ModSources inbox without owning the user's Mods folder."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import traceback
from datetime import datetime

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))
from blpc import unpack_package, build_mod
from runtime import binary
from runtime.packages import digest, fingerprint, atomic_json, discover_packages, ordered, compiler_message


PENDING_DIR = '.blpc-import-pending'
LOCK_WINERRORS = {5, 32, 33}


def pending_paths(project, name):
    folder = project.parent.parent / PENDING_DIR / project.name
    return folder / (name + '.tmod'), folder / (name + '.json')


def clear_pending(candidate, metadata):
    candidate.unlink(missing_ok=True)
    metadata.unlink(missing_ok=True)


def load_pending(project, name, key, package_sha, dest):
    candidate, metadata = pending_paths(project, name)
    if not candidate.exists() and not metadata.exists():
        return None
    try:
        record = json.loads(metadata.read_text('utf-8'))
        if record.get('key') != key or record.get('package_sha') != package_sha:
            clear_pending(candidate, metadata)
            return None
        if candidate.is_symlink():
            raise ValueError('Pending build is a symbolic link.')
        if candidate.is_file() and digest(candidate) == record.get('sha'):
            record['candidate'] = candidate
            return record
        # A crash may occur just after replacement and before state is saved.
        if not candidate.exists() and dest.is_file() and not dest.is_symlink() and digest(dest) == record.get('sha'):
            record['candidate'] = None
            return record
    except (OSError, ValueError, json.JSONDecodeError):
        pass
    clear_pending(candidate, metadata)
    return None


def save_pending(project, name, built, key, package_sha, old_sha):
    candidate, metadata = pending_paths(project, name)
    candidate.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=candidate.parent, suffix='.tmp', delete=False) as out:
        temporary = Path(out.name)
        with built.open('rb') as data:
            shutil.copyfileobj(data, out)
    try:
        temporary.replace(candidate)
    finally:
        temporary.unlink(missing_ok=True)
    atomic_json(metadata, dict(key=key, package_sha=package_sha, sha=digest(candidate), old_sha=old_sha))
    return candidate, metadata


def install_candidate(candidate, dest, expected_sha):
    if dest.exists():
        if dest.is_symlink() or expected_sha is None or digest(dest) != expected_sha:
            raise ValueError('Installed mod changed during import.')
        candidate.replace(dest)
    else:
        candidate.rename(dest)


def is_file_lock(error):
    return isinstance(error, PermissionError) or getattr(error, 'winerror', None) in LOCK_WINERRORS


def find_api(mods):
    installed = mods / (binary.API + '.tmod')
    if installed.is_file():
        return installed
    # Older, unrelated packages can have the same filename on Windows.
    release = mods / 'BLoader.tmod'
    if release.is_file():
        with release.open('rb') as stream:
            header = stream.read(5)
            if len(header) == 5 and header[:4] == b'TMOD' and header[4] < 128:
                # Skip the version string, digest, signature and payload length.
                stream.seek(header[4] + 20 + 256 + 4, os.SEEK_CUR)
                expected = binary.API.encode('ascii')
                if stream.read(len(expected) + 1) == bytes([len(expected)]) + expected:
                    return release
    raise ValueError('Install BLoader.tmod or build BLoader in Mod Sources first.')


def run(install, project, mods, report):
    inbox = project / 'mods'
    inbox.mkdir(exist_ok=True)
    mods.mkdir(exist_ok=True)
    if inbox.resolve() == mods.resolve():
        raise ValueError('Input and output directories must differ')
    api = find_api(mods)
    state = project / 'import-state.json'
    previous = json.loads(state.read_text('utf-8-sig')) if state.exists() else {}
    if (TOOLS / 'runtime/SourceAdapter.cs.txt').is_file():
        binary.SOURCE_ADAPTER = TOOLS / 'runtime/SourceAdapter.cs.txt'
        binary.CONVERTER = sorted((TOOLS / 'runtime/Binary').glob('*.cs.txt'))
        binary.API_FILES = sorted((project / 'Api').glob('*.cs'))
    common = fingerprint(digest(install / 'tModLoader.dll'), digest(api),
                         [(p.name, digest(p)) for p in sorted(TOOLS.rglob('*')) if p.suffix in ('.py', '.txt')])
    packages = list(discover_packages(inbox, report))
    ready = {}
    with tempfile.TemporaryDirectory(prefix='blpc-inbox-') as tmp:
        work = Path(tmp).resolve()
        profile = work / 'stage'
        staged = profile / 'Mods'
        staged.mkdir(parents=True)
        shutil.copyfile(api, staged / (binary.API + '.tmod'))
        for package, deps in ordered(packages, report):
            name = package.name
            try:
                dest = mods / (name + '.tmod')
                old = previous.get(name, {})
                if any(dep not in ready for dep in deps):
                    raise ValueError('A required dependency failed to build.')
                key = fingerprint(common, package.sha, [ready[d] for d in deps])
                pending = load_pending(project, name, key, package.sha, dest)
                if pending and dest.is_file() and not dest.is_symlink() and digest(dest) == pending.get('sha'):
                    shutil.copyfile(dest, staged / dest.name)
                    previous[name] = dict(key=key, sha=pending['sha'])
                    atomic_json(state, previous)
                    clear_pending(*pending_paths(project, name))
                    report(f'{name} - pending build was already installed')
                    ready[name] = key
                    continue
                if dest.is_symlink():
                    raise ValueError(f'{dest.name} already exists outside this importer. Kept unchanged.')
                if dest.exists() and digest(dest) != old.get('sha'):
                    raise ValueError(f'{dest.name} already exists outside this importer. Kept unchanged.')
                if dest.exists() and old.get('key') == key:
                    shutil.copyfile(dest, staged / dest.name)
                    if pending:
                        clear_pending(*pending_paths(project, name))
                    report(f'{name} - cached')
                elif pending:
                    shutil.copyfile(pending['candidate'], staged / dest.name)
                    try:
                        install_candidate(pending['candidate'], dest, old.get('sha'))
                    except OSError as e:
                        if not is_file_lock(e):
                            raise
                        report(f'{name}: Windows refused to replace {dest.name}. Candidate retained. Close tModLoader if it is running, then rerun the importer.', True)
                        continue
                    previous[name] = dict(key=key, sha=digest(dest))
                    atomic_json(state, previous)
                    pending_paths(project, name)[1].unlink(missing_ok=True)
                    report(f'{name} - installed pending build')
                else:
                    report(f'{package.path.name} -> {dest.name}')
                    refs = [*deps, binary.API]
                    source = unpack_package(package.path, work, references=refs, convert=lambda src, data:
                        binary.convert(install, work, src, data, report))
                    if str(package.manifest['blVersion']) == '3':
                        binary.adapt_package(install, work, source, report)
                    built = build_mod(install, source, profile, capture=True)
                    if package.sha != digest(package.path):
                        raise ValueError('Archive changed during import. Retry after copying.')
                    candidate, metadata = save_pending(project, name, built, key, package.sha, old.get('sha'))
                    try:
                        install_candidate(candidate, dest, old.get('sha'))
                    except OSError as e:
                        if not is_file_lock(e):
                            raise
                        report(f'{name}: Windows refused to replace {dest.name}. Candidate retained. Close tModLoader if it is running, then rerun the importer.', True)
                        continue
                    previous[name] = dict(key=key, sha=digest(dest))
                    atomic_json(state, previous)
                    metadata.unlink(missing_ok=True)
                    report(f'{name} - built successfully')
                ready[name] = key
            except subprocess.CalledProcessError as e:
                report(f'{name}: {compiler_message(e)}', True)
            except Exception as e:
                report(f'{name}: {e}', True)
    report('Ready: ' + ', '.join(ready))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('install', type=Path)
    parser.add_argument('mods', type=Path)
    args = parser.parse_args()
    project = TOOLS.parent
    import msvcrt
    with (project / 'import.lock').open('a+b') as lock:
        try:
            msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
        except OSError:
            return 3
        failed = False
        with (project / 'import.log').open('w', encoding='utf-8') as log:
            def report(message, error=False):
                nonlocal failed
                failed |= error
                print(('ERROR: ' if error else '') + message, file=log, flush=True)
            report(str(datetime.now()))
            try:
                run(args.install.resolve(), project, args.mods.resolve(), report)
            except Exception:
                report(traceback.format_exc(), True)
        return 2 if failed else 0


if __name__ == '__main__':
    sys.exit(main())
