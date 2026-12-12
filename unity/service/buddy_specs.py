"""Per-notebook SpecForge settings and work receipts. No CLI call is made while SQLite is locked."""
from datetime import date
import json
from pathlib import Path
import re
import time

import buddy_work
from buddy_locale import spec_text
from spec_paths import SECRET_CONTENT, folder, identity, invalid_text, ordinary, pin_directories
import specforge
import spec_execution
import spec_edits
import vision_cli
import work_rewards


def exists(db, table):
    return db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name=?", (table,)).fetchone()


def settings(db, owner):
    if exists(db, 'spec_folders'):
        row = db.execute('SELECT * FROM spec_folders WHERE notebook_id=?', (owner,)).fetchone()
        if row:
            return dict(workspacePath=row['workspace'], specSavePath=row['save_path'], defaultSpecFolder=bool(row['auto']))
    return dict(workspacePath='', specSavePath='', defaultSpecFolder=True)


def set_folders(db, req, store, current_notebook, profiles):
    db.execute('BEGIN IMMEDIATE')
    owner = current_notebook()
    if owner != req.get('notebookId'):
        raise ValueError(spec_text('changed'))
    root = folder(req.get('workspacePath'), store)
    raw = req.get('specSavePath', '')
    auto = raw == ''
    save = folder(str(root / '.specs') if auto else raw, store, save=True)
    anchor = save
    while not anchor.exists():
        if anchor.parent == anchor:
            raise ValueError(spec_text('save_folder'))
        anchor = anchor.parent
    db.execute('''CREATE TABLE IF NOT EXISTS spec_folders (
        notebook_id TEXT PRIMARY KEY, workspace TEXT NOT NULL, root_key TEXT NOT NULL,
        save_path TEXT NOT NULL, anchor TEXT NOT NULL, anchor_key TEXT NOT NULL, auto INTEGER NOT NULL)''')
    db.execute('INSERT OR REPLACE INTO spec_folders VALUES (?,?,?,?,?,?,?)',
               (owner, str(root), identity(root), str(save), str(anchor), identity(anchor), int(auto)))
    result = dict(ok=True, settings=profiles())
    db.commit()
    return result


def checked_folders(db, owner, store):
    row = (db.execute('SELECT * FROM spec_folders WHERE notebook_id=?', (owner,)).fetchone()
           if exists(db, 'spec_folders') else None)
    if not row:
        raise ValueError(spec_text('workspace'))
    root = folder(row['workspace'], store)
    save = folder(row['save_path'], store, save=True)
    anchor = Path(row['anchor'])
    if identity(root) != row['root_key'] or not save.is_relative_to(anchor) or identity(anchor) != row['anchor_key']:
        raise ValueError(spec_text('changed'))
    return root, save


def ensure_table(db):
    db.execute('''CREATE TABLE IF NOT EXISTS buddy_specs (
        draft_id TEXT NOT NULL REFERENCES drawings(id) ON DELETE CASCADE, notebook_id TEXT NOT NULL,
        spec_id TEXT NOT NULL, message TEXT NOT NULL, state TEXT NOT NULL, data TEXT NOT NULL,
        saved_path TEXT NOT NULL DEFAULT '', PRIMARY KEY (draft_id, notebook_id, spec_id))''')


def current(db, req):
    if exists(db, 'buddy_specs'):
        return db.execute('''SELECT * FROM buddy_specs WHERE draft_id=? AND notebook_id=?
            ORDER BY rowid DESC LIMIT 1''', (req['draftId'], req['notebookId'])).fetchone()


def display(row):
    if not row:
        return dict(state='none')
    data = json.loads(row['data'])
    for key in ('stamps', 'references', 'rootKey', 'cliPath', 'approval'):
        data.pop(key, None)
    warnings = [spec_text(key) for key in data.pop('warnings', [])]
    if data.get('issue'):
        data['issue'] = spec_text(data['issue'])
    return dict(data, specId=row['spec_id'], state=row['state'], savedPath=row['saved_path'],
                verifyWarnings=warnings)


def selected(profiles):
    if profiles['mode'] != 'ai':
        raise ValueError(spec_text('no_ai'))
    provider = profiles['active']
    profile = profiles[provider]
    return dict(provider=provider, cliPath=profile['path'], model=profile['model'])


