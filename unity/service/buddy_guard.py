"""Version checks, rolling SQLite snapshots and offline recovery for one profile."""
from contextlib import closing, contextmanager, ExitStack, nullcontext
from hashlib import sha256
import os
from pathlib import Path
import re
import shutil
import sqlite3
import time
from urllib.parse import quote

from domain import GameError
from runtime import store_lock


SCHEMA_VERSION = 1
LIMIT = 3
SAVE = re.compile(r'notebuddy-save-(\d{20})-(legacy|[0-9a-f]{32})-([0-9a-f]{24})-([0-9a-f]{64})\.sqlite3')
RESET = re.compile(r'notebuddy-reset-([0-9]{12})-[0-9]{8}-[0-9]{6}-([0-9a-f]{32})\.sqlite3')
COLUMNS = {
    'drawings': 'id image_hash image recipe recipe_hash species element',
    'companion': 'slot draft_id core zone x z',
    'notebook_reset': 'slot notebook_id backup_name',
    'ai_profiles': 'provider path model active',
    'ai_drawing_designs': 'draft_id recipe_hash',
    'modular_figurines': 'draft_id design design_hash',
    'basic_figurines': 'draft_id design design_hash mapper_version',
    'notebook_mode': 'slot mode',
    'buddy_interactions': 'draft_id request_id op argument accepted line',
    'buddy_work': 'draft_id work_id mode message language result elapsed_seconds rating reward_coins reward_xp rate_id tip_id',
    'buddy_work_refusals': 'draft_id request_id arguments reason',
    'spec_folders': 'notebook_id workspace root_key save_path anchor anchor_key auto',
    'buddy_specs': 'draft_id notebook_id spec_id message state data saved_path',
    'adventure_receipts': 'draft_id request_id arguments accepted line',
    'memory_quotes': 'draft_id turn_id speaker text',
    'unity_adventure_lab': 'slot source',
    'unity_lab_rebirth': 'slot request_id old_notebook draft_id new_notebook',
}


class Damaged(ValueError):
    pass


class Incompatible(ValueError):
    pass


def corruption(exc):
    return getattr(exc, 'sqlite_errorcode', 0) & 255 in (sqlite3.SQLITE_CORRUPT, sqlite3.SQLITE_NOTADB)


def digest(file):
    with file.open('rb') as stream:
        h = sha256()
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(block)
        return h.hexdigest()


def flush(path):
    with path.open('rb+') as stream:
        os.fsync(stream.fileno())


def filesystem_path(path):
    if os.name != 'nt':
        return path
    name = os.path.abspath(path)
    if name.startswith('\\\\?\\'):
        return Path(name)
    if name.startswith('\\\\'):
        return Path('\\\\?\\UNC\\' + name[2:])
    return Path('\\\\?\\' + name)


def immutable_uri(path):
    if os.name == 'nt':
        # A raw '?' in the Windows device prefix would begin SQLite's query.
        # Encode the native path, including UNC separators and user folder names.
        return 'file:' + quote(str(filesystem_path(path)), safe='') + '?mode=ro&immutable=1'
    return path.resolve().as_uri() + '?mode=ro&immutable=1'


def archives(folder, pattern):
    folder = filesystem_path(folder)
    if not folder.is_dir():
        return []
    return sorted(p for p in folder.iterdir() if pattern.fullmatch(p.name) and p.is_file())


def has_history(store):
    return bool(archives(store / 'save-guard', SAVE) or archives(store / 'backups', RESET))


@contextmanager
def lease(folder, exclusive=False):
    # Normal readers/writers may overlap even while a CLI is running. Replacing
    # the database and its sidecars requires that every such handle has closed.
    with (folder / '.active').open('a+b') as stream:
        if os.name == 'nt':
            import ctypes
            import msvcrt
            from ctypes import wintypes
            kernel = ctypes.WinDLL('kernel32', use_last_error=True)
            handle = wintypes.HANDLE(msvcrt.get_osfhandle(stream.fileno()))
            overlap = ctypes.create_string_buffer(32)
            if not kernel.LockFileEx(handle, 3 if exclusive else 1, 0, 1, 0, ctypes.byref(overlap)):
                raise ValueError('다른 공책 요청이 끝난 뒤 다시 열어 주세요.')
            # Closing the file releases the lock, also after a process crash.
        else:
            import fcntl
            try:
                fcntl.flock(stream.fileno(), (fcntl.LOCK_EX if exclusive else fcntl.LOCK_SH) | fcntl.LOCK_NB)
            except BlockingIOError as exc:
                raise ValueError('다른 공책 요청이 끝난 뒤 다시 열어 주세요.') from exc
        yield


