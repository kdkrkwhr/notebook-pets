"""Check the actual Windows player's music, effects and mixer in a fresh offline notebook."""
import argparse
import base64
import io
import importlib.util
import json
from pathlib import Path
import re
from PIL import Image, ImageDraw
import subprocess

spec = importlib.util.spec_from_file_location('adventure_smoke', Path(__file__).with_name('Smoke-Adventure.py'))
driver = importlib.util.module_from_spec(spec)
spec.loader.exec_module(driver)


def service(game, **request):
    lab = game.profile / 'adventure-lab'
    process = subprocess.run([str(game.service), '--store', str(lab), '--lab'],
                             input=json.dumps(request).encode(), capture_output=True, check=True, timeout=60)
    result = json.loads(process.stdout)
    assert result['ok'], result.get('error')
    return result


def prepare_draft(game):
    born = service(game, op='lab-open', sourceStore=str(game.profile))
    empty = service(game, op='reset', expectedPhase='born', notebookId=born['notebookId'], draftId=born['draftId'])
    service(game, op='set-ai', provider='claude', mode='basic')
    picture = Image.new('RGB', (128,128), 'white')
    ink = ImageDraw.Draw(picture)
    ink.ellipse((10,39,116,95), fill='#ac7354')
    ink.ellipse((52,46,59,53), fill='#281f24')
    buffer = io.BytesIO()
    picture.save(buffer, format='PNG')
    draft = service(game, op='analyze', notebookId=empty['notebookId'], image=base64.b64encode(buffer.getvalue()).decode('ascii'))
    assert draft['phase'] == 'draft' and not draft['needsAiDesign']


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
    game.press('settings.open')
    for fraction in (0, .57):
        state = game.observe(lambda s: s['settingsOpen'] and any(c['id']=='settings.music' for c in s['controls']), 'music slider')
        box = game.hit(state,'settings.music')
        game.pointer(state,box['x']+2+(box['w']-4)*fraction,box['y']+box['h']/2,[(0x200,0),(0x201,1),(0x202,0)])
        game.observe(lambda s: bool(s['music'].strip()) == bool(fraction), 'music slider output')
    game.press('settings.close')
    for zone in ['room', 'yard']:
        game.press('door')
        game.observe(lambda s: s['zone'] == zone and s['music'].split() == [f'bgm_{zone}_loop'], zone)
    footsteps = [c for c in clips(game) if c.startswith('sfx_footstep')]
    assert len(footsteps) >= 2 and all(a != b for a, b in zip(footsteps, footsteps[1:])), footsteps
    for action in ['feed', 'snack', 'pet', 'play', 'sleep']:
        effect = 'sfx_' + action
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
    game.observe(lambda s: s['adventurePage'] == 'explore' and s['music'].split() == ['bgm_dungeon_loop'], 'dungeon score after crossfade')
    game.press('dungeon.home')
    game.observe(lambda s: s['adventurePage'] == '' and s['music'].strip() == 'bgm_yard_loop', 'music restored')
    game.press('desktop.open')
    game.observe(lambda s: s['overlay'] and not s['music'], 'home music faded on desktop')
    game.stop()
    game.launch('born')
    game.observe(lambda s: s['music'].strip() == 'bgm_yard_loop' and s['audioPeak'] > .001, 'music after restart')
    assert 'sfx_birth' not in clips(game)
    game.press('settings.open')
    game.press('settings.photo')
    game.observe(lambda s:s['music'].split()==['bgm_photo_loop'], 'photo score')
    game.stop()
    saved = service(game, op='load')
    placed = service(game, op='position', draftId=saved['draftId'], notebookId=saved['notebookId'], zone='yard', x=16.1, z=-.5)
    assert placed['ok']
    game.launch('born')
    game.observe(lambda s:s['music'].split()==['bgm_village_loop'] and s['audioPeak']>.001,'village score')
    game.stop()
    placed = service(game, op='position', draftId=saved['draftId'], notebookId=saved['notebookId'], zone='yard', x=5.35, z=1.24)
    assert placed['ok']
    game.launch('born')
    game.press('door')
    game.observe(lambda s: s['zone'] == 'room' and s['music'].split() == ['bgm_room_loop'], 'crossed the bridge')
    assert any(c.startswith('sfx_footstep_bridge_') for c in clips(game)), clips(game)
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
