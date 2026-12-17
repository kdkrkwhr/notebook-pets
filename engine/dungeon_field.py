"""Direct dungeon play. Unity predicts these 20 Hz steps, the engine alone settles them.

Positions are integer centimetres. Health uses hundredths of a point. A word has
10 input bits (including a 1-based optional target) and 6 repeat-count bits.
No timestamps, client positions, hit reports, random rerolls or frame-rate math.
"""
import math
import re

LEFT, RIGHT, DOWN, UP, ATTACK, DASH, PULSE, USE = (1 << i for i in range(8))
MAX_TICKS = 2400
X_LIMIT, Z_LIMIT = 815, 670
EXIT_Z, USE_RANGE = 565, 165
REACH, BURST = 315, 415
CAP = 100_000_000


def _enemy(x, z, hp, role):
    return dict(x=x, z=z, hp=hp, maximum=hp, role=role, awake=False, delay=0,
                wind=0, warning=0, aimX=x, aimZ=z, radius=0, sequence=0)


def begin(ex, room, choice, hp, damage, coins, feed, stats, level, advantage, threat, scale):
    """Lock this room's event costs and fighter stats once, even across home visits."""
    boss, rest = room['kind'] == 'boss', room['kind'] == 'rest'
    mirror = -1 if int(ex['choice_id'][0], 16) % 2 else 1
    offset = int(ex['choice_id'][1], 16) % 3
    blocks = [dict(x=mirror*(414 + 32*offset), z=-328),
              dict(x=-mirror*(435 + 28*offset), z=312)]
    base = 10 + level * .8
    power = max(.56, min(2.65, stats['atk'] / base * advantage ** .55))
    defense = max(.45, min(2.4, stats['def'] / base))
    maximum = round(100 * ex['max_hp'])
    hit = max(1, round(100 * base * .078 * power))
    harm = max(1, round(100 * base * (.15 if boss else .079)
                        * threat ** .45 * (scale if boss else scale / .33) ** .65 / defense ** .6))
    foes = []
    if boss:
        foes.append(_enemy(0, 228, max(1, round(100 * base * 1.36 * scale)), 2))
    elif not rest:
        life = max(1, round(100 * base * scale * 1.18))
        foes = [_enemy(-mirror * 288, -55, life, 0), _enemy(mirror * 333, 144, life, 1)]
        if room['index'] > 0 or ex['dungeon_id'] == 'dragonnest':
            foes.append(_enemy(mirror * 96, 429, life, 0))
    return dict(version=1, choice=choice, startHp=round(hp*100), trap=round(damage*100),
                coins=coins, feed=feed, rest=rest, boss=boss, spring=False, done=False,
                tick=0, x=0, z=-EXIT_Z, hp=round(hp*100), maximum=maximum, hit=hit, harm=harm,
                blocks=blocks, foes=foes, swing=0, pulse=0, dash=0, hurt=0, vx=0, vz=0, history=[])


def _inside(x, z, blocks):
    return any(abs(x-p['x']) < 103 and abs(z-p['z']) < 103 for p in blocks)


def _move(unit, dx, dz, blocks):
    x = min(X_LIMIT, max(-X_LIMIT, unit['x'] + dx))
    z = min(Z_LIMIT, max(-Z_LIMIT, unit['z'] + dz))
    if not _inside(x, unit['z'], blocks):
        unit['x'] = x
    if not _inside(unit['x'], z, blocks):
        unit['z'] = z


def _distance(a, x, z):
    return (a['x'] - x)**2 + (a['z'] - z)**2


def _clear(a, b, blocks):
    # The longest sight line is 5.5 m. Check the intervening field every half metre.
    for i in range(1, 11):
        x = a['x'] * (11-i) + b['x'] * i
        z = a['z'] * (11-i) + b['z'] * i
        if any(abs(x - p['x']*11) < 11*74 and abs(z - p['z']*11) < 11*74 for p in blocks):
            return False
    return True


