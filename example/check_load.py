"""Windows load test. Keep tML's forced console on a separate temporary desktop."""
import ctypes as c
from ctypes import wintypes as w
import json
import os
from pathlib import Path
import subprocess
import sys
import uuid


EXAMPLE_MARKERS = (
    'BLPC ready: 22 items, 22 recipes, 4 projectiles. Missing recipes: []',
    'BLPC starter: ExampleSword x1, ExampleWings x1, ExampleWorkbench x1, ExampleItem x100',
)


class StartupInfo(c.Structure):
    _fields_ = [('cb', w.DWORD), ('reserved', w.LPWSTR), ('desktop', w.LPWSTR),
                ('title', w.LPWSTR), ('geometry', w.DWORD * 7), ('flags', w.DWORD),
                ('show', w.WORD), ('reserved_size', w.WORD), ('reserved_ptr', c.c_void_p),
                ('streams', w.HANDLE * 3)]


class ProcessInfo(c.Structure):
    _fields_ = [('process', w.HANDLE), ('thread', w.HANDLE), ('pid', w.DWORD), ('tid', w.DWORD)]


def check(install, profile):
    mod = profile / 'Mods' / 'BLPCExample.tmod'
    if not mod.is_file() or json.loads(mod.with_name('enabled.json').read_text('utf-8-sig')) != ['BLPCExample']:
        raise ValueError('Expected the isolated BLPCExample profile.')
    return check_server(install, profile, ['BLPCExample'])


def check_server(install, profile, names, extra_markers=(), *, timeout=60):
    if not names or not names[0]:
        raise ValueError('A mod ID is mandatory for -testservermodloading.')
    runtime = install / 'dotnet' / 'dotnet.exe'
    log = install / 'tModLoader-Logs' / 'server.log'
    previous = log.stat().st_mtime_ns if log.exists() else None
    (profile / 'Workshop').mkdir(exist_ok=True)
    os.environ['PATH'] = str(install / 'Libraries' / 'Native' / 'Windows') + os.pathsep + os.environ['PATH']
    os.environ['DOTNET_PROCESSOR_COUNT'] = '2'
    # tML accepts exactly one ID here. It adds that ID to the mods in enabled.json.
    args = [str(runtime), 'tModLoader.dll', '-server', '-nosteam', '-testservermodloading', names[0],
            '-tmlsavedirectory', str(profile), '-modpath', str(profile / 'Mods'),
            '-steamworkshopfolder', str(profile / 'Workshop')]
    line = c.create_unicode_buffer(subprocess.list2cmdline(args))
    user = c.WinDLL('user32', use_last_error=True)
    kernel = c.WinDLL('kernel32', use_last_error=True)
    user.CreateDesktopW.restype = w.HANDLE
    user.CreateDesktopW.argtypes = (w.LPCWSTR, w.LPCWSTR, c.c_void_p, w.DWORD, w.DWORD, c.c_void_p)
    user.CloseDesktop.argtypes = (w.HANDLE,)
    kernel.CreateProcessW.argtypes = (w.LPCWSTR, w.LPWSTR, c.c_void_p, c.c_void_p, w.BOOL, w.DWORD,
                                     c.c_void_p, w.LPCWSTR, c.POINTER(StartupInfo), c.POINTER(ProcessInfo))
    kernel.WaitForSingleObject.argtypes = (w.HANDLE, w.DWORD)
    kernel.GetExitCodeProcess.argtypes = (w.HANDLE, c.POINTER(w.DWORD))
    kernel.TerminateProcess.argtypes = (w.HANDLE, w.UINT)
    kernel.CloseHandle.argtypes = (w.HANDLE,)
    name = 'BLPC-Test-' + uuid.uuid4().hex
    # DESKTOP_CREATEWINDOW | DESKTOP_READOBJECTS | DESKTOP_WRITEOBJECTS. Never switch to it.
    desktop = user.CreateDesktopW(name, None, None, 0, 0x83, None)
    if not desktop:
        raise c.WinError(c.get_last_error())
    try:
        startup = StartupInfo(cb=c.sizeof(StartupInfo), desktop=name, flags=1, show=0)
        child = ProcessInfo()
        flags = subprocess.CREATE_NO_WINDOW | subprocess.BELOW_NORMAL_PRIORITY_CLASS
        if not kernel.CreateProcessW(str(runtime), line, None, None, False, flags, None,
                                     str(install), c.byref(startup), c.byref(child)):
            raise c.WinError(c.get_last_error())
        try:
            if kernel.WaitForSingleObject(child.process, timeout * 1000) != 0:
                kernel.TerminateProcess(child.process, 1)
                kernel.WaitForSingleObject(child.process, 5000)
                raise TimeoutError(f'tML loading took over {timeout} seconds. Inspect server.log.')
            code = w.DWORD()
            if not kernel.GetExitCodeProcess(child.process, c.byref(code)):
                raise c.WinError(c.get_last_error())
            print('tML server load test exit code:', code.value)
            if code.value:
                return 1
            if not log.exists() or log.stat().st_mtime_ns == previous:
                raise RuntimeError('Missing fresh tModLoader server.log')
            report = log.read_text(encoding='utf-8-sig')
            markers = [f'Saves Are Located At: {profile}']
            markers.extend(f'[tML]: Finalizing Content: {name} (' for name in names)
            if 'BLPCExample' in names:
                markers.extend(EXAMPLE_MARKERS)
            markers.extend(extra_markers)
            markers.append('Mod Load Completed')
            for marker in markers:
                if marker not in report:
                    raise RuntimeError(f'Missing in server.log: {marker}')
                print(marker)
            return 0
        finally:
            kernel.CloseHandle(child.thread)
            kernel.CloseHandle(child.process)
    finally:
        user.CloseDesktop(desktop)


if __name__ == '__main__':
    root = Path(__file__).resolve().parents[1]
    sys.exit(check(Path(sys.argv[1]).resolve(), root / 'ExampleMod-PC'))
