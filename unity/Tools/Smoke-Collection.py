"""Drive the actual Windows collection, story and daily panels in a fresh, isolated notebook."""
import argparse
import importlib.util
import json
from pathlib import Path
import random
import sqlite3
import subprocess
import sys
import time
import uuid

spec = importlib.util.spec_from_file_location('adventure_smoke', Path(__file__).with_name('Smoke-Adventure.py'))
driver = importlib.util.module_from_spec(spec)
spec.loader.exec_module(driver)


def setup_fixture(game):
    # Use the installed binary to create an independent lab notebook, then stage one
    # reproducible first encounter and funds in that disposable notebook only.
    lab = game.profile / 'adventure-lab'
    opened = subprocess.run([str(game.service), '--store', str(lab), '--lab'],
                            input=json.dumps({'op': 'lab-open', 'sourceStore': str(game.profile)}).encode(),
                            capture_output=True, timeout=60, check=True)
    assert json.loads(opened.stdout)['ok']
    sys.path.insert(0, str(Path(__file__).resolve().parents[2] / 'engine'))
    from game_api import transition
    from ports import ExecutionContext
    data = game.service.parent / 'BuddyRuntime' / 'data'
    rules = json.loads((data / 'game_data.json').read_text('utf-8'))
    templates = json.loads((data / 'image_prompts.json').read_text('utf-8'))
    ctx = ExecutionContext(rules, templates, time.time(), random.Random(0), lambda: uuid.uuid4().hex)
    with sqlite3.connect(lab / 'buddy-unity-v1.sqlite3') as db:
        core = json.loads(db.execute('SELECT core FROM companion WHERE slot=1').fetchone()[0])
        core.update(coins=350, satiety=55, collectibles={'frost-crown': 1})
        result = transition(core, 'walk_begin', ctx)
        assert result.result['ok'] and result.state['journey']['current']['state'] == 'pending'
        db.execute('UPDATE companion SET core=? WHERE slot=1', (json.dumps(result.state),))


class CollectionSmoke(driver.AdventureSmoke):
    def select_item(self, key):
        self.press('catalog.item.' + key)
        return self.observe(lambda s: s['catalogItem'] == key and not s['catalogError']
                            and any(a['id'] == 'catalog.preview' for a in s['controls']), key)

    def worn(self, ids):
        return self.observe(lambda s: not s['adventureBusy'] and set(s['equippedItems']) == set(ids), 'saved outfit')

    def catalog(self):
        self.journal()
        self.press('growth.catalog')
        assert self.page('catalog')['catalogCount'] == 36
        visited = set()
        catalog = json.loads((self.service.parent/'BuddyRuntime'/'catalog_ko.json').read_text('utf-8'))['items']
        for region in ('common', *driver.THEMES):
            self.press('catalog.region.' + region)
            group = [i['id'] for i in catalog if i['region'] == region]
            assert len(group) == 4
            self.observe(lambda v: {a['id'].split('.')[-1] for a in v['controls'] if a['id'].startswith('catalog.item.')}
                         == set(group), 'four regional items')
            for item in group:
                assert self.select_item(item)['equippedItems'] == []
            visited.update(group)
        assert len(visited) == 36
        self.items_previewed = len(visited)
        self.press('catalog.region.icekingdom')
        self.select_item('frost-crown')
        self.capture('catalog-crown')
        self.press('catalog.equip')
        self.worn(['frost-crown'])
        self.press('catalog.region.common')
        self.select_item('traveler-hat')
        self.press('catalog.equip')
        worn = ['traveler-hat']
        self.worn(worn)
        for key, balance in [('red-scarf',300), ('traveler-cape',250), ('little-starlight',200)]:
            self.select_item(key)
            self.press('catalog.buy')
            self.observe(lambda v: not v['adventureBusy'] and v['coins'] == balance, 'purchase')
            self.worn(worn)
            self.press('catalog.equip')
            worn.append(key)
            self.worn(worn)
        self.press('catalog.region.hellgate')
        for key, replaced, balance in [('ember-horns', 'traveler-hat', 150), ('blazing-cape', 'traveler-cape', 0)]:
            self.select_item(key)
            self.press('catalog.buy')
            self.observe(lambda v: not v['adventureBusy'] and v['coins'] == balance, 'regional purchase')
            self.worn(worn)
            self.press('catalog.equip')
            worn.remove(replaced)
            worn.append(key)
            self.worn(worn)
        self.press('catalog.region.all')
        self.press('catalog.filter.owned')
        self.observe(lambda v: sum(a['id'].startswith('catalog.item.') for a in v['controls']) == 7, 'owned tab')
        self.capture('catalog-equipped')
        self.press('catalog.back')
        self.press('adventure.home')
        self.page('')
        self.capture('home-equipped')
        self.stop()
        assert set(self.launch('born')['equippedItems']) == set(worn)

    def story_and_routine(self):
        self.journal()
        self.press('growth.story')
        s = self.page('story')
        token = s['walkToken']
        assert s['storyChapter'] == 1 and s['energyCharges'] == 4
        self.capture('walk-choice')
        self.stop()
        self.launch('born')
        self.journal()
        self.press('growth.story')
        assert self.page('story')['walkToken'] == token
        self.press('story.first')
        s = self.observe(lambda v: not v['adventureBusy'] and v['storyToken'] == token and v['walkKind'] == 'none', 'story ending')
        assert s['storyXp'] > 0 and s['energyCharges'] == 4
        self.capture('walk-ending')
        self.press('story.back')
        self.press('growth.routine')
        assert not self.page('routine')['attended']
        self.press('routine.attendance')
        self.observe(lambda v: v['attended'] and not v['adventureBusy'], 'attendance')
        self.press('routine.back')
        self.press('growth.train')
        self.observe(lambda v: not v['adventureBusy'] and bool(v['adventureMessage']), 'train')
        self.press('adventure.home')
        self.page('')
        self.press('care.feed')
        self.observe(lambda v: v['questReady'] and not v['interaction'], 'meal and daily tasks')
        self.journal()
        self.press('growth.routine')
        ready = self.page('routine')
        self.press('routine.claimquest')
        s = self.observe(lambda v: v['questClaimed'] and not v['adventureBusy'], 'daily reward')
        assert s['coins'] == ready['coins'] + 3
        self.capture('daily-rewards')
        self.stop()
        state = self.launch('born')
        assert state['attended'] and state['questClaimed'] and state['storyToken'] == token
        self.journal()
        self.press('growth.story')
        self.page('story')
        self.press('story.walk')
        self.observe(lambda v: not v['adventureBusy'] and v['energyCharges'] == 3, 'continue the walk')
        return {'itemsPreviewed':self.items_previewed, 'outfit':state['equippedItems'], 'storyXp':state['storyXp'],
                'day':state['dailyDate'], 'rewardCoins':s['coins'] - ready['coins']}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--player', required=True, type=Path)
    parser.add_argument('--out', required=True, type=Path)
    args = parser.parse_args()
    game = CollectionSmoke(args.player, args.out)
    try:
        setup_fixture(game)
        assert game.launch('born')['laboratory']
        game.catalog()
        report = game.story_and_routine()
        assert not (game.profile/'buddy-unity-v1.sqlite3').exists()
        (game.out/'collection-results.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
        print(json.dumps(report, ensure_ascii=False), flush=True)
    finally:
        game.stop()


if __name__ == '__main__':
    main()
