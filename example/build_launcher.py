"""Compile the Windows shortcut and bind it to this exact BLPCExample.tmod."""
import hashlib
import os
from pathlib import Path
import subprocess
import tempfile


ROOT = Path(__file__).resolve().parents[1]


def build_launcher():
    mods = ROOT / "ExampleMod-PC" / "Mods"
    mod = mods / "BLPCExample.tmod"
    compiler = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework/v4.0.30319/csc.exe"
    output = ROOT / "BLPC-Example.exe"
    icon = ROOT / "desktop/Launcher/BLPC.ico"
    with tempfile.TemporaryDirectory(prefix="blpc-launcher-") as staging:
        digest = Path(staging) / "BLPCExample.sha256"
        digest.write_bytes(hashlib.sha256(mod.read_bytes()).digest())
        subprocess.run([
            str(compiler), "/nologo", "/warnaserror+", "/codepage:65001", "/target:winexe",
            "/platform:anycpu", "/optimize+", "/reference:System.Windows.Forms.dll",
            f"/resource:{digest},{digest.name}", f"/win32icon:{icon}", f"/out:{output}",
            str(ROOT / "desktop/Game/TerrariaDiscovery.cs"), str(ROOT / "example/Play.cs"),
        ], cwd=ROOT, check=True)
    enabled = mods / "enabled.json"
    if not enabled.exists():
        enabled.write_text('["BLPCExample"]\n', encoding="utf-8")
    print(f"Built {output.name} for {mod.name}")


if __name__ == "__main__":
    build_launcher()
