"""Build the managed Bunny API and port supported v3 DLLs using the local .NET tools."""
import json
import os
from pathlib import Path
import re
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
API = 'BlpcBunnyApi'
API_FILES = sorted((ROOT / 'runtime/BunnyApi').glob('*.cs'))
CONVERTER = sorted((ROOT / 'runtime/Binary').glob('*.cs'))


def localize_controls(source: Path):
    """Expose Bunny touch labels to desktop ModKeybind and keep the mobile keys intact."""
    suffix = f'Mods.{source.name}.TouchButtons.hjson'
    for path in (source / 'Localization').rglob(f'*{suffix}'):
        # tML accepts lang/Mods.Name.* and lang_Mods.Name.*.
        if not path.is_file() or (path.name != suffix and not path.name.endswith('_' + suffix)):
            continue
        desktop = path.with_name(path.name.removesuffix('TouchButtons.hjson') + 'Keybinds.hjson')
        if not desktop.exists():
            shutil.copyfile(path, desktop)


def _version(path):
    return tuple(int(n) for n in path.name.split('.') if n.isdigit())


def _dotnet():
    return Path(os.environ['ProgramFiles']) / 'dotnet'


def _stable(folder, major=None):
    paths = (p for p in folder.glob('*') if re.fullmatch(r'[0-9]+[.]0[.][0-9]+', p.name)
             and (major is None or _version(p)[0] == major))
    return sorted(paths, key=_version, reverse=True)


def _reference_pack(root, major):
    for pack in _stable(root / 'packs/Microsoft.NETCore.App.Ref', major):
        refs = pack / 'ref' / f'net{major}.0'
        if (refs / 'System.Runtime.dll').is_file() and (refs / 'netstandard.dll').is_file():
            return refs
    return None


def installed_sdks(root):
    # A newer SDK can compile for the game's older runtime. Roslyn itself
    # must run against its own framework and have a compatible host installed.
    if not (root / 'dotnet.exe').is_file():
        return
    for sdk in _stable(root / 'sdk'):
        major = _version(sdk)[0]
        roslyn = sdk / 'Roslyn/bincore'
        if major < 8 or not all((roslyn / name).is_file() for name in (
                'csc.dll', 'Microsoft.CodeAnalysis.dll', 'Microsoft.CodeAnalysis.CSharp.dll')):
            continue
        try:
            config = json.loads((roslyn / 'csc.runtimeconfig.json').read_text('utf-8-sig'))['runtimeOptions']
            minimum = tuple(map(int, config['framework']['version'].split('.')))
        except (OSError, KeyError, TypeError, ValueError, AttributeError):
            continue
        if minimum[:2] != (major, 0) or not _reference_pack(root, major):
            continue
        if any(_version(p) >= minimum and (p / 'System.Private.CoreLib.dll').is_file()
               for p in _stable(root / 'shared/Microsoft.NETCore.App', major)):
            yield sdk


def select_sdk(minimum=8):
    for sdk in installed_sdks(_dotnet()):
        if _version(sdk)[0] >= minimum:
            return sdk
    raise ValueError(f'No complete .NET SDK {minimum} or newer found in {_dotnet()}. '
                     'The SDK needs Roslyn, its runtime and its reference pack.')


def framework_refs(major, install=None):
    pack = _reference_pack(_dotnet(), major)
    if pack:
        return sorted(pack.glob('*.dll'))
    if install is not None and major == 8:
        # A machine with only SDK 9/10 may have no .NET 8 targeting pack.
        # Select only managed assemblies listed by tML's own runtime.
        for runtime in _stable(install / 'dotnet/shared/Microsoft.NETCore.App', 8):
            try:
                deps = json.loads((runtime / 'Microsoft.NETCore.App.deps.json').read_text('utf-8-sig'))
                target = deps['targets'][deps['runtimeTarget']['name']]
                names = {name for entry in target.values() for name in entry.get('runtime', {})
                         if name.endswith('.dll') and Path(name).name == name}
            except (OSError, KeyError, TypeError, ValueError, AttributeError):
                continue
            required = {'System.Runtime.dll', 'System.Private.CoreLib.dll', 'netstandard.dll'}
            if required <= names and all((runtime / name).is_file() for name in names):
                return [runtime / name for name in sorted(names)]
    raise ValueError(f'Missing .NET {major} references. Check the SDK targeting pack and tModLoader installation.')


def run(args, cwd):
    # Steam sets DOTNET_ROLL_FORWARD=Disable for tML. Override it only
    # for our system SDK processes, including csc and the source adapter.
    if Path(args[0]) == _dotnet() / 'dotnet.exe':
        args = [args[0], '--roll-forward', 'LatestPatch', *args[1:]]
    result = subprocess.run([str(a) for a in args], cwd=cwd, creationflags=subprocess.CREATE_NO_WINDOW,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=90,
                            env=dict(os.environ, DOTNET_PROCESSOR_COUNT='2', DOTNET_CLI_TELEMETRY_OPTOUT='1'))
    message = result.stdout.decode('utf-8-sig', 'replace').strip()
    if result.returncode:
        raise ValueError(message[:1600] or f'.NET converter failed (exit code {result.returncode}).')
    return message


