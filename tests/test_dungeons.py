"""Dungeon economy, daily boundaries, old saves and durable result replay."""
import copy
from collections import Counter
import random
import unittest
from datetime import datetime
from unittest.mock import patch
import test_p0
import engine
import dungeons
import collectibles


class DungeonTests(unittest.TestCase):
    setUp = test_p0.RuntimeTests.setUp
    seed = test_p0.RuntimeTests.seed
    parallel = test_p0.RuntimeTests.parallel

    def final_stage(self, key='hellgate'):
        self.opened(training_bonus={'atk':1000,'def':1000,'hp':1000})
        ex=self.enter(key)
        st=engine.load_state('123')
        ex.update(index=ex['room_count']-1,event='fork')
        st['dungeons']['expedition']=ex
        engine.save_state(st)
        return ex

    def test_collectibles_old_save_read_only_and_final_reward_retry(self):
        self.seed()
        before=(self.state/'123.json').read_bytes()
        self.assertEqual(engine.execute('123','status')['collectibles'],{})
        self.assertEqual((self.state/'123.json').read_bytes(),before)
        ex=self.final_stage()
        run=self.choose(ex)
        self.assertTrue(run['complete'])
        self.assertEqual(run['item_awarded'],'ember-horns')
        before=copy.deepcopy(engine.load_state('123'))
        self.assertEqual(self.choose(ex),run)
        self.assertEqual(engine.load_state('123'),before)
        self.assertEqual(engine.execute('123','status')['collectibles'],{'ember-horns':1})

    def test_all_regions_award_standard_then_rare_and_stop_without_duplicates(self):
        for region,rewards in collectibles.REWARDS.items():
            ex=self.final_stage(region)
            for index in range(6):
                if index:
                    st=engine.load_state('123')
                    st['dungeons']['cleared']=[]
                    st['dungeons']['discovered']=[region]
                    st['dungeons']['expires_at']={region:engine.time.time()+86400}
                    st['dungeons']['expedition']=copy.deepcopy(ex)
                    st['dungeons']['expedition']['choice_id']=f'{index:032x}'
                    engine.save_state(st)
                current=engine.execute('123','status')['dungeons']['expedition']
                run=self.choose(current,request=f'{region}-{index}')
                self.assertEqual(run['item_awarded'],rewards[index] if index<4 else None)
                self.assertEqual(engine.execute('123','status')['collectibles'],dict.fromkeys(rewards[:min(index+1,4)],1))
                collectibles.validate(engine.load_state('123'))

    def test_parallel_final_choices_award_one_item_only(self):
        ex=self.final_stage()
        results=self.parallel([['engine/engine.py','123','dungeon_safe',ex['choice_id']] for _ in range(4)])
        self.assertEqual(sum(r['ok'] for r in results),1)
        self.assertEqual(engine.execute('123','status')['collectibles'],{'ember-horns':1})

    def test_invalid_ownership_is_rejected_and_partial_or_lost_stages_award_nothing(self):
        for value in ([],{'unknown':1},{'ember-horns':True},{'ember-horns':2},{'ember-horns':0}):
            with self.assertRaises(ValueError):collectibles.validate({'collectibles':value})
        self.opened(training_bonus={'atk':1000,'def':1000,'hp':1000})
        ex=self.enter();run=self.choose(ex)
        self.assertFalse(run['complete'])
        self.assertNotIn('item_awarded',run)
        self.assertEqual(engine.execute('123','status')['collectibles'],{})

    def opened(self, **changes):
        return self.seed(dungeons={'date': engine.today(), 'discovered': list(dungeons.CATALOG),
                                  'cleared': [], 'misses': 0, 'last_run': None}, **changes)

    def test_old_saves_read_without_mutation_and_walk_discovery_replays_once(self):
        self.seed()
        before = (self.state/'123.json').read_bytes()
        state = engine.execute('123', 'status')['dungeons']
        self.assertEqual(state['coins'], 0)
        self.assertEqual(state['entries'], [])
        self.assertEqual((self.state/'123.json').read_bytes(), before)
        with patch.object(engine.random, 'random', return_value=.9):
            missed = engine.execute('123', 'walk', request_id='miss')
        self.assertIsNone(missed['dungeon_discovered'])
        self.assertEqual(engine.execute('123', 'status')['dungeons']['entries'], [])
        with patch.object(engine.random, 'random', side_effect=[.9, .2499]):
            first = engine.execute('123', 'walk', request_id='discover')
        self.assertIn(first['dungeon_discovered'], dungeons.CATALOG)
        entries = engine.execute('123', 'status')['dungeons']['entries']
        self.assertEqual([e['id'] for e in entries], [first['dungeon_discovered']])
        saved = copy.deepcopy(engine.load_state('123'))
        with patch.object(engine.random, 'random', side_effect=AssertionError('Discovery rerolled')):
            self.assertEqual(engine.execute('123', 'walk', request_id='discover'), first)
        self.assertEqual(engine.load_state('123'), saved)

    def test_expansion_regions_are_catalogued_with_commands_and_stable_bosses(self):
        for key, species, elements in [('sunkenpalace', {'reptile', 'plant'}, {'water', 'nature'}),
                                       ('clockworkcity', {'machine', 'monster'}, {'earth', 'dark'})]:
            self.assertEqual(set(dungeons.CATALOG[key]['species']), species)
            self.assertEqual(set(dungeons.CATALOG[key]['elements']), elements)
            self.assertIn(f'explore_{key}', engine.PLAYER_COMMANDS)
            self.assertIn(dungeons.boss_element(key, '2026-10-15'), elements)
            self.assertEqual(dungeons.room_plan(key, '2026-10-15'), dungeons.room_plan(key, '2026-10-15'))
        st = self.opened()
        self.assertEqual({e['id'] for e in engine.execute('123', 'status')['dungeons']['entries']}, set(dungeons.CATALOG))
        self.assertEqual(engine.execute('123', 'explore_sunkenpalace', request_id='sunken')['ok'], True)
        dungeons.validate(engine.load_state('123'))

    def test_legacy_routes_stay_stable_and_new_regions_offer_different_challenges(self):
        legacy = {
            'hellgate': [(5, 'fire'), (6, 'thunder')], 'icekingdom': [(3, 'water'), (6, 'water')],
            'dreamforest': [(3, 'nature'), (4, 'earth')], 'sunkenpalace': [(3, 'water'), (6, 'nature')],
            'clockworkcity': [(4, 'earth'), (3, 'dark')],
        }
        days = ('2026-12-12', '2026-12-13')
        for key, expected in legacy.items():
            self.assertEqual([(len(dungeons.room_plan(key, day)), dungeons.boss_element(key, day))
                              for day in days], expected)
            for room in dungeons.room_plan(key, days[0]):
                if room['kind'] != 'rest':
                    scale = 1 if room['kind'] == 'boss' else .32 + room['index'] * .04
                    self.assertEqual(dungeons.opponent_scale(key, room), scale)
        expected = {
            'forestruins': (['battle', 'rest', 'boss'], .26, .72, {'nature', 'earth'}),
            'abandonedlab': (['battle', 'rest', 'battle', 'boss'], .32, .96, {'thunder', 'water'}),
            'dragonnest': (['battle', 'battle', 'rest', 'battle', 'boss'], .40, 1.20, {'fire', 'dark'}),
        }
        self.assertEqual(set(dungeons.CATALOG), set(legacy) | set(expected))
        self.assertEqual(set(collectibles.REWARDS), set(dungeons.CATALOG))
        for key, (kinds, first, boss, elements) in expected.items():
            self.assertIn('explore_' + key, engine.PLAYER_COMMANDS)
            self.assertEqual({dungeons.boss_element(key, day) for day in days}, elements)
            for day in days:
                plan = dungeons.room_plan(key, day)
                self.assertEqual([room['kind'] for room in plan], kinds)
                self.assertEqual(dungeons.opponent_scale(key, plan[0]), first)
                self.assertEqual(dungeons.opponent_scale(key, plan[-1]), boss)

    def test_walk_hosts_without_atelier_assets_only_roll_their_five_supported_entrances(self):
        self.seed()
        with patch.object(engine.random, 'random', side_effect=[.9, .01]), \
                patch.object(engine.random, 'randrange', side_effect=lambda count: count-1) as draw:
            result = engine.execute('123', 'walk')
        self.assertEqual(result['dungeon_discovered'], 'clockworkcity')
        draw.assert_called_once_with(5)

    def test_rare_nest_weight_only_affects_eligible_discoveries(self):
        rng = random.Random(19)
        rng.random = lambda: .24999
        counts = Counter()
        for ticket in range(29):
            rng.randrange = lambda n: ticket
            state = {}
            key = dungeons.discover(state, engine.today(), rng)
            counts[key] += 1
            self.assertIsNone(dungeons.discover(state, engine.today(), rng))
        self.assertEqual(counts, {key: 1 if key == 'dragonnest' else 4 for key in dungeons.CATALOG})
        rng.randrange = lambda n: n - 1
        state = {'dungeons': dict(date=engine.today(), discovered=[], expires_at={},
                                   cleared=[k for k in dungeons.CATALOG if k != 'dragonnest'])}
        rng.random = lambda: .25
        self.assertIsNone(dungeons.discover(state, engine.today(), rng))
        rng.random = lambda: 0
        self.assertEqual(dungeons.discover(state, engine.today(), rng), 'dragonnest')
        dungeons.validate(state)

    def test_failed_or_drawn_guardian_fights_do_not_grant_items_or_consume_the_entry(self):
        for key in ('forestruins', 'abandonedlab', 'dragonnest'):
            for expected, damage in (('lose', 10000), ('draw', 0)):
                ex = self.final_stage(key)
                with patch.object(engine, 'battle_damage', return_value=(0, damage, False, False)):
                    result = self.choose(ex, request=key + '-' + expected)
                self.assertEqual((result['outcome'], result['complete'], result['coins_awarded']),
                                 (expected, False, 0))
                self.assertNotIn('item_awarded', result)
                saved = engine.load_state('123')
                self.assertEqual(collectibles.view(saved), {})
                self.assertIn(key, saved['dungeons']['discovered'])
                self.assertNotIn(key, saved['dungeons']['cleared'])
                self.assertFalse(any(m['kind'] == 'dungeon' for m in saved.get('milestones', [])))

    def test_themed_offers_adjust_the_actual_encounter_and_replay_only_once(self):
        for key, offers in [('forestruins', {0:'fork', 1:'sanctuary'}),
                            ('abandonedlab', {0:'thorns', 1:'sanctuary', 2:'altar'}),
                            ('dragonnest', {2:'sanctuary', 4:'trial'})]:
            self.opened(training_bonus={'atk':100, 'def':100, 'hp':100})
            for room in dungeons.room_plan(key, engine.today()):
                i = room['index']
                visit = self.enter(key, f'{key}-enter-{i}')
                if i in offers:
                    self.assertEqual(visit['event'], offers[i])
                risk = i in offers and offers[i] in ('trial', 'altar', 'thorns')
                action = 'risk' if risk else 'safe'
                with patch.object(engine.random, 'random', return_value=.99):
                    run = self.choose(visit, action, f'{key}-play-{i}')
                self.assertEqual(run, self.choose(visit, action, f'{key}-play-{i}'))
                self.assertEqual(run['complete'], room['kind'] == 'boss')
                if room['kind'] != 'rest':
                    scale = dungeons.opponent_scale(key, room)
                    if risk and visit['event'] == 'trial':
                        scale *= 1.25
                        self.assertEqual(run['rare_feed'], 1)
                    self.assertEqual(run['max_hp_enemy'], round(11 * scale, 2))
                if risk and visit['event'] == 'thorns':
                    self.assertEqual((run['route_coins'], run['feed_delta']), (2, 1))
                if risk and visit['event'] == 'altar':
                    self.assertGreater(run['trap_damage'], 0)
                if not run['complete']:
                    self.assertNotIn('item_awarded', run)
            self.assertEqual(engine.load_state('123')['collectibles'], {collectibles.REWARDS[key][0]: 1})
            self.assertEqual(engine.execute('123', 'explore_'+key)['code'], 'dungeon_cleared')

    def test_discovery_has_no_guarantee_even_for_legacy_miss_counter(self):
        st = self.seed()
        st['dungeons'] = {'date':engine.today(),'discovered':[],'cleared':[], 'misses':2,'last_run':None}
        with patch.object(engine.random, 'random', return_value=.25):
            discoveries = [dungeons.discover(st, engine.today(), engine.random) for _ in range(8)]
        self.assertEqual(discoveries, [None]*8)
        dungeons.validate(st)

    def test_clear_each_discovery_before_finding_next_without_repeating_daily_rewards(self):
        st = self.seed()
        found = []
        with patch.object(engine.random, 'random', return_value=.2499):
            for _ in range(len(dungeons.CATALOG)):
                key = dungeons.discover(st, engine.today(), engine.random)
                found.append(key)
                st['dungeons']['cleared'].append(key)
            found.append(dungeons.discover(st, engine.today(), engine.random))
        self.assertEqual(set(found[:-1]), set(dungeons.CATALOG))
        self.assertIsNone(found[-1])
        dungeons.validate(st)

    def test_pending_discovery_blocks_rolls_across_midnight_until_exact_expiry(self):
        start = datetime(2026,10,13,23,30,tzinfo=dungeons.KST).timestamp()
        st = self.seed()
        with patch.object(engine.time, 'time', return_value=start), patch.object(engine.random, 'random', return_value=0):
            key = dungeons.discover(st, '2026-10-13', engine.random)
        for elapsed in (1, 3600, 86399):
            with patch.object(engine.time, 'time', return_value=start+elapsed), patch.object(engine.random, 'random', side_effect=AssertionError('Rolled while dungeon open')):
                day = datetime.fromtimestamp(start+elapsed, dungeons.KST).date().isoformat()
                self.assertIsNone(dungeons.discover(st, day, engine.random))
            self.assertEqual(st['dungeons']['discovered'], [key])
            self.assertEqual(st['dungeons']['expires_at'], {key:start+86400})
        with patch.object(engine.time, 'time', return_value=start+86400), patch.object(engine.random, 'random', return_value=0):
            next_key = dungeons.discover(st, '2026-10-14', engine.random)
        self.assertEqual(st['dungeons']['discovered'], [next_key])
        self.assertEqual(st['dungeons']['expires_at'][next_key], start+172800)


    def test_legacy_completed_discovery_does_not_reopen_and_pending_ones_are_preserved(self):
        start = datetime(2026,10,13,23,30,tzinfo=dungeons.KST).timestamp()
        st = self.seed(dungeons={'date':'2026-10-13','discovered':['hellgate','icekingdom'],
                               'cleared':['hellgate'],'misses':0,'last_run':None,
                               'expires_at':{'hellgate':start+86400,'icekingdom':start+86400}})
        with patch.object(engine.time, 'time', return_value=start+3600):
            state = dungeons.daily(st, '2026-10-14')
            self.assertEqual(state['discovered'], ['icekingdom'])
            self.assertEqual(state['cleared'], [])
            with patch.object(engine.random,'random',side_effect=AssertionError('Pending legacy dungeon')):
                self.assertIsNone(dungeons.discover(st, '2026-10-14', engine.random))
        # Multiple uncompleted pre-update discoveries are kept, never arbitrarily deleted.
        st = self.opened()
        with patch.object(engine.random,'random',side_effect=AssertionError('Pending legacy dungeons')):
            self.assertIsNone(dungeons.discover(st,engine.today(),engine.random))
        self.assertEqual(st['dungeons']['discovered'], list(dungeons.CATALOG))

    def test_entry_guards_never_spend_a_charge(self):
        self.seed()
        self.assertEqual(engine.execute('123', 'explore_hellgate')['code'], 'dungeon_locked')
        self.opened(walk_energy={'charges': 0, 'updated_at': engine.time.time()})
        before = (self.state/'123.json').read_bytes()
        self.assertEqual(engine.execute('123', 'explore_hellgate')['code'], 'walk_recharging')
        self.assertEqual((self.state/'123.json').read_bytes(), before)
        self.opened(_wild={'species_key':'bird','element_key':'fire','species':'bird','element':'fire','level':1})
        before = (self.state/'123.json').read_bytes()
        self.assertEqual(engine.execute('123', 'explore_hellgate')['code'], 'encounter_pending')
        self.assertEqual((self.state/'123.json').read_bytes(), before)





    def test_expired_discovery_can_be_found_again_but_daily_rewards_cannot_repeat(self):
        now = engine.time.time()
        st = self.opened()
        st['dungeons']['expires_at'] = {key:now-1 for key in dungeons.CATALOG}
        st['dungeons']['cleared'] = ['hellgate']
        with patch.object(engine.random, 'random', return_value=0):
            found = []
            for _ in range(len(dungeons.CATALOG)):
                key = dungeons.discover(st,engine.today(),engine.random)
                found.append(key)
                if key:
                    st['dungeons']['cleared'].append(key)
        self.assertEqual(set(found), (set(dungeons.CATALOG) - {'hellgate'}) | {None})
        self.assertEqual(set(st['dungeons']['cleared']), set(dungeons.CATALOG))
        dungeons.validate(st)



    def test_bad_economy_or_unbounded_state_is_rejected(self):
        for value in (-1, True, '10'):
            with self.assertRaises(engine.GameError): self.seed(coins=value)
        for state in [None, {}, {'date':engine.today(),'discovered':['other'],'cleared':[],'misses':0}]:
            with self.assertRaises(engine.GameError): self.seed(dungeons=state)
        for expiry in (True, -1, float('inf'), 'soon', 253402214400):
            with self.assertRaises(engine.GameError):
                self.seed(dungeons={'date':engine.today(),'discovered':['hellgate'],'cleared':[],'misses':0,'expires_at':{'hellgate':expiry}})


    def test_room_plans_are_stable_and_cover_three_to_six_rooms(self):
        from datetime import timedelta, date
        counts = set()
        for offset in range(40):
            day = (date(2026, 10, 1) + timedelta(days=offset)).isoformat()
            plan = dungeons.room_plan('hellgate', day)
            self.assertEqual(plan, dungeons.room_plan('hellgate', day))
            counts.add(len(plan))
            self.assertEqual(plan[-1]['kind'], 'boss')
            self.assertEqual(sum(p['kind']=='rest' for p in plan), int(len(plan)>=4))
        self.assertEqual(counts, {3,4,5,6})




    def enter(self, key='hellgate', request='enter'):
        result = engine.execute('123','explore_'+key,request_id=request)
        self.assertTrue(result['ok'],result)
        return result['dungeon_visit']

    def choose(self, ex, choice='safe', request='choose'):
        result = engine.execute('123','dungeon_'+choice,[ex['choice_id']],request_id=request)
        self.assertTrue(result['ok'],result)
        return result['dungeon_run']

    def test_paid_checkpoint_does_not_fight_and_resumes_without_cost(self):
        before=self.opened()
        with patch.object(engine,'simulate_battle',side_effect=AssertionError('premature combat')):
            ex=self.enter()
            self.assertEqual(self.enter(request='resume'),ex)
            self.assertEqual(self.enter(request='enter'),ex)
        saved=engine.load_state('123')
        self.assertEqual(saved['walk_energy']['charges'],4)
        self.assertEqual(saved.get('coins',0),0)
        self.assertIsNone(saved['dungeons']['last_run'])
        self.assertEqual(engine.execute('123','status')['dungeons']['expedition'],ex)
        for field in ('xp','level','record','inventory','training_bonus'):
            self.assertEqual(saved.get(field),before.get(field))

    def test_every_stage_costs_one_and_only_final_clear_awards_ten(self):
        self.opened(training_bonus={'atk':100,'def':100,'hp':100})
        hp=None
        for i in range(6):
            st=engine.load_state('123');st['walk_energy']={'charges':5,'updated_at':engine.time.time()};engine.save_state(st)
            ex=self.enter(request=f'entry-{i}')
            self.assertEqual(ex['index'],i)
            if hp is not None:self.assertEqual(ex['hp'],hp)
            run=self.choose(ex,request=f'choice-{i}')
            self.assertEqual(len(run['rooms']),1)
            self.assertEqual(engine.load_state('123')['walk_energy']['charges'],4)
            self.assertEqual(run['coins_awarded'],10 if run['complete'] else 0)
            hp=run['hp_me']
            saved=copy.deepcopy(engine.load_state('123'))
            self.assertEqual(self.choose(ex,request=f'choice-{i}'),run)
            self.assertEqual(engine.load_state('123'),saved)
            dungeons.validate(saved)
            if run['complete']:break
        self.assertTrue(run['complete'])
        self.assertEqual(engine.load_state('123')['coins'],10)
        self.assertEqual(engine.execute('123','explore_hellgate')['code'],'dungeon_cleared')

    def set_room_event(self, event):
        ex = self.enter()
        saved = engine.load_state('123')
        saved['dungeons']['expedition']['event'] = ex['event'] = event
        engine.save_state(saved)
        return ex

    def test_risk_can_damage_or_pay_and_safe_never_rolls_a_trap(self):
        for roll,damage,coins in [(0,True,0),(.9,False,2)]:
            self.opened(training_bonus={'atk':100,'def':100,'hp':100})
            ex=self.set_room_event('fork')
            with patch.object(engine.random,'random',return_value=roll):run=self.choose(ex,'risk')
            self.assertEqual(run['trap_damage']>0,damage)
            self.assertEqual(run['route_coins'],coins)
            self.assertEqual(run['rooms'][0]['start_hp'],round(ex['hp']-run['trap_damage'],2))
        self.opened(training_bonus={'atk':100,'def':100})
        ex=self.enter();run=self.choose(ex)
        self.assertEqual((run['trap_damage'],run['route_coins']),(0,0))

    def test_new_room_offers_apply_costs_once_and_preserve_a_safe_exit(self):
        for event in dungeons.ROOM_EVENTS:
            for choice in ('risk', 'safe'):
                with self.subTest(event=event, choice=choice):
                    self.opened(training_bonus={'atk':100,'def':100,'hp':100})
                    ex = self.set_room_event(event)
                    before = engine.load_state('123')
                    before['dungeons']['expedition']['hp'] = round(ex['max_hp'] * .55, 2)
                    engine.save_state(before)
                    with patch.object(engine.random, 'random', return_value=.9), patch.object(
                            engine, 'simulate_battle', wraps=engine.simulate_battle) as battle:
                        run = self.choose(ex, choice)
                    saved = engine.load_state('123')
                    accepted = event if choice == 'risk' else ''
                    feed = -1 if accepted == 'provisions' else int(accepted == 'thorns')
                    self.assertEqual(run['feed_delta'], feed)
                    self.assertEqual(saved['inventory']['normal_feed'], before['inventory']['normal_feed'] + feed)
                    self.assertEqual(run['rare_feed'], int(accepted == 'trial'))
                    self.assertEqual(run['route_coins'], 2 if accepted in ('thorns','shrine') else 0)
                    fighter, foe = battle.call_args.args
                    self.assertEqual(fighter['training_bonus']['atk'] > 100, accepted == 'altar')
                    self.assertEqual(fighter['training_bonus']['def'] < 100, accepted == 'shrine')
                    self.assertAlmostEqual(foe['_dungeon_scale'], .32 * (1.25 if accepted == 'trial' else 1))
                    hp_change = .30 if accepted == 'provisions' else -.15 if accepted == 'altar' else 0
                    self.assertAlmostEqual(run['rooms'][0]['start_hp'], before['dungeons']['expedition']['hp'] + ex['max_hp']*hp_change, places=1)
                    self.assertEqual(self.choose(ex, choice), run)
                    self.assertEqual(engine.load_state('123'), saved)

    def test_unaffordable_offers_keep_the_paid_room(self):
        for event, code in [('altar','event_hp'),('provisions','event_feed')]:
            self.opened()
            ex = self.set_room_event(event)
            state = engine.load_state('123')
            state['inventory']['normal_feed'] = 0
            state['dungeons']['expedition']['hp'] = 1
            engine.save_state(state)
            refused = engine.execute('123', 'dungeon_risk', [ex['choice_id']])
            self.assertEqual(refused['code'], code)
            self.assertEqual(engine.load_state('123'), state)
            self.assertEqual(self.choose(ex)['choice'], 'safe')

    def test_stale_choice_cannot_resolve_a_later_stage_or_spend(self):
        self.opened(training_bonus={'atk':100,'def':100})
        ex=self.enter();self.choose(ex);new=self.enter(request='next')
        before=copy.deepcopy(engine.load_state('123'))
        result=engine.execute('123','dungeon_risk',[ex['choice_id']],request_id='stale')
        self.assertEqual(result['code'],'dungeon_choice_stale')
        self.assertEqual(engine.load_state('123'),before)
        self.assertNotEqual(ex['choice_id'],new['choice_id'])

    def test_paid_stage_survives_expiry_but_next_entry_is_locked(self):
        self.opened(training_bonus={'atk':100,'def':100})
        ex=self.enter()
        with patch.object(engine.time,'time',return_value=engine.time.time()+86401):
            self.assertEqual(self.enter(request='expired-resume'),ex)
            self.assertEqual(engine.execute('123','status')['dungeons']['entries'],[])
            run=self.choose(ex)
            self.assertEqual(run['outcome'],'win')
            self.assertEqual(engine.execute('123','explore_hellgate')['code'],'dungeon_locked')

    def test_parallel_entries_and_choices_charge_and_resolve_once(self):
        self.opened(walk_energy={'charges':1,'updated_at':engine.time.time()},training_bonus={'atk':100,'def':100})
        results=self.parallel([['engine/engine.py','123','explore_hellgate'] for _ in range(4)])
        self.assertTrue(all(r['ok'] for r in results),results)
        self.assertEqual(len({r['dungeon_visit']['choice_id'] for r in results}),1)
        ex=results[0]['dungeon_visit']
        results=self.parallel([['engine/engine.py','123','dungeon_safe',ex['choice_id']] for _ in range(4)])
        self.assertEqual(sum(r['ok'] for r in results),1)
        self.assertEqual(engine.load_state('123')['walk_energy']['charges'],0)

    def test_loss_ends_expedition_and_retry_starts_at_first_stage(self):
        self.opened()
        ex=self.enter();original=engine.simulate_battle
        def lose(*args):
            result=original(*args,rng=random.Random(42));result['outcome']='lose';return result
        with patch.object(engine,'simulate_battle',side_effect=lose):run=self.choose(ex)
        self.assertEqual(run['coins_awarded'],0)
        self.assertEqual(self.enter(request='retry')['index'],0)
        self.assertEqual(engine.load_state('123')['walk_energy']['charges'],3)

    def test_sanctuary_choice_changes_healing_and_coins(self):
        for choice,heal,coins in [('safe',.5,0),('risk',.2,2)]:
            self.opened(training_bonus={'atk':100,'def':100,'hp':100})
            ex=self.enter();st=engine.load_state('123')
            # Select a discovery with a sanctuary, preserving its deterministic plan.
            day=next('2026-10-'+str(d).zfill(2) for d in range(1,29) if len(dungeons.room_plan('hellgate','2026-10-'+str(d).zfill(2)))>=4)
            ex.update(boss_date=day,room_count=len(dungeons.room_plan('hellgate',day)))
            ex.update(index=ex['room_count']-3,event='sanctuary',hp=10)
            st['dungeons']['expedition']=ex;engine.save_state(st)
            run=self.choose(ex,choice)
            self.assertEqual(run['hp_me'],round(min(ex['max_hp'],10+ex['max_hp']*heal),2))
            self.assertEqual(run['route_coins'],coins)
            dungeons.validate(engine.load_state('123'))

    def test_legacy_replay_and_corrupt_new_stage_validation(self):
        self.opened(training_bonus={'atk':100,'def':100})
        ex=self.enter();self.choose(ex)
        st=engine.load_state('123');bad=copy.deepcopy(st)
        bad['dungeons']['last_run']['rooms'][0]['index']=7
        with self.assertRaises(ValueError):dungeons.validate(bad)
        old=st['dungeons']['last_run'];old.pop('format');old.pop('rooms');old.pop('room_count');old['coins_awarded']=10
        dungeons.validate(st)

    def test_trap_at_one_hp_does_not_pay_for_a_failed_shortcut(self):
        self.opened();ex=self.set_room_event('trap');st=engine.load_state('123')
        st['dungeons']['expedition']['hp']=1;engine.save_state(st)
        with patch.object(engine.random,'random',return_value=0):run=self.choose(ex,'risk')
        self.assertEqual(run['route_coins'],0)
        self.assertEqual(run['rooms'][0]['start_hp'],1)
