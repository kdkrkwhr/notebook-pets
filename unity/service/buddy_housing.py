"""Unity's floor grid and rotations; ownership and prices belong to the shared home rules."""
from functools import lru_cache
import json
from pathlib import Path
import sys

import home
import atelier_life
import village_affinity as village
from domain import GameError
from buddy_locale import language


@lru_cache(maxsize=1)
def grid():
    path = (Path(sys._MEIPASS) if getattr(sys, 'frozen', False) else
            Path(__file__).resolve().parents[1] / 'Assets/Resources/Hideout')
    return json.loads((path / 'HousingGrid.json').read_text('utf-8'))


def zone_of(item):
    return 'yard' if item.get('area') == 'yard' else 'room'


def footprint(key, placement):
    item = home.CATALOG[key]
    x, z, rotation = (placement[field] for field in ('x', 'z', 'rotation'))
    if any(type(n) is not int for n in (x, z, rotation)) or rotation not in (0, 90, 180, 270):
        raise ValueError('배치 좌표와 회전을 확인해 주세요.')
    width, depth = item['size']
    if rotation in (90, 270):
        width, depth = depth, width
    rows = grid()[zone_of(item)]
    if x < 0 or z < 0 or z + depth > len(rows) or x + width > len(rows[0]):
        raise ValueError('방이나 마당 안에 가구를 놓아 주세요.')
    cells = {(col, row) for row in range(z, z + depth) for col in range(x, x + width)}
    if any(rows[row][col] != '1' for col, row in cells):
        raise ValueError('벽과 고정 가구, 출입구는 비워 주세요.')
    return cells


def layout(core):
    state = core.get('unityHousing', {'version': 1, 'revision': 0,
                     'placements': {'nest': {'x': 1, 'z': 8, 'rotation': 0}}})
    if not isinstance(state, dict) or state.get('version') != 1 or type(state.get('revision')) is not int or state['revision'] < 0:
        raise ValueError('이 버전의 가구 배치 기록을 읽을 수 없어요.')
    owned = home.state(core)['owned']
    seen = {'yard': set(), 'room': set()}
    if not isinstance(state.get('placements'), dict):
        raise ValueError('가구 배치 목록을 확인해 주세요.')
    for key, p in state['placements'].items():
        if key not in home.CATALOG or key not in owned or not isinstance(p, dict) or set(p) != {'x', 'z', 'rotation'}:
            raise ValueError('보관함과 가구 배치 기록이 일치하지 않아요.')
        cells = footprint(key, p)
        occupied = seen[zone_of(home.CATALOG[key])]
        if occupied & cells:
            raise ValueError('다른 가구와 겹쳐요. 빈 칸에 놓아 주세요.')
        occupied.update(cells)
    return state


def view(core):
    state = layout(core)
    owned = home.state(core)['owned']
    items = []
    for key, item in home.CATALOG.items():
        art = item.get('art', {})
        patron = village.blueprint_owner(key)
        missing = max(0, village.BLUEPRINT_POINTS - village.points(core, patron)) if patron else 0
        items.append(dict(locked=missing > 0, friendshipNeeded=missing, id=key, label=item['en'] if language() == 'en' else item['name'], zone=zone_of(item), price=item['price'],
                          width=item['size'][0], depth=item['size'][1], count=int(key in owned),
                          kind=art.get('kind', key), color=art.get('color', ''), variant=art.get('variant', 0)))
    placed = [dict(key=k, itemId=k, zone=zone_of(home.CATALOG[k]), **p) for k, p in state['placements'].items()]
    return dict(revision=state['revision'], coins=core.get('coins', 0), items=items, placements=placed,
                residents=village.residents_view(core, language()))


def interact(db, req, current_core, context):
    action = req.get('action')
    if action not in ('status', 'buy', 'place', 'store'):
        raise ValueError('가구 배치 요청을 확인해 주세요.')
    db.execute('BEGIN' if action == 'status' else 'BEGIN IMMEDIATE')
    core = current_core()
    state = layout(core)
    accepted, message = True, ''
    if action != 'status':
        key = req.get('itemId')
        try:
            if type(req.get('revision')) is not int or req['revision'] != state['revision']:
                raise ValueError('가구 배치가 바뀌어 최신 상태를 열었어요.')
            if not isinstance(key, str) or key not in home.CATALOG or req.get('zone') != zone_of(home.CATALOG[key]):
                raise ValueError('이 구역에서 쓸 수 있는 가구를 골라 주세요.')
            if action == 'buy':
                home.request(core, 'home_buy', json.dumps(dict(pet_id=core['pet_id'], item_id=key,
                             revision=home.state(core)['revision'])))
                village.earn(core, 'tori', 2)
                message = '가구를 보관함에 넣었어요.'
            else:
                if key not in home.state(core)['owned']:
                    raise ValueError('보유한 가구만 옮길 수 있어요.')
                if action == 'store':
                    if key not in state['placements']:
                        raise ValueError('이미 보관함에 있는 가구예요.')
                    del state['placements'][key]
                    message = '가구를 보관했어요.'
                else:
                    state['placements'][key] = dict(x=req.get('cellX'), z=req.get('cellZ'), rotation=req.get('rotation'))
                    message = '새 배치를 공책에 저장했어요.'
            state['revision'] += 1
            core['unityHousing'] = state
            layout(core)
            atelier_life.record(core, context.now, 'buy' if action == 'buy' else 'decorate')
            db.execute('UPDATE companion SET core=? WHERE slot=1', (json.dumps(core, ensure_ascii=False, allow_nan=False),))
        except (ValueError, GameError) as exc:
            accepted, message = False, str(exc)
            core = current_core()
    result = dict(ok=True, accepted=accepted, line=message, housing=view(core))
    db.commit()
    return result
