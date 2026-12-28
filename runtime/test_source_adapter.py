"""Run the C# source adapter with the runtime policy inherited from Steam tML."""
import argparse
import json
import os
from pathlib import Path
import sys
import tempfile
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from runtime import binary


def check(install, sdk):
    major = binary._version(sdk)[0]
    stable = binary._stable

    def only_selected(folder, requested=None):
        versions = stable(folder, requested)
        if not folder.is_relative_to(binary._dotnet()):
            return versions
        if folder.name == 'sdk':
            return [v for v in versions if v == sdk]
        return [v for v in versions if binary._version(v)[0] == major]

    with tempfile.TemporaryDirectory(prefix='blpc-source-adapter-') as folder:
        work = Path(folder).resolve()
        source = work / 'Probe'
        source.mkdir()
        probe = source / 'Probe.cs'
        probe.write_text('using Terraria; class Probe { public bool Test(Tile tile) => tile.active(); }', 'utf-8')
        with patch.dict(os.environ, DOTNET_ROLL_FORWARD='Disable'), patch.object(binary, '_stable', only_selected):
            binary.adapt_package(install, work, source, print)
            binary.prepare_api(install, work)
            tool = binary.tool(install, work)
            for dll, target in ((tool, 8), (work / 'source-adapter/Adapter.dll', major)):
                config = json.loads(dll.with_suffix('.runtimeconfig.json').read_text('utf-8'))
                if config['runtimeOptions']['tfm'] != f'net{target}.0':
                    raise RuntimeError(f'Wrong target framework for {dll.name}')
            if os.environ['DOTNET_ROLL_FORWARD'] != 'Disable':
                raise RuntimeError('The adapter changed the game runtime policy.')
        if 'tile.HasTile' not in probe.read_text('utf-8-sig'):
            raise RuntimeError('The C# source adapter did not translate the tile access.')
        print(f'Source adapter and compiler checks passed with only SDK {sdk.name}.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('install', type=Path)
    install = parser.parse_args().install.resolve()
    sdks = list(binary.installed_sdks(binary._dotnet()))
    if not sdks:
        parser.exit(1, 'No suitable .NET SDK to test.')
    for sdk in sdks:
        check(install, sdk)
