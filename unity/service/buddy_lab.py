"""Isolated SQLite profile lifecycle and development fixtures for the adventure lab."""
from contextlib import closing
from pathlib import Path
import sqlite3
import tempfile
import uuid

from buddy_guard import has_history
import dungeons
import engine
import journeys
from ports import execution
from runtime import store_lock


LAB_FOLDER = 'adventure-lab'


def target(store, filename):
    parent = store.parent.resolve()
    if store.name != LAB_FOLDER or store.resolve() != parent / LAB_FOLDER or parent.name == LAB_FOLDER:
        raise ValueError('전용 실험 공책 경로를 확인해 주세요.')
    file = store / filename
    if file.resolve() != store.resolve() / filename or (file.exists() and file.stat().st_nlink != 1):
        raise ValueError('실험용 저장 파일의 경로를 확인해 주세요.')
    return file


def check_path(store, filename, lab):
    if lab:
        if not target(store, filename).is_file() and not has_history(store):
            raise ValueError('먼저 실험용 공책을 열어 주세요.')
    elif store.resolve().name == LAB_FOLDER:
        raise ValueError('실험용 공책은 실험 모드에서 열어 주세요.')


def has_marker(db):
    return db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name='unity_adventure_lab'").fetchone()


def check_marker(db, store, lab):
    marked = bool(has_marker(db))
    if marked != lab:
        raise ValueError('요청한 공책과 저장 프로필이 다릅니다.')
    if lab:
        row = db.execute('SELECT source FROM unity_adventure_lab WHERE slot=1').fetchone()
        if not row or Path(row[0]) != store.parent.resolve():
            raise ValueError('실험용 공책의 원본 경로를 확인해 주세요.')


def open_profile(store, source_path, filename, application_id, initialize, seed, snapshot):
    if not isinstance(source_path, str) or not Path(source_path).is_absolute() or Path(source_path).resolve() != store.parent.resolve():
        raise ValueError('원본 공책의 절대 경로를 확인해 주세요.')
    dest = target(store, filename)
    with store_lock(store):
        if dest.exists() or has_history(store):
            # The service opens or recovers this lab under its own profile lock.
            return
        original = Path(source_path).resolve() / filename
        # Publish only a fully initialized database. Concurrent launches use the same profile lock.
        with tempfile.TemporaryDirectory(dir=store, prefix='.initialize-') as scratch:
            temporary = Path(scratch) / filename
            with closing(sqlite3.connect(temporary)) as db:
                db.row_factory = sqlite3.Row
                if original.exists():
                    with closing(sqlite3.connect(original.as_uri() + '?mode=ro', uri=True, timeout=3)) as source:
                        source.row_factory = sqlite3.Row
                        source.execute('BEGIN')
                        if has_marker(source):
                            raise ValueError('일반 공책을 원본으로 선택해 주세요.')
                        if source.execute('SELECT 1 FROM sqlite_master LIMIT 1').fetchone():
                            if source.execute('PRAGMA application_id').fetchone()[0] != application_id:
                                raise ValueError('원본 공책의 저장 형식을 확인해 주세요.')
                            initialize(source)  # Existing compatible databases only require read validation.
                            if snapshot(source)['phase'] == 'born':
                                source.backup(db)
                                # Personal office notes never appear in a new experiment.
                                db.execute('DROP TABLE IF EXISTS office_entries')
                                db.execute('DROP TABLE IF EXISTS office_requests')
                                db.execute('DROP TABLE IF EXISTS office_alarms')
                                db.execute('DROP TABLE IF EXISTS office_lists')
                initialize(db)
                if snapshot(db)['phase'] != 'born':
                    seed(db)
                db.execute('CREATE TABLE unity_adventure_lab(slot INTEGER PRIMARY KEY CHECK(slot=1), source TEXT NOT NULL)')
                db.execute('INSERT INTO unity_adventure_lab VALUES(1,?)', (str(original.parent),))
                db.execute('''CREATE TABLE IF NOT EXISTS notebook_reset(
                    slot INTEGER PRIMARY KEY CHECK(slot=1), notebook_id TEXT NOT NULL, backup_name TEXT NOT NULL)''')
                db.execute('INSERT OR REPLACE INTO notebook_reset VALUES(1,?,?)', (uuid.uuid4().hex, ''))
                db.commit()
            temporary.replace(dest)


def release_encounters(core):
    core['_wild'] = None
    core.pop('_walk_choice', None)
    if journeys.pending(core):
        core['journey']['current'] = None
    if core.get('dungeons'):
        core['dungeons']['expedition'] = {}


def fixture(core, context):
    # Also migrate old copied saves before adjusting conditions.
    with execution(context):
        copy = engine.migrate_state(core, '1')
    release_encounters(copy)
    return copy


def make_ready(core, status, context):
    copy = fixture(core, context)
    memory = journeys.memory(copy)
    for req in status['evolution']['requirements']:
        key, value = req['key'], max(0, req['target'] - req['current'])
        if key == 'level':
            copy['level'] += value
        elif key == 'stories':
            memory['completed'] += value
        else:
            action = 'feed' if key == 'care' else key
            memory['counts'][action] = memory['counts'].get(action, 0) + value
    return copy


def unlock(core, key, context, status):
    copy = fixture(core, context)
    with execution(context):
        state = dungeons.daily(copy, status['dungeons']['date'])
    state['discovered'] = [key]
    state['expires_at'] = {key: context.now + dungeons.LIFETIME}
    state['cleared'] = [k for k in state['cleared'] if k != key]
    copy.update(dungeons=state, walk_energy=dict(charges=status['walk_energy']['capacity'], updated_at=context.now))
    return copy
