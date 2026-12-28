"""Build and install a Bunny Loader source package through desktop tModLoader."""

import argparse
import json
import os
import re
import shutil
import subprocess
import tempfile
import uuid
from pathlib import Path, PurePosixPath, PureWindowsPath
from zipfile import BadZipFile, ZipFile


def read_manifest(archive):
    entries = {}
    if len(archive.filelist) > 10000 or sum(e.file_size for e in archive.filelist) > 256 * 1024**2:
        raise ValueError("Package exceeds 10,000 entries or 256 MiB uncompressed.")
    for entry in archive.infolist():
        parts = entry.filename.rstrip("/").split("/")
        if any(part in {"", ".", ".."} or re.search(r'[<>:"\\|?*\x00-\x1f]', part)
               or part.endswith((" ", ".")) or PureWindowsPath(part).is_reserved() for part in parts):
            raise ValueError(f"Invalid archive path: {entry.filename}")
        path = PurePosixPath(*parts)
        key = str(path).casefold()
        if key in entries:
            raise ValueError(f"Duplicate archive path: {path}")
        entries[key] = (path, entry)
    manifests = [(path, entry) for path, entry in entries.values()
                 if path.name == "manifest.json" and len(path.parts) <= 2 and not entry.is_dir()]
    if len(manifests) != 1 or manifests[0][1].file_size > 262144:
        raise ValueError("Expected one manifest.json (up to 256 KiB) at the package root or one level below it.")
    manifest_path, manifest_entry = manifests[0]
    manifest = json.loads(archive.read(manifest_entry).decode("utf-8-sig"))
    if not isinstance(manifest, dict) or str(manifest.get("blVersion")) not in ("2", "3"):
        raise ValueError("Expected a Bunny Loader v2 or v3 package.")
    if (manifest.get("type") or "mod") != "mod":
        raise ValueError("Texture and font packs are not supported yet.")
    mod_id = manifest.get("id", "")
    if not isinstance(mod_id, str) or not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]{0,63}", mod_id):
        raise ValueError("Invalid mod ID.")
    if PureWindowsPath(mod_id).is_reserved() or mod_id.lower() in {"modloader", "terraria", "tmodloader", "blpcmenu", "blpcexample", "blpcbunnyapi", "bunnyloader"}:
        raise ValueError("Reserved mod ID.")
    version = manifest.get("version", "")
    if not isinstance(version, str) or not re.fullmatch(r"[0-9]+(?:\.[0-9]+){1,3}", version):
        raise ValueError("Expected a numeric version such as 1.0.0.")
    deps = manifest.get("dependencies", [])
    if not isinstance(deps, list) or not all(isinstance(d, str) and d for d in deps):
        raise ValueError("The dependencies field must be a list of UIDs or mod IDs.")
    return manifest, manifest_path.parent, entries.values()


def package_inputs(root, entries, mod_id):
    sources, binaries = [], []
    for path, entry in entries:
        if entry.is_dir() or not path.is_relative_to(root):
            continue
        relative = path.relative_to(root)
        if relative.as_posix().casefold() in {f'{mod_id}.dll'.casefold(), f'bin/{mod_id}.dll'.casefold()}:
            binaries.append(entry)
        if any(part.casefold() in {"bin", "obj", "compile_temp", ".git", ".vs"} for part in relative.parts[:-1]):
            continue
        if path.suffix.lower() == '.cs':
            sources.append(entry)
    return sources, binaries


def uses_bunny_api(archive, root, entries, mod_id):
    sources, binaries = package_inputs(root, entries, mod_id)
    if not sources:
        return bool(binaries)
    return any(re.search(rb'\b(?:BunnyLoader|HitWireSingle|UpdateWorld_OvergroundTile|KillTile_DropItems|TileInteractionsUse|TileInteractionsMouseOver|readOnlyData|ModScreenEffect|GUIInstance|GetPickaxeDamage|KillTile_GetItemDrops|KillWall_GetItemDrops|WorldItem|Tile|tile|_beginCalled|key\.bits|CalculateDamagePlayersTake|GetDefaultDrawData|DoUpdate_WhilePaused|(?:hasJumpOption|canJumpAgain|isPerformingJump)_\w+|NPC\.Spawner|BuffTextHandlers|NPCPortraits(?:CloseUpOffsets|FullBodyRetroOffsets)?|BasicPortrait|NPCInteractions?(?:Database|List)?|NPCShopDatabase)\b', archive.read(entry))
               for entry in sources)


