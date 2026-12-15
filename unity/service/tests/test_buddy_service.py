import base64
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
from io import BytesIO
import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import sys
import tempfile
import time
from threading import Event
import unittest
from unittest.mock import Mock, patch

from PIL import Image

SERVICE = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SERVICE))
import buddy_service as service


def drawing(color='blue'):
    image = Image.new('RGB', (16, 16), 'white')
    image.paste(color, (3, 4, 12, 13))
    stream = BytesIO()
    image.save(stream, format='PNG')
    return base64.b64encode(stream.getvalue()).decode('ascii')


def recipe():
    return dict(name='구름이', species='ghost', element='wind', baseBody='RoundMascot',
                headPart='None', backPart='None', tailPart='None', primaryColor='#3366FF',
                accentColor='#112233', marking='Plain',
                likeness=dict(posture='Compact', face='Soft', fringe='None', whiskers='None',
                              irisColor='#494139', detailColor='#C4C0AE', markColor='#112233'))



def assert_reloaded_notebook(case, saved, reload):
    """Check the live KST minute separately, including across real EXE restarts."""
    start = int(time.time() // 60)
    actual = reload()
    end = int(time.time() // 60)
    minute = actual['life']['minute']
    case.assertIs(type(minute), int)
    case.assertIn(minute, {(t + 9 * 60) % 1440 for t in range(start, end + 1)})
    case.assertEqual(dict(saved, life=dict(saved['life'], minute=minute)), actual)


class BuddyTests(unittest.TestCase):
    def setUp(self):
        self.scratch = tempfile.TemporaryDirectory()
        self.addCleanup(self.scratch.cleanup)
        self.root = Path(self.scratch.name)
        service.handle(self.root, dict(op='set-ai', provider='claude'))
        self.infer = Mock(return_value=json.dumps(recipe(), ensure_ascii=False))
        self.request = dict(op='analyze', image=drawing(), provider='claude')

    def call(self, request):
        return service.handle(self.root, request, self.infer)

    def child(self, request, fixture_path=None):
        exe = os.environ.get('BUDDY_SERVICE_TEST_EXE')
        cmd = [exe] if exe else [sys.executable, str(SERVICE / 'buddy_service.py')]
        # Even a regression that attempts another inference cannot discover
        # the developer's real CLI installation or account in this test.
        env = dict(os.environ, PATH=str(self.root), USERPROFILE=str(self.root), HOME=str(self.root))
        if fixture_path:
            env['PATH'] = fixture_path
        proc = subprocess.run([*cmd, '--store', str(self.root)], capture_output=True, timeout=30,
                              input=json.dumps(request, ensure_ascii=False).encode('utf-8'), check=True, env=env)
        lines = proc.stdout.decode('utf-8').splitlines()
        self.assertEqual(len(lines), 1, proc.stderr)
        return json.loads(lines[0])

    def confirm(self, draft):
        return dict(op='birth', draftId=draft['draftId'], name='별콩', species='plant', element='nature')

    def reset_request(self, saved):
        return dict(op='reset', notebookId=saved['notebookId'], draftId=saved['draftId'], expectedPhase=saved['phase'])

    def test_ai_birth_uses_selected_profile_and_reuses_the_accepted_design(self):
        with self.assertRaises(ValueError):
            self.call(dict(self.request, offlineDesign=True, localDesign=json.dumps(recipe())))
        self.infer.assert_not_called()
        self.call(dict(op='set-ai', provider='codex', model='vision-model'))
        draft = self.call(self.request)
        self.assertFalse(draft['needsAiDesign'])
        self.assertEqual('modular-v1', json.loads(draft['recipeJson'])['designSource'])
        provider, png, _, _, model = self.infer.call_args.args
        self.assertEqual((provider, model), ('codex', 'vision-model'))
        self.assertEqual(png, service.checked_png(self.request['image'])[1])
        self.assertEqual(draft, self.call(self.request))
        born = self.call(self.confirm(draft))
        assert_reloaded_notebook(self, born, lambda: self.call(dict(op='load')))
        self.assertEqual(self.infer.call_count, 1)

    def test_redraw_uses_saved_original_and_recovers_without_another_model_call(self):
        draft = self.call(self.request)
        self.call(dict(op='load'))  # settle the previous analysis journal
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            raw = db.execute('SELECT recipe FROM drawings').fetchone()[0]
            self.assertNotIn('designSource', json.loads(raw))  # older players validate these exact bytes
            db.execute('DELETE FROM ai_drawing_designs')
            db.execute('DELETE FROM modular_figurines')
        saved = self.call(dict(op='load'))
        self.assertTrue(saved['needsAiDesign'])
        with self.assertRaises(ValueError):
            self.call(self.confirm(saved))
        update = dict(op='refresh-design', notebookId=saved['notebookId'], draftId=saved['draftId'])
        with self.assertRaises(ValueError):
            self.call(dict(update, draftId='stale'))
        with self.assertRaises(ValueError):
            self.call(dict(update, notebookId='stale'))
        self.infer.reset_mock()
        self.infer.return_value = '{}'
        with self.assertRaises(ValueError):
            self.call(update)
        self.assertEqual(self.call(dict(op='load')), saved)
        new = recipe()
        new['primaryColor'] = '#975632'
        new['species'] = 'dragon'
        self.infer.return_value = json.dumps(new)
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute("CREATE TRIGGER simulate_full BEFORE UPDATE ON drawings "
                       "BEGIN SELECT RAISE(ABORT,'disk full'); END")
            with self.assertRaises(sqlite3.IntegrityError):
                self.call(dict(update, image=drawing('red')))
            db.execute('DROP TRIGGER simulate_full')
        self.assertEqual(self.infer.call_args.args[1], service.checked_png(saved['image'])[1])
        current = self.call(dict(op='load'))
        self.assertEqual((current['species'], current['needsAiDesign']), ('dragon', False))
        self.assertEqual((current['draftId'], current['image']), (saved['draftId'], saved['image']))
        self.assertEqual(self.call(update), current)
        self.call(self.confirm(current))
        with self.assertRaises(ValueError):
            self.call(update)
        self.assertEqual(self.infer.call_count, 2)

    def test_care_persists_engine_rules_refusals_and_replays(self):
        draft = self.call(self.request)
        req = dict(op='care', notebookId=draft['notebookId'], draftId=draft['draftId'], action='feed', requestId='meal')
        self.assertFalse(self.child(req)['ok'])
        born = self.child(self.confirm(draft))
        self.assertEqual((born['care']['fullness'], born['care']['bond'], born['care']['feedCount']), (80, 50, 3))
        for invalid in [dict(req, notebookId='stale'), dict(req, draftId='wrong'), dict(req, action='reward'),
                        dict(req, requestId=''), {k:v for k,v in req.items() if k != 'notebookId'}]:
            self.assertFalse(self.child(invalid)['ok'])
        with ThreadPoolExecutor(2) as pool:
            first, replay = pool.map(self.child, [req, req])
        self.assertEqual(first, replay)
        self.assertEqual(set(first), {'ok', 'accepted', 'error', 'care', 'line', 'adventure'})
        self.assertTrue(first['accepted'])
        self.assertEqual((first['care']['fullness'], first['care']['feedCount'], first['care']['xp']), (100,2,10))
        self.assertFalse(self.child(dict(req, action='play'))['ok'])
        refused = dict(req, requestId='meal-2')
        blocked = self.child(refused)
        self.assertTrue(blocked['ok'])
        self.assertFalse(blocked['accepted'])
        self.assertIn('쿨타임', blocked['line'])
        for action, fullness, bond, xp in [('play',90,70,20), ('snack',90,85,25), ('sleep',90,85,25), ('pet',90,87,25)]:
            result = self.child(dict(req, action=action, requestId=action))
            self.assertTrue(result['accepted'], result)
            self.assertEqual((result['care']['fullness'], result['care']['bond'], result['care']['xp']), (fullness,bond,xp))
        for action in ('sleep', 'pet'):
            self.assertFalse(self.child(dict(req, action=action, requestId=action+'2'))['accepted'])
        # After the cooldown expires the old refusal still replays; only a new action consumes food.
        with closing(sqlite3.connect(self.root / service.DB_NAME)) as db:
            core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
            core['cooldowns']['feed'] -= 3601
            db.execute('UPDATE companion SET core=?', (json.dumps(core),))
            db.commit()
        self.assertFalse(self.child(refused)['accepted'])
        self.assertEqual(self.child(dict(req, requestId='meal-3'))['care']['feedCount'], 1)
        self.assertEqual(self.child(dict(op='load'))['care']['xp'], 35)
        self.infer.assert_called_once()

    def test_chat_uses_local_context_saves_turns_and_survives_backup(self):
        born = self.call(self.confirm(self.call(self.request)))
        req = dict(op='chat', notebookId=born['notebookId'], draftId=born['draftId'], message='별콩아 안녕!', requestId='turn')
        chat = Mock(return_value='안녕! 만나서 반가워.')
        self.call(dict(op='set-ai', provider='codex', model='selected'))
        first = service.handle(self.root, req, chat=chat)
        self.assertEqual(chat.call_args.args[::2], ('codex', ''))
        self.assertEqual(chat.call_args.args[-1], 'selected')
        self.assertIn('별콩아 안녕!', chat.call_args.args[1])
        self.assertEqual(first, self.child(req))
        self.assertEqual(first['care']['history'], [dict(message=req['message'], reply=first['line'])])
        self.assertEqual({**first['care'], 'history':[]}, born['care'])
        self.assertFalse(self.child(dict(req, message='다른 말'))['ok'])
        self.assertFalse(self.child(dict(req, requestId='huge', message='가'*301))['ok'])
        self.assertFalse(self.child(dict(req, requestId='blank', message='  '))['ok'])
        second = service.handle(self.root, dict(req, requestId='turn-2', message='오늘 뭐 했어?'), chat=chat)
        self.assertIn(first['line'], chat.call_args.args[1])
        self.assertEqual(chat.call_count, 2)
        self.assertEqual(second['care'], self.child(dict(op='load'))['care'])
        reset = self.child(self.reset_request(born))
        self.assertTrue(reset['ok'], reset)
        self.assertFalse(self.child(req)['ok'])
        restore = self.root / 'restore'
        restore.mkdir()
        shutil.copyfile(self.root / 'backups' / reset['backupName'], restore / service.DB_NAME)
        self.assertEqual(service.handle(restore, dict(op='load'))['care'], second['care'])

    def test_chat_in_flight_allows_care_and_reset_and_rechecks_identity(self):
        born = self.call(self.confirm(self.call(self.request)))
        req = dict(op='chat', notebookId=born['notebookId'], draftId=born['draftId'], message='안녕', requestId='wait')
        started, proceed = Event(), Event()
        def delayed(*args):
            started.set()
            self.assertTrue(proceed.wait(8))
            return '이전 버디의 답'
        with ThreadPoolExecutor(1) as pool:
            future = pool.submit(service.handle, self.root, req, chat=delayed)
            self.assertTrue(started.wait(5))
            try:
                self.assertTrue(self.call(dict(req, op='care', action='feed', requestId='meal'))['accepted'])
                self.assertEqual(self.call(dict(op='load'))['care']['history'], [])
                self.assertTrue(self.call(self.reset_request(born))['ok'])
            finally:
                proceed.set()
            with self.assertRaisesRegex(ValueError, '새 공책'):
                future.result()
        with closing(sqlite3.connect(self.root / service.DB_NAME)) as db:
            self.assertEqual(db.execute('SELECT count(*) FROM buddy_interactions').fetchone()[0], 0)

    def test_unconfirmed_chat_is_never_reissued_by_request_replay(self):
        born = self.call(self.confirm(self.call(self.request)))
        req = dict(op='chat', notebookId=born['notebookId'], draftId=born['draftId'], message='안녕', requestId='failed')
        chat = Mock(side_effect=RuntimeError('interrupted process'))
        with self.assertRaisesRegex(RuntimeError, 'interrupted'):
            service.handle(self.root, req, chat=chat)
        with self.assertRaisesRegex(ValueError, '이미 전송'):
            service.handle(self.root, req, chat=chat)
        chat.assert_called_once()
        self.assertTrue(self.child(req)['needsNewRequest'])
        self.assertEqual(self.child(dict(op='load'))['care'], born['care'])

    def test_failed_cli_preflight_keeps_local_answer_after_settings_change(self):
        born = self.call(self.confirm(self.call(self.request)))
        req = dict(op='chat', notebookId=born['notebookId'], draftId=born['draftId'], message='안녕', requestId='safe')
        self.call(dict(op='set-ai', provider='codex'))
        missing = self.child(req)
        self.assertTrue(missing['ok'] and missing['basicReply'])
        self.assertFalse(missing.get('needsNewRequest'))
        self.call(dict(op='set-ai', provider='claude'))
        ai = Mock(return_value='안녕!')
        reply = service.handle(self.root, req, chat=ai)
        self.assertEqual(reply, missing)
        ai.assert_not_called()
        self.assertTrue(reply['accepted'])
        self.assertEqual(self.child(req), reply)

    def test_reset_archives_entire_born_notebook_and_regenerates_original(self):
        self.call(dict(op='set-ai', provider='claude', model='old-model'))
        settings = self.call(dict(op='set-ai', provider='codex', model='chosen-model'))['settings']
        self.call(dict(self.request, image=drawing('green')))
        draft = self.call(self.request)
        self.call(self.confirm(draft))
        move = dict(op='position', draftId=draft['draftId'], zone='room', x=1.25, z=0.5)
        self.call(move)
        before = self.call(dict(op='load'))
        reset = self.reset_request(before)
        # A stale screen that saw only the draft cannot reset an established buddy.
        self.assertFalse(self.child(self.reset_request(draft))['ok'])
        with closing(sqlite3.connect(self.root / service.DB_NAME)) as db:
            old_core = db.execute('SELECT core FROM companion').fetchone()
        empty = self.child(reset)
        self.assertTrue(empty['ok'], empty['error'])
        self.assertEqual(empty['phase'], 'empty')
        self.assertEqual(empty['settings'], settings)
        self.assertEqual(empty, self.child(dict(op='load')))
        for stale in (reset, move, self.confirm(draft), self.request):
            self.assertFalse(self.child(stale)['ok'])
        self.assertEqual(1, len(list((self.root / 'backups').iterdir())))

        recovered = self.root / 'restore'
        recovered.mkdir()
        shutil.copyfile(self.root / 'backups' / empty['backupName'], recovered / service.DB_NAME)
        assert_reloaded_notebook(self, before, lambda: service.handle(recovered, dict(op='load')))
        with closing(sqlite3.connect(recovered / service.DB_NAME)) as db:
            self.assertEqual(db.execute('SELECT core FROM companion').fetchone(), old_core)
            self.assertEqual(db.execute('SELECT count(*) FROM drawings').fetchone()[0], 2)
        with closing(sqlite3.connect(self.root / service.DB_NAME)) as db:
            self.assertEqual(db.execute('SELECT count(*) FROM drawings').fetchone()[0], 0)
        fresh = self.call(dict(self.request, notebookId=empty['notebookId']))
        self.assertNotEqual(fresh['draftId'], draft['draftId'])
        self.assertEqual(fresh['settings'], settings)
        self.assertEqual(self.infer.call_count, 3)
        self.assertFalse(self.child(reset)['ok'])
        self.assertEqual(fresh, self.call(dict(op='load')))

    def test_reset_and_current_notebook_share_three_backups_and_keep_manual_files(self):
        folder = self.root / 'backups'
        folder.mkdir()
        manual = folder / 'my-copy.sqlite3'
        manual.write_bytes(b'manual')
        drafts, archives = [], []
        token = ''
        for i in range(5):
            draft = self.call(dict(self.request, notebookId=token))
            reset = self.child(self.reset_request(draft))
            self.assertTrue(reset['ok'], reset['error'])
            drafts.append(draft)
            archives.append(reset['backupName'])
            token = reset['notebookId']
            self.assertEqual(sorted(path.name for path in folder.iterdir() if path != manual), archives[-2:])
            self.assertLessEqual(len(list((self.root / 'save-guard').glob('*.sqlite3'))) + len(archives[-2:]), 3)
        self.assertEqual(manual.read_bytes(), b'manual')
        self.assertEqual(self.infer.call_count, 5)
        for i in range(3, 5):
            restored = self.root / str(i)
            restored.mkdir()
            shutil.copyfile(folder / archives[i], restored / service.DB_NAME)
            self.assertEqual(drafts[i], service.handle(restored, dict(op='load')))

    def test_reset_backup_failure_and_rotation_rollback_leave_notebook_intact(self):
        draft = self.call(self.request)
        folder = self.root / 'backups'
        folder.write_text('unrelated', 'utf-8')
        self.assertFalse(self.child(self.reset_request(draft))['ok'])
        self.assertEqual(self.call(dict(op='load')), draft)
        self.assertEqual(folder.read_text('utf-8'), 'unrelated')
        folder.unlink()
        for i in range(3):
            cleared = self.call(self.reset_request(draft))
            draft = self.call(dict(self.request, notebookId=cleared['notebookId']))
        before = {p.name: p.read_bytes() for p in folder.iterdir()}
        rename = os.replace

        def locked(src, dest):
            if Path(src) == folder / '.notebuddy-reset.tmp':
                raise PermissionError('simulated open backup file')
            return rename(src, dest)

        with patch.object(os, 'replace', side_effect=locked), self.assertRaises(ValueError):
            self.call(self.reset_request(draft))
        self.assertEqual(self.call(dict(op='load')), draft)
        self.assertEqual(before, {p.name: p.read_bytes() for p in folder.iterdir()})

        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute("CREATE TRIGGER disk_fault BEFORE DELETE ON drawings "
                       "BEGIN SELECT RAISE(ABORT, 'simulated save failure'); END")
        self.assertFalse(self.child(self.reset_request(draft))['ok'])
        self.assertEqual(self.call(dict(op='load')), draft)
        self.assertEqual(before, {p.name: p.read_bytes() for p in folder.iterdir()})

    def test_interrupted_reset_rotation_recovers_on_load(self):
        token = ''
        for i in range(4):
            draft = self.call(dict(self.request, notebookId=token))
            cleared = self.call(self.reset_request(draft))
            token = cleared['notebookId']
        folder = self.root / 'backups'
        names = sorted(p.name for p in folder.iterdir())
        oldest = folder / names[0]
        retired = folder / (oldest.name + '.retiring')
        journal = folder / '.notebuddy-reset.json'
        # Interruption after publishing a backup and before the SQLite reset commits.
        orphan = folder / cleared['backupName'].replace('000000000004', '000000000005')
        shutil.copyfile(folder / cleared['backupName'], orphan)
        oldest.rename(retired)
        journal.write_text(json.dumps(dict(new=orphan.name, older=[oldest.name])), 'utf-8')
        self.assertEqual(cleared, self.child(dict(op='load')))
        self.assertEqual(names, sorted(p.name for p in folder.iterdir()))
        # Interruption after the receipt commits and before a retired archive is unlinked.
        retired_name = oldest.name.replace('000000000002', '000000000001')
        shutil.copyfile(oldest, folder / (retired_name + '.retiring'))
        journal.write_text(json.dumps(dict(new=cleared['backupName'], older=[retired_name])), 'utf-8')
        self.assertEqual(cleared, self.child(dict(op='load')))
        self.assertEqual(names, sorted(p.name for p in folder.iterdir()))

    def test_simultaneous_reset_confirmations_create_one_backup(self):
        draft = self.call(self.request)
        with ThreadPoolExecutor(2) as pool:
            replies = list(pool.map(self.child, [self.reset_request(draft)] * 2))
        self.assertEqual(sum(r['ok'] for r in replies), 1)
        self.assertEqual(len(list((self.root / 'backups').iterdir())), 1)
        self.assertEqual(self.child(dict(op='load'))['phase'], 'empty')
        self.infer.assert_called_once()

    def test_restart_and_lost_birth_response(self):
        self.assertEqual(self.child({'op': 'load'})['phase'], 'empty')
        draft = self.call(self.request)
        self.assertEqual(draft['image'], self.request['image'])
        self.assertEqual(draft, self.child(dict(op='load')))
        self.assertEqual(self.child(self.request), draft)  # No CLI required, uses the saved analysis.
        self.assertEqual(self.infer.call_count, 1)
        confirm = self.confirm(draft)
        born = self.child(confirm)
        self.assertTrue(born['ok'], born['error'])
        self.assertEqual((born['phase'], born['name'], born['species'], born['element']),
                         ('born', '별콩', 'plant', 'nature'))
        assert_reloaded_notebook(self, born, lambda: self.child(confirm))
        self.assertFalse(self.child(dict(confirm, element='dark'))['ok'])
        self.assertFalse(self.child(dict(confirm, draftId='stale'))['ok'])
        move = dict(op='position', draftId=draft['draftId'], zone='room', x=0.25, z=0.5)
        ack = self.child(move)
        self.assertTrue(ack['ok'])
        self.assertEqual((ack['image'], ack['recipeJson']), ('', ''))
        self.assertEqual(ack['draftId'], draft['draftId'])
        self.assertFalse(self.child(dict(move, draftId='other'))['ok'])
        self.assertFalse(self.child(dict(move, x=100))['ok'])
        self.assertFalse(self.child(dict(move, z=float('nan')))['ok'])
        saved = self.child(dict(op='load'))
        self.assertEqual((saved['zone'], saved['x'], saved['z']), ('room', 0.25, 0.5))
        self.assertEqual(saved['recipeJson'], draft['recipeJson'])
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
        receipt = core['processed_requests']['birth:' + draft['draftId']]
        self.assertEqual(receipt['result']['image']['pet_id'], core['pet_id'])
        self.assertEqual(receipt['result']['image']['species'], 'plant')
        self.assertEqual(receipt['result']['image']['element'], 'nature')
        self.assertEqual(len([h for h in core['history'] if h['event'] == 'hatched']), 1)
        self.assertFalse(self.child(dict(self.request, image=drawing('red')))['ok'])
        assert_reloaded_notebook(self, saved, lambda: self.child(dict(op='load')))
        with closing(sqlite3.connect(self.root / service.DB_NAME)) as db:
            self.assertEqual(core, json.loads(db.execute('SELECT core FROM companion').fetchone()[0]))

    def test_invalid_analysis_preserves_existing_draft(self):
        saved = self.call(self.request)
        bad = dict(self.request, image=drawing('green'))
        for item in [dict(recipe(), element='unregistered'), dict(recipe(), parts=[]),
                     dict(recipe(), baseBody='unknown'), dict(recipe(), headPart='DragonTail'),
                     dict(recipe(), tailPart='Shell'), dict(recipe(), accentColor='red')]:
            self.infer.return_value = json.dumps(item)
            calls = self.infer.call_count
            fallback = self.call(bad)
            self.assertEqual(fallback['mapperVersion'], 2)
            self.assertEqual(self.infer.call_count, calls + 1)
            self.assertEqual(self.call({'op': 'load'}), fallback)
            self.assertEqual(self.call(self.request), saved)
            # A distinct valid PNG exercises the next malformed model response.
            bad['image'] = drawing((calls, 120, 8))
        for invalid in [dict(self.request, image='not-base64!'), dict(self.request, image=drawing('white')),
                        dict(self.request, provider='invalid'), dict(self.confirm(saved), species='alien')]:
            calls = self.infer.call_count
            with self.assertRaises(ValueError):
                self.call(invalid)
            self.assertEqual(calls, self.infer.call_count)
        self.assertEqual(self.call({'op': 'load'}), saved)

    def test_two_processes_cannot_replace_or_reroll_existing_birth(self):
        first = self.call(self.request)
        second = self.call(dict(self.request, image=drawing('green')))
        self.assertNotEqual(first['draftId'], second['draftId'])
        self.assertFalse(self.child(self.confirm(first))['ok'])
        # Previously accepted artwork is still cached.
        self.assertEqual(first, self.call(self.request))
        self.assertEqual(self.infer.call_count, 2)
        with ThreadPoolExecutor(2) as pool:
            results = list(pool.map(self.child, [self.confirm(first)] * 2))
        self.assertTrue(all(r['ok'] for r in results))
        self.assertEqual(results[0], results[1])

    def test_overlapping_analyze_requests_share_one_model_call(self):
        started, proceed = Event(), Event()

        def infer(*args):
            started.set()
            self.assertTrue(proceed.wait(3))
            return json.dumps(recipe())

        self.infer.side_effect = infer
        with ThreadPoolExecutor(2) as pool:
            first = pool.submit(self.call, self.request)
            self.assertTrue(started.wait(3))
            second = pool.submit(self.call, self.request)
            try:
                self.assertEqual(self.call({'op': 'load'})['phase'], 'empty')
            finally:
                proceed.set()
            self.assertEqual(first.result(), second.result())
        self.assertEqual(1, self.infer.call_count)

    def test_failed_birth_commit_rolls_back_then_retries_locally(self):
        draft = self.call(self.request)
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute("CREATE TRIGGER disk_fault BEFORE UPDATE OF core ON companion "
                       "BEGIN SELECT RAISE(ABORT, 'simulated save failure'); END")
        self.assertFalse(self.child(self.confirm(draft))['ok'])
        self.assertEqual(self.child({'op': 'load'}), draft)
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute('DROP TRIGGER disk_fault')
        born = self.child(self.confirm(draft))
        self.assertEqual(born['phase'], 'born')
        self.assertEqual(born['draftId'], draft['draftId'])
        self.assertEqual(1, self.infer.call_count)

    def test_completed_analysis_recovers_after_database_write_failure(self):
        first = self.call(self.request)
        # Simulate an interruption after the model has returned a valid
        # result, before SQLite accepts its transaction.
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute("CREATE TRIGGER disk_fault BEFORE INSERT ON drawings "
                       "BEGIN SELECT RAISE(ABORT, 'simulated save failure'); END")
        later = dict(self.request, image=drawing('orange'))
        with self.assertRaises(sqlite3.IntegrityError):
            self.call(later)
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            self.assertEqual(db.execute('SELECT draft_id FROM companion').fetchone()[0], first['draftId'])
            db.execute('DROP TRIGGER disk_fault')
        self.infer.side_effect = AssertionError('Recovery must never call the provider.')
        recovered = self.child({'op': 'load'})
        self.assertTrue(recovered['ok'], recovered['error'])
        self.assertEqual(recovered['image'], later['image'])
        self.assertNotEqual(first['draftId'], recovered['draftId'])
        self.assertEqual(self.call(later), recovered)
        self.assertFalse(self.child(self.confirm(first))['ok'])
        self.assertEqual(2, self.infer.call_count)

    @unittest.skipUnless(os.name == 'nt' and shutil.which('node'), 'Windows npm CLI fixture')
    def test_packaged_vision_transports_with_local_cli_fixtures(self):
        # Exercise both normal Windows CLI discovery/wire formats without
        # accounts or network. The npm shims are recognized but never run.
        folder = self.root / 'fixture-cli'
        folder.mkdir()
        calls = folder / 'calls.txt'
        path = os.pathsep.join((str(folder), str(Path(shutil.which('node')).parent)))
        for provider, entry, color in [('claude', '@anthropic-ai/claude-code/cli.js', 'red'),
                                       ('codex', '@openai/codex/bin/codex.js', 'green')]:
            (folder / (provider + '.cmd')).write_text('exit /b 1', 'ascii')
            js = folder / 'node_modules' / entry
            js.parent.mkdir(parents=True)
            js.write_text("const fixture = " + json.dumps(recipe()) + ";\nconst calls = "
                          + json.dumps(str(calls)) + ";\n" + r"""
const fs = require('node:fs');
const args = process.argv.slice(2);
if (args.includes('--help')) {
  console.log('--safe-mode --restricted --strict-mcp-config --permission-prompts --setting-sources '
    + '--no-session-persistence --input-format --ignore-user-config --ignore-rules --ephemeral');
} else if (args.includes('auth')) {
  console.log(JSON.stringify({loggedIn:true, authMethod:'claude.ai', apiProvider:'firstParty'}));
} else if (args.includes('login')) {
  console.log('Logged in using ChatGPT');
} else {
  if (args[args.indexOf('--model') + 1] !== 'test-vision') process.exit(4);
  const input = fs.readFileSync(0, 'utf8');
  const codex = args.includes('exec');
  const content = codex ? [] : JSON.parse(input).message.content;
  if (codex ? !args.includes('--image') : content.length === 1) {
    const body = codex ? input : content[0].text;
    if (!(body.includes('대화') && body.includes('별콩'))) process.exit(7);
    if (codex ? !args.includes('read-only') : !args.includes('--safe-mode')) process.exit(8);
    if (codex) fs.writeFileSync(args[args.indexOf('--output-last-message')+1], '반가워!');
    else console.log(JSON.stringify({type:'result',result:'반가워!'}));
    fs.appendFileSync(calls, 'chat\n');
    process.exit(0);
  }
  let png, prompt;
  if (args.includes('--image')) {
    png = fs.readFileSync(args[args.indexOf('--image') + 1]); prompt = input;
    fs.writeFileSync(args[args.indexOf('--output-last-message') + 1], JSON.stringify(fixture));
  } else {
    const [image, text] = JSON.parse(input).message.content;
    png = Buffer.from(image.source.data, 'base64'); prompt = text.text;
    console.log(JSON.stringify({type:'result', result:JSON.stringify(fixture)}));
  }
  if (png.readUInt32BE(0) !== 0x89504e47 || !prompt.includes('Species keys:')) process.exit(3);
  fs.appendFileSync(calls, 'one\n');
}
""", 'utf-8')
            profile = dict(provider=provider, cliPath=str(folder / (provider + '.cmd')), model='test-vision')
            self.assertTrue(self.child(dict(op='check-ai', **profile), path)['ok'])
            self.assertTrue(self.child(dict(op='set-ai', **profile), path)['ok'])
            req = dict(op='analyze', image=drawing(color))
            draft = self.child(req, path)
            self.assertTrue(draft['ok'], draft['error'])
            self.assertEqual(draft['phase'], 'draft')
            self.assertEqual(json.loads(draft['recipeJson'])['modular']['likeness'], recipe()['likeness'])
            self.assertEqual(self.child(req, path), draft)
        cleared = self.child(self.reset_request(draft), path)
        self.assertTrue(cleared['ok'], cleared['error'])
        fresh = self.child(dict(req, notebookId=cleared['notebookId']), path)
        self.assertTrue(fresh['ok'], fresh['error'])
        self.assertNotEqual(fresh['draftId'], draft['draftId'])
        self.assertEqual(self.child(dict(req, notebookId=cleared['notebookId']), path), fresh)
        born = self.child(self.confirm(fresh), path)
        for provider in ('claude', 'codex'):
            self.assertTrue(self.child(dict(op='set-ai', provider=provider, model='test-vision',
                                            cliPath=str(folder / (provider+'.cmd'))), path)['ok'])
            turn = dict(op='chat', notebookId=fresh['notebookId'], draftId=born['draftId'],
                        message='별콩아 안녕!', requestId=provider)
            result = self.child(turn, path)
            self.assertTrue(result['ok'], result)
            self.assertEqual(result['line'], '반가워!')
            self.assertEqual(self.child(turn, path), result)
        self.assertEqual(calls.read_text('utf-8').splitlines(), ['one', 'one', 'one', 'chat', 'chat'])

    def test_settings_survive_restart_and_do_not_replace_existing_buddy(self):
        draft = self.call(self.request)
        born = self.child(self.confirm(draft))
        self.assertTrue(self.child(dict(op='set-ai', provider='codex', model='model-01'))['ok'])
        self.assertFalse(self.child(dict(op='set-ai', provider='claude', model='--bad'))['ok'])
        self.assertFalse(self.child(dict(op='set-ai', provider='claude', cliPath='missing.exe'))['ok'])
        saved = self.child(dict(op='load'))
        self.assertEqual(saved['settings']['codex']['model'], 'model-01')
        self.assertEqual(saved['settings']['active'], 'codex')
        self.assertEqual(saved['image'], born['image'])
        self.assertEqual(saved['draftId'], born['draftId'])
        self.assertEqual(saved['phase'], 'born')
        swapped = self.child(dict(op='set-ai', provider='claude', model='sonnet'))
        self.assertEqual(swapped['settings']['active'], 'claude')
        self.assertEqual(swapped['settings']['codex']['model'], 'model-01')
        self.assertEqual(self.infer.call_count, 1)

    def test_upload_orientation_alpha_and_size_without_analysis(self):
        for fmt in ('PNG', 'JPEG', 'WEBP'):
            with self.subTest(fmt=fmt):
                src = Image.new('RGBA', (3000, 600), (150, 180, 45, 0))
                src.paste((12, 32, 233, 255), (200, 100, 900, 400))
                data = BytesIO()
                if fmt == 'JPEG':
                    exif = Image.Exif()
                    exif[274] = 6
                    src.convert('RGB').save(data, format=fmt, exif=exif)
                else:
                    src.save(data, format=fmt)
                prepared = self.child(dict(op='prepare-image', image=base64.b64encode(data.getvalue()).decode()))
                self.assertTrue(prepared['ok'], prepared)
                png = base64.b64decode(prepared['image'])
                with Image.open(BytesIO(png)) as img:
                    self.assertEqual(img.format, 'PNG')
                    self.assertLessEqual(len(png), 4 * 1024 * 1024)
                    self.assertEqual(img.size, (410, 2048) if fmt == 'JPEG' else (2048, 410))
                    if fmt != 'JPEG':
                        self.assertEqual(img.getpixel((0, 0))[3], 0)
        self.assertFalse(self.child(dict(op='prepare-image', image='!!!!'))['ok'])
        self.assertEqual(self.child(dict(op='load'))['phase'], 'empty')
        self.infer.assert_not_called()

    def test_checksums_and_foreign_save(self):
        self.call(self.request)
        # With no valid recovery copy, neither opening nor a new analysis
        # may silently change the damaged original. Recovery has separate tests.
        for file in (self.root / 'save-guard').glob('*.sqlite3'):
            file.unlink()
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute("UPDATE drawings SET recipe_hash='altered'")
        self.assertFalse(self.child({'op': 'load'})['ok'])
        with self.assertRaises(ValueError):
            self.call(dict(self.request, image=drawing('red')))
        self.assertEqual(self.infer.call_count, 1)
        foreign = self.root / 'other'
        foreign.mkdir()
        with closing(sqlite3.connect(foreign / service.DB_NAME, isolation_level=None)) as db:
            db.execute('CREATE TABLE existing(v TEXT)')
            db.execute("INSERT INTO existing VALUES('preserved')")
        with self.assertRaises(ValueError):
            service.handle(foreign, {'op': 'load'}, self.infer)
        with closing(sqlite3.connect(foreign / service.DB_NAME, isolation_level=None)) as db:
            self.assertEqual(db.execute('SELECT v FROM existing').fetchone()[0], 'preserved')


if __name__ == '__main__':
    unittest.main()
