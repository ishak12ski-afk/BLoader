"""Compare the public names in local BunnyLoader C# sources with the current PC converter.

Run python -I -B -X utf8 runtime/tests/api_coverage.py <tML folder> [--list-missing].
Requires SDK 10 or newer for C# 14 parsing. Compiles no mobile code.
"""
import argparse
from pathlib import Path
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))
from runtime import binary


def inspect(install, work, missing):
    dotnet = binary._dotnet()
    sdk = binary.select_sdk(minimum=10)
    major = binary._version(sdk)[0]
    roslyn = sdk / 'Roslyn/bincore'
    cecil = max((install / 'Libraries/mono.cecil').glob('*/lib/netstandard2.0/Mono.Cecil.dll'), default=None)
    if not cecil:
        raise ValueError('Mono.Cecil.dll was not found in the supplied tModLoader directory.')
    api = binary.prepare_api(install, work) / (binary.API + '.dll')
    tool = work / 'ApiCoverage.dll'
    # Compile into the same assembly as Converter to use its exact DesktopName rules.
    refs = [*binary.framework_refs(major), cecil, roslyn / 'Microsoft.CodeAnalysis.dll',
            roslyn / 'Microsoft.CodeAnalysis.CSharp.dll']
    binary.run([dotnet / 'dotnet.exe', roslyn / 'csc.dll', '-nostdlib+', '-noconfig', '-nologo',
                '-langversion:14', '-target:exe', '-utf8output', '-out:' + str(tool),
                *('-r:' + str(path) for path in refs), Path(__file__).resolve().with_name('ApiCoverage.cs'),
                *binary.CONVERTER], work)
    tool.with_suffix('.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net%d.0","framework":{"name":"Microsoft.NETCore.App","version":"%d.0.0"}}}' % (major, major),
        encoding='utf-8')
    libs = [install / 'tModLoader.dll', api]
    for name in ('FNA', 'ReLogic', 'TerrariaHooks', 'log4net', 'Newtonsoft.Json'):
        files = sorted((install / 'Libraries' / name).rglob(name + '.dll'))
        if name == 'Newtonsoft.Json':
            files = [path for path in files if path.parent.name == 'net6.0']
        if files:
            libs.append(files[-1])
    return binary.run([binary._dotnet() / 'dotnet.exe', tool, roslyn, cecil,
                       ROOT / 'upstream-bunny-loader/app', str(int(missing)), *libs], work)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('install', type=Path, help='Folder containing tModLoader.dll')
    parser.add_argument('--list-missing', action='store_true', help='Print unmatched type names')
    args = parser.parse_args()
    try:
        with tempfile.TemporaryDirectory(prefix='blpc-coverage-') as temp:
            print(inspect(args.install.resolve(), Path(temp), args.list_missing).replace('\r', ''))
    except (ValueError, OSError) as exc:
        parser.exit(1, f'BLPC API coverage failed. {exc}\n')


if __name__ == '__main__':
    main()
