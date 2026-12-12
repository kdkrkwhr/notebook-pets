"""Per-notebook SpecForge settings and work receipts. No CLI call is made while SQLite is locked."""
from datetime import date
import json
from pathlib import Path
import re

import buddy_work
from buddy_locale import spec_text
from spec_paths import folder, identity, ordinary, pin_directories
import specforge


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
        anchor = anchor.parent
    db.execute('''CREATE TABLE IF NOT EXISTS spec_folders (
        notebook_id TEXT PRIMARY KEY, workspace TEXT NOT NULL, root_key TEXT NOT NULL,
        save_path TEXT NOT NULL, anchor TEXT NOT NULL, anchor_key TEXT NOT NULL, auto INTEGER NOT NULL)''')
    db.execute('DELETE FROM spec_folders')
    db.execute('INSERT INTO spec_folders VALUES (?,?,?,?,?,?,?)',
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
    for key in ('stamps', 'references', 'rootKey', 'cliPath'):
        data.pop(key, None)
    warnings = [spec_text(key) for key in data.pop('warnings', [])]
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
    if not buddy_work.valid_text(message, 4000):
        raise ValueError(spec_text('message'))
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
        text = perform(profile['provider'], specforge.prompt(context, message),
                       profile['cliPath'], profile['model'], 'spec')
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


def interact(db, req, store, current_core, context, settings_for, perform):
    action = req['action']
    db.execute('BEGIN' if action in ('spec_status', 'open_spec_folder') else 'BEGIN IMMEDIATE')
    core = current_core()
    row = current(db, req)
    extra = {}
    if action == 'generate_spec':
        row = generate(db, req, store, current_core, settings_for, perform)
        core = current_core()
    elif action == 'save_spec':
        row = save_spec(db, req, store, row)
    elif action == 'open_spec_folder':
        extra['folder'] = saved_folder(db, req, store, row)
    elif action != 'spec_status':
        raise ValueError(spec_text('changed'))
    result = buddy_work.reply(db, req['draftId'], core, context)
    result.update(spec=display(row), **extra)
    db.commit()
    return result
