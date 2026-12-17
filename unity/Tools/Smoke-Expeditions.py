"""Play ordinary walk discoveries in an installed Windows player and verify their durable rewards."""
import argparse
from contextlib import closing
import importlib.util
import json
from pathlib import Path
import random
import sqlite3
import subprocess
import sys
import time
import uuid

spec = importlib.util.spec_from_file_location('language_smoke', Path(__file__).with_name('Smoke-Language.py'))
language = importlib.util.module_from_spec(spec)
spec.loader.exec_module(language)

# Only prior training and the discovery walk are seeded. All combat is played by the installed service.
ROUTES = {
    'forestruins': (58, 3, 'head', 'acorn-cap'),
    'abandonedlab': (361, 4, 'aura', 'ion-orbit'),
    'dragonnest': (120, 5, 'back', 'starwing-mantle'),
}
DATABASE = 'buddy-unity-v1.sqlite3'


def prepare(game, region):
    """Advance a fresh disposable notebook through existing training and walk actions while Unity is closed."""
    assert game.proc is None and game.profile.is_relative_to(game.out) and not (game.profile / DATABASE).exists()
    if region:
        game.select_regular_profile(region)
        language.onboarding.seed_drawing(game.profile, born=True)
    else:
        # The chosen installation creates this lab. Never open an existing user profile.
        assert not any(game.profile.iterdir())
        game.call(dict(op='lab-open', sourceStore=str(game.profile)))
        sys.path.insert(0, str(Path(__file__).resolve().parents[2] / 'engine'))
    import dungeons
    from game_api import transition
    from ports import ExecutionContext
    data = game.service.parent / 'BuddyRuntime' / 'data'
    rules = json.loads((data / 'game_data.json').read_text('utf-8'))
    rules['dungeon_regions'] = tuple(dungeons.CATALOG)
    templates = json.loads((data / 'image_prompts.json').read_text('utf-8'))
    rng = random.Random(19)
    with closing(sqlite3.connect(game.store / DATABASE)) as db, db:
        core = json.loads(db.execute('SELECT core FROM companion WHERE slot=1').fetchone()[0])

        def apply(command, now, *args):
            nonlocal core
            context = ExecutionContext(rules, templates, now, rng, lambda: uuid.uuid4().hex)
            outcome = transition(core, command, context, arguments=args)
            assert outcome.result['ok'], (command, outcome.result)
            core = outcome.state
            return outcome.result

        # Give the companion a history of practice. Do not set stats, entrance, inventory or rewards directly.
        walk_time = time.time() - 1200
        noon = (int((walk_time + 9 * 3600) // 86400) * 86400) + 3 * 3600
        for day in range(31, 0, -1):
            when = noon - day * 86400
            for hour, command in enumerate(('attendance', 'train', 'feed', 'train', 'feed', 'train')):
                apply(command, when + hour * 3610)
        if region:
            rng = random.Random(ROUTES[region][0])
            walk = apply('walk_begin', walk_time)
            assert walk['dungeon_discovered'] == region, walk
            apply('walk_leave', walk_time + 2, core['journey']['current']['choice_id'])
        assert not core.get('collectibles') and not core.get('unity_wardrobe', {}).get('equipped')
        db.execute('UPDATE companion SET core=? WHERE slot=1', (json.dumps(core),))
        print(region or 'Legacy lab', core['level'], core['training_bonus'], core.get('coins', 0), flush=True)


class Expedition(language.LanguageSmoke):
    @property
    def store(self):
        return self.profile / 'adventure-lab' if self.env['NOTEBUDDY_UNITY_LAB'] == '1' else self.profile

    def call(self, request):
        assert self.proc is None and self.store.resolve().is_relative_to(self.out)
        command = [str(self.service), '--store', str(self.store)]
        if self.store != self.profile:
            command.append('--lab')
        result = subprocess.run(command, input=json.dumps(request).encode(), capture_output=True, timeout=45, check=True)
        response = json.loads(result.stdout)
        assert response['ok'], response.get('error')
        return response

    def read_book(self):
        with closing(sqlite3.connect((self.store / DATABASE).as_uri() + '?mode=ro', uri=True)) as db:
            core = json.loads(db.execute('SELECT core FROM companion WHERE slot=1').fetchone()[0])
            rows = db.execute('SELECT request_id,arguments FROM adventure_receipts WHERE accepted=1 ORDER BY rowid')
            receipts = [(rid, json.loads(arguments)) for rid, arguments in rows]
            return core, receipts

    def replay(self, region):
        before, receipts = self.read_book()
        info = self.call(dict(op='load') if self.store == self.profile else
                         dict(op='lab-open', sourceStore=str(self.profile)))
        rid, (action, token, route, key, stage) = next(r for r in reversed(receipts) if r[1][0] == 'safe')
        assert key == region
        request = dict(op='adventure', notebookId=info['notebookId'], draftId=info['draftId'],
                       requestId=rid, action=action, choiceId=token, routeId=route, dungeonId=key, stage=stage)
        assert self.call(request)['accepted']
        assert not self.call(dict(request, requestId=uuid.uuid4().hex))['accepted']
        assert (before, receipts) == self.read_book(), 'A repeated choice changed progress or duplicate rewards'

    def enter(self, key, code, label):
        self.journal()
        self.press('growth.dungeons')
        self.page('dungeons')
        control = 'dungeon.enter.' + key
        state = self.label(control, code)
        # A page change can precede the first frame with the new map controls.
        # Previous players have no mode toggle and always use playback.
        if state.get('directDungeon'):
            self.press('dungeon.auto')
            state = self.observe(lambda s: not s['directDungeon'], 'automatic encounter mode')
        assert not state['laboratory'] or self.store != self.profile
        if not state['laboratory']:
            assert self.hit(state, control)['label'] in ('들어가기', 'Enter')
        self.capture(label + '-map')
        self.press(control)
        state = self.page('explore')
        assert state['dungeonName'] == key
        return state

    def play(self, region, code, label):
        entry = self.enter(region, code, label)
        _, initial_receipts = self.read_book()
        count = entry['rooms']
        if region in ROUTES:
            assert count == ROUTES[region][1]
        self.press('dungeon.pause')
        self.observe(lambda s: s['paused'], 'paused')
        self.press('dungeon.speed')
        self.observe(lambda s: s['playbackSpeed'] == 3, '3x')
        self.press('dungeon.pause')
        for i in range(count):
            state = self.observe(lambda s: not s['adventureBusy'] and s['dungeonPhase'] in ('choice', 'result'),
                                 'arrival at ' + str(i + 1))
            assert state['room'] == i and state['dungeonPhase'] == 'choice', (region, i, state['adventureMessage'])
            self.label('dungeon.safe', code)
            if i == count - 1:
                self.press('dungeon.speed')
                self.observe(lambda s: s['playbackSpeed'] == 1, 'guardian speed')
            self.capture(label + '-room-' + str(i+1))
            self.press('dungeon.safe')
            state = self.observe(lambda s: not s['adventureBusy'] and s['dungeonPhase'] != 'choice', 'resolution')
            if state['dungeonPhase'] == 'combat':
                if i == count - 1:
                    time.sleep(.78)
                    self.capture(label + '-guardian')
                elif i == 0:
                    time.sleep(.16)
                    self.capture(label + '-encounter')
                if i < count - 1:
                    self.press('dungeon.skip')
        result = self.observe(lambda s: s['dungeonPhase'] == 'result', 'guardian reward')
        self.capture(label + '-reward')
        assert result['bossCleared'] and result['coins'] == entry['coins'] + 10 and result['rewardItem'], region
        core, receipts = self.read_book()
        run = core['dungeons']['last_run']
        drop = run['item_awarded']
        assert (run['dungeon_id'], run['complete'], run['coins_awarded']) == (region, True, 10)
        assert core['collectibles'][drop] == 1 and run['turns'] and run['outcome'] == 'win'
        assert sum(m.get('region') == region for m in core['milestones']) == 1
        assert sum(a[0] == 'safe' and a[3] == region for _, a in receipts[len(initial_receipts):]) == count
        return drop, result['rewardItem']

    def equip(self, region, item, code, label, legacy=False):
        if legacy:
            self.press('dungeon.finish')
            self.page('')
            self.journal()
            self.press('growth.catalog')
            self.page('catalog')
            self.press('catalog.region.' + region)
            self.press('catalog.item.' + item)
        else:
            self.label('dungeon.item', code)
            self.press('dungeon.item')
        state = self.page('catalog')
        assert state['catalogItem'] == item and not state['catalogError']
        assert item not in state['equippedItems']
        self.label('catalog.equip', code)
        self.capture(label + '-preview')
        self.press('catalog.equip')
        state = self.observe(lambda s: not s['adventureBusy'] and item in s['equippedItems'], 'equip ' + item)
        assert not state['catalogError']
        self.capture(label + '-equipped')
        self.press('catalog.back')
        self.page('growth')
        self.press('adventure.home')
        self.page('')
        self.capture(label + '-home')
        return state['equippedItems']

    def ordinary(self, region, code):
        prepare(self, region)
        self.launch('born')
        assert not self.guide('born', False)['laboratory']
        self.language(code)
        drop, name = self.play(region, code, region)
        _, count, slot, expected = ROUTES[region]
        assert drop == expected
        catalog = json.loads((self.service.parent / 'BuddyRuntime' / f'catalog_{code}.json').read_text('utf-8'))
        assert name == next(item['name'] for item in catalog['items'] if item['id'] == drop)
        assert self.equip(region, drop, code, region) == [drop]
        self.stop()
        core, receipts = self.read_book()
        assert core['unity_wardrobe']['equipped'] == {slot: drop} and core['collectibles'] == {drop: 1}
        assert core['village']['bram']['points'] == 2
        assert not any(a[0].startswith('debug-') or a[0] == 'buy' for _, a in receipts)
        self.replay(region)
        state = self.launch('born')
        assert state['language'] == code and state['coins'] == core['coins'] and state['equippedItems'] == [drop]
        self.capture(region + '-reloaded')
        self.journal()
        self.press('growth.dungeons')
        self.page('dungeons')
        self.capture(region + '-cleared')
        self.stop()
        assert (core, receipts) == self.read_book()
        return dict(region=region, rooms=count, name=name, item=drop, equipped=slot, coins=core['coins'],
                    language=code, bram=2, reloaded=True, ordinary=True, replayChecked=True,
                    level=core['level'], training=core['training_bonus'])


    def collect_sets(self, code):
        """Use repeatable lab entry only. Play, collect and equip every piece via real buttons."""
        prepare(self, None)
        assert self.launch('born')['laboratory']
        self.language(code)
        items = json.loads((self.service.parent / 'BuddyRuntime' / f'catalog_{code}.json').read_text('utf-8'))['items']
        collected, outfit = [], {}
        for region in ROUTES:
            group = [item for item in items if item['region'] == region]
            assert len(group) == 4
            for index, item in enumerate(group):
                label = region + '-' + str(index + 1)
                drop, name = self.play(region, code, label)
                assert (drop, name) == (item['id'], item['name'])
                collected.append(drop)
                outfit[item['slot']] = drop
                worn = self.equip(region, drop, code, label)
                assert set(worn) == set(outfit.values())
                assert self.read_book()[0]['collectibles'] == dict.fromkeys(collected, 1)
            self.stop()
            self.replay(region)
            state = self.launch('born')
            assert set(state['equippedItems']) == {item['id'] for item in group}
            assert state['coins'] == len(collected) * 10
            self.capture(region + '-full-set')
        self.stop()
        core, receipts = self.read_book()
        assert core['village']['bram']['points'] == 24
        assert len([m for m in core['milestones'] if m['kind'] == 'dungeon']) == 3
        assert not any(a[0] == 'buy' for _, a in receipts)
        assert not (self.profile / DATABASE).exists()
        return dict(laboratory=True, equippedInOrder=collected, coins=core['coins'], bram=24, reloadedSets=3)

    def legacy(self, current):
        prepare(self, None)
        prior = self.launch('born')
        assert prior['laboratory'] and prior['catalogCount'] == 24
        self.language('ko')
        item, _ = self.play('hellgate', 'ko', 'old-hellgate')
        assert item == 'ember-horns'
        self.equip('hellgate', item, 'ko', 'old-hellgate', legacy=True)
        self.enter('dreamforest', 'ko', 'old-forest')
        self.observe(lambda s: s['dungeonPhase'] == 'choice', 'old paid room')
        self.capture('old-forest-choice')
        self.stop()
        saved = self.read_book()
        self.player = current.resolve(strict=True)
        self.service = self.player.parent / (self.player.stem + '_Data') / 'StreamingAssets' / 'BuddyService.exe'
        new = self.launch('born')
        assert new['laboratory'] and new['catalogCount'] == 36 and new['equippedItems'] == [item]
        assert self.read_book() == saved, 'Opening the new build changed the old notebook'
        self.capture('new-hellgate-equipped')
        self.stop()
        self.replay('hellgate')
        self.launch('born')
        reward, _ = self.play('dreamforest', 'ko', 'resumed-forest')
        assert reward == 'moonflower-crown'
        self.stop()
        core, receipts = self.read_book()
        assert core['collectibles'] == {item: 1, reward: 1} and core['unity_wardrobe']['equipped'] == {'head': item}
        assert core['coins'] == 20 and core['village']['bram']['points'] == 4
        assert sum(a[:1] == ['debug-enter'] for _, a in receipts) == 2
        assert not (self.profile / DATABASE).exists()
        return dict(legacy=True, carried=item, resumed='dreamforest', drop=reward, coins=20)



def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--player', type=Path, required=True)
    parser.add_argument('--previous-player', type=Path, help='Optional isolated 24-item player for old-save coverage')
    parser.add_argument('--sets', action='store_true', help='Also earn and wear all twelve pieces in one new lab')
    parser.add_argument('--language', choices=('ko', 'en', 'both'), default='both')
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    if not __debug__:
        parser.error('Checks require Python assertions')
    args.out.mkdir(parents=True, exist_ok=False)
    results = []
    for code in ('ko', 'en') if args.language == 'both' else (args.language,):
        for region in ROUTES:
            game = Expedition(args.player, args.out / code / region)
            try:
                report = game.ordinary(region, code)
                results.append(report)
                print(json.dumps(report, ensure_ascii=False), flush=True)
            finally:
                game.stop()
    if args.previous_player:
        game = Expedition(args.previous_player, args.out / 'legacy')
        try:
            results.append(game.legacy(args.player))
        finally:
            game.stop()
    if args.sets:
        game = Expedition(args.player, args.out / 'sets')
        try:
            results.append(game.collect_sets('en' if args.language == 'en' else 'ko'))
        finally:
            game.stop()
    (args.out / 'results.json').write_text(json.dumps(results, ensure_ascii=False, indent=2), 'utf-8')


if __name__ == '__main__':
    main()
