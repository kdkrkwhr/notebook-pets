from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
import base64
from io import BytesIO
import json
from pathlib import Path
import sqlite3
import tempfile
import unittest
from unittest.mock import Mock, patch
from PIL import Image

from test_buddy_service import drawing, recipe, service


class BasicModeTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.store = Path(temp.name)
        self.request = dict(op='analyze', image=drawing())

    def call(self, req, **transports):
        return service.handle(self.store, req, **transports)

    def test_basic_birth_chat_and_recovery_never_call_a_model(self):
        nope = Mock(side_effect=AssertionError('Unexpected model call'))
        draft = self.call(self.request, infer=nope)
        self.assertEqual((draft['settings']['mode'], draft['mapperVersion']), ('basic', 1))
        self.assertFalse(draft['needsAiDesign'])
        birth = dict(op='birth', draftId=draft['draftId'], species=draft['species'], element=draft['element'], name='콩이')
        self.assertEqual(self.call(birth)['recipeJson'], draft['recipeJson'])
        chat = dict(op='chat', notebookId=draft['notebookId'], draftId=draft['draftId'], requestId='greeting', message='산책?')
        with ThreadPoolExecutor(max_workers=2) as pool:
            replies = list(pool.map(lambda _: self.call(chat, chat=nope), range(2)))
        self.assertEqual(replies[0], replies[1])
        self.assertTrue(replies[0]['basicReply'])
        self.assertEqual(len(self.call(dict(op='load'))['care']['history']), 1)
        self.assertEqual(self.call(birth)['draftId'], draft['draftId'])
        nope.assert_not_called()

    def test_failed_ai_falls_back_once_and_failed_redraw_keeps_draft(self):
        self.call(dict(op='set-ai', provider='codex'))
        for i, error in enumerate((TimeoutError('deadline'), OSError('missing'), ValueError('malformed'))):
            infer = Mock(side_effect=error)
            req = dict(self.request, image=drawing((20+i, 120, 145)))
            draft = self.call(req, infer=infer)
            self.assertEqual(draft['mapperVersion'], 1)
            self.assertEqual(self.call(req, infer=infer), draft)
            infer.assert_called_once()
            redraw = dict(op='refresh-design', draftId=draft['draftId'], notebookId=draft['notebookId'])
            with self.assertRaises(type(error)):
                self.call(redraw, infer=infer)
            self.assertEqual(self.call(dict(op='load')), draft)
        upgraded = self.call(redraw, infer=Mock(return_value=json.dumps(recipe())))
        self.assertEqual(upgraded['mapperVersion'], 0)
        self.assertEqual((upgraded['image'], upgraded['draftId']), (draft['image'], draft['draftId']))

    def test_supported_upload_formats_use_the_same_local_birth_path(self):
        for fmt in ('PNG', 'JPEG', 'WEBP'):
            with self.subTest(fmt=fmt):
                image = Image.new('RGB', (90, 40), '#387F51')
                image.paste('#F5D395', (18, 9, 66, 30))
                buffer = BytesIO()
                image.save(buffer, fmt)
                prepared = self.call(dict(op='prepare-image', image=base64.b64encode(buffer.getvalue()).decode('ascii')))
                draft = self.call(dict(op='analyze', image=prepared['image']), infer=Mock(side_effect=AssertionError))
                self.assertEqual((draft['phase'], draft['mapperVersion']), ('draft', 1))

    def test_fallback_journal_replays_after_interrupted_first_save(self):
        self.call(dict(op='set-ai', provider='codex'))
        with closing(sqlite3.connect(self.store / service.DB_NAME)) as db, db:
            db.execute("CREATE TRIGGER fail_insert BEFORE INSERT ON drawings BEGIN SELECT RAISE(ABORT,'disk fault'); END")
        infer = Mock(side_effect=TimeoutError())
        with self.assertRaises(sqlite3.IntegrityError):
            self.call(self.request, infer=infer)
        with closing(sqlite3.connect(self.store / service.DB_NAME)) as db, db:
            db.execute('DROP TRIGGER fail_insert')
        draft = self.call(dict(op='load'))
        self.assertEqual((draft['mapperVersion'], draft['image']), (1, self.request['image']))
        self.assertEqual(self.call(self.request, infer=infer)['recipeJson'], draft['recipeJson'])
        infer.assert_called_once()

    def test_existing_profile_and_ai_design_survive_opt_out(self):
        self.call(dict(op='set-ai', provider='codex', model='saved-model'))
        with closing(sqlite3.connect(self.store / service.DB_NAME)) as db, db:
            db.execute('DROP TABLE notebook_mode')  # previous installer
        self.assertEqual(self.call(dict(op='load'))['settings']['mode'], 'ai')
        draft = self.call(self.request, infer=Mock(return_value=json.dumps(recipe())))
        settings = self.call(dict(op='set-ai', mode='basic'))['settings']
        self.assertEqual(settings['codex']['model'], 'saved-model')
        self.assertEqual(self.call(dict(op='load'))['recipeJson'], draft['recipeJson'])

    def test_missing_login_ready_and_failed_probes(self):
        import vision_cli
        for error, code in [(vision_cli.MissingCli('missing'), 'missing'), (vision_cli.SignInRequired('sign in'), 'signed-out'),
                            (ValueError('unsupported'), 'error'), (None, 'ready')]:
            with patch.object(vision_cli, 'command', return_value=['test']), patch.object(vision_cli, 'signed_in', side_effect=error):
                report = self.call(dict(op='check-ai', provider='codex'))
                self.assertEqual((report['connectionStatus'], report['ok']), (code, code == 'ready'))
