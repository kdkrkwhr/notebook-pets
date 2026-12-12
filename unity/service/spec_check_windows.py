"""Run a fixed verifier with a fresh Windows AppContainer SID, no capabilities, and no children."""
from contextlib import ExitStack
import ctypes as c
from ctypes import wintypes as w
import msvcrt
import os
from pathlib import Path
import subprocess
import tempfile
import time
import uuid

PTR = c.c_void_p
SIZE = c.c_size_t
kernel = c.WinDLL('kernel32', use_last_error=True)
security = c.WinDLL('advapi32', use_last_error=True)
userenv = c.WinDLL('userenv', use_last_error=True)


class Startup(c.Structure):
    _fields_ = [('size', w.DWORD), ('reserved', PTR), ('desktop', PTR), ('title', PTR),
                ('geometry', w.DWORD * 7), ('flags', w.DWORD), ('show', w.WORD), ('padding', w.WORD),
                ('reserved2', PTR), ('stdin', w.HANDLE), ('stdout', w.HANDLE), ('stderr', w.HANDLE),
                ('attributes', PTR)]


class Child(c.Structure):
    _fields_ = [('process', w.HANDLE), ('thread', w.HANDLE), ('pid', w.DWORD), ('tid', w.DWORD)]


class Capabilities(c.Structure):
    _fields_ = [('sid', PTR), ('capabilities', PTR), ('count', w.DWORD), ('reserved', w.DWORD)]


def call(api, *args):
    if not api(*args):
        raise c.WinError(c.get_last_error())


def appcontainer(directory, argv, cwd, timeout):
    """The only ACL change is read/execute on this invocation's private staging tree."""
    with ExitStack() as scope:
        sid = PTR()
        name = 'NoteBuddy.SpecCheck.' + uuid.uuid4().hex
        hr = userenv.CreateAppContainerProfile(name, name, 'Temporary NoteBuddy checks', None, 0, c.byref(sid))
        if hr != 0:
            raise OSError(f'Could not create a sandbox identity ({hr}).')
        scope.callback(userenv.DeleteAppContainerProfile, name)
        scope.callback(security.FreeSid, sid)
        string = w.LPWSTR()
        call(security.ConvertSidToStringSidW, sid, c.byref(string))
        scope.callback(kernel.LocalFree, string)
        system = Path(os.environ['SystemRoot']) / 'System32'
        subprocess.run([str(system / 'icacls.exe'), str(directory), '/grant', f'*{string.value}:(OI)(CI)(RX)'],
                       check=True, capture_output=True, timeout=10, creationflags=subprocess.CREATE_NO_WINDOW)
        stdin = scope.enter_context(open(os.devnull, 'rb'))
        log = scope.enter_context(tempfile.TemporaryFile())
        handles = (w.HANDLE * 2)(msvcrt.get_osfhandle(stdin.fileno()), msvcrt.get_osfhandle(log.fileno()))
        for handle in handles:
            os.set_handle_inheritable(handle, True)
        size = SIZE()
        kernel.InitializeProcThreadAttributeList(None, 3, 0, c.byref(size))
        storage = c.create_string_buffer(size.value)
        call(kernel.InitializeProcThreadAttributeList, storage, 3, 0, c.byref(size))
        scope.callback(kernel.DeleteProcThreadAttributeList, storage)
        caps, no_children = Capabilities(sid, None, 0, 0), w.DWORD(1)
        # SECURITY_CAPABILITIES, CHILD_PROCESS_POLICY and HANDLE_LIST.
        for attribute, value in ((0x20009, caps), (0x2000E, no_children), (0x20002, handles)):
            call(kernel.UpdateProcThreadAttribute, storage, 0, SIZE(attribute), c.byref(value),
                 SIZE(c.sizeof(value)), None, None)
        startup = Startup(size=c.sizeof(Startup), flags=0x100, stdin=handles[0], stdout=handles[1],
                          stderr=handles[1], attributes=c.addressof(storage))
        info = Child()
        # No shell, inherited credentials, package configuration, PATH from the project, or network capability.
        env = c.create_unicode_buffer(
            f'LOCALAPPDATA={os.environ["LOCALAPPDATA"]}\0PATH={system}\0SystemRoot={system.parent}\0'
            f'TEMP={directory}\0TMP={directory}\0USERPROFILE={os.environ["USERPROFILE"]}\0')
        flags = 0x80000 | subprocess.DETACHED_PROCESS | 0x400  # extended startup + Unicode env
        call(kernel.CreateProcessW, argv[0], c.create_unicode_buffer(subprocess.list2cmdline(argv)),
             None, None, True, flags, env, str(cwd), c.byref(startup), c.byref(info))
        process = w.HANDLE(info.process)
        scope.callback(kernel.CloseHandle, process)
        kernel.CloseHandle(w.HANDLE(info.thread))
        end = time.monotonic() + timeout
        status = w.DWORD()
        try:
            while True:
                wait = kernel.WaitForSingleObject(process, 100)
                if wait == 0:
                    break
                if wait != 258:
                    raise c.WinError(c.get_last_error())
                if time.monotonic() >= end or os.fstat(log.fileno()).st_size > 1024 * 1024:
                    raise subprocess.TimeoutExpired(argv, timeout)
            call(kernel.GetExitCodeProcess, process, c.byref(status))
        except BaseException:
            kernel.TerminateProcess(process, 1)
            kernel.WaitForSingleObject(process, 5000)
            raise
        log.seek(0)
        return status.value, log.read(1024 * 1024)
