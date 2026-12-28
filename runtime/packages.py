"""Read Bunny manifests and resolve dependencies for both desktop importers."""
import hashlib
import json
from pathlib import Path
import re
import tempfile
from collections import Counter
from dataclasses import dataclass
from uuid import UUID
from zipfile import ZipFile

from blpc import read_manifest, uses_bunny_api

def digest(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def fingerprint(*parts):
    return hashlib.sha256(json.dumps(parts, sort_keys=True).encode()).hexdigest()


def atomic_json(path, obj):
    with tempfile.NamedTemporaryFile(mode='w', encoding='utf-8', dir=path.parent, delete=False) as tmp:
        json.dump(obj, tmp, ensure_ascii=False, indent=2)
    Path(tmp.name).replace(path)


@dataclass
class Package:
    path: Path
    manifest: dict
    uid: str
    sha: str
    api: bool = False
    alias: str = ""

    @property
    def name(self):
        return self.manifest['id']

    @property
    def target(self):
        return self.alias or self.name


def discover_packages(folder, report, aliases=None):
    aliases = aliases or {}
    disabled_file = folder / 'disabled.json'
    disabled = set()
    if disabled_file.exists():
        values = json.loads(disabled_file.read_text('utf-8-sig'))
        if not isinstance(values, list):
            raise ValueError('Expected an array of UIDs in disabled.json.')
        disabled = {str(UUID(value)) for value in values}
    items = []
    for path in sorted(folder.iterdir(), key=lambda p: p.name.casefold()):
        if path.suffix.lower() not in ('.bl', '.bmod') or not path.is_file():
            continue
        try:
            if path.resolve().parent != folder.resolve() or path.stat().st_size > 128 * 1024**2:
                raise ValueError('The package is outside the mods folder or exceeds 128 MB.')
            sha = digest(path)
            with ZipFile(path) as archive:
                manifest, root, entries = read_manifest(archive)
                api = (sha not in aliases
                       and str(manifest['blVersion']) == '3'
                       and uses_bunny_api(archive, root, entries, manifest['id']))
            uid = str(UUID(str(manifest['uid']))) if 'uid' in manifest else ''
            if uid in disabled:
                report(f'{path.name} - disabled')
                continue
            items.append(Package(path, manifest, uid, sha, api, aliases.get(sha, '')))
        except Exception as error:
            report(f'{path.name} — {error}', True)
    ids = Counter(p.name.lower() for p in items)
    uids = Counter(p.uid for p in items if p.uid)
    for p in items:
        if ids[p.name.lower()] != 1 or uids[p.uid] > 1:
            report(f'{p.path.name} - duplicate ID or UID. Keep one version of {p.name}.', True)
        else:
            yield p


def ordered(items, report):
    by_key = {p.name.lower(): p for p in items}
    by_key.update({p.uid: p for p in items if p.uid})
    pending = {p.name: p for p in items}
    while pending:
        before = len(pending)
        for name, p in list(pending.items()):
            keys = p.manifest.get('dependencies', [])
            missing = [key for key in keys if key.lower() not in by_key]
            if missing:
                report(f'{p.path.name} - missing dependency {", ".join(missing)}', True)
            else:
                deps = list(dict.fromkeys(by_key[key.lower()].target for key in keys))
                if any(by_key[key.lower()].name in pending for key in keys):
                    continue
                yield p, deps
            del pending[name]
        if len(pending) == before:
            report('Dependency cycle involving ' + ', '.join(pending), True)
            return


def compiler_message(error):
    output = (error.stdout or b'') + b'\n' + (error.stderr or b'')
    lines = [line.strip() for line in output.decode('utf-8', 'replace').splitlines() if line.strip()]
    errors = [line for line in lines if 'error CS' in line or 'Error:' in line]
    return '\n'.join((errors[:3] or lines[-3:]))[:1200] or str(error)