def generate(db, req, store, current_core, settings_for, perform):
    key = (req['draftId'], req['notebookId'], buddy_work.check_id(req.get('requestId')))
    message = req.get('message')
    if not buddy_work.valid_text(message, 4000) or invalid_text(message.replace('\r\n', '\n')):
        raise ValueError(spec_text('message'))
    if SECRET_CONTENT.search(message):
        raise ValueError(spec_text('sensitive'))
    ensure_table(db)
    prior = db.execute('SELECT * FROM buddy_specs WHERE draft_id=? AND notebook_id=? AND spec_id=?', key).fetchone()
    if prior:
        if prior['message'] != message:
            raise ValueError(spec_text('id'))
        if prior['state'] in ('generating_spec', 'generation_failed'):
            raise buddy_work.UnconfirmedWork(spec_text('interrupted'))
        return prior
    root, save = checked_folders(db, req['notebookId'], store)
    profile = selected(settings_for())
    data = dict(profile, workspacePath=str(root), rootKey=identity(root), specSavePath=str(save))
    db.execute('''INSERT INTO buddy_specs(draft_id, notebook_id, spec_id, message, state, data)
                  VALUES (?,?,?,?,'generating_spec',?)''', (*key, message, json.dumps(data)))
    db.commit()
    try:
        context = specforge.scan_context(root, message, save)
        args = (profile['provider'], specforge.prompt(context, message), profile['cliPath'], profile['model'])
        text = (perform(*args, 'spec') if perform is not None else
                vision_cli.request(*args, work_mode='spec', source_root=root))
        if isinstance(text, str):
            text = text.replace('\r\n', '\n').strip()
        data.update(specforge.verify_spec(text, root, context, save))
        db.execute('BEGIN IMMEDIATE')
        current_core()
        if (checked_folders(db, req['notebookId'], store) != (root, save)
                or data['rootKey'] != identity(root) or profile != selected(settings_for())):
            raise ValueError(spec_text('changed'))
        db.execute('''UPDATE buddy_specs SET state='spec_ready', data=?
                      WHERE draft_id=? AND notebook_id=? AND spec_id=?''', (json.dumps(data), *key))
    except (ValueError, OSError) as exc:
        db.rollback()
        db.execute("UPDATE buddy_specs SET state='generation_failed' WHERE draft_id=? AND notebook_id=? AND spec_id=?", key)
        db.commit()
        raise buddy_work.UnconfirmedWork(str(exc) if isinstance(exc, ValueError) else spec_text('failed')) from exc
    return current(db, req)


def reviewed(db, req, store, row):
    if not row or row['spec_id'] != req.get('specId'):
        raise ValueError(spec_text('changed'))
    data = json.loads(row['data'])
    root, save = checked_folders(db, req['notebookId'], store)
    if (not data.get('specMarkdown') or identity(root) != data['rootKey']
            or str(root) != data['workspacePath'] or str(save) != data['specSavePath']
            or any(req.get(k) != data[k] for k in ('workspacePath', 'specSavePath', 'specMarkdown'))):
        raise ValueError(spec_text('changed'))
    return root, save, data


def saved_folder(db, req, store, row):
    if not row or row['spec_id'] != req.get('specId') or not row['saved_path']:
        raise ValueError(spec_text('saved_file'))
    _, save = checked_folders(db, req['notebookId'], store)
    file = Path(row['saved_path'])
    data = json.loads(row['data'])
    expected = data['specMarkdown'].encode('utf-8')
    with pin_directories(save):
        if file.parent != save or ordinary(file).st_size != len(expected) or file.read_bytes() != expected:
            raise ValueError(spec_text('saved_file'))
    return str(save)


def save_spec(db, req, store, row):
    _, save, data = reviewed(db, req, store, row)
    if row['saved_path']:
        saved_folder(db, req, store, row)
        return row
    slug = re.sub(r'[^\w-]+', '-', data['title'].lower()).strip('_-')[:60] or 'spec'
    base = f'{date.today().isoformat()}_{slug}'
    try:
        with pin_directories(save, create=True):
            checked_folders(db, req['notebookId'], store)
            for number in range(1, 1001):
                suffix = '' if number == 1 else f'-{number}'
                file = save / (base + suffix + '.md')
                try:
                    with file.open('xb') as stream:
                        stream.write(data['specMarkdown'].encode('utf-8'))
                    break
                except FileExistsError:
                    continue
            else:
                raise ValueError(spec_text('write'))
            db.execute('UPDATE spec_folders SET anchor=?,anchor_key=? WHERE notebook_id=?',
                       (str(save), identity(save), req['notebookId']))
            db.execute('UPDATE buddy_specs SET saved_path=? WHERE draft_id=? AND notebook_id=? AND spec_id=?',
                       (str(file), req['draftId'], req['notebookId'], row['spec_id']))
    except OSError as exc:
        raise ValueError(spec_text('write')) from exc
    return current(db, req)


def update(db, row, state, data):
    db.execute('UPDATE buddy_specs SET state=?,data=? WHERE draft_id=? AND notebook_id=? AND spec_id=?',
               (state, json.dumps(data), row['draft_id'], row['notebook_id'], row['spec_id']))


def review_run(db, req, store, row, settings_for):
    root, save, data = reviewed(db, req, store, row)
    if (any(data[key] != value for key, value in selected(settings_for()).items())
            or any(req.get(key) != data[key] for key in ('provider', 'model'))):
        raise ValueError(spec_text('changed'))
    if row['saved_path']:
        saved_folder(db, req, store, row)
    return root, save, data