def unpack_package(package, staging, references=None, convert=None):
    with ZipFile(package) as archive:
        manifest, root, entries = read_manifest(archive)
        mod_id, version = manifest["id"], manifest["version"]
        if manifest.get("dependencies") and references is None:
            raise ValueError("To load dependencies, place all required .bl files in mods and run BLPC-Play.")

        source = staging / "source" / mod_id
        source.mkdir(parents=True)
        binary = False
        if str(manifest["blVersion"]) == "2":
            from runtime.legacy import prepare_legacy
            prepare_legacy(archive, root, manifest, source)
        else:
            sources, binaries = package_inputs(root, entries, mod_id)
            if not sources:
                if len(binaries) != 1:
                    raise ValueError(f"Expected C# sources or a single {mod_id}.dll at the package root or in bin/.")
                if convert is None:
                    raise ValueError("To convert a mobile DLL, place the .bl file in mods and run BLPC-Play.")
                with archive.open(binaries[0]) as data:
                    convert(source, data)
                binary = True
            extract_sources(archive, root, entries, source, binary)
            from runtime.binary import localize_controls
            localize_controls(source)
            if references is None and uses_bunny_api(archive, root, entries, mod_id):
                from runtime.binary import API_FILES, ROOT
                support = source / '__BLPCInterop'
                support.mkdir()
                for file in API_FILES:
                    if file.name != 'BlpcBunnyApi.cs':
                        shutil.copyfile(file, support / file.name)
                shutil.copyfile(ROOT / 'ModSources/BlpcBunnyApi' / 'BUNNY-LOADER-NOTICE.md', support / 'BUNNY-LOADER-NOTICE.md')
        display_name = str(manifest.get("name") or mod_id).splitlines()[0].strip() or mod_id
        metadata = f"displayName = {display_name}\nversion = {version}\n"
        if binary:
            metadata += 'noCompile = true\n'
        if references:
            metadata += "modReferences = " + ", ".join(references) + "\n"
        (source / "build.txt").write_text(metadata, encoding="utf-8")
        return source


def extract_sources(archive, root, entries, source, binary=False):
    from runtime.bunny_source import adapt_source
    for path, entry in entries:
        if entry.is_dir() or not path.is_relative_to(root):
            continue
        relative = path.relative_to(root)
        if any(part.casefold() in {"bin", "obj", "compile_temp", ".git", ".vs"} for part in relative.parts[:-1]):
            continue
        if path.suffix.lower() not in {".cs", ".frag", ".png", ".wav", ".ogg", ".mp3", ".hjson", ".json", ".txt", ".md", ".csv"}:
            continue
        if relative.as_posix().casefold() in {"build.txt", "manifest.json", "launchparameters.txt"}:
            continue
        target = source.joinpath(*relative.parts)
        target.parent.mkdir(parents=True, exist_ok=True)
        with archive.open(entry) as original, target.open("xb") as output:
            if path.suffix.lower() == '.cs':
                output.write(adapt_source(original.read().decode('utf-8-sig')).encode('utf-8'))
            else:
                shutil.copyfileobj(original, output)
    if binary:
        return
    # A Bunny mod may consist of a global class or nested hook sources only.
    with (source / "__BLPCMarker.cs").open("x", encoding="utf-8") as marker:
        marker.write(f"namespace {source.name}_BLPC {{ internal static class Marker {{ }} }}\n")


def build_mod(install, source, profile, capture=False):
    engine = install / "tModLoader.dll"
    if not engine.is_file():
        raise ValueError(f"tModLoader.dll was not found in {install}")
    bundled_runtime = install / "dotnet" / "dotnet.exe"
    runtime = str(bundled_runtime) if bundled_runtime.is_file() else "dotnet"
    (profile / "Mods").mkdir(parents=True, exist_ok=True)
    env = os.environ.copy()
    if os.name == "nt":
        env["PATH"] = str(install / "Libraries" / "Native" / "Windows") + os.pathsep + env.get("PATH", "")
    workshop = profile / "Workshop"
    workshop.mkdir(exist_ok=True)
    subprocess.run(
        [runtime, str(engine), "-server", "-nosteam", "-build", str(source),
         "-tmlsavedirectory", str(profile), "-steamworkshopfolder", str(workshop)],
        cwd=install, check=True, env=env, capture_output=capture, timeout=120,
        creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0,
    )
    built = profile / "Mods" / f"{source.name}.tmod"
    if not built.is_file() or built.stat().st_size == 0:
        raise ValueError(f"tModLoader did not produce {built.name}.")
    return built


def install_package(package, install, mods, replace=False, prepare=unpack_package):
    with tempfile.TemporaryDirectory(prefix="blpc-") as temp:
        staging = Path(temp)
        source = prepare(package, staging)
        profile = staging / "profile"
        filename = f"{source.name}.tmod"
        target = mods / filename
        if target.exists() and not replace:
            raise ValueError(f"{target} already exists. Pass --replace to update it.")
        built = build_mod(install, source, profile)
        mods.mkdir(parents=True, exist_ok=True)
        pending = mods / f".{filename}.{uuid.uuid4().hex}.tmp"
        try:
            shutil.copyfile(built, pending)
            if replace:
                pending.replace(target)
            elif os.name == "nt":
                pending.rename(target)
            else:
                target.hardlink_to(pending)
        finally:
            pending.unlink(missing_ok=True)
        return target


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package", type=Path, help="Bunny Loader .bl, .bmod or .zip")
    parser.add_argument("--tml", type=Path, required=True, help="Folder containing tModLoader.dll")
    parser.add_argument("--mods", type=Path, required=True, help="Destination Mods folder")
    parser.add_argument("--replace", action="store_true", help="Replace an installed mod with the same ID")
    parser.add_argument("--example-basic", action="store_true", help="Port the reviewed ExampleMod 0.43.1 subset")
    args = parser.parse_args()
    try:
        prepare = unpack_package
        if args.example_basic:
            from example_basic import prepare_example
            prepare = prepare_example
        target = install_package(args.package.resolve(), args.tml.resolve(), args.mods.resolve(), args.replace, prepare)
    except (OSError, ValueError, BadZipFile, subprocess.CalledProcessError) as error:
        parser.exit(1, f"BLPC: {error}\n")
    print(f"Installed {target}. Enable it in tModLoader and reload mods.")


if __name__ == "__main__":
    main()
