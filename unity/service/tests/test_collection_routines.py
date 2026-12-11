import json
import sqlite3
import unittest
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing

import test_adventure
from test_buddy_service import service
import buddy_collection
import buddy_routines
import collectibles
import journeys
import personality


class CollectionRoutineTests(unittest.TestCase):
    setUp = test_adventure.AdventureTests.setUp
    born = test_adventure.AdventureTests.born
    request = test_adventure.AdventureTests.request
    act = test_adventure.AdventureTests.act
    child = test_adventure.AdventureTests.child

    def core(self, change=None):
        with closing(sqlite3.connect(self.real / service.DB_NAME)) as db:
            raw = db.execute('SELECT core FROM companion WHERE slot=1').fetchone()[0]
            if change:
                state = json.loads(raw)
                change(state)
                db.execute('UPDATE companion SET core=?', (json.dumps(state, ensure_ascii=False),))
                db.commit()
            return raw

    def test_legacy_catalog_read_is_pure_and_fitting_comes_from_saved_recipe(self):
        born = self.born()
        self.core(lambda st: st.update(version=4, collectible_discoveries=['gear-goggles']))
        before = self.core()
        book = self.act(born, 'status')['adventure']['wardrobe']
        self.assertEqual(len(book['items']), 24)
        self.assertEqual({i['id'] for i in book['items'] if i['region'] != 'common'}, collectibles.IDS)
        self.assertEqual([i['id'] for i in book['items'] if i['owned']], ['traveler-hat'])
        self.assertEqual(book['equippedIds'], [])
        self.assertFalse(book['hasHand'])
        self.assertEqual(before, self.core())
        for name, joint, has_hand in [('wing', 'armR', False), ('팔', 'armL', True), ('꼬리', 'tail', False)]:
            recipe = dict(parts=[dict(name=name, joint=joint)])
            self.assertEqual('hand' in buddy_collection.available_slots(recipe), has_hand)
            fitted = buddy_collection.wardrobe(json.loads(before), recipe, service.rules())
            self.assertEqual(fitted['hasHand'], has_hand)
            for item in fitted['items']:
                self.assertEqual(item['compatible'], item['slot'] == 'aura')
                self.assertEqual(bool(item['fitReason']), not item['compatible'])

    def test_guardian_and_shop_ownership_nonconsuming_across_restart(self):
        born = self.born()
        self.act(born, 'equip', itemId='gear-goggles', accepted=False)
        self.act(born, 'buy', itemId='red-scarf', accepted=False)
        self.core(lambda st: st.update(coins=24, collectibles={'gear-goggles':1}))
        self.act(born, 'equip', itemId='traveler-hat')
        self.act(born, 'equip', itemId='gear-goggles')
        self.act(born, 'unequip', itemId='traveler-hat', accepted=False)
        for key in ('red-scarf', 'traveler-cape', 'little-starlight'):
            req = self.request(born, 'buy', itemId=key)
            with ThreadPoolExecutor(2) as pool:
                first, replay = pool.map(lambda _:service.handle(self.real, req), range(2))
            self.assertTrue(first['accepted'], first)
            self.assertEqual(first, replay)
            self.act(born, 'buy', itemId=key, accepted=False)
            self.act(born, 'equip', itemId=key)
            with self.assertRaises(ValueError):
                service.handle(self.real, dict(req, itemId='traveler-hat'))
        snapshot = self.child(self.real, dict(op='load'))['adventure']
        self.assertEqual(snapshot['coins'], 0)
        self.assertEqual(set(snapshot['wardrobe']['equippedIds']),
                         {'gear-goggles','red-scarf','traveler-cape','little-starlight'})
        self.act(born, 'unequip', itemId='gear-goggles')
        self.assertEqual(json.loads(self.core())['collectibles'], {'gear-goggles': 1})
        self.assertNotIn('equipment', json.loads(self.core()))

    def test_one_daily_reward_per_korean_day_across_retries_and_rollover(self):
        born = self.born()
        today = born['adventure']['daily']['date']
        attendance = self.request(born, 'attendance', day=today)
        first = service.handle(self.real, attendance)
        self.assertTrue(first['adventure']['daily']['attended'])
        self.assertEqual((first['care']['xp'], first['care']['feedCount']), (50, 6))
        self.assertEqual(first, service.handle(self.real, attendance))
        self.act(born, 'attendance', day=today, accepted=False)
        self.act(born, 'claimquest', day=today, accepted=False)
        service.handle(self.real, dict(self.request(born, 'feed'), op='care'))
        self.act(born, 'train')
        ready = self.act(born, 'walk')['adventure']['daily']
        self.assertTrue(ready['ready'])
        self.assertTrue(all(task['complete'] for task in ready['tasks']))
        claim = self.request(born, 'claimquest', day=today)
        result = service.handle(self.real, claim)
        self.assertTrue(result['accepted'])
        self.assertTrue(result['adventure']['daily']['claimed'])
        self.assertIn('경험치 +30', result['line'])
        self.assertEqual(json.loads(self.core())['inventory']['rare_feed'], 1)
        self.assertEqual(result['adventure']['coins'], 3)
        self.assertEqual(result, service.handle(self.real, claim))
        self.act(born, 'claimquest', day=today, accepted=False)
        before = self.core()
        self.now += 86400
        fresh = self.act(born, 'status')['adventure']['daily']
        self.assertNotEqual(fresh['date'], today)
        self.assertFalse(fresh['attended'] or fresh['claimed'] or fresh['ready'])
        self.assertEqual([task['progress'] for task in fresh['tasks']], [0, 0, 0])
        self.assertFalse(service.handle(self.real, attendance)['adventure']['daily']['attended'])
        self.assertEqual(service.handle(self.real, claim)['line'], result['line'])
        self.act(born, 'attendance', day=today, accepted=False)
        self.assertEqual(self.core(), before)
        second = self.act(born, 'attendance', day=fresh['date'])
        self.assertEqual(second['care']['feedCount'], result['care']['feedCount'] + 3)
        self.assertEqual(second['adventure']['coins'], 3)

    def test_story_choices_use_the_actual_energy_xp_bond_and_temperament_deltas(self):
        born = self.born()
        def near_threshold(st):
            for _ in range(7):
                journeys.record(st, 'safe')
            st['intimacy'] = 99
        self.core(near_threshold)
        self.dice.script = [.99, .99]
        started = self.act(born, 'walk')['adventure']
        choice = started['walk']
        self.assertEqual(choice['kind'], 'story')
        self.assertEqual(choice['chapter'], 1)
        self.assertEqual(started['energy'], dict(charges=4, capacity=5, nextInSeconds=300, rechargeSeconds=300))
        request = self.request(born, 'leave', choiceId=choice['choiceId'])
        first = service.handle(self.real, request)
        story = first['adventure']['lastStory']
        self.assertEqual((story['xp'], story['bond'], story['coins']), (5, 1, 0))
        self.assertEqual(story['chosenLabel'], choice['secondLabel'])
        self.assertEqual(story['traitDelta'], {'warmth':1, 'caution':1, 'energy':0, 'curiosity':0})
        self.assertEqual(first['care']['xp'], 5)
        self.assertEqual(first['adventure']['personality']['warmth'], 51)
        self.assertEqual(first, service.handle(self.real, request))
        self.assertEqual(story, self.child(self.real, dict(op='load'))['adventure']['lastStory'])
        self.act(born, 'collect', choiceId=choice['choiceId'], accepted=False)
        self.now += 120
        self.assertEqual(self.act(born, 'status')['adventure']['energy']['nextInSeconds'], 180)
        self.dice.script = [.99, .99]
        next_walk = self.act(born, 'walk')['adventure']
        self.assertEqual(next_walk['lastStory'], story)
        self.assertEqual(next_walk['walk']['chapter'], 2)
        self.assertIn('지난번', next_walk['walk']['description'])

    def test_all_six_arcs_three_chapters_and_three_authored_endings(self):
        catalog = buddy_collection.catalog()['stories']
        self.assertEqual(set(catalog), set(journeys.ARCS))
        titles, endings = set(), set()
        for arc, definition in catalog.items():
            self.assertEqual(len(definition['chapters']), 3)
            for index, chapter in enumerate(definition['chapters']):
                for choice, prepared, ending_index in [(0, True, 0), (0, False, 1), (1, False, 2)]:
                    event = dict(arc=arc, chapter=index, choice_id='a'*32, previous_choice=None,
                                 prepared=prepared, state='done', choice=choice, intimacy=0, coins=0)
                    shown = buddy_routines.story_view(event)
                    titles.add(shown['title'])
                    endings.add(shown['ending'])
                    self.assertEqual(shown['description'], chapter['scene'])
                    self.assertEqual(shown['chosenLabel'], chapter['labels'][choice])
                    self.assertTrue(shown['ending'].startswith(chapter['endings'][ending_index]))
                    # Old completed choices have no retroactive XP or invented temperament evidence.
                    self.assertEqual(shown['xp'], 0)
                    self.assertEqual(shown['traitDelta'], dict.fromkeys(personality.AXES, 0))
        self.assertEqual((len(titles), len(endings)), (18, 54))

    def test_eighteen_consecutive_real_chapters_remember_choices_and_rewards(self):
        born = self.born()
        arcs = set()
        coins = 0
        for _ in range(6):
            arc = None
            for chapter in range(1, 4):
                self.now += 301
                self.dice.script = [.99, .99]
                adventure = self.act(born, 'walk')['adventure']
                walk = adventure['walk']
                self.assertEqual((walk['kind'], walk['chapter']), ('story', chapter))
                if arc is None:
                    arc = walk['arc']
                self.assertEqual(walk['arc'], arc)
                result = self.act(born, 'leave', choiceId=walk['choiceId'])['adventure']
                actual = result['lastStory']
                self.assertEqual(actual['chosenLabel'], walk['secondLabel'])
                self.assertEqual(actual['xp'], 5)
                self.assertEqual(actual['coins'], 4 if chapter == 3 else 0)
                coins += actual['coins']
                self.assertEqual(result['coins'], coins)
            arcs.add(arc)
        self.assertEqual(arcs, set(journeys.ARCS))
        self.assertEqual(json.loads(self.core())['journey']['completed'], 6)

    def test_packaged_service_reopens_equipment_and_paid_story_receipts(self):
        born = self.born()
        self.core(lambda st: st.update(coins=10))
        purchase = self.request(born, 'buy', itemId='little-starlight')
        bought = self.child(self.real, purchase)
        self.assertTrue(bought['accepted'], bought)
        self.assertEqual(self.child(self.real, purchase)['adventure']['coins'], 0)
        equip = self.request(born, 'equip', itemId='little-starlight')
        self.assertTrue(self.child(self.real, equip)['accepted'])
        self.dice.script = [.99, .99]
        choice = self.act(born, 'walk')['adventure']['walk']
        request = self.request(born, 'collect', choiceId=choice['choiceId'])
        result = self.child(self.real, request)
        self.assertTrue(result['accepted'], result)
        self.assertEqual(result['adventure']['lastStory']['xp'], 5)
        self.assertEqual(result['line'], self.child(self.real, request)['line'])
        self.assertEqual(result['care']['xp'], 5)
        opened = self.child(self.real, dict(op='load'))['adventure']
        self.assertEqual(opened['wardrobe']['equippedIds'], ['little-starlight'])
        self.assertEqual(opened['lastStory'], result['adventure']['lastStory'])