def execute(db, req, store, row, current_core, settings_for, context):
    buddy_work.check_id(req.get('requestId'))
    if not row or row['spec_id'] != req.get('specId'):
        raise ValueError(spec_text('changed'))
    if row['state'] in ('executing_spec', 'execution_done', 'execution_failed'):
        # A lost UI reply, restart or duplicate click can only read the first receipt.
        return 0, 0
    if row['state'] != 'spec_ready':
        raise ValueError(spec_text('review'))
    root, save, data = review_run(db, req, store, row, settings_for)
    spec_execution.approved(req, data)
    data.update(changes=[], modifiedFiles=[], issue='', testsRan=False, testsPassed=False,
                testExitCode=-1, testTimedOut=False, rewardCoins=0, rewardXp=0)
    try:
        before = spec_execution.validate(root, save, data, row['message'])
    except vision_cli.CliUnavailable:
        data.pop('approval', None)
        data.update(issue='cli')
        update(db, row, 'execution_failed', data)
        return 0, 0
    # Durable admission before launching anything. A service crash cannot authorize a retry.
    update(db, row, 'executing_spec', data)
    db.commit()
    start = time.monotonic()

    def recheck(cmd=None):
        current_core()
        live = current(db, req)
        _, _, latest = review_run(db, req, store, live, settings_for)
        if live['state'] != 'executing_spec' or latest['approval'] != data['approval']:
            raise spec_execution.StopExecution('changed')
        if cmd is not None:
            spec_execution.approved(req, latest)
        spec_execution.validate(root, save, latest, live['message'], launched=cmd)

    def before_launch(cmd):
        db.execute('BEGIN')
        try:
            recheck(cmd)
        except (ValueError, OSError) as exc:
            raise spec_execution.StopExecution('changed') from exc
        finally:
            db.rollback()

    coins = xp = 0
    try:
        with pin_directories(root):
            proposed = spec_execution.propose(root, data, before, before_launch)
            spec_execution.check(data, root, before, proposed)
            # No DB lock during model inference or tests. Revalidate again while committing the result.
            db.execute('BEGIN IMMEDIATE')
            recheck()
            core, coins, xp = work_rewards.grant(current_core(), context, mode='thorough',
                                                  elapsed=int(time.monotonic() - start), rating='positive')
            try:
                changes = spec_edits.apply(root, before, proposed)
            except OSError as exc:
                raise spec_execution.StopExecution('apply') from exc
    except (ValueError, OSError) as exc:
        db.rollback()
        db.execute('BEGIN IMMEDIATE')
        current_core()
        data['issue'] = exc.issue if isinstance(exc, spec_execution.StopExecution) else 'changed'
        coins = xp = 0
    else:
        data.update(changes=changes, modifiedFiles=[item['path'] for item in changes],
                    rewardCoins=coins, rewardXp=xp)
        db.execute('UPDATE companion SET core=? WHERE slot=1', (json.dumps(core, ensure_ascii=False, allow_nan=False),))
    data.pop('approval', None)
    update(db, row, 'execution_failed' if data['issue'] else 'execution_done', data)
    return coins, xp


def interact(db, req, store, current_core, context, settings_for, perform):
    action = req['action']
    db.execute('BEGIN' if action in ('spec_status', 'open_spec_folder') else 'BEGIN IMMEDIATE')
    core = current_core()
    row = current(db, req)
    extra = {}
    coins = xp = 0
    if action == 'generate_spec':
        row = generate(db, req, store, current_core, settings_for, perform)
        core = current_core()
    elif action == 'save_spec':
        row = save_spec(db, req, store, row)
    elif action == 'open_spec_folder':
        extra['folder'] = saved_folder(db, req, store, row)
    elif action == 'prepare_spec':
        if not row or row['state'] != 'spec_ready':
            raise ValueError(spec_text('review'))
        root, save, data = review_run(db, req, store, row, settings_for)
        extra['approval'] = spec_execution.prepare(root, save, data, row['message'])
        update(db, row, 'spec_ready', data)
    elif action == 'cancel_spec':
        if not row or row['spec_id'] != req.get('specId') or row['state'] != 'spec_ready':
            raise ValueError(spec_text('changed'))
        data = json.loads(row['data'])
        if spec_execution.matches_challenge(req, data):
            del data['approval']
            update(db, row, 'spec_ready', data)
    elif action == 'execute_spec':
        coins, xp = execute(db, req, store, row, current_core, settings_for, context)
        core, row = current_core(), current(db, req)
    elif action != 'spec_status':
        raise ValueError(spec_text('changed'))
    result = buddy_work.reply(db, req['draftId'], core, context, awarded_coins=coins, awarded_xp=xp)
    result.update(spec=display(row), **extra)
    db.commit()
    return result
