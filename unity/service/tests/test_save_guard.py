from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
import json
from pathlib import Path
import shutil
import sqlite3
import tempfile
import unittest
from unittest.mock import Mock, patch

from test_buddy_service import drawing, recipe, service
import buddy_guard


class SaveGuardTests(unittest.TestCase):
    def setUp(self):
        profile = tempfile.TemporaryDirectory()
        self.addCleanup(profile.cleanup)
        self.store = Path(profile.name)
        self.path = self.store / service.DB_NAME
        self.folder = self.store / 'save-guard'
        self.infer = Mock(return_value=json.dumps(recipe()))
        self.chat = Mock(return_value='기억해 둘게!')

    def call(self, op, **fields):
        return service.handle(self.store, dict(op=op, **fields), self.infer, self.chat)

    def saves(self):
        return buddy_guard.archives(self.folder, buddy_guard.SAVE)

    def buddy(self):
        self.call('analyze', image=drawing('green'))
        draft = self.call('analyze', image=drawing('blue'))
        return self.call('birth', draftId=draft['draftId'], name='별콩', species='plant', element='nature')

    def sql(self, sql):
        with closing(sqlite3.connect(self.path, isolation_level=None)) as conn:
            return conn.execute(sql).fetchall()

    def test_corrupt_latest_archive_and_file_restore_entire_previous_save(self):
        self.call('set-ai', provider='claude')
        born = self.buddy()
        ident = dict(draftId=born['draftId'], notebookId=born['notebookId'])
        self.call('chat', **ident, requestId='hello', message='안녕!')
        drawings = self.sql('SELECT image, recipe FROM drawings ORDER BY id')
        chats = self.sql('SELECT * FROM buddy_interactions ORDER BY rowid')
        self.call('set-ai', provider='codex', model='test-model')
        past = self.saves()[-2]
        self.assertEqual(len(self.saves()), 3)
        self.saves()[-1].write_bytes(b'broken backup')
        self.path.write_bytes(b'broken notebook')
        with ThreadPoolExecutor(3) as pool:
            loads = list(pool.map(lambda _: self.call('load'), range(3)))
        self.assertEqual([r['recoveredFrom'] for r in loads if r.get('recoveredFrom')], [past.name])
        self.assertTrue(all(r['image'] == born['image'] and r['care']['history'][-1]['reply'] == '기억해 둘게!' for r in loads))
        self.assertEqual(self.sql('SELECT image, recipe FROM drawings ORDER BY id'), drawings)
        self.assertEqual(self.sql('SELECT * FROM buddy_interactions ORDER BY rowid'), chats)
        self.assertEqual((self.folder / 'original.damaged').read_bytes(), b'broken notebook')
        self.assertEqual((self.infer.call_count, self.chat.call_count), (2, 1))

    def test_polling_and_requests_without_new_receipts_leave_archives_untouched(self):
        born = self.buddy()
        ident = dict(draftId=born['draftId'], notebookId=born['notebookId'])
        self.call('care', **ident, action='feed', requestId='meal')
        def inventory():
            return {p.name: p.stat().st_mtime_ns for p in self.saves()}
        before = inventory()
        for _ in range(3):
            self.call('load')
            self.call('care', **ident, action='feed', requestId='meal')
            self.call('adventure', **ident, action='status')
            self.call('memories', **ident, action='status')
            self.call('housing', **ident, action='status')
        self.assertEqual(inventory(), before)
        self.assertEqual(len(before), 3)

    def test_logical_corruption_and_missing_required_table_recover(self):
        born = self.buddy()
        for sql in ("UPDATE drawings SET recipe_hash='bad'", 'DROP TABLE companion'):
            with self.subTest(sql=sql):
                self.sql(sql)
                restored = self.call('load')
                self.assertTrue(restored['recoveredFrom'])
                self.assertEqual((restored['phase'], restored['image']), ('born', born['image']))
                self.assertEqual(self.sql('PRAGMA quick_check'), [('ok',)])

    def test_future_schema_foreign_application_and_future_game_state_are_preserved(self):
        self.buddy()
        original = self.path.read_bytes()
        for sql in ('PRAGMA user_version=2', 'PRAGMA application_id=12345',
                    "UPDATE companion SET core=json_set(core,'$.version',6)",
                    "UPDATE companion SET core=json_set(core,'$.unityHousing',json_object('version',2))"):
            with self.subTest(sql=sql):
                self.path.write_bytes(original)
                self.sql(sql)
                incompatible = self.path.read_bytes()
                with self.assertRaises(buddy_guard.Incompatible):
                    self.call('load')
                self.assertEqual(self.path.read_bytes(), incompatible)
                self.assertFalse((self.folder / 'original.damaged').exists())

    def test_reset_boundary_and_missing_file_recover_current_empty_notebook(self):
        born = self.buddy()
        reset = self.call('reset', draftId=born['draftId'], notebookId=born['notebookId'], expectedPhase='born')
        archive = self.store / 'backups' / reset['backupName']
        self.assertTrue(archive.is_file())
        self.path.unlink()
        reopened = self.call('load')
        self.assertEqual((reopened['phase'], reopened['notebookId'], reopened['backupName']),
                         ('empty', reset['notebookId'], archive.name))
        self.assertEqual(self.sql('SELECT count(*) FROM drawings'), [(0,)])
        for p in self.saves():
            p.write_bytes(b'broken')
        self.path.write_bytes(b'damaged')
        with self.assertRaises(buddy_guard.Damaged):
            self.call('load')
        self.assertTrue(archive.is_file())
        self.assertEqual(self.path.read_bytes(), b'damaged')

    def test_reset_does_not_erase_notebook_if_inactive_art_fails_archive_verification(self):
        born = self.buddy()
        self.sql("UPDATE drawings SET recipe_hash='bad' WHERE id NOT IN (SELECT draft_id FROM companion)")
        with self.assertRaises(ValueError):
            self.call('reset', draftId=born['draftId'], notebookId=born['notebookId'], expectedPhase='born')
        self.assertEqual(self.sql('SELECT count(*) FROM drawings'), [(2,)])
        self.assertEqual(self.sql('SELECT draft_id FROM companion'), [(born['draftId'],)])
        self.assertEqual(buddy_guard.archives(self.store / 'backups', buddy_guard.RESET), [])
        self.assertTrue(self.call('load')['recoveredFrom'])

    def test_missing_lab_database_uses_its_backup_before_copying_the_real_notebook(self):
        born = self.buddy()
        original = self.path.read_bytes()
        lab = self.store / 'adventure-lab'
        def launch():
            return service.handle(lab, dict(op='lab-open', sourceStore=str(self.store)), lab=True)
        first = launch()
        service.handle(lab, dict(op='set-ai', provider='codex', model='lab-only'), lab=True)
        (lab / service.DB_NAME).unlink()
        restored = launch()
        self.assertTrue(restored['recoveredFrom'])
        self.assertEqual(restored['settings']['codex']['model'], 'lab-only')
        self.assertEqual(restored['notebookId'], first['notebookId'])
        self.assertEqual(restored['image'], born['image'])
        self.assertEqual(self.path.read_bytes(), original)

    def test_long_korean_lab_path_creates_rotates_and_reads_full_checksum_backups(self):
        root = self.store / ('한글 공책 #100% 긴 이름 ' * 6 + '끝')
        lab = root / 'adventure-lab'
        self.addCleanup(shutil.rmtree, buddy_guard.filesystem_path(root), True)
        def launch():
            return service.handle(lab, dict(op='lab-open', sourceStore=str(root)), lab=True)
        first = launch()
        for i in range(4):
            saved = service.handle(lab, dict(op='set-ai', provider='codex', model=f'test-{i}'), lab=True)
            self.assertNotIn('backupWarning', saved)
        files = buddy_guard.archives(lab / 'save-guard', buddy_guard.SAVE)
        self.assertEqual(len(files), 3)
        newest = files[-1]
        self.assertGreater(len(str(lab / 'save-guard' / newest.name)), 260)
        self.assertEqual(buddy_guard.SAVE.fullmatch(newest.name)[4], buddy_guard.digest(newest))
        (lab / service.DB_NAME).write_bytes(b'damaged')
        restored = launch()
        self.assertEqual((restored['recoveredFrom'], restored['notebookId'], restored['settings']['codex']['model']),
                         (newest.name, first['notebookId'], 'test-3'))

    def test_backup_failure_preserves_committed_action_and_previous_copies(self):
        born = self.buddy()
        before = self.saves()
        req = dict(draftId=born['draftId'], notebookId=born['notebookId'], requestId='once', action='feed')
        with patch.object(buddy_guard, 'flush', side_effect=OSError('disk full')):
            reply = self.call('care', **req)
        self.assertTrue(reply['ok'] and reply['accepted'] and reply['backupWarning'])
        self.assertEqual(self.saves(), before)
        self.assertEqual(self.call('care', **req)['care'], reply['care'])
        self.assertEqual(self.call('load')['care'], reply['care'])
        self.assertEqual(len(self.saves()), 3)


if __name__ == '__main__':
    unittest.main()
