"""Exercise evolution, the album and eight dungeon entrances in a new offline Windows lab."""
import argparse
import ctypes
from ctypes import wintypes
import importlib.util
import json
from pathlib import Path
import time
from types import SimpleNamespace

spec = importlib.util.spec_from_file_location('player_smoke', Path(__file__).with_name('Smoke-Player.py'))
player_smoke = importlib.util.module_from_spec(spec)
spec.loader.exec_module(player_smoke)
THEMES = ('hellgate', 'icekingdom', 'dreamforest', 'sunkenpalace', 'clockworkcity',
          'forestruins', 'abandonedlab', 'dragonnest')


class AdventureSmoke(player_smoke.Smoke):
    def __init__(self, player, output):
        super().__init__(SimpleNamespace(player=player, out=output, resume=False))
        self.env['NOTEBUDDY_UNITY_LAB'] = '1'
        self.profile.mkdir()
        self.desktop.focus = lambda hwnd: None

    def pointer(self, state, x, y, messages):
        client = wintypes.RECT()
        self.desktop.u.GetClientRect(self.hwnd, ctypes.byref(client))
        px = round(x * client.right / state['width'])
        py = round(y * client.bottom / state['height'])
        assert 0 <= px < client.right and 0 <= py < client.bottom, (px, py, client.right, client.bottom)
        for message, flags in messages:
            self.desktop.u.PostMessageW(self.hwnd, message, flags, (py << 16) | px)
            time.sleep(.07)

    def press(self, name):
        state = self.observe(lambda s: any(a['id'] == name for a in s['controls']), name)
        box = self.hit(state, name)
        self.pointer(state, box['x'] + box['w']/2, box['y'] + box['h']/2, [(0x200,0), (0x201,1), (0x202,0)])

    def page(self, name):
        return self.observe(lambda s: s['adventurePage'] == name and not s['adventureBusy'], name)

    def journal(self):
        self.press('adventure.open')
        return self.page('growth')

    def growth(self):
        for stage in (1, 2, 3):
            state = self.journal()
            assert state['stage'] == stage and state['laboratory']
            self.press('lab.ready')
            self.observe(lambda s: s['readyToEvolve'] and not s['adventureBusy'], 'requirements')
            self.press('growth.evolve')
            state = self.observe(lambda s: not s['adventureBusy'] and len(
                [a for a in s['controls'] if a['id'].startswith('evolution.route.')]) == 3, 'three choices')
            options = [a['id'] for a in state['controls'] if a['id'].startswith('evolution.route.')]
            self.press(next(o for o in options if not o.endswith('.keep')))
            if stage == 1: self.capture('evolution-options')
            self.press('evolution.confirm')
            self.observe(lambda s: s['adventurePage'] == 'transform' and s['stage'] == stage+1, 'transformation')
            if stage == 1:
                time.sleep(1.4)
                self.capture('evolution-sequence')
            self.page('')
        self.stop()
        assert self.launch('born')['stage'] == 4
        self.journal()
        self.press('growth.album')
        self.page('album')
        for stage in range(1, 5):
            self.press('album.stage.' + str(stage))
            if stage == 1:
                self.press('album.egg')
                self.observe(lambda s: s['albumShowsEgg'] and not s['albumError'], 'hatching egg')
                self.press('album.egg')
        s = self.observe(lambda v: v['adventurePage'] == 'album' and not v['albumError'] and
                         any(a['id'] == 'album.preview' for a in v['controls']), 'album preview surface')
        box = self.hit(s, 'album.preview')
        x, y = box['x'] + box['w']*.35, box['y'] + box['h']*.5
        self.pointer(s, x, y, [(0x200,0), (0x201,1)])
        for step in range(1, 7):
            self.pointer(s, x + box['w']*.055*step, y, [(0x200,1)])
        self.pointer(s, x + box['w']*.33, y, [(0x202,0)])
        self.observe(lambda s: abs(s['albumAngle']) > 5, 'turntable rotation')
        self.capture('growth-album')
        self.press('album.back')

    def dungeon(self, key):
        self.press('growth.dungeons')
        self.page('dungeons')
        self.press('dungeon.auto')
        self.press('dungeon.enter.' + key)
        state = self.page('explore')
        assert state['dungeonName'] == key and 3 <= state['rooms'] <= 6, state['dungeonName']
        if key == THEMES[0]:
            self.press('dungeon.home')
            self.page('')
            self.journal()
            self.press('growth.dungeons')
            self.page('dungeons')
            self.press('dungeon.enter.' + key)
            resumed = self.page('explore')
            assert (resumed['room'], resumed['rooms'], resumed['coins']) == (state['room'], state['rooms'], state['coins'])
        self.press('dungeon.pause')
        self.observe(lambda s: s['paused'], 'paused')
        self.press('dungeon.speed')
        self.observe(lambda s: s['playbackSpeed'] == 3, 'three times speed')
        self.press('dungeon.pause')
        resolved = 0
        while resolved < state['rooms']:
            s = self.observe(lambda v: not v['adventureBusy'] and v['dungeonPhase'] in ('travel','choice','result'), 'room arrival')
            if s['dungeonPhase'] == 'result': break
            if s['dungeonPhase'] == 'travel' and resolved: self.press('dungeon.skip')
            self.observe(lambda v: v['dungeonPhase'] == 'choice', 'route selection')
            if resolved == 0: self.capture('dungeon-' + key)
            self.press('dungeon.risk' if key == 'dreamforest' else 'dungeon.safe')
            s = self.observe(lambda v: not v['adventureBusy'] and v['dungeonPhase'] in ('combat','result','next','travel'), 'engine result')
            if s['dungeonPhase'] == 'combat':
                if resolved == state['rooms']-1:
                    time.sleep(.4)
                    self.capture('guardian-' + key)
                self.press('dungeon.skip')
            resolved += 1
        # Skip changes the phase in the input pass. Wait for the result panel
        # to register its controls before checking the entire button set.
        s = self.observe(lambda s: s['dungeonPhase'] == 'result' and
                         any(b['id'] == 'dungeon.finish' for b in s['controls']), 'result panel')
        buttons = {b['id'] for b in s['controls'] if b['id'].startswith('dungeon.')}
        expected = {'dungeon.finish'}
        if s['bossCleared'] and s.get('rewardItem'):
            expected.add('dungeon.item')
        assert buttons == expected, (key, buttons, expected)
        self.capture(('reward-' if s['bossCleared'] else 'result-') + key)
        self.press('dungeon.finish')
        self.page('')
        return dict(theme=key, rooms=state['rooms'], resolved=resolved, cleared=s['bossCleared'],
                    item=s.get('rewardItem'), coins=s['coins'])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--player', required=True, type=Path)
    parser.add_argument('--out', required=True, type=Path)
    args = parser.parse_args()
    smoke = AdventureSmoke(args.player, args.out)
    try:
        assert smoke.launch('born')['laboratory']
        smoke.growth()
        results = []
        for theme in THEMES:
            if results: smoke.journal()
            result = smoke.dungeon(theme)
            results.append(result)
            print(json.dumps(result, ensure_ascii=False), flush=True)
        smoke.journal()
        smoke.press('lab.rebirth')
        smoke.observe(lambda s: s['adventurePage'] == 'growth' and s['stage'] == 1
                      and not s['adventureBusy'], 'repeat growth with the same drawing')
        assert not (smoke.profile/'buddy-unity-v1.sqlite3').exists(), 'Live profile was written'
        (smoke.out/'adventure-results.json').write_text(json.dumps(results, ensure_ascii=False, indent=2), encoding='utf-8')
    finally:
        smoke.stop()


if __name__ == '__main__':
    main()