def _strike(f, mask):
    burst = mask & PULSE and not f['pulse']
    if not burst and (not mask & ATTACK or f['swing']):
        return
    radius = BURST if burst else REACH
    picked = (mask >> 8) - 1
    targets = []
    for i, e in enumerate(f['foes']):
        d = _distance(e, f['x'], f['z'])
        if e['hp'] and d <= radius**2 and _clear(f, e, f['blocks']):
            targets.append((0 if i == picked else d + 1, i))
    if burst:
        f['pulse'] = 64
        f['swing'] = 6
    else:
        f['swing'] = 8 if targets else 4
        targets = [min(targets)] if targets else []
    for _, i in targets:
        e = f['foes'][i]
        e['awake'] = True
        e['hp'] = max(0, e['hp'] - (f['hit'] * 5 // 2 if burst else f['hit']))
        if not e['hp']:
            e['wind'] = 0


def _enemy_turn(f, e):
    if not e['hp']:
        return
    d = _distance(f, e['x'], e['z'])
    boss = e['role'] == 2
    if not e['awake']:
        if d > (610 if boss else 508)**2:
            return
        e['awake'] = True
    if e['wind']:
        e['wind'] -= 1
        if not e['wind']:
            if (not f['hurt'] and f['dash'] <= 18
                    and _distance(f, e['aimX'], e['aimZ']) <= e['radius']**2):
                f['hp'] = max(0, f['hp']-f['harm'])
                f['hurt'] = 11
            e['delay'] = 10 if boss else 22
        return
    if e['delay']:
        e['delay'] -= 1
    rage = boss and 2*e['hp'] <= e['maximum']
    caster = e['role'] == 1 or (boss and e['sequence'] != 1)
    reach = 550 if caster else 182 if boss else 135
    if d <= reach**2 and _clear(e, f, f['blocks']):
        if not e['delay']:
            target = f if caster else e
            e['aimX'], e['aimZ'] = target['x'], target['z']
            e['radius'] = (222 if rage else 183) if caster else 308 if boss else 205
            e['warning'] = e['wind'] = 11 if rage else 15 if boss else 16 if caster else 13
            e['sequence'] = (e['sequence'] + 1) % 3
        return
    speed = 11 if rage else 9 if boss else 7
    old = (e['x'], e['z'])
    dx, dz = f['x'] - e['x'], f['z'] - e['z']
    norm = max(1, math.isqrt(d))
    sx, sz = (1 if dx >= 0 else -1), (1 if dz >= 0 else -1)
    _move(e, sx*(abs(dx)*speed // norm), sz*(abs(dz)*speed // norm), f['blocks'])
    if old == (e['x'], e['z']):
        # Slide around the nearest corner when a pillar blocks pursuit.
        if abs(dx) > abs(dz):
            _move(e, 0, sz*speed, f['blocks'])
        else:
            _move(e, sx*speed, 0, f['blocks'])


def _record(f, before, enemy_before):
    after = sum(e['hp'] for e in f['foes'])
    if before == f['hp'] and after == enemy_before:
        return
    history = f['history']
    incoming, outgoing = before - f['hp'], enemy_before - after
    # stage-v1 stores at most twenty exchanges. Fold extra damage into the last frame.
    if len(history) == 20:
        last = history.pop()
        incoming += last['incoming']
        outgoing += last['outgoing']
    history.append(dict(hp=f['hp'], enemy=after, incoming=incoming, outgoing=outgoing))


def step(f, mask):
    f['tick'] += 1
    for key in ('swing', 'pulse', 'dash', 'hurt'):
        f[key] = max(0, f[key]-1)
    dx = int(bool(mask & RIGHT)) - int(bool(mask & LEFT))
    dz = int(bool(mask & UP)) - int(bool(mask & DOWN))
    if mask & DASH and f['dash'] == 0:
        f['dash'] = 26
        speed = 43 if dx and dz else 61
        f['vx'], f['vz'] = dx*speed, (dz if dx or dz else -1)*speed
    if f['dash'] > 22:
        _move(f, f['vx'], f['vz'], f['blocks'])
    else:
        speed = 16 if dx and dz else 22
        _move(f, dx*speed, dz*speed, f['blocks'])
    before = f['hp']
    enemy_before = sum(e['hp'] for e in f['foes'])
    if enemy_before:
        if f['dash'] <= 22:
            _strike(f, mask)
        for e in f['foes']:
            _enemy_turn(f, e)
        _record(f, before, enemy_before)
    if not f['hp']:
        f['done'] = True
    elif mask & USE:
        if f['rest'] and not f['spring'] and _distance(f, 0, 0) <= USE_RANGE**2:
            f['spring'] = True
            recovery = f['maximum'] // (2 if f['choice'] == 'safe' else 5)
            f['hp'] = min(f['maximum'], f['hp'] + recovery)
        elif ((not f['rest'] or f['spring']) and not any(e['hp'] for e in f['foes'])
              and _distance(f, 0, EXIT_Z) <= USE_RANGE**2):
            f['done'] = True


def inputs(trace):
    """Validate the entire bounded envelope before modifying a candidate."""
    if not isinstance(trace, str) or not 0 < len(trace) <= 4*MAX_TICKS or len(trace) % 4 or not re.fullmatch('[0-9a-f]+', trace):
        raise ValueError('Invalid dungeon inputs')
    words = [int(trace[i:i+4], 16) for i in range(0, len(trace), 4)]
    if sum((w & 63) + 1 for w in words) > MAX_TICKS:
        raise ValueError('Too many dungeon inputs')
    return [(w >> 6, (w & 63) + 1) for w in words]


def replay(field, commands):
    for mask, count in commands:
        for _ in range(count):
            if field['done']:
                raise ValueError('Input after end of room')
            step(field, mask)


def combat(f):
    frames = [dict(round=i+1, hp_me=t['hp']/100, hp_enemy=t['enemy']/100,
                   damage_me=t['incoming']/100, damage_enemy=t['outgoing']/100)
              for i, t in enumerate(f['history'])]
    return dict(outcome='win' if f['hp'] else 'lose', hp_me=f['hp']/100,
                max_hp_me=f['maximum']/100, hp_enemy=sum(e['hp'] for e in f['foes'])/100,
                max_hp_enemy=sum(e['maximum'] for e in f['foes'])/100,
                turns=frames, rounds=len(frames))


def validate(f, ex, room):
    def require(check):
        if not check:
            raise ValueError('Invalid dungeon field')

    def number(obj, key, lo=0, hi=CAP):
        require(type(obj.get(key)) is int and lo <= obj[key] <= hi)

    def point(obj):
        number(obj, 'x', -X_LIMIT, X_LIMIT)
        number(obj, 'z', -Z_LIMIT, Z_LIMIT)

    require(isinstance(f, dict))
    number(f, 'version', 1, 1)
    number(f, 'tick', 0, 2_000_000_000)
    require(f.get('choice') in ('safe', 'risk') and f.get('done') is False)
    require(f.get('boss') is (room['kind'] == 'boss') and f.get('rest') is (room['kind'] == 'rest'))
    require(type(f.get('spring')) is bool and (not f['spring'] or f['rest']))
    for key in ('maximum', 'hit', 'harm', 'startHp', 'hp'):
        number(f, key, 1)
    require(f['maximum'] == round(ex['max_hp']*100) and f['hp'] == round(ex['hp']*100))
    require(f['startHp'] <= f['maximum'])
    for key, limit in (('swing', 8), ('hurt', 11), ('dash', 26), ('pulse', 64)):
        number(f, key, 0, limit)
    for key in ('vx', 'vz'):
        number(f, key, -61, 61)
    number(f, 'trap', 0, f['maximum'])
    number(f, 'coins', 0, 2)
    number(f, 'feed', -1, 1)
    event = ex['event'] if f['choice'] == 'risk' else ''
    coins = 2 if event in ('shrine', 'sanctuary') else 0
    if event in ('fork', 'trap', 'thorns'):
        require(f['coins'] in (0, 2))
    else:
        require(f['coins'] == coins)
    require(f['feed'] == (-1 if event == 'provisions' else int(event == 'thorns' and f['coins'] == 2)))
    require(isinstance(f.get('blocks'), list) and len(f['blocks']) == 2)
    for block in f['blocks']:
        point(block)
    point(f)
    require(not _inside(f['x'], f['z'], f['blocks']))
    count = 0 if f['rest'] else 1 if f['boss'] else 3 if room['index'] or ex['dungeon_id'] == 'dragonnest' else 2
    require(isinstance(f.get('foes'), list) and len(f['foes']) == count)
    for i, e in enumerate(f['foes']):
        point(e)
        require(not _inside(e['x'], e['z'], f['blocks']))
        role = 2 if f['boss'] else int(i == 1)
        number(e, 'role', role, role)
        number(e, 'maximum', 1)
        number(e, 'hp', 0, e['maximum'])
        require(type(e.get('awake')) is bool)
        number(e, 'aimX', -X_LIMIT, X_LIMIT)
        number(e, 'aimZ', -Z_LIMIT, Z_LIMIT)
        for key, limit in (('delay', 22), ('warning', 16), ('wind', 16), ('radius', 308), ('sequence', 2)):
            number(e, key, 0, limit)
        require(e['wind'] <= e['warning'])
    require(isinstance(f.get('history'), list) and len(f['history']) <= 20)
    hp, enemy = f['startHp'], sum(e['maximum'] for e in f['foes'])
    for frame in f['history']:
        for key in ('hp', 'enemy', 'incoming', 'outgoing'):
            number(frame, key)
        hp -= frame['incoming']
        enemy -= frame['outgoing']
        require(frame['hp'] == hp and frame['enemy'] == enemy)
    require(enemy == sum(e['hp'] for e in f['foes']))
    if not f['spring']:
        require(hp == f['hp'])
