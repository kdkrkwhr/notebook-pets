"""One JSON request on stdin, one UTF-8 JSON reply on stdout. See README.md."""
import argparse
import base64
from contextlib import closing, nullcontext
from datetime import datetime
from functools import lru_cache
from hashlib import sha256
import json
import os
from pathlib import Path
import random
import re
import sqlite3
import sys
import time
import uuid

from appearance import MAX_IMAGE, MAX_UPLOAD, MAX_REPLY, PROMPT, checked_png, label, number, parse_analysis, prepare_upload, recipe_json, traits


ROOT = Path(sys._MEIPASS) if getattr(sys, 'frozen', False) else Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(ROOT / 'engine'))
import buddy_care
import buddy_adventure
import buddy_guard
import buddy_housing
import buddy_life
import buddy_lab
import buddy_memories
import buddy_locale
import buddy_work
import buddy_specs
import modular_catalog
import offline_design
import art
import dungeons
from domain import GameError
from ports import ExecutionContext
from runtime import store_lock
DB_NAME = 'buddy-unity-v1.sqlite3'
APPLICATION_ID = 0x42554459
MAX_REQUEST = 4 * ((MAX_IMAGE + 2) // 3) + 8000
SPAWN = ('yard', -0.88, 2.46)
# The causeway and village extend the existing yard coordinate system.
BOUNDS = {'yard': ((-7.05, 7.051, -4.401, 4.551), (7.05, 10, .15, 2.75), (9.999, 30, -6, 7)),
          'room': ((-4.03, 4.02, -2.85, 3.02),)}
AUTO_BACKUP = buddy_guard.RESET
BACKUP_LIMIT = buddy_guard.LIMIT


@lru_cache(maxsize=1)
def rules():
    data = json.loads((ROOT / 'data/game_data.json').read_text('utf-8'))
    data['dungeon_regions'] = tuple(dungeons.CATALOG)
    return data


@lru_cache(maxsize=1)
def templates():
    return json.loads((ROOT / 'data/image_prompts.json').read_text('utf-8'))


def game_context():
    return ExecutionContext(rules(), templates(), time.time(), random, lambda: uuid.uuid4().hex)


def empty():
    return dict(ok=True, error='', phase='empty', draftId='', name='', species='', element='',
                recipeJson='', image='', zone=SPAWN[0], x=SPAWN[1], z=SPAWN[2])


def digest(data):
    return sha256(data).hexdigest()


def ai_settings(db):
    profiles = dict(active='claude', configured=False, claude=dict(path='', model=''), codex=dict(path='', model=''))
    if db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name='ai_profiles'").fetchone():
        for provider, path, model, active in db.execute('SELECT provider, path, model, active FROM ai_profiles'):
            profiles[provider] = dict(path=path, model=model)
            if active:
                profiles.update(active=provider, configured=True)
    profiles['mode'] = 'ai' if profiles['configured'] else 'basic'
    if db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name='notebook_mode'").fetchone():
        row = db.execute('SELECT mode FROM notebook_mode WHERE slot=1').fetchone()
        if row:
            profiles['mode'] = row[0]
    profiles.update(buddy_specs.settings(db, notebook_info(db)['notebookId']))
    return profiles


def ai_profile(req):
    provider = req.get('provider')
    path, model = req.get('cliPath') or '', req.get('model') or ''
    if provider not in ('claude', 'codex') or not isinstance(path, str) or not isinstance(model, str):
        raise ValueError('AI 연결 설정을 확인해 주세요.')
    path, model = path.strip(), model.strip()
    if path and (len(path) > 2000 or not Path(path).is_absolute() or not Path(path).is_file()):
        raise ValueError('설치된 CLI의 전체 파일 경로를 입력하거나 자동 탐색을 위해 비워 주세요.')
    if model and not re.fullmatch(r'[a-zA-Z0-9][a-zA-Z0-9._:-]{0,99}', model):
        raise ValueError('모델 ID에는 영문, 숫자, 마침표, 콜론, 밑줄, 하이픈을 사용할 수 있어요.')
    return provider, path, model


def save_ai(db, req):
    mode = req.get('mode') or 'ai'
    if mode not in ('basic', 'ai'):
        raise ValueError('AI 연결 설정을 확인해 주세요.')
    db.execute('BEGIN IMMEDIATE')
    db.execute("""CREATE TABLE IF NOT EXISTS notebook_mode(slot INTEGER PRIMARY KEY CHECK(slot=1),
                  mode TEXT NOT NULL CHECK(mode IN ('basic','ai')))""")
    db.execute('INSERT OR REPLACE INTO notebook_mode VALUES(1,?)', (mode,))
    if mode == 'basic':
        result = dict(ok=True, settings=ai_settings(db))
        db.commit()
        return result
    provider, path, model = ai_profile(req)
    db.execute('''CREATE TABLE IF NOT EXISTS ai_profiles(
        provider TEXT PRIMARY KEY, path TEXT NOT NULL, model TEXT NOT NULL, active INTEGER NOT NULL)''')
    db.execute('UPDATE ai_profiles SET active=0 WHERE active=1')
    db.execute('INSERT OR REPLACE INTO ai_profiles VALUES(?,?,?,1)', (provider, path, model))
    result = dict(ok=True, settings=ai_settings(db))
    db.commit()
    return result


def initialize(db):
    application_id = db.execute('PRAGMA application_id').fetchone()[0]
    if application_id == APPLICATION_ID:
        if db.execute('PRAGMA user_version').fetchone()[0] != buddy_guard.SCHEMA_VERSION:
            raise ValueError('이 저장 파일은 다른 버전에서 만들어졌습니다.')
        return
    # Recheck inside the lock: two first launches can see an empty directory.
    db.execute('BEGIN IMMEDIATE')
    if db.execute('PRAGMA application_id').fetchone()[0] == APPLICATION_ID:
        db.commit()
        return initialize(db)
    if application_id or db.execute('SELECT 1 FROM sqlite_master LIMIT 1').fetchone():
        raise ValueError('다른 형식의 저장 파일입니다. 원본을 유지했습니다.')
    db.execute('''CREATE TABLE drawings (
        id TEXT PRIMARY KEY, image_hash TEXT NOT NULL UNIQUE, image BLOB NOT NULL,
        recipe TEXT NOT NULL, recipe_hash TEXT NOT NULL, species TEXT NOT NULL, element TEXT NOT NULL)''')
    db.execute('''CREATE TABLE companion (
        slot INTEGER PRIMARY KEY CHECK(slot = 1), draft_id TEXT REFERENCES drawings(id) NOT NULL,
        core TEXT, zone TEXT NOT NULL, x REAL NOT NULL, z REAL NOT NULL)''')
    db.execute(f'PRAGMA application_id={APPLICATION_ID}')
    db.execute(f'PRAGMA user_version={buddy_guard.SCHEMA_VERSION}')
    db.commit()


def snapshot(db):
    row = db.execute('''SELECT drawings.*, c.core, c.zone, c.x, c.z
        FROM companion c LEFT JOIN drawings ON drawings.id=c.draft_id WHERE c.slot=1''').fetchone()
    if not row:
        return empty()
    if (not row['image'] or digest(row['image']) != row['image_hash']
            or digest(row['recipe'].encode('utf-8')) != row['recipe_hash']):
        raise ValueError('저장된 그림 또는 3D 형태의 무결성을 확인할 수 없습니다.')
    recipe = json.loads(row['recipe'])
    if recipe_json(recipe) != row['recipe']:
        raise ValueError('저장된 3D 형태를 읽을 수 없습니다.')
    traits(row['species'], row['element'], rules())
    check_position(row['zone'], row['x'], row['z'])
    # Keep the stored recipe readable by older installers; the presentation tag travels to Unity.
    marked = db.execute("SELECT 1 FROM sqlite_master WHERE name='ai_drawing_designs' AND type='table'").fetchone()
    if marked:
        marked = db.execute('SELECT 1 FROM ai_drawing_designs WHERE draft_id=? AND recipe_hash=?',
                            (row['id'], row['recipe_hash'])).fetchone()
    render_recipe = row['recipe']
    model, mapper = modular_catalog.load_entry(db, row['id'])
    if (model and not (marked or mapper)) or (mapper and marked):
        raise ValueError('저장된 3D 형태를 읽을 수 없습니다.')
    if model:
        recipe['modular'] = dict(model, sourceSpecies=row['species'], sourceElement=row['element'])
        render_recipe = json.dumps(dict(recipe, designSource='modular-v1'), ensure_ascii=False, separators=(',', ':'))
    elif marked:
        render_recipe = json.dumps(dict(recipe, designSource='ai-reference-v1'), ensure_ascii=False, separators=(',', ':'))
    result = dict(ok=True, error='', phase='draft', draftId=row['id'], name=recipe['name'],
                  recipeJson=render_recipe, mapperVersion=mapper, needsAiDesign=not (marked or mapper),
                  canRemap=bool((mapper or (marked and 'likeness' not in (model or {}))) and row['core'] is None),
                  image=base64.b64encode(row['image']).decode('ascii'),
                  species=row['species'], element=row['element'], zone=row['zone'], x=row['x'], z=row['z'])
    if row['core'] is not None:
        core = born_core(row['core'], row['id'])
        traits(core['species'], core['element'], rules())
        context = game_context()
        status = buddy_adventure.saved_status(core, context)
        result.update(phase='born', name=core['name'], species=core['species'], element=core['element'],
                      care=buddy_care.view(db, core, row['id'], context, status),
                      work=buddy_work.view(db, row['id'], status),
                      housing=buddy_housing.view(core), life=buddy_life.snapshot(core, context),
                      adventure=buddy_adventure.view(core, context, status, recipe))
    return result


def born_core(raw, draft_id):
    core = json.loads(raw)
    receipt = core['processed_requests']['birth:' + draft_id]
    image = receipt['result']['image']
    element = image['element']
    for record in core.get('evolution', {}).get('records', []):
        if record['from_element'] != element:
            raise ValueError('진화 기록의 속성을 확인할 수 없습니다.')
        element = record['element']
    if (receipt['command'] != 'start' or receipt['arguments'] != [core['name']]
            or image['pet_id'] != art.pet_identity(core) or image['species'] != core['species']
            or element != core['element']):
        raise ValueError('저장된 버디의 탄생 기록을 확인할 수 없습니다.')
    return core


def check_position(zone, x, z):
    if zone not in BOUNDS:
        raise ValueError('아지트 구역을 확인해 주세요.')
    # Scene collision handles furniture, banks and doors. Never store an
    # out-of-bounds or nonfinite position even if a client sends one.
    if not any(number(x, left, right) and number(z, back, front) for left, right, back, front in BOUNDS[zone]):
        raise ValueError('아지트 좌표가 범위를 벗어났습니다.')


def attach_drawing(db, draft_id):
    db.execute('''INSERT INTO companion(slot,draft_id,zone,x,z) VALUES(1,?,?,?,?)
        ON CONFLICT(slot) DO UPDATE SET draft_id=excluded.draft_id''', (draft_id, *SPAWN))


def insert_drawing(db, draft, image):
    db.execute('INSERT INTO drawings VALUES(?,?,?,?,?,?,?)',
               (draft['id'], draft['imageHash'], image, draft['recipe'], draft['recipeHash'],
                draft['species'], draft['element']))
    if draft.get('aiDrawn'):
        mark_ai_design(db, draft)
    if draft.get('modular'):
        modular_catalog.save(db, draft)
    attach_drawing(db, draft['id'])


def mark_ai_design(db, draft):
    db.execute('''CREATE TABLE IF NOT EXISTS ai_drawing_designs(
        draft_id TEXT PRIMARY KEY REFERENCES drawings(id) ON DELETE CASCADE, recipe_hash TEXT NOT NULL)''')
    db.execute('INSERT OR REPLACE INTO ai_drawing_designs VALUES(?,?)', (draft['id'], draft['recipeHash']))


def begin_request(db, op, pending, reset_journal):
    # The local analysis journal is fsynced before changing SQLite. A lost
    # process or failed DB write after inference can then finish entirely
    # offline, even if the client has lost its copy of the drawing.
    while True:
        write = op != 'load' or pending.is_file() or reset_journal.is_file()
        db.execute('BEGIN IMMEDIATE' if write else 'BEGIN')
        if write and reset_journal.is_file():
            recover_reset(db, reset_journal)
        current = snapshot(db)
        if not write or not pending.is_file():
            return current
        if pending.stat().st_size > MAX_REQUEST + MAX_REPLY * 6 + 8192:
            raise ValueError('임시 분석 저장본의 크기를 확인할 수 없습니다.')
        draft = json.loads(pending.read_text('utf-8'))
        if not re.fullmatch(r'[a-f0-9]{32}', draft['id']):
            raise ValueError('임시 분석 저장본의 ID를 확인할 수 없습니다.')
        replacing = 'replaceHash' in draft
        if replacing:
            stale = (current['phase'] != 'draft' or not (current['needsAiDesign'] or current.get('canRemap')) or draft['id'] != current['draftId']
                     or draft['replaceHash'] != digest(current['recipeJson'].encode('utf-8')))
        else:
            stale = (draft['id'] == current['draftId'] or current['phase'] == 'born'
                     or draft['previousId'] != current['draftId'])
        if stale:
            pending.unlink()
            return current
        image, _ = checked_png(draft['image'])
        if (digest(image) != draft['imageHash'] or digest(draft['recipe'].encode('utf-8')) != draft['recipeHash']
                or recipe_json(json.loads(draft['recipe'])) != draft['recipe']):
            raise ValueError('임시 분석 저장본이 손상되었습니다.')
        traits(draft['species'], draft['element'], rules())
        if replacing:
            if draft['image'] != current['image']:
                raise ValueError('임시 분석 저장본의 원본 그림이 다릅니다.')
            update_drawing(db, draft)
        else:
            insert_drawing(db, draft, image)
        db.commit()
        # Keep the journal until the commit is confirmed in a new transaction.


def update_drawing(db, draft):
    db.execute('UPDATE drawings SET recipe=?, recipe_hash=?, species=?, element=? WHERE id=?',
               (draft['recipe'], draft['recipeHash'], draft['species'], draft['element'], draft['id']))
    if draft.get('aiDrawn'):
        mark_ai_design(db, draft)
    if draft.get('modular'):
        modular_catalog.save(db, draft)


def analyze(db, req, previous, infer, pending):
    from runtime import atomic_write_json

    if req.get('offlineDesign') or req.get('localDesign'):
        raise ValueError('활성 AI 설정을 확인해 주세요.')
    legacy = req.get('provider')
    if legacy and legacy not in ('claude', 'codex'):
        raise ValueError('활성 AI 설정을 확인해 주세요.')

    redraw = req['op'] == 'refresh-design'
    if redraw:
        if previous['phase'] != 'draft' or previous['draftId'] != req.get('draftId'):
            raise ValueError('현재 버디와 요청의 그림이 다릅니다. 저장된 버디를 다시 열어 주세요.')
        if not previous['needsAiDesign'] and not previous.get('canRemap'):
            return
    encoded = previous['image'] if redraw else req.get('image')
    image, reference = checked_png(encoded)
    image_hash = digest(image)
    if not redraw:
        saved = db.execute('SELECT id FROM drawings WHERE image_hash=?', (image_hash,)).fetchone()
        if saved and saved['id'] == previous['draftId']:
            return
        if previous['phase'] == 'born':
            raise ValueError('이미 탄생한 버디가 있습니다.')
        if saved:
            attach_drawing(db, saved['id'])
            return

    settings = ai_settings(db)
    provider = settings['active'] if settings['configured'] else (legacy or settings['active'])
    profile = settings[provider]
    if infer is None:
        from vision_cli import analyze as infer
    catalog = rules()
    use_ai = settings['mode'] == 'ai'
    mapper = 0
    if use_ai:
        name_language = 'English' if buddy_locale.language() == 'en' else 'Korean'
        prompt = (PROMPT + '\nCatalog IDs: ' + modular_catalog.choices()
                  + '\nLocal pigment hints: ' + ', '.join(modular_catalog.pigment_hints(image))
                  + f'\nGive the companion a short {name_language} name.'
                  + '\nSpecies keys: ' + ', '.join(catalog['species'])
                  + '\nElement keys: ' + ', '.join(catalog['elements']))
        try:
            output = infer(provider, reference, prompt, profile['path'], profile['model'])
            recipe, species, element, model = parse_analysis(output, catalog)
            from reference_fit import measure
            model['fit'] = measure(offline_design.reference(image), model, model.pop('proportions', {}))
        except (ValueError, OSError, TimeoutError):
            if redraw:
                raise
            use_ai = False
    if not use_ai:
        if redraw and not previous['needsAiDesign'] and previous['mapperVersion'] != 1:
            return
        name, species, element, model = offline_design.design(image, modular_catalog.catalog(), buddy_locale.language())
        traits(species, element, catalog)
        recipe = recipe_json(modular_catalog.compatible_recipe(name, modular_catalog.checked(model)))
        mapper = offline_design.VERSION
    draft = dict(id=previous['draftId'] if redraw else uuid.uuid4().hex,
                 previousId=previous['draftId'], image=encoded, imageHash=image_hash, aiDrawn=use_ai,
                 mapperVersion=mapper, modular=model,
                 recipe=recipe, recipeHash=digest(recipe.encode('utf-8')), species=species, element=element)
    if redraw:
        draft['replaceHash'] = digest(previous['recipeJson'].encode('utf-8'))
    atomic_write_json(pending, draft)
    if redraw:
        update_drawing(db, draft)
    else:
        insert_drawing(db, draft, image)


def birth(db, req, previous):
    name = label(req.get('name'))
    species, element = req.get('species'), req.get('element')
    traits(species, element, rules())
    raw = req.get('appearanceTuning')
    tuning = modular_catalog.validate_tuning(json.loads(raw)) if raw else {}
    if previous['phase'] == 'born':
        saved = modular_catalog.load(db,previous['draftId']) or {}
        if saved.get('tuning', {}) != tuning:
            raise ValueError('저장된 외형과 다른 요청이에요. 공책을 다시 열어 주세요.')
        core = born_core(db.execute('SELECT core FROM companion WHERE slot=1').fetchone()['core'], previous['draftId'])
        original = core['processed_requests']['birth:' + previous['draftId']]['result']['image']
        if (name, species, element) != (previous['name'], original['species'], original['element']):
            raise ValueError('이미 다른 선택으로 탄생한 버디입니다.')
        return
    if tuning:
        model = modular_catalog.load(db, previous['draftId'])
        if not model or 'fit' not in model:
            raise ValueError('이전 도안은 원래 외형을 유지합니다.')
        modular_catalog.save(db,dict(id=previous['draftId'],mapperVersion=previous['mapperVersion'],
                                     modular=dict(model,tuning=tuning)))
    # Reuse the exact drawing birth transition, including corrected artwork
    # keys on the canonical start receipt. This function only handles JSON;
    # it never opens an Anna account or any Anna save.
    from anna.executas.notebuddy.game_worker import run
    outcome = run(dict(command='start', state=None, name=name, birth_species=species,
                       birth_element=element, request_id='birth:' + previous['draftId']))
    if not outcome['result']['ok'] or not outcome['changed']:
        raise ValueError(outcome['result'].get('msg') or '버디를 저장할 수 없습니다.')
    db.execute('UPDATE companion SET core=? WHERE slot=1',
               (json.dumps(outcome['state'], ensure_ascii=False, allow_nan=False),))


def seed_lab(db):
    from io import BytesIO
    from PIL import Image, ImageDraw

    image = Image.new('RGB', (96, 96), '#fff8e8')
    pen = ImageDraw.Draw(image)
    pen.ellipse((49, 9, 71, 36), fill='#487e44')
    pen.ellipse((18, 26, 78, 85), fill='#91c983')
    for x in (38, 59):
        pen.ellipse((x-3, 48, x+3, 56), fill='#302936')
    stream = BytesIO()
    image.save(stream, format='PNG')
    data = stream.getvalue()
    def part(name, color, p, s, joint='body', shape='oval'):
        return dict(name=name, shape=shape, color=color, p=p, s=s, joint=joint)
    parts = [part('연두색 몸', '#91c983', [0, .95, 0], [1.35, 1.45, 1.15]),
             part('새싹', '#487e44', [.14, 1.82, 0], [.34, .63, .24], 'crest', 'leaf')]
    for x in (-.25, .25):
        parts.append(part('왼눈' if x < 0 else '오른눈', '#302936', [x, 1.05, .52], [.12, .18, .08]))
    name = 'Sprout' if buddy_locale.language() == 'en' else '새싹이'
    recipe = recipe_json(dict(name=name, gait='hover', parts=parts))
    draft_id = digest(data)[:32]
    insert_drawing(db, dict(id=draft_id, imageHash=digest(data), recipe=recipe, recipeHash=digest(recipe.encode()),
                            species='plant', element='nature'), data)
    birth(db, dict(name=name, species='plant', element='nature'), dict(phase='draft', draftId=draft_id))


def save_position(db, req):
    zone, x, z = req.get('zone'), req.get('x'), req.get('z')
    check_position(zone, x, z)
    db.execute('BEGIN IMMEDIATE')
    # The active drawing key and canonical receipt protect the target. A
    # checkpoint does not fetch, decode, checksum or return large artwork.
    row = db.execute('''SELECT c.draft_id, c.core FROM companion c
        JOIN drawings d ON d.id=c.draft_id WHERE c.slot=1''').fetchone()
    if not row or row['draft_id'] != req.get('draftId'):
        raise ValueError('현재 버디와 요청의 그림이 다릅니다. 저장된 버디를 다시 열어 주세요.')
    if row['core'] is None:
        raise ValueError('버디의 탄생을 먼저 확정해 주세요.')
    core = born_core(row['core'], row['draft_id'])
    db.execute('UPDATE companion SET zone=?, x=?, z=? WHERE slot=1', (zone, x, z))
    db.commit()
    result = empty()
    result.update(phase='born', draftId=row['draft_id'], name=core['name'], species=core['species'],
                  element=core['element'], zone=zone, x=x, z=z)
    return result


def notebook_info(db):
    # Version 1 saves predate reset. Their empty notebook token also admits
    # requests from older players until the owner starts a new notebook.
    if db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name='notebook_reset'").fetchone():
        row = db.execute('SELECT notebook_id, backup_name FROM notebook_reset WHERE slot=1').fetchone()
        return dict(notebookId=row['notebook_id'], backupName=row['backup_name'])
    return dict(notebookId='', backupName='')


def recover_reset(db, journal):
    # The writer lock and the committed receipt determine which side of an
    # interrupted rotation to keep. The journal contains only managed names.
    plan = json.loads(journal.read_text('utf-8'))
    name, older = plan['new'], plan['older']
    if not AUTO_BACKUP.fullmatch(name) or any(not AUTO_BACKUP.fullmatch(old) or old >= name for old in older):
        raise ValueError('공책 백업 정리 기록을 확인할 수 없습니다.')
    folder = journal.parent
    committed = notebook_info(db)['backupName'] == name
    for old in older:
        retired = folder / (old + '.retiring')
        if retired.is_file():
            if committed:
                retired.unlink()
            else:
                os.replace(retired, folder / old)
    if not committed:
        (folder / name).unlink(missing_ok=True)
    journal.unlink()


def reset_notebook(db, store, req, previous, journal):
    if (previous['phase'] not in ('born', 'draft') or req.get('expectedPhase') != previous['phase']
            or req.get('draftId') != previous['draftId']):
        raise ValueError('초기화를 요청한 공책과 현재 기록이 다릅니다. 저장 상태를 다시 확인해 주세요.')

    notebook_id = uuid.uuid4().hex
    stamp = datetime.now().strftime('%Y%m%d-%H%M%S')
    folder = store / 'backups'
    # Only a single writer can stage a reset. An interrupted backup may leave
    # this private temp file, which the next reset rebuilds from the beginning.
    temp = folder / '.notebuddy-reset.tmp'
    try:
        folder.mkdir(exist_ok=True)
        existing = sorted(path for path in folder.iterdir() if AUTO_BACKUP.fullmatch(path.name) and path.is_file())
        sequence = int(AUTO_BACKUP.fullmatch(existing[-1].name)[1]) + 1 if existing else 1
        name = f'notebuddy-reset-{sequence:012d}-{stamp}-{notebook_id}.sqlite3'
        archive_path = folder / name
        temp.unlink(missing_ok=True)
        # begin_request owns the writer lock and has recovered any pending
        # drawing. An independent reader can back up this committed snapshot,
        # including cached artwork, game state, AI settings and future tables.
        with closing(sqlite3.connect(store / DB_NAME)) as source, closing(sqlite3.connect(temp)) as archive:
            source.backup(archive)
            if archive.execute('PRAGMA quick_check').fetchall() != [('ok',)] or archive.execute('PRAGMA foreign_key_check').fetchone():
                raise ValueError('백업 파일의 무결성을 확인하지 못했습니다. 초기화를 중단했습니다.')
            archive.row_factory = sqlite3.Row
            verify_notebook(archive)
        with temp.open('rb+') as file:
            os.fsync(file.fileno())
        from runtime import atomic_write_json
        older = existing[:max(0, len(existing) + 1 - BACKUP_LIMIT)]
        atomic_write_json(journal, dict(new=name, older=[path.name for path in older]))
        for path in older:
            os.replace(path, folder / (path.name + '.retiring'))
        os.replace(temp, archive_path)
    except (OSError, sqlite3.Error) as exc:
        if journal.is_file():
            recover_reset(db, journal)
        raise ValueError('공책 백업을 저장할 수 없습니다. 열어 둔 백업 파일을 닫고 저장 폴더의 여유 공간과 쓰기 권한을 확인해 주세요.') from exc
    finally:
        if temp.is_file():
            temp.unlink()

    try:
        db.execute('DELETE FROM companion')
        db.execute('DELETE FROM drawings')
        if buddy_specs.exists(db, 'spec_folders'):
            db.execute('DELETE FROM spec_folders')
        db.execute('''CREATE TABLE IF NOT EXISTS notebook_reset (
            slot INTEGER PRIMARY KEY CHECK(slot=1), notebook_id TEXT NOT NULL, backup_name TEXT NOT NULL)''')
        db.execute('INSERT OR REPLACE INTO notebook_reset VALUES(1,?,?)', (notebook_id, name))
        result = dict(empty(), settings=ai_settings(db), notebookId=notebook_id, backupName=name)
        db.commit()
    finally:
        # Reacquire the writer lock after the receipt commits or rolls back.
        # Another request can also finish this journal safely after a crash.
        db.rollback()
        db.execute('BEGIN IMMEDIATE')
        if journal.is_file():
            recover_reset(db, journal)
    return result


def interaction_core(db, req):
    if req.get('notebookId') != notebook_info(db)['notebookId']:
        raise ValueError('새 공책이 열려 있습니다. 저장 상태를 다시 확인해 주세요.')
    row = db.execute('SELECT draft_id,core FROM companion WHERE slot=1').fetchone()
    if not row or row['draft_id'] != req.get('draftId') or row['core'] is None:
        raise ValueError('돌봄이나 대화를 할 버디의 탄생 기록을 다시 열어 주세요.')
    return born_core(row['core'], row['draft_id'])


def lab_rebirth(db, req):
    request_id = req.get('requestId')
    if not isinstance(request_id, str) or not re.fullmatch(r'[A-Za-z0-9:_-]{1,100}', request_id):
        raise ValueError('실험 공책 요청 번호를 확인해 주세요.')
    db.execute('BEGIN IMMEDIATE')
    db.execute('''CREATE TABLE IF NOT EXISTS unity_lab_rebirth(
        slot INTEGER PRIMARY KEY CHECK(slot=1), request_id TEXT NOT NULL, old_notebook TEXT NOT NULL,
        draft_id TEXT NOT NULL, new_notebook TEXT NOT NULL)''')
    current = snapshot(db)
    info = notebook_info(db)
    prior = db.execute('SELECT * FROM unity_lab_rebirth WHERE slot=1').fetchone()
    if prior and prior['request_id'] == request_id:
        if ((prior['old_notebook'], prior['draft_id'], prior['new_notebook'])
                != (req.get('notebookId'), req.get('draftId'), info['notebookId'])):
            raise ValueError('다른 실험 공책에서 사용한 요청 번호예요.')
    else:
        if req.get('notebookId') != info['notebookId'] or req.get('draftId') != current['draftId']:
            raise ValueError('실험 공책이 바뀌었어요. 현재 상태를 다시 확인해 주세요.')
        if current['phase'] == 'empty':
            seed_lab(db)
        else:
            draft_id = current['draftId']
            element = current['element']
            if current['phase'] == 'born':
                core = interaction_core(db, req)
                element = core['processed_requests']['birth:' + draft_id]['result']['image']['element']
            for table in ('buddy_interactions', 'adventure_receipts', 'memory_quotes', 'buddy_work', 'buddy_work_refusals', 'buddy_specs',
                          'office_entries', 'office_requests', 'office_alarms', 'office_lists'):
                if db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name=?", (table,)).fetchone():
                    db.execute(f'DELETE FROM {table} WHERE draft_id=?', (draft_id,))
            db.execute('UPDATE companion SET core=NULL,zone=?,x=?,z=? WHERE slot=1', SPAWN)
            birth(db, dict(name=current['name'], species=current['species'], element=element),
                  dict(phase='draft', draftId=draft_id))
        new_id = uuid.uuid4().hex
        db.execute("UPDATE notebook_reset SET notebook_id=?,backup_name='' WHERE slot=1", (new_id,))
        db.execute('INSERT OR REPLACE INTO unity_lab_rebirth VALUES(1,?,?,?,?)',
                   (request_id, info['notebookId'], current['draftId'], new_id))
        current = snapshot(db)
        info = notebook_info(db)
    result = dict(current, settings=ai_settings(db), accepted=True, line='실험 공책의 성장을 처음부터 시작했어요.', **info)
    db.commit()
    return result


def verify_notebook(db):
    # snapshot checks the active drawing, birth receipt and playable state.
    # Cached drawings belong to the notebook too, including superseded drafts.
    for (raw,) in db.execute('SELECT core FROM companion WHERE core IS NOT NULL'):
        core = json.loads(raw)
        if type(core.get('version')) is int and core['version'] > 5:
            raise buddy_guard.Incompatible('이 게임 기록은 더 새로운 버전에서 저장했습니다.')
        housing = core.get('unityHousing')
        if isinstance(housing, dict) and type(housing.get('version')) is int and housing['version'] > 1:
            raise buddy_guard.Incompatible('이 가구 배치 기록은 더 새로운 버전에서 저장했습니다.')
        if housing is not None:
            buddy_housing.layout(core)
        journal = core.get('atelierLife')
        if isinstance(journal, dict) and type(journal.get('version')) is int and journal['version'] > 1:
            raise buddy_guard.Incompatible('이 생활 수첩은 더 새로운 버전에서 저장했습니다.')
    snapshot(db)
    notebook_info(db)
    ai_settings(db)
    for image, image_hash, recipe, recipe_hash in db.execute('SELECT image,image_hash,recipe,recipe_hash FROM drawings'):
        if digest(image) != image_hash or digest(recipe.encode('utf-8')) != recipe_hash:
            raise ValueError('저장된 그림이나 3D 도안의 무결성을 확인할 수 없습니다.')


def handle(store, req, infer=None, chat=None, *, work=None, lab=False):
    with buddy_locale.request_language(req):
        result = _handle(store, req, infer, chat, work, lab=lab)
        if 'backupWarning' in result:
            result['backupWarning'] = buddy_locale.text(result['backupWarning'])
        if 'line' in result and req.get('op') != 'chat':
            result['line'] = buddy_locale.feedback(result['line'])
        return result


def _handle(store, req, infer, chat, work, *, lab):
    op = req.get('op') if isinstance(req, dict) else None
    store = Path(store)
    if op == 'adventure' and req.get('action') in ('debug-ready', 'debug-enter', 'debug-rebirth') and not lab:
        raise ValueError('실험용 공책에서만 사용할 수 있어요.')
    if op == 'lab-open':
        if not lab:
            raise ValueError('실험 모드에서 실험용 공책을 열어 주세요.')
        buddy_lab.open_profile(store, req.get('sourceStore'), DB_NAME, APPLICATION_ID, initialize, seed_lab, snapshot)
        op = 'load'
    if op == 'office-compare':
        from office_compare import compare
        return compare(req)
    if op == 'office-preview':
        from office_preview import preview
        return preview(req)
    if op == 'update':
        import buddy_updates
        if req.get('action') == 'download':
            buddy_lab.check_path(store, DB_NAME, lab)
        return buddy_updates.handle(store, req, buddy_locale.language())
    if op == 'prepare-image':
        return dict(ok=True, image=prepare_upload(req.get('image')))
    if op == 'check-ai':
        import vision_cli
        provider, _, _ = ai_profile(dict(req, cliPath=''))
        path = req.get('cliPath') or ''
        if not isinstance(path, str) or len(path) > 2000 or (path and not Path(path).is_absolute()):
            raise ValueError('설치된 CLI의 전체 파일 경로를 입력하거나 자동 탐색을 위해 비워 주세요.')
        return vision_cli.connection_status(provider, path)
    if op not in ('load', 'analyze', 'birth', 'position', 'set-ai', 'set-spec-folders', 'reset', 'care', 'chat',
                  'adventure', 'memories', 'housing', 'refresh-design', 'work', 'office', 'life'):
        raise ValueError('알 수 없는 게임 요청입니다.')
    buddy_lab.check_path(store, DB_NAME, lab)
    store.mkdir(parents=True, exist_ok=True)
    guard = buddy_guard.NotebookGuard(store / DB_NAME, APPLICATION_ID, initialize,
                                      lambda db: buddy_lab.check_marker(db, store, lab), verify_notebook)

    def execute(db):
        nonlocal chat
        if op == 'life':
            return buddy_life.interact(db, req, lambda: interaction_core(db, req), game_context())
        if op == 'memories':
            return buddy_memories.interact(db, req, lambda: interaction_core(db, req))
        if op == 'adventure':
            if req.get('action') == 'debug-rebirth' and lab:
                return lab_rebirth(db, req)
            return buddy_adventure.interact(db, req, lambda: interaction_core(db, req), game_context(), lab)
        if op == 'housing':
            return buddy_housing.interact(db, req, lambda: interaction_core(db, req), game_context())
        if op == 'set-spec-folders':
            return buddy_specs.set_folders(db, req, store.resolve(), lambda: notebook_info(db)['notebookId'],
                                           lambda: ai_settings(db))
        if op == 'office':
            from office_journal import interact
            from vision_cli import perform_work
            lock = store_lock(store / 'work', timeout=2) if req.get('action') == 'assist' else nullcontext()
            with lock:
                return interact(db, req, lambda: interaction_core(db, req), lambda: ai_settings(db), work or perform_work)
        if op == 'work':
            from vision_cli import perform_work
            lock = (store_lock(store / 'work', timeout=2)
                    if req.get('action') in ('run', 'generate_spec', 'execute_spec') else nullcontext())
            with lock:
                if req.get('action') in ('generate_spec', 'save_spec', 'spec_status', 'open_spec_folder',
                                          'prepare_spec', 'cancel_spec', 'execute_spec'):
                    return buddy_specs.interact(db, req, store.resolve(), lambda: interaction_core(db, req),
                                                game_context(), lambda: ai_settings(db), work)
                return buddy_work.interact(db, req, lambda: interaction_core(db, req), game_context(),
                                           lambda: ai_settings(db), work or perform_work)
        if op == 'set-ai':
            return save_ai(db, req)
        if op == 'position':
            return save_position(db, req)
        if op in ('care', 'chat'):
            if chat is None:
                from vision_cli import converse as chat
            # Only conversations serialize on this process-released lock. All game writes use SQLite.
            lock = store_lock(store / 'chat', timeout=2) if op == 'chat' else nullcontext()
            with lock:
                return buddy_care.interact(db, req, lambda: interaction_core(db, req), game_context(),
                                           lambda: ai_settings(db), chat)
        # One writer owns admission through commit, including analysis. A
        # competing process cannot start a second inference for the same PNG.
        pending = store / 'buddy-pending-analysis-v1.json'
        reset_journal = store / 'backups' / '.notebuddy-reset.json'
        previous = begin_request(db, op, pending, reset_journal)
        info = notebook_info(db)
        if op == 'load':
            if previous['phase'] == 'born':
                from office_journal import alarm_state, today
                alarm = alarm_state(db,previous['draftId'],today())
                if alarm:
                    info['officeAlarm'] = alarm
            return dict(previous, settings=ai_settings(db), **info)
        if op in ('analyze', 'reset', 'refresh-design') and (req.get('notebookId') or '') != info['notebookId']:
            raise ValueError('새 공책이 열려 있습니다. 저장 상태를 다시 확인해 주세요.')
        if op in ('analyze', 'refresh-design'):
            analyze(db, req, previous, infer, pending)
        elif op == 'reset':
            return reset_notebook(db, store, req, previous, reset_journal)
        else:
            if previous['phase'] == 'empty' or previous['draftId'] != req.get('draftId'):
                raise ValueError('현재 버디와 요청의 그림이 다릅니다. 저장된 버디를 다시 열어 주세요.')
            if previous['phase'] == 'draft' and previous.get('needsAiDesign'):
                raise ValueError('원본 그림을 활성 AI로 다시 그린 뒤 탄생을 확정해 주세요.')
            birth(db, req, previous)
        result = dict(snapshot(db), settings=ai_settings(db), **info)
        db.commit()
        return result

    return guard.run(op, execute)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--store', required=True, type=Path)
    parser.add_argument('--lab', action='store_true')
    args = parser.parse_args()
    result = empty()
    request = None
    try:
        limit = 4 * ((MAX_UPLOAD + 2) // 3) + 8000
        data = sys.stdin.buffer.read(limit + 1)
        if len(data) > limit:
            raise ValueError('게임 요청이 너무 큽니다.')
        request = json.loads(data.decode('utf-8-sig'))
        if isinstance(request, dict) and request.get('op') in ('care', 'chat', 'adventure', 'memories', 'work'):
            result = dict(ok=False, accepted=False, error='')
        result = handle(args.store, request, lab=args.lab)
    except sqlite3.OperationalError as exc:
        busy = getattr(exc, 'sqlite_errorcode', 0) in (sqlite3.SQLITE_BUSY, sqlite3.SQLITE_LOCKED)
        result.update(ok=False, error='다른 게임 요청을 처리 중입니다.' if busy else '게임 저장소를 열거나 기록할 수 없습니다.')
    except (buddy_care.UnconfirmedChat, buddy_work.UnconfirmedWork) as exc:
        result.update(ok=False, needsNewRequest=True, error=str(exc)[:300])
    except (ValueError, UnicodeError, GameError) as exc:
        result.update(ok=False, error=str(exc)[:300] or '그림 또는 게임 요청 형식을 확인해 주세요.')
    except (OSError, sqlite3.Error, TypeError, KeyError, RecursionError):
        result.update(ok=False, error='그림 분석 또는 저장 기록을 확인할 수 없습니다. 원본은 보존됩니다.')
    except Exception:
        result.update(ok=False, error='요청을 완료하지 못했습니다. 원본 저장을 보존했습니다.')
    if result.get('error'):
        with buddy_locale.request_language(request):
            result['error'] = buddy_locale.feedback(result['error'])
    sys.stdout.buffer.write((json.dumps(result, ensure_ascii=False, allow_nan=False) + '\n').encode('utf-8'))


if __name__ == '__main__':
    main()
