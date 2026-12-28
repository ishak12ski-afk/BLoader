"""Build BLPC-Play.exe with the location and digest of this signed Python install."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys
import tempfile


ROOT = Path(__file__).resolve().parents[1]


def build_launcher():
    windows = Path(os.environ['WINDIR'])
    compiler = windows / 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
    powershell = windows / 'System32/WindowsPowerShell/v1.0/powershell.exe'
    python = Path(sys.executable).resolve(strict=True)
    if python.name.lower() != 'python.exe':
        raise SystemExit('Run this build with python.exe from the Python Software Foundation.')
    digest = hashlib.sha256(python.read_bytes()).hexdigest()
    subprocess.run([
        str(powershell), '-NoProfile', '-NonInteractive', '-Command',
        "$sig = Get-AuthenticodeSignature -LiteralPath $env:BLPC_BUILD_PYTHON; "
        "if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch "
        "'(^|, )CN=Python Software Foundation(,|$)') { throw 'Unverified Python binary' }",
    ], env=dict(os.environ, BLPC_BUILD_PYTHON=str(python)), check=True,
        creationflags=subprocess.CREATE_NO_WINDOW)

    output = ROOT / 'BLPC-Play.exe'
    icon = ROOT / 'desktop/Launcher/BLPC.ico'
    with tempfile.TemporaryDirectory(prefix='blpc-play-', dir=ROOT) as staging:
        candidate = Path(staging) / output.name
        resource = Path(staging) / 'python.txt'
        resource.write_text(f'{python}\n{digest}\n', encoding='utf-8')
        subprocess.run([
            str(compiler), '/nologo', '/warnaserror+', '/codepage:65001', '/target:winexe',
            '/platform:anycpu', '/optimize+',
            f'/resource:{resource},BLPC.python', f'/win32icon:{icon}', f'/out:{candidate}',
            str(ROOT / 'desktop/Game/TerrariaDiscovery.cs'), str(ROOT / 'runtime/Play.cs'),
        ], cwd=ROOT, check=True, creationflags=subprocess.CREATE_NO_WINDOW)
        if output.exists():
            backup = output.with_suffix('.previous.exe')
            if not backup.exists():
                output.rename(backup)
                try:
                    candidate.rename(output)
                except OSError:
                    backup.rename(output)
                    raise
                print(f'Previous build saved as {backup.name}')
            else:
                candidate.replace(output)
        else:
            candidate.rename(output)
    print(f'Built {output.name}')


if __name__ == '__main__':
    build_launcher()
