"""Reproducible Unity field inputs and stage-v1 rewards, without a renderer."""
import copy
import json
from pathlib import Path
import random
import sys
import unittest

import test_p0
import dungeon_field as field
import dungeons
import engine


def scenario(key='forestruins', index=0, choice='safe', seed=0):
    day = '2030-01-01'
    room = dungeons.room_plan(key, day)[index]
    ex = dict(choice_id=f'{seed:02x}'+'b'*30, dungeon_id=key, index=room['index'], hp=12, max_hp=12,
              event='sanctuary' if room['kind'] == 'rest' else 'fork')
    return field.begin(ex, room, choice, 12, 0, 0, 0, dict(atk=12, **{'def':11}), 1, 1, 1,
                       dungeons.opponent_scale(key, room))


def fixtures():
    """PlayMode compares the whole simulated state, including windups and cooldowns."""
    rng = random.Random(482)
    cases = []
    for i, key in enumerate(dungeons.CATALOG):
        for room in (0, -1, 1):
            start = scenario(key, room, seed=i*23)
            state = copy.deepcopy(start)
            controls = []
            for tick in range(360):
                if state['done']:
                    break
                if tick < 23:
                    mask = field.UP
                elif state['rest']:
                    mask = field.USE | field.UP
                else:
                    mask = rng.choice([0, 1, 2, 4, 8, 5, 10, 9, 6]) | rng.choice([16, 0, 16, 80, 32, 0, 272, 528])
                field.step(state, mask)
                controls.append(mask)
                if len(controls) == 37 or tick == 359 or state['done']:
                    start.pop('history', None)
                    end = copy.deepcopy(state)
                    end.pop('history')
                    cases.append(dict(start=start, inputs=controls, expected=end))
                    start, controls = copy.deepcopy(end), []
    return dict(cases=cases)


class FieldRules(unittest.TestCase):
    def test_inputs_are_bounded_and_reproducible(self):
        for value in ('', '0', '12345', '0x12', 'ABCD', '00x0', [], 'ffff'*38, '0000'*2401):
            with self.assertRaises(ValueError):
                field.inputs(value)
        a, b = scenario(), scenario()
        field.replay(a, field.inputs('020b0406'))
        for mask in [field.UP]*12 + [field.ATTACK]*7:
            field.step(b, mask)
        self.assertEqual(a, b)
        self.assertEqual(a['tick'], 19)
        self.assertEqual(a['z'], -301)
        self.assertFalse(a['done'])

    def test_idle_does_not_farm_and_living_enemies_lock_the_gate(self):
        a = scenario()
        field.replay(a, [(0, 200), (field.ATTACK, 20)])
        self.assertTrue(all(e['hp'] == e['maximum'] and not e['awake'] for e in a['foes']))
        field.replay(a, [(field.UP, 52), (field.USE, 1)])
        self.assertFalse(a['done'])
        self.assertEqual(a['hp'], a['maximum'])
        self.assertTrue(any(e['awake'] for e in a['foes']))

    def test_solids_block_dashing_and_basic_attacks(self):
        a = scenario()
        a.update(x=282, z=-328)
        e = a['foes'][0]
        e.update(x=545, z=-328)
        field.step(a, field.ATTACK)
        self.assertEqual(e['hp'], e['maximum'])
        field.replay(a, [(field.RIGHT | field.DASH, 4)])
        self.assertLess(a['x'], 312)
        field.replay(a, [(field.LEFT | field.DOWN, 80)])
        self.assertEqual((a['x'], a['z']), (-field.X_LIMIT, -field.Z_LIMIT))

    def test_target_and_burst_cooldown(self):
        a = scenario()
        a['x'] = a['z'] = 0
        for i, foe in enumerate(a['foes']):
            foe.update(x=60+i*170, z=0)
        field.step(a, field.ATTACK | (2 << 8))
        first, second = a['foes']
        self.assertEqual(first['hp'], first['maximum'])
        self.assertLess(second['hp'], second['maximum'])
        field.step(a, field.PULSE)
        hits = [e['hp'] for e in a['foes']]
        self.assertLess(hits[0], first['maximum'])
        field.step(a, field.PULSE)
        self.assertEqual(hits, [e['hp'] for e in a['foes']])
        self.assertEqual(a['pulse'], 63)

    def test_warning_can_be_evaded_or_take_damage(self):
        a = scenario('dragonnest', -1)
        field.replay(a, [(field.UP, 14)])
        foe = a['foes'][0]
        self.assertGreater(foe['wind'], 0)
        b = copy.deepcopy(a)
        t = foe['wind']
        field.replay(a, [(0, t)])
        field.replay(b, [(field.RIGHT | field.DASH, t)])
        self.assertLess(a['hp'], b['hp'])
        self.assertEqual(b['hp'], b['maximum'])
        self.assertGreater(b['dash'], 0)
        for _ in range(600):
            if a['done']:
                break
            field.step(a, 0)
        self.assertEqual(field.combat(a)['outcome'], 'lose')

    def test_spring_once_then_use_gate_and_reject_trailing_ticks(self):
        for choice, amount in (('safe', 600), ('risk', 240)):
            a = scenario(index=1, choice=choice)
            a['hp'] = 80
            field.replay(a, [(field.USE, 1), (field.UP, 51), (field.USE, 1)])
            self.assertFalse(a['done'] or a['spring'])
            field.replay(a, [(field.DOWN, 25), (field.USE, 2)])
            self.assertEqual(a['hp'], 80+amount)
            field.replay(a, [(field.UP, 26), (field.USE, 1)])
            self.assertTrue(a['done'])
            with self.assertRaises(ValueError):
                field.replay(a, [(0, 1)])

    def test_eight_regions_two_layouts_and_clean_spawn(self):
        for key in dungeons.CATALOG:
            for room in dungeons.room_plan(key, '2030-01-01'):
                for seed in (0, 17, 34, 49):
                    a = scenario(key, room['index'], seed=seed)
                    self.assertTrue(all(not field._inside(e['x'], e['z'], a['blocks']) for e in a['foes']))
                    self.assertEqual(a['boss'], room['kind']=='boss')
                    self.assertEqual(a['rest'], not a['foes'])
                    self.assertTrue(all(not e['awake'] for e in a['foes']))

    def test_history_is_bounded_and_preserves_totals(self):
        a = scenario('dragonnest', -1)
        a.update(hit=10, harm=1, z=120)
        for _ in range(1800):
            field.step(a, field.ATTACK)
            if a['foes'][0]['hp'] == 0:
                break
        combat = field.combat(a)
        self.assertEqual(combat['rounds'], 20)
        self.assertEqual(combat['hp_enemy'], 0)
        self.assertAlmostEqual(sum(t['damage_enemy'] for t in combat['turns']), combat['max_hp_enemy'])


