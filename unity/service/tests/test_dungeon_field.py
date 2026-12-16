"""Exercise the actual SQLite request boundary with separate player and lab saves."""
from concurrent.futures import ThreadPoolExecutor
import copy
import json
import sqlite3
from contextlib import closing
import unittest

import test_adventure
from test_buddy_service import service
import dungeon_field as rules


def encode(masks):
    groups = []
    for mask in masks:
        if groups and groups[-1] >> 6 == mask and groups[-1] % 64 != 63:
            groups[-1] += 1
        else:
            groups.append(mask << 6)
    return ''.join(f'{group:04x}' for group in groups)


def controls(field, *, lose=False):
    """Drive a simulated keyboard, never supply HP, rewards, positions or victory."""
    f = copy.deepcopy(field)
    f['history'] = []
    inputs = []
    while not f['done'] and len(inputs) < rules.MAX_TICKS:
        living = [e for e in f['foes'] if e['hp']]
        def distance(e):
            return (e['x']-f['x'])**2 + (e['z']-f['z'])**2
        mask = 0
        if lose:
            mask = rules.UP if f['z'] < 0 else 0
        else:
            if living:
                target = min(living, key=distance)
                dx, dz = target['x']-f['x'], target['z']-f['z']
                if distance(target) <= rules.REACH**2:
                    mask |= rules.ATTACK | rules.PULSE
                if distance(target) < 190**2:
                    dx = dz = 0
                if any(0 < e['wind'] <= 2 for e in living) and not f['dash']:
                    mask = rules.DASH
                    dx, dz = (-280 if f['x'] > 0 else 280), 0
            else:
                dx, dz = -f['x'], (0 if f['rest'] and not f['spring'] else rules.EXIT_Z) - f['z']
                if dx*dx + dz*dz <= 100**2:
                    mask = rules.USE
            mask |= rules.LEFT if dx < -15 else rules.RIGHT if dx > 15 else 0
            mask |= rules.DOWN if dz < -15 else rules.UP if dz > 15 else 0
        inputs.append(mask)
        rules.step(f, mask)
    assert f['done'] and bool(f['hp']) != lose, (len(inputs), f)
    return encode(inputs), f


