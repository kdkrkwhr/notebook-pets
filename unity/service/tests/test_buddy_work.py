from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import sys
import tempfile
from threading import Event
import unittest
from unittest.mock import Mock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import buddy_service as service
import buddy_work
import vision_cli
from test_buddy_service import drawing, recipe


class BuddyWorkTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.store = Path(tmp.name)
        service.handle(self.store, dict(op='set-ai', provider='claude'))
        draft = service.handle(self.store, dict(op='analyze', image=drawing()), lambda *args: json.dumps(recipe()))
        self.born = service.handle(self.store, dict(op='birth', draftId=draft['draftId'], name='Willow', species='ghost', element='wind'))
        self.identity = dict(notebookId=self.born['notebookId'], draftId=draft['draftId'], language='en')
        self.model = Mock(return_value='Day one\nWrite the opening paragraph.')
        self.task = dict(op='work', action='run', mode='quick', message='Plan a week of writing.',
                         requestId='writing', **self.identity)
        self.rate = dict(op='work', action='rate', workId='writing', requestId='rating', rating='positive', **self.identity)
        self.tip = dict(op='work', action='tip', workId='writing', requestId='oliver', **self.identity)

    def call(self, request):
        return service.handle(self.store, request, work=self.model)

    def reopen(self):
        return self.call(dict(op='load', language=self.identity['language']))['work']

    def test_basic_commissions_localize_and_settle_feedback_once(self):
        self.call(dict(op='set-ai', provider='claude', mode='basic'))
        for key, trait in [('sort','insight'),('letter','empathy'),('trail','courage')]:
            request = dict(self.task, requestId=key, jobId=key, language='ko')
            ready = self.call(request)['work']
            self.assertEqual((ready['jobId'], ready['state']), (key, 'ready'))
            self.assertEqual(self.call(dict(request, language='en'))['work']['result'], ready['result'])
            rate = dict(self.rate, workId=key, requestId='rate-'+key, feedback=trait)
            with ThreadPoolExecutor(2) as pool:
                outcomes = list(pool.map(self.call, [rate,rate]))
            self.assertCountEqual([v['awardedNow'] for v in outcomes], [True,False])
            saved = self.call(dict(op='load', language='en'))
            self.assertEqual(saved['work']['feedback'], trait)
            self.assertEqual(next(a['points'] for a in saved['adventure']['aptitudes'] if a['id']==trait), 2)
        self.assertFalse(next(i['locked'] for i in saved['housing']['items'] if i['id']=='oliver-writing-table'))
        self.model.assert_not_called()

    def test_real_task_modes_and_all_reward_bands_ignore_client_claims(self):
        self.call(dict(op='set-ai', provider='codex', model='chosen-model'))
        cases = [('quick', 14, 30, 12), ('quick', 15, 35, 18), ('quick', 45, 40, 24),
                 ('thorough', 0, 40, 24), ('thorough', 44, 45, 32), ('thorough', 45, 50, 40)]
        total = 0
        for i, (mode, duration, coins, xp) in enumerate(cases):
            key = str(i)
            request = dict(self.task, mode=mode, requestId=key, elapsedSeconds=999, rewardCoins=9999)
            with patch.object(buddy_work, 'monotonic', side_effect=[10., 10. + duration]):
                ready = self.call(request)['work']
            provider, prompt, path, model, model_mode = self.model.call_args.args
            self.assertEqual((provider, path, model, model_mode), ('codex', '', 'chosen-model', mode))
            self.assertIn('English', prompt)
            self.assertIn(self.task['message'], prompt)
            self.assertIn('well-developed' if mode == 'thorough' else 'concise', prompt)
            self.assertEqual((ready['result'], ready['elapsedSeconds'], ready['state'], ready['coins']),
                             (self.model.return_value, duration, 'ready', total))
            self.assertEqual(self.call(request)['work'], ready)
            self.assertFalse(self.call(dict(request, requestId='too-early-' + key))['accepted'])
            award = self.call(dict(self.rate, requestId='rate' + key, workId=key, mode='quick',
                                   elapsedSeconds=999, rewardXp=9999))
            total += coins
            self.assertEqual((award['work']['rewardCoins'], award['work']['rewardXp'], award['work']['state']),
                             (coins, xp, 'rated'))
            self.assertEqual((award['awardedNow'], award['awardedCoins'], award['awardedXp']), (True, coins, xp))
            for field in ('work', 'housing', 'adventure'):
                self.assertEqual(award[field]['coins'], total)
            self.assertEqual(award['work']['xp'], award['care']['xp'])
        self.assertEqual(self.model.call_count, len(cases))
        saved = self.reopen()
        self.assertEqual((saved['level'], saved['xp'], saved['tipCount'], saved['tipWorkId']), (2, 50, 6, '0'))
        for i in range(6):
            result = self.call(dict(self.tip, requestId='tip' + str(i), workId=str(i)))['work']
            self.assertEqual((result['tipCount'], result['coins']), (5 - i, total + 3 * (i + 1)))
        self.assertEqual((result['tipCoins'], result['tipWorkId']), (0, ''))

    def test_ratings_tips_retry_concurrency_and_transaction_rollback(self):
        self.call(self.task)
        with closing(sqlite3.connect(self.store / service.DB_NAME, isolation_level=None)) as db:
            for action, request, column, old_coins, new_coins in [
                    ('rating', self.rate, 'rate_id', 0, 30), ('tip', self.tip, 'tip_id', 30, 33)]:
                db.execute(f"""CREATE TRIGGER no_write BEFORE UPDATE OF {column} ON buddy_work
                               BEGIN SELECT RAISE(ABORT,'disk full'); END""")
                with self.assertRaises(sqlite3.IntegrityError):
                    self.call(request)
                self.assertEqual(self.reopen()['coins'], old_coins)
                db.execute('DROP TRIGGER no_write')
                with ThreadPoolExecutor(2) as pool:
                    first, replay = pool.map(self.call, [request, request])
                self.assertEqual(first['work'], replay['work'])
                self.assertCountEqual([first['awardedNow'], replay['awardedNow']], [True, False])
                self.assertTrue(replay['accepted'])
                duplicate = self.call(dict(request, requestId='another-' + action))
                self.assertFalse(duplicate['accepted'])
                self.assertEqual(self.reopen()['coins'], new_coins)
        self.assertFalse(self.call(dict(self.rate, rating='negative', requestId='change'))['accepted'])
        with self.assertRaises(ValueError):
            self.call(dict(self.rate, rating='negative'))
        with self.assertRaises(ValueError):
            self.call(dict(self.tip, requestId=self.rate['requestId']))
        self.assertEqual(self.reopen()['rewardXp'], 12)
        # A different game feature spends the exact wallet into which Buddy Work paid.
        order = self.call(dict(op='housing', action='buy', zone='yard', itemId='yard-daisies', revision=0, **self.identity))
        self.assertTrue(order['accepted'])
        self.assertLess(order['housing']['coins'], 33)
        self.assertEqual(self.reopen()['coins'], order['housing']['coins'])

    def test_negative_reward_and_no_tip_for_unrated_or_negative_work(self):
        self.assertEqual(self.reopen()['state'], 'none')
        self.assertFalse(self.call(dict(self.rate, requestId='premature'))['accepted'])
        ready = self.call(self.task)['work']
        self.assertEqual(self.reopen(), ready)
        self.assertFalse(self.call(self.tip)['accepted'])
        negative = self.call(dict(self.rate, rating='negative'))['work']
        self.assertEqual((negative['rating'], negative['coins'], negative['rewardXp'], negative['tipCount']),
                         ('negative', 5, 2, 0))
        self.assertFalse(self.call(self.tip)['accepted'])
        self.assertEqual(self.reopen(), negative)
        self.model.assert_called_once()

    def test_distinct_dispatches_refusal_replay_and_previous_rating_never_hide_new_work(self):
        entered, finish = Event(), Event()
        def delayed(*_):
            entered.set()
            if not finish.wait(12):
                raise AssertionError('test timed out')
            return 'First response'
        self.model.side_effect = delayed
        second = dict(self.task, requestId='second')
        with ThreadPoolExecutor(1) as pool:
            first = pool.submit(self.call, self.task)
            try:
                self.assertTrue(entered.wait(5))
                with self.assertRaises(service.GameError) as busy:
                    self.call(second)
                self.assertEqual(busy.exception.code, 'busy')
            finally:
                finish.set()
            self.assertEqual(first.result()['work']['result'], 'First response')
        self.assertFalse(self.call(second)['accepted'])
        self.assertTrue(self.call(self.rate)['awardedNow'])
        self.assertFalse(self.call(second)['accepted'])  # the declined ID cannot launch a model on retry
        self.model.side_effect = None
        self.model.return_value = 'Another result'
        self.call(dict(second, requestId='fresh'))
        old = self.call(self.rate)
        self.assertTrue(old['accepted'])
        self.assertEqual((old['awardedNow'], old['awardedCoins'], old['awardedXp']), (False, 0, 0))
        self.assertEqual((old['work']['workId'], old['work']['result'], old['work']['state']),
                         ('fresh', 'Another result', 'ready'))
        self.assertEqual(self.model.call_count, 2)

    def test_failure_restart_preflight_and_stale_identity(self):
        for req in (dict(self.task, message=' '), dict(self.task, message='x' * 4001),
                    dict(self.task, mode='bogus'), dict(self.task, draftId='previous'), dict(self.task, notebookId='old')):
            with self.assertRaises(ValueError):
                self.call(req)
        self.model.assert_not_called()
        self.model.side_effect = vision_cli.CliUnavailable('offline')
        with self.assertRaises(vision_cli.CliUnavailable):
            self.call(self.task)
        self.assertEqual(self.reopen()['state'], 'none')
        self.model.side_effect = ValueError('interrupted')
        with self.assertRaises(buddy_work.UnconfirmedWork):
            self.call(self.task)
        lost = self.reopen()
        self.assertEqual((lost['state'], lost['coins'], lost['tipCount']), ('unconfirmed', 0, 0))
        with self.assertRaises(buddy_work.UnconfirmedWork):
            self.call(self.task)
        with self.assertRaises(ValueError):
            self.call(dict(self.task, message='different task'))
        self.assertEqual(self.model.call_count, 2)
        self.assertFalse(self.call(self.rate)['accepted'])
        self.model.side_effect = None
        self.assertEqual(self.call(dict(self.task, requestId='explicit-retry'))['work']['state'], 'ready')
        self.assertEqual(self.model.call_count, 3)

    def test_inference_does_not_hold_database_lock_or_write_to_replacement_pet(self):
        entered, finish = Event(), Event()
        def delayed(*_):
            entered.set()
            if not finish.wait(12):
                raise AssertionError('test timed out')
            return 'A finished draft'
        self.model.side_effect = delayed
        with ThreadPoolExecutor(2) as pool:
            pending = pool.submit(self.call, self.task)
            try:
                self.assertTrue(entered.wait(5))
                self.assertEqual(self.reopen()['state'], 'unconfirmed')
                other = pool.submit(self.call, self.task)
                feed = self.call(dict(op='care', action='feed', requestId='meal', **self.identity))
                self.assertTrue(feed['accepted'])
            finally:
                finish.set()
            first = pending.result()
            self.assertEqual(first['care']['xp'], 10)
            self.assertEqual(other.result()['work'], first['work'])
        self.model.assert_called_once()
        self.call(self.rate)
        entered.clear()
        finish.clear()
        with ThreadPoolExecutor(1) as pool:
            pending = pool.submit(self.call, dict(self.task, requestId='reset-during-work'))
            try:
                self.assertTrue(entered.wait(5))
                self.call(dict(op='reset', expectedPhase='born', **self.identity))
            finally:
                finish.set()
            with self.assertRaises(ValueError):
                pending.result()
        self.assertEqual(self.call(dict(op='load'))['phase'], 'empty')

    def test_both_configured_cli_transports_receive_only_the_text_and_selected_effort(self):
        fixture = self.store / 'fixture_cli.py'
        fixture.write_text("""import json, pathlib, sys
a = sys.argv[1:]
if '--help' in a:
    print('--safe-mode --restricted --strict-mcp-config --permission-prompts --setting-sources '
          '--no-session-persistence --input-format --ignore-user-config --ignore-rules --ephemeral')
elif 'auth' in a:
    print(json.dumps(dict(loggedIn=True, authMethod='claude.ai', apiProvider='firstParty')))
elif 'login' in a:
    print('Logged in using ChatGPT')
else:
    data = sys.stdin.buffer.read().decode('utf-8')
    assert 'Weekly plan' in data and '--image' not in a
    if 'exec' in a:
        assert 'read-only' in a and 'shell_tool' in a and 'web_search="disabled"' in a
        assert 'model_reasoning_effort="high"' in a
        pathlib.Path(a[a.index('--output-last-message') + 1]).write_text('An actual plan.', 'utf-8')
    else:
        assert a[a.index('--tools') + 1] == '' and a[a.index('--effort') + 1] == 'low'
        assert 'deliverable' in a[a.index('--system-prompt') + 1]
        assert len(json.loads(data)['message']['content']) == 1
        print(json.dumps(dict(type='result', result='A short draft.')))
""", encoding='utf-8')
        with patch.object(vision_cli, 'command', return_value=[sys.executable, str(fixture)]):
            for provider, mode, answer in [('claude', 'quick', 'A short draft.'), ('codex', 'thorough', 'An actual plan.')]:
                self.assertEqual(vision_cli.perform_work(provider, 'Weekly plan', '', '', mode), answer)


if __name__ == '__main__':
    unittest.main()
