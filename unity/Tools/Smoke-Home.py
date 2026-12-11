"""Exercise 3D purchases, drag/rotation, restart and the memory frame in an isolated Windows lab."""
import argparse
import ctypes
from ctypes import wintypes
import importlib.util
import json
from pathlib import Path
import sqlite3
import subprocess
import sys
from contextlib import closing
import time


spec = importlib.util.spec_from_file_location('adventure_smoke', Path(__file__).with_name('Smoke-Adventure.py'))
driver = importlib.util.module_from_spec(spec)
spec.loader.exec_module(driver)


def point(value):
    return value['x'], value['y']


def cell(state, x, z):
    # Project fractional cell centres with the installed player's orthographic camera.
    start = point(state['homeGrid00'])
    right = point(state['homeGrid10'])
    front = point(state['homeGrid01'])
    return tuple(start[i] + x*(right[i]-start[i]) + z*(front[i]-start[i]) for i in (0, 1))


def piece(state, item_id):
    return next((p for p in state['placements'] if p['itemId'] == item_id), {})


def pose(p):
    return p.get('x'), p.get('z'), p.get('rotation')


class HomeSmoke(driver.AdventureSmoke):
    def aim(self, state, x, y, flags=0):
        rect = wintypes.RECT()
        self.desktop.u.GetClientRect(self.hwnd, ctypes.byref(rect))
        pos = wintypes.POINT(round(x * rect.right / state['width']), round(y * rect.bottom / state['height']))
        assert 0 <= pos.x < rect.right and 0 <= pos.y < rect.bottom
        self.desktop.u.ClientToScreen(self.hwnd, ctypes.byref(pos))
        self.desktop.u.SetCursorPos(pos.x, pos.y)
        self.pointer(state, x, y, [(0x200, flags)])

    def click_at(self, state, x, y):
        self.aim(state, x, y)
        self.pointer(state, x, y, [(0x201, 1), (0x202, 0)])

    def click(self, control):
        state = self.observe(lambda s: any(a['id'] == control for a in s['controls']), control)
        box = self.hit(state, control)
        self.click_at(state, box['x'] + box['w']/2, box['y'] + box['h']/2)

    def seed_funds(self):
        # Create the laboratory with the installed service before giving only that notebook 24 coins.
        lab = self.profile / 'adventure-lab'
        run = subprocess.run([str(self.service), '--store', str(lab), '--lab'],
                             input=json.dumps({'op': 'lab-open', 'sourceStore': str(self.profile)}).encode(),
                             cwd=self.service.parent, capture_output=True, timeout=60, check=True)
        buddy = json.loads(run.stdout)
        assert buddy['phase'] == 'born'
        sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'service'))
        import buddy_service
        buddy_service.handle(lab, dict(op='set-ai', provider='claude'), lab=True)
        chat = dict(op='chat', notebookId=buddy['notebookId'], draftId=buddy['draftId'],
                    requestId='home-test-quote', message='오늘은 어디에 쉴까?')
        response = buddy_service.handle(lab, chat, chat=lambda *args: '튤립 옆에 앉으면 봄 냄새가 나.', lab=True)
        assert response['accepted']
        with closing(sqlite3.connect(lab/'buddy-unity-v1.sqlite3')) as db, db:
            core = json.loads(db.execute('SELECT core FROM companion WHERE slot=1').fetchone()[0])
            core['coins'] = 24
            db.execute('UPDATE companion SET core=? WHERE slot=1', (json.dumps(core),))

    def edit(self):
        self.click('housing.open')
        return self.observe(lambda s: s['housingEditing'] and not s['housingBusy'], 'furniture editor')

    def buy(self, item_id, price):
        old = self.state()
        self.click('housing.shop')
        self.click('housing.item.' + item_id)
        self.click('housing.buy')
        return self.observe(lambda s: s['housingRevision'] == old['housingRevision']+1 and
                            s['housingCoins'] == old['housingCoins']-price and not s['housingBusy'], 'purchase ' + item_id)

    def saved(self, item_id, x, z, rotation, revision):
        return self.observe(lambda s: not s['housingBusy'] and s['housingRevision'] == revision and
                            pose(piece(s,item_id)) == (x,z,rotation), 'saved placement ' + item_id)

    def preview(self, item_id, x, z, rotation, valid):
        return self.observe(lambda s: (s.get('housingPreview') or {}).get('itemId') == item_id and
                            pose(s['housingPreview']) == (x,z,rotation) and s['previewValid'] == valid,
                            f'preview {item_id} at {(x,z,rotation)} valid={valid}', 12)

    def return_home(self):
        self.click('housing.close')
        self.observe(lambda s: not s['housingEditing'], 'finish decorating')

    def enter(self, zone):
        self.click('door')
        return self.observe(lambda s: s['zone'] == zone, 'enter ' + zone, 65)

    def drag_nest(self, state):
        original = piece(state,'nest')
        assert state['nestVisible'] and pose(original) == (1,8,0), original
        source = point(state['nestScreen'])
        start = cell(state,1,8)
        finish = cell(state,5,7)
        self.aim(state,*source)
        time.sleep(.12)
        self.pointer(state,*source,[(0x201,1)])
        target = source
        try:
            self.preview('nest',1,8,0,True)
            for part in range(1,10):
                target = tuple(source[i]+(finish[i]-start[i])*part/9 for i in (0,1))
                self.aim(state,*target,flags=1)
                time.sleep(.045)
            self.preview('nest',5,7,0,True)
            self.capture('home-nest-drag')
        finally:
            self.pointer(state,*target,[(0x202,0)])
        return self.saved('nest',5,7,0,state['housingRevision']+1)

    def memories(self):
        self.desktop.focus(self.hwnd)
        s = self.observe(lambda v: v['frameVisible'] and v['zone']=='room', 'wall frame')
        self.desktop.move(self.hwnd, s, *point(s['frameScreen']))
        time.sleep(.15)
        self.desktop.mouse(True)
        try:
            time.sleep(.12)
        finally:
            self.desktop.mouse(False)
        self.observe(lambda v: v['adventurePage']=='memories' and v['memoryReady'] and not v['memoryError'],
                     'open the notebook by clicking the wall frame')
        for index in range(4):
            self.click('memories.tab.'+str(index))
            state = self.observe(lambda v: v['memoryReady'] and not v['memoryError'] and v['memoryPage']==index,
                                 'memory tab '+str(index))
            ids={a['id'] for a in state['controls']}
            if index==0: assert 'memories.drawing' in ids
            if index==3:
                assert {'memories.saved','memories.recent'} <= ids
                self.click('memories.recent')
                self.click('memories.save.home-test-quote.buddy')
                self.observe(lambda v: any(c['id'] == 'memories.remove.home-test-quote.buddy' for c in v['controls']),
                             'saved dialogue from the recent conversation')
                self.click('memories.saved')
                self.observe(lambda v: any(c['id'] == 'memories.remove.home-test-quote.buddy' for c in v['controls']),
                             'saved dialogue visible on the saved tab')
            time.sleep(.23)
            self.capture('memory-tab-'+str(index+1))
        self.click('memories.home')
        self.observe(lambda v: v['adventurePage']=='', 'close the notebook')

    def run(self):
        self.seed_funds()
        first = self.launch('born')
        assert first['laboratory'] and first['zone']=='yard' and first['housingCoins']==24
        self.edit()
        s = self.buy('yard-tulips',4)
        self.click_at(s,*cell(s,15,13))
        self.saved('yard-tulips',15,13,0,s['housingRevision']+1)
        self.capture('yard-planted')
        self.return_home()
        self.enter('room')
        self.drag_nest(self.edit())
        s = self.buy('desk',10)
        invalid = cell(s,4.5,4)
        self.aim(s,*invalid)
        self.preview('desk',4,4,0,False)
        self.click_at(s,*invalid)
        rejected = self.preview('desk',4,4,0,False)
        assert not piece(rejected,'desk') and rejected['housingRevision'] == s['housingRevision']
        self.capture('desk-invalid')
        self.click('housing.rotate')
        destination = cell(s,8,4.5)
        self.aim(s,*destination)
        self.preview('desk',8,4,90,True)
        self.capture('desk-rotated-preview')
        self.click_at(s,*destination)
        s = self.saved('desk',8,4,90,s['housingRevision']+1)
        expected = {p['key']: p for p in s['placements']}
        assert set(expected)=={'desk','nest','yard-tulips'} and s['housingCoins']==10
        self.return_home()
        self.capture('room-decorated')
        audio_log = (self.run_dir / f'player-{self.launches}.log').read_text('utf-8', errors='replace')
        for clip in ('sfx_furniture_turn', 'sfx_furniture_place'):
            assert '[Audio probe] ' + clip in audio_log, clip
        self.stop()
        restored = self.launch('born')
        assert restored['zone']=='room' and restored['nestVisible'] and restored['draftId']==first['draftId']
        assert {p['key']:p for p in restored['placements']} == expected and restored['housingCoins']==10
        self.capture('room-reopened')
        self.memories()
        self.enter('yard')
        self.capture('yard-reopened')
        assert not (self.profile/'buddy-unity-v1.sqlite3').exists()
        return dict(launches=self.launches, coins=10, placements=expected,
                    captures=sorted(p.name for p in self.frames.glob('*.png')), memoryTabs=4, savedQuote=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--player', required=True, type=Path)
    parser.add_argument('--out', required=True, type=Path)
    args = parser.parse_args()
    game = HomeSmoke(args.player,args.out)
    # World drag reads the physical cursor. Focus the isolated test window before sending input.
    game.desktop.focus = driver.player_smoke.Desktop.focus.__get__(game.desktop)
    try:
        result = game.run()
        (game.out/'home-results.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
        print(json.dumps(result,ensure_ascii=False),flush=True)
    except Exception as error:
        if game.proc and game.proc.poll() is None and (game.frames/'ui.json').exists():
            try:
                game.capture('failed-frame')
            except Exception as capture_error:
                print('Failed to capture frame:', capture_error, flush=True)
        (game.out/'failure.txt').write_text(str(error),encoding='utf-8')
        raise
    finally:
        try:
            game.stop()
        finally:
            game.desktop.restore()


if __name__ == '__main__':
    main()