class NotebookGuard:
    def __init__(self, path, application_id, initialize, check_profile, check_data):
        self.path = filesystem_path(path)
        self.folder = self.path.parent / 'save-guard'
        self.reset_folder = self.path.parent / 'backups'
        self.application_id = application_id
        self.initialize = initialize
        self.check_profile = check_profile
        self.check_data = check_data

    def connect(self, path):
        db = sqlite3.connect(path, timeout=3, isolation_level=None, uri=isinstance(path, str))
        db.row_factory = sqlite3.Row
        db.execute('PRAGMA foreign_keys=ON')
        return db

    def verify(self, db, deep):
        if db.execute('PRAGMA application_id').fetchone()[0] != self.application_id:
            raise Incompatible('다른 형식의 저장 파일입니다. 원본을 유지했습니다.')
        if db.execute('PRAGMA user_version').fetchone()[0] != SCHEMA_VERSION:
            raise Incompatible('이 저장 파일은 다른 버전에서 만들어졌습니다.')
        tables = {r[0] for r in db.execute("SELECT name FROM sqlite_master WHERE type='table'")}
        if not {'drawings', 'companion'} <= tables:
            raise Damaged('공책의 필수 테이블을 확인할 수 없습니다.')
        for table in tables & COLUMNS.keys():
            columns = {r[1] for r in db.execute(f'PRAGMA table_info({table})')}
            if not set(COLUMNS[table].split()) <= columns:
                raise Damaged('공책의 저장 항목을 확인할 수 없습니다.')
        self.check_profile(db)  # An intact notebook from another profile must never be replaced.
        if deep:
            if db.execute('PRAGMA quick_check').fetchone()[0] != 'ok' or db.execute('PRAGMA foreign_key_check').fetchone():
                raise Damaged('공책 데이터의 무결성을 확인할 수 없습니다.')
            try:
                self.check_data(db)
            except Incompatible:
                raise
            except (KeyError, IndexError, TypeError, ValueError, AttributeError, OverflowError) as exc:
                raise Damaged('공책에 저장된 그림 또는 게임 기록을 읽을 수 없습니다.') from exc

    def open_live(self, deep):
        missing = not self.path.exists()
        if missing or self.path.stat().st_size == 0:
            if not missing or has_history(self.path.parent):
                raise Damaged('공책 파일이 비어 있거나 사라졌습니다.')
        db = self.connect(self.path)
        try:
            if missing:
                self.initialize(db)
            db.execute('BEGIN')
            self.verify(db, deep)
            db.rollback()
            return db
        except BaseException:
            db.close()
            raise

    def prune(self, newest, epoch, reset_name):
        saves = archives(self.folder, SAVE)
        resets = archives(self.reset_folder, RESET)
        pinned = {newest, self.reset_folder / reset_name}
        same_epoch = [p for p in saves if SAVE.fullmatch(p.name)[2] == epoch]
        candidates = sorted([*same_epoch, *resets], key=lambda p: (p.stat().st_mtime_ns, p.name), reverse=True)
        keep = set(p for p in candidates if p in pinned)
        for p in candidates:
            if len(keep) < LIMIT:
                keep.add(p)
        for p in [*saves, *resets]:
            if p not in keep:
                p.unlink()

    def checkpoint(self, op):
        # A read transaction pins a consistent source while SQLite copies all
        # tables, including chats, inactive drawings and extension tables.
        with closing(self.connect(self.path)) as source:
            source.execute('BEGIN')
            self.verify(source, False)
            saved = source.execute("SELECT 1 FROM sqlite_master WHERE name='notebook_reset'").fetchone()
            epoch, reset_name = source.execute('SELECT notebook_id,backup_name FROM notebook_reset WHERE slot=1').fetchone() if saved else ('legacy', '')
            if not re.fullmatch(r'legacy|[0-9a-f]{32}', epoch):
                raise Damaged('공책 번호를 확인할 수 없습니다.')
            # In rollback mode SQLite increments the header change counter on
            # each commit. Include the WAL stamp for imported WAL-mode profiles.
            with self.path.open('rb') as stream:
                header = stream.read(100)
                stat = os.fstat(stream.fileno())
            wal = Path(str(self.path) + '-wal')
            stamp = f'{stat.st_ino}:{stat.st_size}:{stat.st_mtime_ns}'
            if wal.exists():
                wal_stat = wal.stat()
                stamp += f':{wal_stat.st_mtime_ns}:{wal_stat.st_size}'
            source_key = sha256(header + stamp.encode()).hexdigest()[:24]
            saves = archives(self.folder, SAVE)
            if saves:
                match = SAVE.fullmatch(saves[-1].name)
                if match[2] == epoch and match[3] == source_key and (op != 'load' or digest(saves[-1]) == match[4]):
                    self.prune(saves[-1], epoch, reset_name)
                    return
                # Movement writes can be frequent. The next load or substantive
                # action checkpoints the current coordinates without this delay.
                if op == 'position' and match[2] == epoch and time.time_ns() - int(match[1]) < 60_000_000_000:
                    return
            tmp = self.folder / '.snapshot.tmp'
            tmp.unlink(missing_ok=True)
            try:
                with closing(self.connect(tmp)) as dest:
                    source.backup(dest)
                    self.verify(dest, True)
                flush(tmp)
                checksum = digest(tmp)
                seq = max(time.time_ns(), int(SAVE.fullmatch(saves[-1].name)[1]) + 1 if saves else 0)
                new = self.folder / f'notebuddy-save-{seq:020d}-{epoch}-{source_key}-{checksum}.sqlite3'
                os.replace(tmp, new)
                self.prune(new, epoch, reset_name)
            finally:
                tmp.unlink(missing_ok=True)

    def recover(self):
        if self.path.is_file():
            with self.path.open('rb') as stream:
                header = stream.read(100)
            # SQLite may fail before PRAGMA can read an otherwise recognizable
            # foreign application's header. Its backup history is not ours.
            if len(header) >= 72 and header.startswith(b'SQLite format 3\0'):
                if int.from_bytes(header[68:72], 'big') != self.application_id:
                    raise Incompatible('다른 형식의 저장 파일입니다. 원본을 유지했습니다.')
                if int.from_bytes(header[60:64], 'big') != SCHEMA_VERSION:
                    raise Incompatible('이 저장 파일은 다른 버전에서 만들어졌습니다.')
        saves = archives(self.folder, SAVE)
        if not saves:
            raise Damaged('복구할 수 있는 자동 백업이 없습니다. 공책 원본을 보존했습니다.')
        epoch = SAVE.fullmatch(saves[-1].name)[2]
        resets = archives(self.reset_folder, RESET)
        if resets and resets[-1].stat().st_mtime_ns > int(SAVE.fullmatch(saves[-1].name)[1]):
            # A reset may have committed just before its first checkpoint.
            epoch = RESET.fullmatch(resets[-1].name)[2]
        for file in reversed(saves):
            match = SAVE.fullmatch(file.name)
            if match[2] != epoch or digest(file) != match[4]:
                continue
            try:
                with closing(self.connect(immutable_uri(file))) as archive:
                    self.verify(archive, True)
            except ValueError:
                continue
            except sqlite3.DatabaseError as exc:
                if corruption(exc):
                    continue
                raise
            tmp = self.folder / '.restore.tmp'
            try:
                shutil.copyfile(file, tmp)
                flush(tmp)
                if digest(tmp) != match[4]:
                    raise Damaged('복구할 백업을 복사하지 못했습니다.')
                if self.path.exists():
                    shutil.copyfile(self.path, self.folder / 'original.damaged')
                    flush(self.folder / 'original.damaged')
                for suffix in ('-journal', '-wal', '-shm'):
                    sidecar = Path(str(self.path) + suffix)
                    if sidecar.exists():
                        os.replace(sidecar, self.folder / ('original.damaged' + suffix))
                os.replace(tmp, self.path)
            finally:
                tmp.unlink(missing_ok=True)
            return file.name
        raise Damaged('현재 공책에 사용할 수 있는 정상 백업이 없습니다. 공책 원본을 보존했습니다.')

    def run(self, op, execute):
        recovered = ''
        with ExitStack() as active:
            with store_lock(self.folder):
                try:
                    db = self.open_live(op == 'load')
                except (Damaged, sqlite3.DatabaseError) as exc:
                    if isinstance(exc, sqlite3.DatabaseError) and not corruption(exc):
                        raise
                    # Never replay an action (particularly an AI call) against
                    # earlier state. Recovery is performed when opening a notebook.
                    if op != 'load':
                        raise Damaged('공책을 다시 열어 자동 복구를 진행해 주세요.') from exc
                    with lease(self.folder, exclusive=True):
                        recovered = self.recover()
                        db = self.open_live(True)
                active.callback(db.close)
                active.enter_context(lease(self.folder))
            # Reset also publishes an archive. Serialize its rotation with the
            # rolling snapshots while ordinary game actions keep using SQLite.
            with (store_lock(self.folder) if op == 'reset' else nullcontext()):
                result = execute(db)
                changed = db.total_changes != 0
        if result.get('phase'):
            result['saveSchemaVersion'] = SCHEMA_VERSION
        if recovered:
            result['recoveredFrom'] = recovered
        if changed or (op == 'load' and not recovered):
            try:
                with store_lock(self.folder):
                    self.checkpoint(op)
            except (OSError, sqlite3.Error, ValueError, GameError):
                # Actions have already committed. A failed snapshot must not
                # turn an accepted purchase or AI conversation into a retry.
                result['backupWarning'] = '공책은 저장했지만 자동 백업을 갱신하지 못했어요. 저장 공간과 파일 권한을 확인한 뒤 공책을 다시 열어 주세요.'
        return result