class FieldServiceTests(unittest.TestCase):
    setUp = test_adventure.AdventureTests.setUp
    born = test_adventure.AdventureTests.born
    open_lab = test_adventure.AdventureTests.open_lab
    request = test_adventure.AdventureTests.request
    act = test_adventure.AdventureTests.act

    def start_lab(self, key='forestruins'):
        buddy = self.open_lab()
        ex = self.act(buddy, 'debug-enter', lab=True, dungeonId=key)['adventure']['expedition']
        return buddy, dict(choiceId=ex['choiceId'], dungeonId=key)

    def test_checkpoint_reopens_at_exact_state_without_more_energy(self):
        buddy, args = self.start_lab()
        entry = self.act(buddy, 'field-safe', lab=True, **args)['adventure']
        trace = encode([rules.UP]*20 + [rules.ATTACK]*10 + [rules.DASH | rules.LEFT])
        req = self.request(buddy, 'field-step', fieldTick=0, fieldTrace=trace, **args)
        out = service.handle(self.lab, req, lab=True)
        self.assertTrue(out['accepted'])
        self.assertEqual(out, service.handle(self.lab, req, lab=True))
        loaded = self.open_lab()['adventure']
        saved = loaded['expedition']['field']
        self.assertEqual(saved, out['adventure']['expedition']['field'])
        self.assertEqual(saved['tick'], 31)
        self.assertTrue(saved['dash'] and saved['x'])
        self.assertEqual(entry['energy']['charges'], loaded['energy']['charges'])
        self.assertNotIn('history', saved)
        self.act(buddy, 'field-step', lab=True, accepted=False, fieldTick=0, fieldTrace=trace, **args)
        self.act(buddy, 'safe', lab=True, accepted=False, **args)
        self.act(buddy, 'field-risk', lab=True, accepted=False, **args)
        with self.assertRaises(ValueError):
            service.handle(self.lab, dict(req, fieldTrace='0001'), lab=True)
        tail, predicted = controls(saved)
        result = self.act(buddy, 'field-step', lab=True, fieldTick=31, fieldTrace=tail, **args)['adventure']
        self.assertEqual(result['lastRun']['hp'], predicted['hp']/100)
        self.assertEqual(result['expedition']['phase'], 'next')
        self.assertNotIn('field', result['expedition'])

    def test_invalid_stale_mismatched_and_untrusted_result_input(self):
        buddy, args = self.start_lab()
        self.act(buddy, 'field-safe', lab=True, **args)
        before = self.open_lab()['adventure']['expedition']
        for fields in (dict(fieldTrace='zzzz'), dict(fieldTrace='ffff'*40), dict(fieldTrace=''),
                       dict(fieldTick=42), dict(choiceId='stale'), dict(dungeonId='hellgate')):
            payload = dict(args, fieldTrace='0001', fieldTick=0, language='en')
            payload.update(fields)
            res = self.act(buddy, 'field-step', lab=True, accepted=False, **payload)
            self.assertIn('room' if 'choiceId' in fields or 'dungeonId' in fields or 'fieldTick' in fields else 'run', res['line'])
        self.assertEqual(before, self.open_lab()['adventure']['expedition'])
        out = self.act(buddy, 'field-step', lab=True, fieldTick=0, fieldTrace='0000',
                       hp=999, complete=True, coins=900, foes=[], **args)['adventure']
        self.assertEqual(out['expedition']['field']['hp'], before['field']['hp'])
        self.assertEqual(out['coins'], buddy['adventure']['coins'])
        self.assertFalse(out['lastRun']['id'])

    def test_no_payout_on_loss_and_repeated_free_lab_entry(self):
        buddy, args = self.start_lab('icekingdom')
        entry = self.act(buddy, 'field-safe', lab=True, **args)['adventure']
        trace, _ = controls(entry['expedition']['field'], lose=True)
        res = self.act(buddy, 'field-step', lab=True, fieldTick=0, fieldTrace=trace, **args)['adventure']
        self.assertEqual(res['lastRun']['outcome'], 'lose')
        self.assertFalse(res['lastRun']['complete'] or res['lastRun']['itemId'])
        self.assertEqual(res['coins'], entry['coins'])
        for _ in range(7):
            again = self.act(buddy, 'debug-enter', lab=True, dungeonId='icekingdom')['adventure']
            self.assertEqual(again['expedition']['roomIndex'], 0)
            self.assertEqual(again['energy']['charges'], again['energy']['capacity']-1)

    def test_forest_three_rooms_and_one_reward_with_concurrent_retries(self):
        buddy, args = self.start_lab()
        for i in range(3):
            entry = self.act(buddy, 'field-safe', lab=True, **args)['adventure']['expedition']
            trace, predicted = controls(entry['field'])
            req = self.request(buddy, 'field-step', fieldTick=0, fieldTrace=trace, **args)
            with ThreadPoolExecutor(3) as pool:
                replies = list(pool.map(lambda _: service.handle(self.lab, req, lab=True), range(3)))
            self.assertTrue(all(r['accepted'] and r == replies[0] for r in replies))
            current = replies[0]['adventure']
            run = current['lastRun']
            self.assertEqual(run['hp'], predicted['hp']/100)
            self.assertEqual(run['roomIndex'], i)
            self.assertEqual(run['complete'], i == 2)
            self.assertEqual(run['coins'], 10 if i == 2 else 0)
            if i < 2:
                nxt = self.act(buddy, 'enter', lab=True, **args)['adventure']['expedition']
                args.update(choiceId=nxt['choiceId'])
        self.assertEqual(run['itemId'], 'acorn-cap')
        self.assertEqual(self.open_lab()['adventure']['coins'], buddy['adventure']['coins'] + 10)
        with closing(sqlite3.connect(self.lab / service.DB_NAME)) as db:
            core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
            self.assertEqual(core['collectibles']['acorn-cap'], 1)
            self.assertEqual(core['dungeons']['last_run']['format'], 'stage-v1')
            self.assertGreater(core['dungeons']['last_run']['rooms'][0]['field_ticks'], 1)

    def test_existing_normal_room_and_independent_lab(self):
        buddy = self.born()
        self.dice.script = [.8, .01]
        walk = self.act(buddy, 'walk')['adventure']['walk']
        self.act(buddy, 'flee' if walk['kind']=='wild' else 'leave', choiceId=walk['choiceId'])
        old = self.act(buddy, 'enter', dungeonId='hellgate')['adventure']
        args = dict(choiceId=old['expedition']['choiceId'], dungeonId='hellgate')
        self.assertNotIn('field', old['expedition'])
        reopen = service.handle(self.real, dict(op='load'))
        state = self.act(reopen, 'field-safe', **args)['adventure']
        self.assertEqual(state['energy']['charges'], old['energy']['charges'])
        lab_buddy, _ = self.start_lab()
        self.assertNotEqual(lab_buddy['notebookId'], buddy['notebookId'])
        result = service.handle(self.real, dict(op='load'))['adventure']
        self.assertEqual(state['expedition'], result['expedition'])
        with self.assertRaises(ValueError):
            self.act(buddy, 'debug-enter', dungeonId='hellgate')
