"""Check the actual Windows player's music, effects and mixer in a fresh offline notebook."""
import argparse
import hashlib
import importlib.util
import json
from pathlib import Path
import re
import sqlite3
import subprocess

spec = importlib.util.spec_from_file_location('adventure_smoke', Path(__file__).with_name('Smoke-Adventure.py'))
driver = importlib.util.module_from_spec(spec)
spec.loader.exec_module(driver)


def prepare_draft(game):
    lab = game.profile / 'adventure-lab'
    result = subprocess.run([game.service, '--store', lab, '--lab'],
                            input=json.dumps({'op': 'lab-open', 'sourceStore': str(game.profile)}).encode(),
                            capture_output=True, check=True, timeout=60)
    assert json.loads(result.stdout)['ok']
    # Give the lab's floating sample two feet and return it to the confirmation screen.
    with sqlite3.connect(lab / 'buddy-unity-v1.sqlite3') as db:
        recipe = json.loads(db.execute('SELECT recipe FROM drawings').fetchone()[0])
        recipe['gait'] = 'biped'
        for name, x in [('legFL', -.3), ('legFR', .3)]:
            recipe['parts'].append(dict(shape='oval', joint=name, color='#487e44', name=name,
                                        p=[x, .25, 0], s=[.3, .5, .3], r=[0, 0, 0]))
        raw = json.dumps(recipe, ensure_ascii=False, separators=(',', ':'))
        db.execute('UPDATE drawings SET recipe=?,recipe_hash=?', (raw, hashlib.sha256(raw.encode()).hexdigest()))
        db.execute('UPDATE companion SET core=NULL')


def clips(game):
    path = game.run_dir / f'player-{game.launches}.log'
    return re.findall(r'\[Audio probe\] (\w+)', path.read_text('utf-8', errors='replace'))


def check(game):
    prepare_draft(game)
    assert not game.launch('draft')['music']
    game.press('confirm')
    home = game.observe(lambda s: s['phase'] == 'born' and s['music'].strip() == 'bgm_yard_loop'
                        and s['audioPeak'] > .001, 'audible yard after birth')
    assert clips(game).count('sfx_birth') == 1
    for zone in ['room', 'yard']:
        game.press('door')
        game.observe(lambda s: s['zone'] == zone and s['music'].split() == [f'bgm_{zone}_loop'], zone)
    footsteps = [c for c in clips(game) if c.startswith('sfx_footstep')]
    assert len(footsteps) >= 2 and all(a != b for a, b in zip(footsteps, footsteps[1:])), footsteps
    for action in ['feed', 'snack', 'pet', 'play', 'sleep']:
        effect = 'sfx_' + ('feed' if action == 'snack' else action)
        count = clips(game).count(effect)
        game.press('care.' + action)
        game.observe(lambda s: s['interaction'] == action, 'started ' + action)
        game.wait(lambda: clips(game).count(effect) == count + 1, action)
        game.observe(lambda s: not s['interaction'], 'care animation finished')
    played = set(clips(game))
    assert {'sfx_ui_click', 'sfx_bubble_pop', 'sfx_birth'} <= played, played
    game.journal()
    game.press('growth.dungeons')
    game.press('dungeon.enter.icekingdom')
    game.observe(lambda s: s['adventurePage'] == 'explore' and not s['music'], 'home music faded in dungeon')
    game.press('dungeon.home')
    game.observe(lambda s: s['adventurePage'] == '' and s['music'].strip() == 'bgm_yard_loop', 'music restored')
    game.press('desktop.open')
    game.observe(lambda s: s['overlay'] and not s['music'], 'home music faded on desktop')
    game.stop()
    game.launch('born')
    game.observe(lambda s: s['music'].strip() == 'bgm_yard_loop' and s['audioPeak'] > .001, 'music after restart')
    assert 'sfx_birth' not in clips(game)
    print(f'{len(played)} distinct clips, {len(footsteps)} alternating footsteps, mixer peak {home["audioPeak"]:.3f}.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--player', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    game = driver.AdventureSmoke(args.player, args.out)
    try:
        check(game)
    finally:
        game.stop()
