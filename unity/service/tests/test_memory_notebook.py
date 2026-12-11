from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import tempfile
import unittest
from unittest.mock import Mock

from test_buddy_service import drawing, recipe, service


class MemoryNotebookTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.store = Path(folder.name) / 'store'
        service.handle(self.store, dict(op='set-ai', provider='claude'))
        self.image = drawing()
        infer = Mock(return_value=json.dumps(recipe(), ensure_ascii=False))
        draft = service.handle(self.store, dict(op='analyze', image=self.image), infer=infer)
        born = service.handle(self.store, dict(op='birth', draftId=draft['draftId'], name='기록이',
                                               species='plant', element='nature'))
        self.key = dict(notebookId=born['notebookId'], draftId=born['draftId'])
        self.database = self.store / service.DB_NAME

    def book(self, action='status', **args):
        return service.handle(self.store, dict(self.key, op='memories', action=action, **args))['memories']

    def test_reads_original_drawing_and_only_reliable_legacy_evidence_without_writes(self):
        before = self.database.read_bytes()
        new = self.book()
        self.assertEqual([(m['kind'], m['hasDate']) for m in new['milestones']], [('met', True)])
        self.assertEqual(self.database.read_bytes(), before)
        self.assertEqual(service.handle(self.store, dict(op='load'))['image'], self.image)
        with closing(sqlite3.connect(self.database)) as db:
            core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
            core.pop('milestones')
            core.update(stage=3, level=30, version=4, history=[dict(event='evolved', stage=2)],
                        record=dict(win=20, lose=1))
            core.pop('evolution', None)
            db.execute('UPDATE companion SET core=?', (json.dumps(core),))
            db.commit()
        legacy = self.database.read_bytes()
        self.assertEqual(self.book()['milestones'], [dict(kind='evolved', stage=2, region='', at=0, hasDate=False)])
        self.assertEqual(self.database.read_bytes(), legacy)
        self.assertEqual(service.handle(self.store, dict(op='load'))['image'], self.image)

    def test_chat_lines_are_per_speaker_idempotent_exact_and_survive_rolling_history(self):
        chat = Mock(return_value='반가워! 오늘은 비가 오네.')
        req = dict(self.key, op='chat', requestId='first', message='오늘 뭐 해?')
        result = service.handle(self.store, req, chat=chat)
        recent = self.book()['recent']
        self.assertEqual([x['text'] for x in recent], [req['message'], result['line']])
        self.assertEqual(self.book()['quotes'], [])
        line = dict(turnId='first', speaker='buddy')
        with ThreadPoolExecutor(2) as pool:
            replies = list(pool.map(lambda _: self.book('save', **line), range(2)))
        self.assertEqual(replies[0], replies[1])
        self.assertEqual(replies[0]['quotes'], [recent[1]])
        self.assertEqual(self.book('save', turnId='first', speaker='user')['quotes'], [recent[1], recent[0]])
        with self.assertRaises(ValueError):
            self.book('save', turnId='unknown', speaker='buddy')
        with self.assertRaises(ValueError):
            self.book('save', turnId='first', speaker='other')
        with closing(sqlite3.connect(self.database)) as db:
            db.executemany('INSERT INTO buddy_interactions(draft_id,request_id,op,argument,accepted,line) VALUES(?,?,?,?,?,?)',
                           [(self.key['draftId'], f'new{i}', 'chat', '다음 말', 1, '다음 답') for i in range(12)]
                           + [(self.key['draftId'], 'pending', 'chat', '전송 중', None, None)])
            db.commit()
        with self.assertRaises(ValueError):
            self.book('save', turnId='pending', speaker='user')
        self.assertNotIn(recent[1], self.book()['recent'])
        self.assertEqual(self.book('save', **line)['quotes'], [recent[1], recent[0]])
        self.assertEqual(self.book('remove', **line)['quotes'], [recent[0]])
        self.assertEqual(self.book('remove', **line)['quotes'], [recent[0]])
        with closing(sqlite3.connect(self.database)) as db:
            self.assertEqual(db.execute('SELECT argument,line FROM buddy_interactions WHERE request_id=?', ('first',)).fetchone(),
                             (req['message'], result['line']))
        chat.assert_called_once()

    def test_full_notebook_rejects_overflow_and_reset_is_identity_scoped(self):
        req = dict(self.key, op='chat', requestId='q0', message='첫 질문')
        service.handle(self.store, req, chat=lambda *args: '첫 답')
        with closing(sqlite3.connect(self.database)) as db:
            db.executemany('INSERT INTO buddy_interactions(draft_id,request_id,op,argument,accepted,line) VALUES(?,?,?,?,?,?)', [
                (self.key['draftId'], f'q{i}', 'chat', f'질문 {i}', 1, f'답변 {i}') for i in range(1, 11)])
            db.commit()
        for i in range(10):
            for speaker in ('user', 'buddy'):
                state = self.book('save', turnId=f'q{i}', speaker=speaker)
        with self.assertRaisesRegex(ValueError, '20개'):
            self.book('save', turnId='q10', speaker='user')
        self.assertEqual(self.book()['quotes'], state['quotes'])
        lab = self.store / 'adventure-lab'
        local = service.handle(lab, dict(op='lab-open', sourceStore=str(self.store)), lab=True)
        key = dict(notebookId=local['notebookId'], draftId=local['draftId'])
        self.assertEqual(service.handle(lab, dict(key, op='memories', action='status'), lab=True)['memories']['quotes'], state['quotes'])
        new = service.handle(lab, dict(key, op='adventure', action='debug-rebirth', requestId='restart'), lab=True)
        self.assertEqual(service.handle(lab, dict(key, notebookId=new['notebookId'], op='memories', action='status'),
                                       lab=True)['memories']['quotes'], [])
        self.assertEqual(self.book()['quotes'], state['quotes'])
        service.handle(self.store, dict(self.key, op='reset', expectedPhase='born'))
        with self.assertRaises(ValueError):
            self.book('remove', turnId='q0', speaker='buddy')
        with closing(sqlite3.connect(self.database)) as db:
            self.assertEqual(db.execute('SELECT COUNT(*) FROM memory_quotes').fetchone()[0], 0)

    def test_utf8_document_and_per_line_limits_preserve_existing_lines(self):
        service.handle(self.store, dict(self.key, op='chat', requestId='hello', message='안녕'), chat=lambda *args: '안녕!')
        with closing(sqlite3.connect(self.database)) as db:
            db.executemany('INSERT INTO buddy_interactions(draft_id,request_id,op,argument,accepted,line) VALUES(?,?,?,?,?,?)', [
                (self.key['draftId'], f'long{i}', 'chat', '질문', 1, '봄' * (3001 if i == 5 else 3000))
                for i in range(6)])
            db.commit()
        for i in range(4):
            self.book('save', turnId=f'long{i}', speaker='buddy')
        before = self.book()['quotes']
        with self.assertRaisesRegex(ValueError, '용량'):
            self.book('save', turnId='long4', speaker='buddy')
        with self.assertRaisesRegex(ValueError, '3,000'):
            self.book('save', turnId='long5', speaker='buddy')
        self.assertEqual(self.book()['quotes'], before)