class DungeonEconomy(unittest.TestCase):
    setUp = test_p0.RuntimeTests.setUp
    seed = test_p0.RuntimeTests.seed

    def test_old_room_event_lock_save_validation_and_expiry(self):
        key = 'forestruins'
        self.seed(dungeons=dict(date=engine.today(), discovered=[key], cleared=[], misses=0, last_run=None))
        visit = engine.execute('123', 'explore_' + key)['dungeon_visit']
        st = engine.load_state('123')
        token = visit['choice_id']
        st['dungeons']['expedition']['event'] = 'provisions'
        self.assertTrue(engine.cmd_dungeon_choice(st, 'risk', token, direct=True)['ok'])
        st = engine.load_state('123')
        self.assertEqual(st['inventory']['normal_feed'], 2)
        self.assertFalse(engine.cmd_dungeon_choice(st, 'safe', token)['ok'])
        self.assertFalse(engine.cmd_dungeon_choice(st, 'risk', token, direct=True)['ok'])
        self.assertFalse(engine.cmd_field_step(st, token, 1, [(0, 1)])['ok'])
        st['dungeons']['expires_at'][key] = 1
        self.assertTrue(engine.cmd_field_step(st, token, 0, [(field.UP, 8)])['ok'])
        saved = engine.load_state('123')
        self.assertEqual(saved['dungeons']['expedition']['field']['tick'], 8)
        self.assertEqual(saved['inventory']['normal_feed'], 2)
        for changes in (dict(x=True), dict(tick=-1), dict(hp=0), dict(coins=2), dict(foes=[]),
                        dict(version=2), dict(history=[{}]), dict(dash=400)):
            broken = copy.deepcopy(saved)
            broken['dungeons']['expedition']['field'].update(changes)
            with self.assertRaises(ValueError):
                dungeons.validate(broken)


if __name__ == '__main__':
    if len(sys.argv) == 3 and sys.argv[1] == '--fixtures':
        Path(sys.argv[2]).write_text(json.dumps(fixtures(), separators=(',', ':')), 'utf8')
    else:
        unittest.main()
