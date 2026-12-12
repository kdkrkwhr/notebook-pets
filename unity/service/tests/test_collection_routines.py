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
        self.assertEqual(len(book['items']), 36)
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
        self.core(lambda st: st.update(coins=150, collectibles={'gear-goggles':1}))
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

    def test_each_region_has_four_localized_wearables_in_guardian_order(self):
        ko, en = (buddy_collection.catalog(lang)['items'] for lang in ('ko', 'en'))
        self.assertEqual(len({item['id'] for item in ko}), 36)
        self.assertEqual([i['id'] for i in ko], [i['id'] for i in en])
        for a, b in zip(ko, en):
            for field in ('id', 'slot', 'source', 'rarity', 'region'):
                self.assertEqual(a[field], b[field])
            for field in ('name', 'description'):
                self.assertRegex(a[field], '[가-힣]')
                self.assertRegex(b[field], '[a-zA-Z]')
                self.assertNotRegex(b[field], '[가-힣]')
        for region, rewards in collectibles.REWARDS.items():
            entries = {i['id']: i for i in ko if i['region'] == region}
            self.assertEqual(set(entries), set(rewards))
            self.assertEqual({i['slot'] for i in entries.values()}, {'head', 'neck', 'back', 'aura'})
            self.assertEqual([(entries[k]['rarity'], entries[k]['source']) for k in rewards],
                             [('standard', 'regional')] * 3 + [('rare', 'milestone')])

    def test_new_rewards_survive_concurrent_settlement_and_cross_language_reopen(self):
        born = self.born()
        self.core(lambda st: st.update(training_bonus={'atk':5, 'hp':5, 'def':5}))
        equipped = []
        for region, first in [('forestruins','acorn-cap'), ('abandonedlab','ion-orbit'),
                              ('dragonnest','starwing-mantle')]:
            self.act(born, 'equip', itemId=first, accepted=False)
            self.core(lambda st: st.update(dungeons=dict(date='2030-01-01', discovered=[region],
                cleared=[], expires_at={region:self.now+86400}, misses=0), walk_energy=dict(charges=5, updated_at=self.now)))
            ex = self.act(born, 'enter', dungeonId=region)['adventure']['expedition']
            for i in range(ex['roomCount']):
                self.dice.call = 0
                request = self.request(born, 'safe', dungeonId=region, choiceId=ex['choiceId'])
                with ThreadPoolExecutor(2) as pool:
                    a, b = pool.map(lambda _:service.handle(self.real, request), range(2))
                self.assertEqual(a, b)
                self.assertTrue(a['accepted'])
                run = a['adventure']['lastRun']
                self.assertEqual(run['outcome'], 'win')
                self.act(born, 'risk', dungeonId=region, choiceId=ex['choiceId'], accepted=False)
                if i < ex['roomCount'] - 1:
                    self.assertFalse(run['itemId'])
                    ex = self.act(born, 'enter', dungeonId=region, choiceId=ex['choiceId'])['adventure']['expedition']
            self.assertEqual((run['complete'], run['itemId'], run['coins']), (True, first, 10))
            equipped.append(first)
            self.act(born, 'equip', itemId=first)
            before = self.core()
            replay = service.handle(self.real, dict(request, language='en'))
            self.assertEqual(self.core(), before)
            self.assertEqual(replay['adventure']['coins'], 10 * len(equipped))
            self.assertNotRegex(replay['adventure']['lastRun']['itemName'], '[가-힣]')
            loaded = self.child(self.real, dict(op='load', language='en'))['adventure']
            self.assertEqual(set(loaded['wardrobe']['equippedIds']), set(equipped))
            self.assertEqual(loaded['coins'], 10 * len(equipped))
            self.assertEqual(json.loads(self.core())['collectibles'], dict.fromkeys(equipped, 1))

    def test_all_prices_and_purchases_use_the_housing_wallet_and_skip_owned_guardian_rewards(self):
        born = self.born()
        items = born['adventure']['wardrobe']['items']
        self.assertEqual(len(items), 36)
        self.assertEqual({i['id'] for i in items if i['owned']}, {'traveler-hat'})
        for item in items:
            self.assertEqual(item['price'], {'standard': 50, 'rare': 150}[item['rarity']])
        budget = sum(i['price'] for i in items if not i['owned'])
        shelf = next(i for i in born['housing']['items'] if i['id'] == 'bookshelf')
        self.core(lambda st: st.update(coins=budget + shelf['price']))
        self.act(born, 'buy', itemId='traveler-hat', accepted=False)
        furniture = dict(op='housing', action='buy', itemId=shelf['id'], revision=0, zone=shelf['zone'],
                         draftId=born['draftId'], notebookId=born['notebookId'])
        self.assertEqual(service.handle(self.real, furniture)['housing']['coins'], budget)
        self.assertEqual(self.act(born, 'status')['adventure']['coins'], budget)
        for item in items:
            if item['owned']:
                continue
            with self.subTest(item=item['id']):
                bought = self.act(born, 'buy', itemId=item['id'])['adventure']
                budget -= item['price']
                self.assertEqual(bought['coins'], budget)
                self.assertIn(item['id'], self.act(born, 'equip', itemId=item['id'])['adventure']['wardrobe']['equippedIds'])
        reopened = self.child(self.real, dict(op='load', language='en'))
        self.assertEqual((reopened['housing']['coins'], reopened['adventure']['coins']), (0, 0))
        self.assertTrue(all(i['owned'] for i in reopened['adventure']['wardrobe']['items']))
        core = json.loads(self.core())
        self.assertEqual(core['collectibles'], dict.fromkeys(collectibles.IDS, 1))
        for region in collectibles.REWARDS:
            self.assertIsNone(collectibles.award(core, region))

    def test_legacy_equipment_and_purchase_receipts_survive_new_prices(self):
        born = self.born()
        saved = dict(purchased=['red-scarf'], equipped={'neck': 'red-scarf', 'head': 'gear-goggles'})
        self.core(lambda st: st.update(coins=149, collectibles={'gear-goggles': 1}, unity_wardrobe=saved))
        before = self.core()
        failed = self.request(born, 'buy', itemId='blazing-cape')
        self.assertFalse(service.handle(self.real, failed)['accepted'])
        for item in ('red-scarf', 'gear-goggles'):
            self.act(born, 'buy', itemId=item, accepted=False)
        self.assertEqual(self.core(), before)
        self.core(lambda st: st.update(coins=150))
        self.assertFalse(service.handle(self.real, failed)['accepted'])
        request = self.request(born, 'buy', itemId='blazing-cape', language='en')
        with ThreadPoolExecutor(2) as pool:
            first, replay = pool.map(lambda _: service.handle(self.real, request), range(2))
        self.assertTrue(first['accepted'], first)
        self.assertEqual(first, replay)
        self.assertEqual(first['adventure']['coins'], 0)
        self.assertNotRegex(first['line'], '[가-힣]')
        self.assertEqual(json.loads(self.core())['unity_wardrobe'], saved)
        self.assertEqual(self.child(self.real, request)['adventure']['coins'], 0)
        self.assertEqual(collectibles.award(json.loads(self.core()), 'clockworkcity'), 'clockwork-locket')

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
        self.assertEqual([r['points'] for r in result['adventure']['residents']], [1,1,1,1])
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
        self.core(lambda st: st.update(coins=50))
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
