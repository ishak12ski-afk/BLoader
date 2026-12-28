"""Translate additive Bunny screen effects to FNA Effect bytecode at import time."""
import os
from pathlib import Path
import re
import subprocess
import tempfile


def translate(s):
    s = s.replace('#include <bl/screen>', '')
    if '#' in s or '\\' in s:
        raise ValueError('unsupported preprocessor directive')
    samplers = re.findall(r'uniform\s+sampler2D\s+(\w+)\s*;', s)
    if len(samplers) > 3:
        raise ValueError('too many texture inputs')
    for slot, name in enumerate(samplers, 1):
        s = re.sub(r'uniform\s+sampler2D\s+' + name + r'\s*;', f'sampler2D {name} : register(s{slot});', s)
    # SpriteBatch blends this pass over the existing screen. Preserve the
    # original RGB contribution without sampling the active render target.
    s = re.sub(r'\bblScreen\([^;]*\);', 'float4(0,0,0,0);', s)
    s = re.sub(r'\bvec([234])\b', r'float\1', s)
    s = re.sub(r'\bfloat([234])\(([^(),;\n]+)\)', r'((float\1)(\2))', s)
    s = re.sub(r'\bfract\b', 'frac', s)
    s = re.sub(r'\bmix\b', 'lerp', s)
    s = re.sub(r'\btexture\(', 'tex2D(', s)
    s = re.sub(r'\brefract\b', 'shiftAmount', s)
    s = re.sub(r'\bvoid\s+main\s*\(\s*\)\s*\{', '''float4 blRect;
float4 Render(float2 uv : TEXCOORD0) : COLOR0 {
    float2 vUV = blRect.xy + uv * blRect.zw;
    vUV.y = 1 - vUV.y;''', s)
    s = re.sub(r'fragColor\s*=\s*([^;]+);\s*(?:return\s*;)?', r'return \1;\n', s)
    s = re.sub(r'any\(lessThan\(pixel, (.*?)\)\)', r'any(pixel < \1)', s)
    s = re.sub(r'any\(greaterThan\(pixel, (.*?)\)\)', r'any(pixel > \1)', s)
    return s + '\ntechnique Desktop { pass P { PixelShader = compile ps_3_0 Render(); } }\n', samplers


def compile_effects(source, report):
    files = sorted(source.rglob('*.frag'))
    if not files:
        return
    kits = Path(os.environ['ProgramFiles(x86)']) / 'Windows Kits/10/bin'
    fxc = max(kits.glob('*/x64/fxc.exe'), default=None)
    for path in files:
        try:
            if not fxc:
                raise ValueError('Windows SDK fxc.exe missing')
            if path.stat().st_size > 256 * 1024:
                raise ValueError('shader exceeds 256 KiB')
            code = path.read_text('utf-8-sig')
            if 'blScreen(' in code and not re.search(r'fragColor\s*=\s*vec4\s*\(\s*\w+\.rgb\s*\+', code):
                raise ValueError('screen sampling requires a separate renderer')
            fx, names = translate(code)
            with tempfile.TemporaryDirectory() as folder:
                tmp = Path(folder)
                (tmp / 'pass.fx').write_text(fx, 'utf8')
                result = subprocess.run([fxc, '/nologo', '/T', 'fx_2_0', '/Fo', 'pass.bin', 'pass.fx'],
                    cwd=tmp, capture_output=True, timeout=15, creationflags=subprocess.CREATE_NO_WINDOW)
                if result.returncode:
                    raise ValueError((result.stderr or result.stdout).decode('utf8','replace')[:400])
                with path.with_suffix('.blfx').open('xb') as out:
                    out.write((','.join(names)+'\n').encode('utf8'))
                    out.write((tmp / 'pass.bin').read_bytes())
            report(f'{path.name}: desktop FX compiled ({len(names)} samplers)')
        except (ValueError, OSError, subprocess.TimeoutExpired) as e:
            report(f'{path.name}: using graphics fallback ({e})')
        finally:
            path.unlink()  # temporary extracted input, original .bl stays intact
