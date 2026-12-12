"""Project boundaries shared by scanning, saving, review and execution."""
from contextlib import contextmanager, ExitStack
import hashlib
import os
from pathlib import Path
import re
import stat
import unicodedata

from buddy_locale import spec_text

EXCLUDED = frozenset('node_modules obj bin build builds dist target library temp logs artifacts packages-cache '
                     'venv __pycache__ coverage vendor backups save-guard state notebook notebooks notes '
                     'credentials secrets private diary diaries journals'.split())
PROTECTED = frozenset('package-lock.json yarn.lock pnpm-lock.yaml poetry.lock uv.lock pipfile.lock cargo.lock '
                      'go.sum agents.md claude.md gemini.md'.split())
SECRET_NAME = re.compile(r'(?:credential|secret|password|passwd|(?:^|[-._])(?:keys?|tokens?|auth|access|'
                         r'accounts?|id_rsa|id_ed25519|notes?|notebook|diary|journal|local|config\.local)(?:[-._]|$)|'
                         r'buddy-unity|service[-_]?account|api[-_]?key)', re.I)
SECRET_CONTENT = re.compile(r'-----BEGIN [^-\n]*PRIVATE KEY|(?:api[_-]?key|secret|password|passwd|token|'
                            r'database[_-]?url|connection[_-]?string|private[_-]?key)["\x27]?\s*[:=]\s*["\x27]?\S{4}|'
                            r'\b(?:sk-|gh[pousr]_|github_pat_|AKIA|xox[baprs]-)[\w-]{12,}|'
                            r'\b(?:postgres(?:ql)?|mongodb(?:\+srv)?|mysql|redis)://[^/\s]+@', re.I)
RESERVED = re.compile(r'^(?:con|prn|aux|nul|com[0-9¹²³]|lpt[0-9¹²³]|conin\$|conout\$)(?:\.|$)', re.I)
SOURCE_EXT = frozenset('.py .pyi .js .jsx .mjs .cjs .ts .tsx .cs .c .cpp .h .hpp .java .kt .go .rs .rb '
                       '.swift .php .gd .lua .html .css .scss .vue .svelte .dart .sql .sh .ps1 .scala'.split())
MAX_SOURCE = 128 * 1024


def invalid_text(value):
    return any(c not in '\n\t' and unicodedata.category(c) in ('Cc', 'Cf', 'Cs', 'Zl', 'Zp') for c in value)


def component(name):
    if (not name or name[-1] in ' .' or name != name.strip() or RESERVED.match(name)
            or re.search(r'[\\/:*?"<>|\x00-\x1f]', name) or invalid_text(name)):
        raise ValueError(spec_text('unsafe'))


def ordinary(path, *, directory=False, optional=False):
    """Never follow a reparse point, including a broken link or a junction."""
    try:
        info = path.lstat()
    except FileNotFoundError:
        if optional:
            return None
        raise ValueError(spec_text('changed')) from None
    if (getattr(info, 'st_file_attributes', 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT
            or not (stat.S_ISDIR if directory else stat.S_ISREG)(info.st_mode)
            or (not directory and info.st_nlink != 1)):
        raise ValueError(spec_text('unsafe'))
    return info


def identity(path):
    info = ordinary(path, directory=True)
    return f'{info.st_dev}:{info.st_ino}'


def folder(raw, store, *, save=False):
    error = spec_text('save_folder' if save else 'workspace')
    if not isinstance(raw, str) or not raw or len(raw) > 1600 or raw.startswith(('\\', '//')):
        raise ValueError(error)
    path = Path(raw)
    if not path.is_absolute() or path == Path(path.anchor) or '..' in path.parts:
        raise ValueError(error)
    current = Path(path.anchor)
    try:
        ordinary(current, directory=True)
        for name in path.parts[1:]:
            component(name)
            if name.lower() in ('.git', '.ssh', '.aws', '.codex', '.claude', 'save-guard'):
                raise ValueError(spec_text('unsafe'))
            current /= name
            ordinary(current, directory=True, optional=save)
        canonical = path.resolve(strict=not save)
        if (canonical != path or canonical.is_relative_to(store) or store.is_relative_to(canonical)
                or canonical == Path.home().resolve() or (canonical / 'buddy-unity-v1.sqlite3').exists()):
            raise ValueError(spec_text('unsafe'))
        return canonical
    except (OSError, RuntimeError) as exc:
        raise ValueError(error) from exc


def target(root, name, *, new=False):
    """Require literal project-relative paths. New files require an ordinary, existing parent."""
    if not isinstance(name, str) or not name or len(name) > 300 or name.startswith('/') or '\\' in name:
        raise ValueError(spec_text('files'))
    parts = name.split('/')
    path = root
    for part in parts:
        component(part)
        if part.startswith('.') or part.lower() in EXCLUDED | PROTECTED or SECRET_NAME.search(part):
            raise ValueError(spec_text('unsafe'))
        path /= part
        if path != root / name:
            ordinary(path, directory=True)
            if os.path.lexists(path / '.git') or os.path.lexists(path / 'buddy-unity-v1.sqlite3'):
                raise ValueError(spec_text('unsafe'))
    if path.suffix.lower() not in SOURCE_EXT | {'.md', '.rst'}:
        raise ValueError(spec_text('files'))
    info = ordinary(path, optional=new)
    if (new and info is not None) or path.resolve(strict=not new) != path:
        raise ValueError(spec_text('files'))
    return path


def source(path):
    info = ordinary(path)
    if info.st_size > MAX_SOURCE:
        raise ValueError(spec_text('files'))
    with path.open('rb') as file:
        if not os.path.samestat(info, os.fstat(file.fileno())):
            raise ValueError(spec_text('changed'))
        data = file.read(MAX_SOURCE + 1)
    text = data.decode('utf-8-sig')
    if len(data) > MAX_SOURCE or '\x00' in text or SECRET_CONTENT.search(text):
        raise ValueError(spec_text('unsafe'))
    return data


def digest(data):
    return hashlib.sha256(data).hexdigest()


@contextmanager
def pin_directories(path, *, create=False):
    """Pin ordinary Windows ancestors against deletion/rename while creating or opening a file."""
    if os.name == 'nt':
        import ctypes
        from ctypes import wintypes as wt
        kernel = ctypes.WinDLL('kernel32', use_last_error=True)
        open_dir = kernel.CreateFileW
        open_dir.argtypes = (wt.LPCWSTR, wt.DWORD, wt.DWORD, wt.LPVOID, wt.DWORD, wt.DWORD, wt.HANDLE)
        open_dir.restype = wt.HANDLE
        kernel.CloseHandle.argtypes = (wt.HANDLE,)
    with ExitStack() as stack:
        current = Path(path.anchor)
        for name in path.parts[1:]:
            current /= name
            if create:
                current.mkdir(exist_ok=True)
            if os.name == 'nt':
                # READ_ATTRIBUTES, share read/write only, OPEN_EXISTING, BACKUP_SEMANTICS | OPEN_REPARSE_POINT.
                handle = open_dir(str(current), 0x80, 3, None, 3, 0x02200000, None)
                if handle == wt.HANDLE(-1).value:
                    raise ctypes.WinError(ctypes.get_last_error())
                stack.callback(kernel.CloseHandle, handle)
            ordinary(current, directory=True)
        yield
