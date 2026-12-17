"""Play the real Windows dungeon with ordinary window messages in a fresh notebook.

No field state is set by this driver. The smoke probe supplies read-only snapshots.
Run this on a QA desktop. The optional --all walk-through visits every region.
"""
import argparse
import importlib.util
import json
from pathlib import Path
import time

spec = importlib.util.spec_from_file_location('expeditions', Path(__file__).with_name('Smoke-Expeditions.py'))
expeditions = importlib.util.module_from_spec(spec)
spec.loader.exec_module(expeditions)

VK = dict(w=87, a=65, s=83, d=68, up=38, left=37, right=39, down=40,
          space=32, shift=16, q=81, f=70, escape=27, r=82)
REGIONS = ('forestruins', 'icekingdom', 'dreamforest', 'hellgate',
           'clockworkcity', 'sunkenpalace', 'abandonedlab', 'dragonnest')


class FieldSmoke(expeditions.Expedition):
    def __init__(self, player, output):
        super().__init__(player, output)
        self.down = set()
        self.code = ''
        self.metrics = dict(hits=0, casts=0, dodges=0, kills=0, warnings=0, springs=0, gates=0)

    def post_key(self, key, down):
        vk = VK[key]
        scan = self.desktop.u.MapVirtualKeyW(vk, 0)
        message = 0x0100 if down else 0x0101
        flags = 1 | (scan << 16) | (0 if down else 0xC0000000)
        if key in ('up', 'left', 'right', 'down'):
            flags |= 0x01000000
        assert self.desktop.u.PostMessageW(self.hwnd, message, vk, flags)

    def hold(self, keys=()):
        keys = set(keys)
        for key in self.down - keys:
            self.post_key(key, False)
        for key in keys - self.down:
            self.post_key(key, True)
        self.down = keys

    def tap(self, key):
        self.post_key(key, True)
        time.sleep(.053)
        self.post_key(key, False)

    def stop(self):
        if self.proc and self.proc.poll() is None and self.hwnd:
            self.hold()
        super().stop()

    def enter(self, key):
        self.journal()
        self.press('growth.dungeons')
        state = self.page('dungeons')
        assert state['directDungeon'], 'Direct play must be the default'
        self.label('dungeon.direct', self.code)
        self.label('dungeon.enter.' + key, self.code)
        self.press('dungeon.enter.' + key)
        state = self.page('explore')
        assert state['dungeonName'] == key and state['directDungeon']
        return state

    def room(self, index, risk=False):
        self.observe(lambda s: not s['adventureBusy'] and s['room'] == index and s['dungeonPhase'] == 'route',
                     'room offer ' + str(index))
        self.label('dungeon.safe', self.code)
        if index == 0:
            self.capture(self.code + '-entry')
        if risk:
            self.tap('r')
        else:
            self.press('dungeon.safe')
        return self.live()

    def live(self, condition=lambda f: True, label='active field', timeout=24):
        return self.observe(lambda s: s['dungeonPhase'] == 'field' and s.get('field') and not s['adventureBusy']
                            and condition(s['field']), label, timeout)

    def controls(self, key, state):
        f = state['field']
        assert not any(e['awake'] for e in f['foes'])
        self.tap('f')
        time.sleep(.35)
        idle = self.live()
        assert not idle['field']['done'] and idle['field']['foes'] == f['foes']
        self.label('dungeon.attack', self.code)
        self.hold(['up'])
        moved = self.live(lambda a: a['z'] > -460, 'arrow-key movement', 6)
        self.hold()
        self.tap('escape')
        paused = self.observe(lambda s: s['paused'], 'keyboard pause', 5)
        self.hold(['d', 'space'])
        time.sleep(.45)
        self.hold()
        assert paused['field'] == self.state()['field'], 'Movement while paused'
        assert moved['fieldHero'] != state['fieldHero'] and moved['fieldCamera'] != state['fieldCamera']
        self.press('dungeon.resume')
        self.observe(lambda s: not s['paused'], 'resume')
        self.hold(['d'])
        self.tap('shift')
        self.live(lambda a: a['dash'] > 0 and a['x'] > 50, 'lateral dodge', 6)
        self.hold()
        self.press('dungeon.home')
        self.page('')
        core, _ = self.read_book()
        saved = core['dungeons']['expedition']['field']
        assert saved['tick'] and saved['x'] and saved['z'] != -565
        self.stop()
        self.launch('born')
        restored = self.enter(key)
        assert restored['paused'] and restored['room'] == 0
        assert restored['energyCharges'] == state['energyCharges']
        for name in ('tick', 'x', 'z', 'hp', 'dash', 'foes', 'blocks'):
            assert restored['field'][name] == saved[name], name
        self.press('dungeon.resume')
        self.observe(lambda s: not s['paused'], 'restored checkpoint')
        print('Actual arrow, dodge, pause, save/home, restart and checkpoint verified', flush=True)

    @staticmethod
    def toward(dx, dz, margin=56):
        keys = set()
        if abs(dx) > margin:
            keys.add('d' if dx > 0 else 'a')
        if abs(dz) > margin:
            keys.add('w' if dz > 0 else 's')
        return keys

    def hunt(self, key, index, label):
        last = None
        seen = set()
        state = self.live()
        started = time.monotonic()
        last_use = last_pulse = last_dash = 0
        while time.monotonic() - started < 75:
            state = self.state()
            if not state:
                time.sleep(.05)
                continue
            if state['dungeonPhase'] != 'field' or state.get('field', {}).get('done'):
                break
            assert not state['paused'], 'Field unexpectedly paused'
            assert not any(b['id'] == 'dungeon.skip' for b in state['controls'])
            f = state['field']
            if last and f['tick'] == last['tick']:
                time.sleep(.025)
                continue
            alive = [e for e in f['foes'] if e['hp']]
            now = time.monotonic()
            if last:
                for old, new in zip(last['foes'], f['foes']):
                    self.metrics['hits'] += int(new['hp'] < old['hp'])
                    self.metrics['kills'] += int(old['hp'] and new['hp'] == 0)
                    self.metrics['warnings'] += int(new['wind'] and not old['wind'])
                self.metrics['casts'] += int(f['pulse'] > last['pulse'])
                self.metrics['dodges'] += int(f['dash'] > last['dash'])
                self.metrics['springs'] += int(f['spring'] and not last['spring'])
            last = f
            x, z = f['x'], f['z']
            if alive:
                distance = lambda e:(e['x']-x)**2 + (e['z']-z)**2
                target = min(alive, key=distance)
                dx, dz = target['x']-x, target['z']-z
                keys = self.toward(dx, dz) if distance(target) > 197**2 else set()
                danger = next((e for e in alive if 0 < e['wind'] <= 7 and
                               (e['aimX']-x)**2 + (e['aimZ']-z)**2 < e['radius']**2), None)
                if danger and not f['dash'] and now-last_dash > .5:
                    keys = {'a' if x > 0 else 'd'}
                    self.hold(keys)
                    self.tap('shift')
                    last_dash = now
                else:
                    if distance(target) <= 350**2:
                        keys.add('space')
                    self.hold(keys)
                    if not f['pulse'] and distance(target) < 316**2 and now-last_pulse > .5:
                        self.tap('q')
                        last_pulse = now
                if 'hunt' not in seen and distance(target) < 398**2:
                    seen.add('hunt')
                    self.capture(label + ('-guardian' if f['boss'] else '-hunt'))
                if 'warning' not in seen and any(e['wind'] > 6 for e in alive):
                    seen.add('warning')
                    self.capture(label + '-warning')
            else:
                goal = 0 if f['rest'] and not f['spring'] else 565
                if x*x+(z-goal)**2 < 142**2:
                    self.hold()
                    if now-last_use > .4:
                        if 'interact' not in seen:
                            self.capture(label + ('-spring' if goal == 0 else '-exit'))
                            seen.add('interact')
                        self.tap('f')
                        last_use = now
                else:
                    self.hold(self.toward(-x,goal-z))
            time.sleep(.032)
        else:
            raise AssertionError(('room timeout',key,index,last))
        self.hold()
        after = self.observe(lambda s:not s['adventureBusy'] and s['dungeonPhase'] in ('result','route'),
                             'verified room result',35)
        core, _ = self.read_book()
        run = core['dungeons']['last_run']
        assert run['rooms'][0]['field_ticks'] > 0 and run['rooms'][0]['index'] == index
        assert run['outcome'] == 'win', (key, index, run['hp_me'], run['hp_enemy'])
        self.metrics['gates'] += 1
        print(key, index+1, run['hp_me'], run['rooms'][0]['field_ticks'], after['dungeonPhase'], flush=True)
        return after

    def play_field(self, key, code, test_inputs=False):
        self.code = code
        self.language(code)
        entry = self.enter(key)
        count = entry['rooms']
        before = entry['coins']
        for index in range(count):
            state = self.room(index, risk=key=='forestruins' and index==1)
            if test_inputs and index == 0:
                self.controls(key, state)
            after = self.hunt(key,index,code+'-'+key+'-'+str(index+1))
        assert after['bossCleared'] and after['coins'] == before+10+(2 if key=='forestruins' else 0)
        self.label('dungeon.finish',code)
        time.sleep(.72)
        self.capture(code+'-'+key+'-reward')
        self.press('dungeon.finish')
        self.page('')
        return dict(region=key,language=code,rooms=count,reward=after['rewardItem'],coins=after['coins']-before)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--player',type=Path,required=True)
    parser.add_argument('--out',type=Path,required=True)
    parser.add_argument('--all',action='store_true')
    parser.add_argument('--ordinary',action='store_true')
    args=parser.parse_args()
    game=FieldSmoke(args.player,args.out)
    results=[]
    try:
        if args.ordinary:
            expeditions.prepare(game,'forestruins')
        game.launch('born')
        regions = REGIONS if args.all else ('forestruins',) if args.ordinary else REGIONS[:2]
        for i, key in enumerate(regions):
            results.append(game.play_field(key, 'en' if i%2 else 'ko', test_inputs=i==0))
        game.stop()
        if not args.ordinary:
            assert not (game.profile/expeditions.DATABASE).exists()
        assert game.metrics['kills'] and game.metrics['casts'] and game.metrics['springs']
        result = dict(results=results,metrics=game.metrics)
        print(json.dumps(result,ensure_ascii=False),flush=True)
        (game.out/'field-results.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),'utf-8')
    finally:
        game.stop()


if __name__ == '__main__':
    main()
