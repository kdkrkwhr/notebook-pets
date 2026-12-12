import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import sys
import tempfile
import unittest
import uuid
from contextlib import closing
from concurrent.futures import ThreadPoolExecutor
from unittest.mock import patch

from test_buddy_service import SERVICE, drawing, recipe, service
from ports import ExecutionContext
import collectibles
import dungeons


class ExpeditionDice:
    """Control only injected chance and time, retaining the engine's HP, XP and reward math."""
    def __init__(self):
        self.script = []
        self.region = 0
        self.combat = (.2, 0)
        self.call = 0

    def random(self):
        if self.script:
            return self.script.pop(0)
        value = self.combat[self.call % 2]
        self.call += 1
        return value

    def uniform(self, a, b):
        return (a + b) / 2

    def choice(self, options):
        return 'atk' if 'atk' in options else options[0]

    def randrange(self, n):
        return self.region % n

    def randint(self, a, b):
        return b


class AdventureTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.real = Path(folder.name) / 'notebook'
        self.lab = self.real / 'adventure-lab'
        self.now = 1893466800  # 2030-01-01 noon in Korea; the eight-region scenario fits in one game day.
        self.dice = ExpeditionDice()
        context = patch.object(service, 'game_context', side_effect=lambda: ExecutionContext(
            service.rules(), service.templates(), self.now, self.dice, lambda: uuid.uuid4().hex))
        context.start()
        self.addCleanup(context.stop)

    def born(self):
        draft = service.handle(self.real, dict(op='analyze', image=drawing()), lambda *args: json.dumps(recipe()))
        return service.handle(self.real, dict(op='birth', draftId=draft['draftId'], name='연두', species='plant', element='nature'))

    def open_lab(self):
        return service.handle(self.lab, dict(op='lab-open', sourceStore=str(self.real)), lab=True)

    def request(self, buddy, action, **kwargs):
        return dict(op='adventure', notebookId=buddy['notebookId'], draftId=buddy['draftId'],
                    requestId=uuid.uuid4().hex, action=action, **kwargs)

    def act(self, buddy, action, *, lab=False, accepted=True, **kwargs):
        req = self.request(buddy, action, **kwargs)
        out = service.handle(self.lab if lab else self.real, req, lab=lab)
        self.assertEqual(out['accepted'], accepted, out)
        return out

    def child(self, path, req, lab=False):
        exe = os.environ.get('BUDDY_SERVICE_TEST_EXE')
        cmd = [exe] if exe else [sys.executable, str(SERVICE / 'buddy_service.py')]
        proc = subprocess.run([*cmd, '--store', str(path), *(['--lab'] if lab else [])], check=True,
                              capture_output=True, input=json.dumps(req).encode(), timeout=30)
        return json.loads(proc.stdout.decode('utf-8'))

    def test_lab_demo_and_packaged_boundary(self):
        open_req = dict(op='lab-open', sourceStore=str(self.real))
        self.assertFalse(self.child(self.real, open_req, True)['ok'])
        self.assertFalse(self.child(self.lab, open_req)['ok'])
        self.assertFalse(self.child(self.lab, dict(op='load'), True)['ok'])
        self.assertFalse(self.child(self.real, dict(op='adventure', action='debug-enter', dungeonId='hellgate'))['ok'])
        self.assertFalse((self.real / service.DB_NAME).exists())
        sample = self.child(self.lab, open_req, True)
        self.assertEqual(sample['phase'], 'born', sample)
        self.assertEqual(self.child(self.lab, open_req, True)['notebookId'], sample['notebookId'])
        self.assertFalse(self.child(self.lab, dict(op='load'))['ok'])
        ready = self.child(self.lab, self.request(sample, 'debug-ready', stage=1), True)
        self.assertTrue(ready['adventure']['ready'], ready)
        prepared = self.child(self.lab, self.request(sample, 'prepare', stage=1), True)['adventure']
        option = prepared['options'][2]
        evolve = self.request(sample, 'evolve', stage=1, choiceId=prepared['choiceId'], routeId=option['id'])
        evolved = self.child(self.lab, evolve, True)
        self.assertEqual(evolved, self.child(self.lab, evolve, True))
        self.assertEqual(evolved['adventure']['album'][1]['description'], option['description'])
        visit = self.child(self.lab, self.request(sample, 'debug-enter', dungeonId='clockworkcity'), True)
        self.assertEqual(visit['adventure']['expedition']['phase'], 'choice', visit)
        move = self.request(sample, 'safe', choiceId=visit['adventure']['expedition']['choiceId'])
        run = self.child(self.lab, move, True)['adventure']['lastRun']
        self.assertEqual(run['dungeonId'], 'clockworkcity')
        self.assertGreater(len(run['turns']), 0)
        self.assertEqual(self.child(self.lab, open_req, True)['adventure']['lastRun'], run)
        self.assertFalse((self.real / service.DB_NAME).exists())

    def test_copy_evolution_replays_album_and_original_birth(self):
        real = self.born()
        lab = self.open_lab()
        self.assertEqual(lab['image'], real['image'])
        self.assertNotEqual(lab['notebookId'], real['notebookId'])
        self.assertEqual(self.act(real, 'prepare', stage=1, accepted=False)['adventure']['options'], [])
        # From this point on only lab writes occur. The real database bytes must remain identical.
        before = (self.real / service.DB_NAME).read_bytes()
        for stage in (1, 2, 3):
            current = self.act(lab, 'debug-ready', stage=stage, lab=True)['adventure']
            self.assertTrue(current['ready'])
            prepared = self.act(lab, 'prepare', stage=stage, lab=True)['adventure']
            self.assertEqual(len(prepared['options']), 3)
            self.assertEqual(len(set(o['id'] for o in prepared['options'])), 3)
            self.assertEqual(prepared['options'], self.open_lab()['adventure']['options'])
            route = prepared['options'][1]
            req = self.request(lab, 'evolve', stage=stage, choiceId=prepared['choiceId'], routeId=route['id'])
            with ThreadPoolExecutor(2) as pool:
                results = list(pool.map(lambda _: service.handle(self.lab, req, lab=True), range(2)))
            self.assertEqual(results[0], results[1])
            after = self.open_lab()['adventure']
            self.assertEqual((after['stage'], after['element']), (stage + 1, route['element']))
            snapshot = after['album'][stage]
            self.assertTrue(snapshot['reached'])
            self.assertEqual((snapshot['title'], snapshot['description']), (route['title'], route['description']))
            self.assertGreater(snapshot['achievedAt'], 0)
            book = service.handle(self.lab, dict(op='memories', action='status', draftId=lab['draftId'],
                                                 notebookId=lab['notebookId']), lab=True)['memories']
            stages = [event for event in book['milestones'] if event['kind'] == 'evolved']
            self.assertEqual([event['stage'] for event in stages], list(range(2, stage + 2)))
            self.assertEqual(stages[-1]['at'], snapshot['achievedAt'])
            with closing(sqlite3.connect(self.lab / service.DB_NAME)) as db:
                core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
                self.assertEqual(core['evolution']['records'][-1]['prose']['appearance'], snapshot['description'])
            self.act(lab, 'evolve', stage=stage, choiceId=prepared['choiceId'], routeId=route['id'], lab=True, accepted=False)
        self.assertEqual(after['options'], [])
        self.assertFalse(after['ready'])
        birth = dict(op='birth', draftId=lab['draftId'], name=real['name'], species=real['species'], element=real['element'])
        self.assertEqual(service.handle(self.lab, birth, lab=True)['adventure']['stage'], 4)
        self.assertEqual((self.real / service.DB_NAME).read_bytes(), before)
        self.assertEqual(service.handle(self.real, dict(op='load'))['adventure']['stage'], 1)
        with self.assertRaises(ValueError):
            service.handle(self.real, self.request(real, 'debug-ready', stage=1))
        with self.assertRaises(ValueError):
            service.handle(self.real, self.request(real, 'debug-enter', dungeonId='hellgate'), lab=True)
        rebirth = self.request(lab, 'debug-rebirth')
        restarted = service.handle(self.lab, rebirth, lab=True)
        self.assertEqual(restarted, service.handle(self.lab, rebirth, lab=True))
        self.assertNotEqual(restarted['notebookId'], lab['notebookId'])
        self.assertEqual((restarted['adventure']['stage'], restarted['element'], restarted['image']), (1, real['element'], real['image']))
        with self.assertRaises(ValueError):
            self.act(lab, 'debug-ready', stage=1, lab=True)
        reset = service.handle(self.lab, dict(op='reset', expectedPhase='born', notebookId=restarted['notebookId'], draftId=lab['draftId']), lab=True)
        self.assertEqual(self.open_lab()['phase'], 'empty')
        demo = service.handle(self.lab, self.request(reset, 'debug-rebirth'), lab=True)
        self.assertEqual((demo['phase'], demo['name']), ('born', '새싹이'))
        self.assertEqual((self.real / service.DB_NAME).read_bytes(), before)

    def test_legacy_stage_migrates_on_action_and_reset_guards_identity(self):
        buddy = self.born()
        with closing(sqlite3.connect(self.real / service.DB_NAME)) as db:
            core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
            core.update(version=4, level=10, stage=2)
            core.pop('milestones', None)
            for key in ('journey', 'evolution'):
                core.pop(key, None)
            db.execute('UPDATE companion SET core=?', (json.dumps(core),))
            db.commit()
        saved = service.handle(self.real, dict(op='load'))['adventure']
        self.assertEqual(saved['stage'], 2)
        self.assertTrue(saved['album'][1]['reached'])
        self.assertEqual(saved['album'][1]['achievedAt'], 0)
        self.act(buddy, 'train')
        with closing(sqlite3.connect(self.real / service.DB_NAME)) as db:
            upgraded = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
            self.assertEqual((upgraded['version'], upgraded['pet_id']), (5, core['pet_id']))
        stale = self.request(buddy, 'walk')
        reset = service.handle(self.real, dict(op='reset', expectedPhase='born', notebookId=buddy['notebookId'], draftId=buddy['draftId']))
        with self.assertRaises(ValueError):
            service.handle(self.real, stale)
        restored = self.real.parent / 'restore'
        restored.mkdir()
        shutil.copyfile(self.real / 'backups' / reset['backupName'], restored / service.DB_NAME)
        self.assertEqual(service.handle(restored, dict(op='load'))['adventure']['stage'], 2)
        self.assertEqual(service.handle(self.real, dict(op='load'))['phase'], 'empty')

    def test_normal_walk_to_eight_guardians_and_atomic_loot(self):
        buddy = self.born()
        keys = list(dungeons.CATALOG)
        self.assertEqual(len(keys), 8)
        coins = 0
        for i, key in enumerate(keys):
            if key == 'dragonnest':
                # This day's fire guardian resists the plant starter. Use actual training actions.
                self.act(buddy, 'train')
                self.act(buddy, 'train')
            # Cleared regions are removed from the eligible set. The first remaining key is the next region.
            self.dice.script = [[.8, .3, .1][i % 3], .01]
            choice = self.act(buddy, 'walk')['adventure']
            entry = next(d for d in choice['dungeons'] if d['id'] == key)
            self.assertTrue(entry['discovered'])
            self.assertEqual(entry['nextRewardId'], collectibles.REWARDS[key][0])
            pending = choice['walk']
            action = {'wild':'flee', 'story':'leave', 'treasure':'collect'}[pending['kind']]
            self.act(buddy, action, choiceId='stale', accepted=False)
            resolved = self.act(buddy, action, choiceId=pending['choiceId'])
            coins = resolved['adventure']['coins']
            visit = self.act(buddy, 'enter', dungeonId=key)['adventure']['expedition']
            self.assertEqual(visit['dungeonId'], key)
            rounds = visit['roomCount']
            for room in range(rounds):
                token = visit['choiceId']
                self.dice.call = 0
                req = self.request(buddy, 'safe', dungeonId=key, choiceId=token)
                result = service.handle(self.real, req)
                replay = service.handle(self.real, req)
                self.assertEqual(result, replay)
                run = result['adventure']['lastRun']
                self.assertEqual(run['roomIndex'], room)
                self.assertEqual(run['outcome'], 'win', run)
                self.assertEqual(run['complete'], room == rounds - 1)
                book = service.handle(self.real, dict(op='memories', action='status', draftId=buddy['draftId'],
                                                      notebookId=buddy['notebookId']))['memories']
                guardians = [m for m in book['milestones'] if m['kind'] == 'dungeon']
                self.assertEqual([m['region'] for m in guardians], keys[:i + int(run['complete'])])
                if run['complete']:
                    self.assertEqual(guardians[-1]['at'], self.now)
                self.assertEqual(run['coins'], 10 if run['complete'] else 0)
                if run['roomKind'] == 'rest':
                    self.assertEqual(run['turns'], [])
                else:
                    self.assertGreater(len(run['turns']), 0)
                    self.assertEqual(run['turns'][-1]['enemyHp'], run['enemyHp'])
                self.act(buddy, 'risk', choiceId=token, accepted=False)
                if room < rounds - 1:
                    self.now += 301
                    self.act(buddy, 'enter', dungeonId=key, choiceId='stale', accepted=False)
                    visit = self.act(buddy, 'enter', dungeonId=key, choiceId=token)['adventure']['expedition']
            self.assertEqual(run['itemId'], entry['nextRewardId'])
            cleared = next(d for d in result['adventure']['dungeons'] if d['id'] == key)
            self.assertTrue(cleared['cleared'])
            self.assertEqual(cleared['nextRewardId'], collectibles.REWARDS[key][1])
            self.assertTrue(run['itemName'])
            self.assertEqual(run['itemRarity'], '일반')
            self.assertEqual(result['adventure']['coins'], coins + 10)
            self.assertEqual(self.act(buddy, 'status')['adventure']['lastRun'], run)
            self.act(buddy, 'enter', dungeonId=key, accepted=False)
            self.now += 601

    def test_story_offers_match_saved_choices_in_both_languages(self):
        buddy = self.open_lab()
        for region, events in [('abandonedlab', {0:('잠긴 표본함', 'Sealed Sample Case'), 2:('비상 전원', 'Backup Power')}),
                               ('dragonnest', {4:('고룡의 시험', 'Ancient Dragon’s Trial')})]:
            ex = self.act(buddy, 'debug-enter', lab=True, dungeonId=region)['adventure']['expedition']
            for index in range(max(events) + 1):
                self.assertEqual(ex['roomIndex'], index)
                for lang, title in zip(('ko','en'), events.get(index, ())):
                    view = self.act(buddy, 'status', lab=True, language=lang)['adventure']['expedition']
                    self.assertEqual(view['choiceId'], ex['choiceId'])
                    self.assertEqual(view['eventTitle'], title)
                    self.assertTrue(view['eventDetail'])
                    if lang == 'en':
                        self.assertNotRegex(view['eventDetail'], '[가-힣]')
                if index < max(events):
                    self.dice.call = 0
                    self.act(buddy, 'safe', lab=True, dungeonId=region, choiceId=ex['choiceId'])
                    ex = self.act(buddy, 'enter', lab=True, dungeonId=region, choiceId=ex['choiceId'])['adventure']['expedition']

    def test_wild_choice_restores_and_replays_engine_results_once(self):
        buddy = self.born()
        for action, odds, expected in [('battle', (0, .99), 'lose'), ('battle', (.99, 0), 'win'),
                                       ('battle', (0, 0), 'draw'), ('greet', (0, 0), 'greet'),
                                       ('flee', (0, 0), 'flee')]:
            self.now += 86400
            self.dice.script = [.1, .99]
            element = 'water' if expected == 'win' else 'fire'
            with patch.object(self.dice, 'choice', side_effect=lambda options: element if 'fire' in options else options[0]):
                walk = self.act(buddy, 'walk')['adventure']['walk']
            restored = self.child(self.real, dict(op='load', language='en'))['adventure']['walk']
            self.assertEqual(restored['choiceId'], walk['choiceId'])
            self.assertEqual((walk['species'], walk['element']), ('mammal', element))
            self.assertEqual((walk['attackMultiplier'], walk['enemyMultiplier']), (1.5, .67) if element == 'water' else (.67, 1.5))
            self.assertIn(f"Level {walk['level']}", restored['description'])
            self.dice.call, self.dice.combat = 0, odds
            req = self.request(buddy, action, choiceId=walk['choiceId'])
            with ThreadPoolExecutor(2) as pool:
                a, b = pool.map(lambda _: service.handle(self.real, req), range(2))
            self.assertEqual(a, b)
            result = a['adventure']['lastWild']
            self.assertEqual((a['adventure']['walk']['kind'], result['outcome'], result['choiceId']),
                             ('none', expected, walk['choiceId']))
            self.assertEqual(self.child(self.real, dict(op='load'))['adventure']['lastWild'], result)
            self.act(buddy, action, choiceId=walk['choiceId'], accepted=False)
            if action == 'battle':
                self.assertTrue(result['turns'])
                self.assertGreater(result['xp'], 0)
                last = result['turns'][-1]
                ratio = last['hp'] / result['maxHp'] - last['enemyHp'] / result['maxEnemyHp']
                self.assertEqual(expected, 'lose' if ratio < 0 else 'win' if ratio > 0 else 'draw')
            else:
                self.assertEqual((result['turns'], result['xp'], result['food'], result['rareFood']), ([], 0, 0, 0))

    def test_defeat_draw_and_failed_receipt_do_not_award_loot(self):
        buddy = self.open_lab()
        for outcome, odds in [('lose', (0, .2)), ('draw', (0, 0))]:
            entered = self.act(buddy, 'debug-enter', dungeonId='hellgate', lab=True)
            token = entered['adventure']['expedition']['choiceId']
            # Pin the damage branch: trap HP loss also decides a timed-out fight at equal HP ratios.
            with closing(sqlite3.connect(self.lab / service.DB_NAME)) as db, db:
                core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
                core['dungeons']['expedition']['event'] = 'trap'
                db.execute('UPDATE companion SET core=? WHERE slot=1', (json.dumps(core),))
            has_trap = outcome == 'lose'
            req = self.request(buddy, 'risk' if has_trap else 'safe', choiceId=token)
            self.dice.call, self.dice.combat = 0, odds
            self.dice.script = [.1] if has_trap else []
            with closing(sqlite3.connect(self.lab / service.DB_NAME)) as db:
                db.execute("""CREATE TRIGGER fail_receipt BEFORE INSERT ON adventure_receipts
                              BEGIN SELECT RAISE(ABORT, 'injected storage failure'); END""")
                with self.assertRaises(sqlite3.IntegrityError):
                    service.handle(self.lab, req, lab=True)
                self.assertEqual(self.open_lab()['adventure']['expedition']['choiceId'], token)
                db.execute('DROP TRIGGER fail_receipt')
            self.dice.call = 0
            self.dice.script = [.1] if has_trap else []
            result = service.handle(self.lab, req, lab=True)
            run = result['adventure']['lastRun']
            self.assertEqual((run['outcome'], run['itemId'], run['coins'], result['adventure']['coins']), (outcome, '', 0, 0))

    def test_lab_five_clears_have_three_standard_one_rare_then_coins_only(self):
        buddy = self.open_lab()
        first_clear = None
        for expected in ('일반', '일반', '일반', '희귀', ''):
            expedition = self.act(buddy, 'debug-enter', dungeonId='dreamforest', lab=True)['adventure']['expedition']
            for room in range(expedition['roomCount']):
                # The reward depends on the room offer; pass costly offers on this collections run.
                self.dice.script = [.9] if expedition['eventName'] in ('fork','trap','thorns') else []
                self.dice.call = 0
                token = expedition['choiceId']
                bonus = expedition['eventName'] in ('fork', 'trap', 'sanctuary', 'shrine', 'thorns')
                state = self.act(buddy, 'risk' if bonus else 'safe', choiceId=token, lab=True)['adventure']
                run = state['lastRun']
                self.assertEqual(run['outcome'], 'win')
                self.assertEqual(run['coins'], (10 if run['complete'] else 0) + (2 if bonus else 0))
                if run['complete']:
                    self.assertEqual(run['itemRarity'], expected)
                    self.assertEqual(bool(run['itemId']), bool(expected))
                    break
                expedition = self.act(buddy, 'enter', dungeonId='dreamforest', choiceId=token, lab=True)['adventure']['expedition']
            self.assertTrue(run['complete'])
            book = service.handle(self.lab, dict(op='memories', action='status', draftId=buddy['draftId'],
                                                 notebookId=buddy['notebookId']), lab=True)['memories']
            if first_clear is None:
                first_clear = self.now
            self.assertEqual([(m['region'], m['at']) for m in book['milestones'] if m['kind'] == 'dungeon'],
                             [('dreamforest', first_clear)])
            self.now += 60

    def test_normal_training_story_and_walk_progress_reach_all_stages(self):
        buddy = self.born()
        adventure = buddy['adventure']
        for day in range(65):
            self.now += 86400
            for action in ('feed', 'snack', 'play', 'sleep'):
                req = dict(self.request(buddy, action), op='care')
                self.assertTrue(service.handle(self.real, req)['accepted'])
            self.act(buddy, 'train')
            for roll, action in [(.8, 'leave'), (.1, 'battle')]:
                self.dice.script = [roll, .99]
                walk = self.act(buddy, 'walk')['adventure']['walk']
                self.dice.call = 0
                adventure = self.act(buddy, action, choiceId=walk['choiceId'])['adventure']
            if adventure['ready']:
                options = self.act(buddy, 'prepare', stage=adventure['stage'])['adventure']
                adventure = self.act(buddy, 'evolve', stage=adventure['stage'], routeId='keep', choiceId=options['choiceId'])['adventure']
            if adventure['stage'] == 4:
                break
        self.assertEqual(adventure['stage'], 4)
        self.assertTrue(all(page['reached'] for page in adventure['album']))