def compile_cs(output: Path, sources: list[Path], references: list[Path], *, executable=False,
               install=None, sdk=None):
    # Invoke Roslyn directly. No NuGet, restore, MSBuild targets or project files from mods.
    root = _dotnet()
    sdk = sdk or select_sdk()
    # tML loads the API and runs Convert.dll on its bundled .NET 8.
    # Standalone tools and synthetic mobile fixtures use the SDK's own runtime.
    target = 8 if install is not None else _version(sdk)[0]
    compiler = sdk / 'Roslyn/bincore/csc.dll'
    kind = 'exe' if executable else 'library'
    args = [root / 'dotnet.exe', compiler, '-nologo', '-nostdlib+', '-noconfig', '-utf8output',
            '-deterministic+', '-optimize+', '-langversion:12', '-target:' + kind, '-out:' + str(output.resolve())]
    assemblies = [*framework_refs(target, install), *references]
    run([*args, *('-r:' + str(f.resolve()) for f in assemblies), *(f.resolve() for f in sources)], output.parent)
    if executable:
        config = {'runtimeOptions': {'tfm': f'net{target}.0',
                  'framework': {'name': 'Microsoft.NETCore.App', 'version': f'{target}.0.0'}}}
        output.with_suffix('.runtimeconfig.json').write_text(json.dumps(config), encoding='utf-8')


def prepare_api(install, work):
    source = work / 'source' / API
    dll = source / (API + '.dll')
    if not dll.exists():
        source.mkdir(parents=True, exist_ok=True)
        refs = [install / 'tModLoader.dll']
        for name in ('FNA', 'ReLogic', 'TerrariaHooks', 'log4net'):
            refs.append(max((install / 'Libraries' / name).glob('*/' + name + '.dll')))
        compile_cs(dll, API_FILES, refs, install=install)
        shutil.copyfile(ROOT / 'ModSources/BlpcBunnyApi' / 'BUNNY-LOADER-NOTICE.md', source / 'BUNNY-LOADER-NOTICE.md')
        (source / 'build.txt').write_text('displayName = BLPC Bunny API\nversion = 1.2.0\n'
                                          'author = BLPC\nnoCompile = true\nsortAfter = SubworldLibrary\n', 'utf-8')
    return source


def tool(install, work):
    tools = work / 'converter'
    runner = tools / 'Convert.dll'
    if not runner.exists():
        tools.mkdir(exist_ok=True)
        cecil = sorted((install / 'Libraries/mono.cecil').glob('*/lib/netstandard2.0/Mono.Cecil.dll'))
        if not cecil:
            raise ValueError('Mono.Cecil was not found in the tModLoader libraries.')
        local = tools / 'Mono.Cecil.dll'
        shutil.copyfile(cecil[-1], local)
        compile_cs(runner, CONVERTER, [local], executable=True, install=install)
    return runner


def convert(install, work, source, data, report):
    runner = tool(install, work)
    api = prepare_api(install, work) / (API + '.dll')
    # Keep mobile code outside the source tree. Only the converted assembly goes into the .tmod.
    original = work / (source.name + '.mobile')
    with original.open('xb') as output:
        shutil.copyfileobj(data, output)
    target = source / (source.name + '.dll')
    message = run([install / 'dotnet/dotnet.exe', runner, install, api, original, target], runner.parent)
    if not target.is_file():
        raise ValueError('The converter did not produce a DLL.')
    report(message)

SOURCE_ADAPTER = Path(__file__).with_name('SourceAdapter.cs')


def adapt_package(install, work, source, report):
    from runtime.shaders import compile_effects
    compile_effects(source, report)
    if (source / (source.name + '.dll')).is_file():
        return
    root = _dotnet()
    sdk = select_sdk()
    roslyn = sdk / 'Roslyn/bincore'
    tools = work / 'source-adapter'
    runner = tools / 'Adapter.dll'
    if not runner.is_file():
        tools.mkdir(exist_ok=True)
        refs = [roslyn / 'Microsoft.CodeAnalysis.dll', roslyn / 'Microsoft.CodeAnalysis.CSharp.dll']
        for ref in refs:
            shutil.copyfile(ref, tools / ref.name)
        compile_cs(runner, [SOURCE_ADAPTER], refs, executable=True, sdk=sdk)
        report(f'Bunny C# adapter: .NET SDK {sdk.name}, game target net8.0')
    refs = [*framework_refs(8, install), install / 'tModLoader.dll']
    for name in ('FNA', 'ReLogic', 'TerrariaHooks', 'log4net'):
        refs.append(max((install / 'Libraries' / name).glob('*/' + name + '.dll')))
    report(run([root / 'dotnet.exe', runner, source, *refs], tools))

