"""Small Unity projections over the shared engine and transactional action receipts."""
import hashlib
import json
import re

import art
import buddy_care
import collectibles
import dungeons
import evolution
import journeys
import memories
from game_api import transition


def saved_status(core, context):
    result = transition(core, 'status', context).result
    if not result['ok']:
        raise ValueError(result['msg'])
    return result


def evolution_view(core, status, context):
    state = status['evolution']
    pending = state['pending'] or {}
    catalog = {entry['id']: entry for entry in state['catalog']}
    options = []
    for key in pending.get('ids', []):
        prose = pending['prose'].get(key, {})
        entry = catalog[key]
        options.append(dict(id=key, element=entry['element'], title=prose.get('title', entry['title']['ko']),
                            description=prose.get('appearance', entry['appearance']['ko'])))

    records = {r['stage']: r for r in state['records']}
    dates = {r.get('stage', 1): r['at'] or 0 for r in memories.view(core) if r['kind'] in ('met', 'evolved')}
    album = []
    original_element = state['records'][0]['from_element'] if records else core['element']
    element = original_element
    for stage in context.rules['stages']:
        index, label = stage['stage'], stage['label']
        record = records.get(index)
        reached = index <= core['stage']
        title = label if reached else ''
        description = '공책에서 처음 만난 모습이에요.' if index == 1 else ''
        if record:
            element = record['element']
            route = evolution.ROUTES[record['route_id']]
            prose = record['prose'] or {}
            title = prose.get('title', route[1])
            description = prose.get('appearance', route[3])
        album.append(dict(stage=index, label=label, reached=reached, element=element if reached else '',
                          title=title, description=description, achievedAt=dates.get(index, 0)))

    counts = status['memories']['counts']
    values = dict(level=status['level'], care=sum(counts.get(k, 0) for k in ('feed', 'snack', 'play', 'sleep')),
                  train=counts.get('train', 0), walk=counts.get('walk', 0), stories=status['memories']['completed'])
    required = {r['key']: r for r in state['requirements']}
    requirements = [required.get(k, dict(key=k, current=v, target=0, complete=True)) for k, v in values.items()]
    return dict(stage=core['stage'], element=core['element'], ready=state['ready'], blocked=state['blocked'],
                requirements=requirements, choiceId=pending.get('id', ''), options=options, album=album)


def resolve_evolution(core, action, req, context):
    if type(req.get('stage')) is not int or req['stage'] != core['stage']:
        return core, dict(ok=False, msg='성장 단계가 바뀌었어요. 다시 확인해 주세요.')
    pet_id = art.pet_identity(core)
    pending = core.get('evolution', {}).get('pending')
    if action == 'prepare':
        outcome = transition(core, 'evolution_prepare', context,
                             arguments=[json.dumps(dict(pet_id=pet_id, stage=core['stage']))])
        if not outcome.result['ok']:
            return core, outcome.result
        core = outcome.state
        pending = core['evolution']['pending']
    # Pin the offered Korean text in the authoritative record. Future catalog edits must not
    # change an achieved album page. Existing personalized options keep their own prose.
    if pending and pending['phase'] == 'reserved' and not pending['prose']:
        basis = pending['basis']
        reason = f"함께한 활동 · 훈련 {basis.get('train', 0)}회, 산책 {basis.get('walk', 0)}회"
        options = [dict(route_id=k, title=evolution.ROUTES[k][1], appearance=evolution.ROUTES[k][3], reason=reason)
                   for k in pending['ids']]
        payload = dict(pet_id=pet_id, choice_id=pending['id'], options=options, language='ko',
                       memory=core['evolution']['memory'], features=evolution.ROUTES['keep'][3])
        saved = transition(core, 'evolution_options', context, arguments=[json.dumps(payload, ensure_ascii=False)])
        if not saved.result['ok']:
            return core, saved.result
        core = saved.state
    if action == 'prepare':
        return core, outcome.result
    payload = dict(pet_id=pet_id, choice_id=req.get('choiceId'), route_id=req.get('routeId'))
    outcome = transition(core, 'evolve', context, arguments=[json.dumps(payload)])
    return outcome.state, outcome.result


STORIES = {
    'trail': ('등산로', '발자국이 이어지는 산길'), 'garden': ('정원', '꽃들 사이로 난 산책길'),
    'shelter': ('쉼터', '잠시 쉬어 갈 수 있는 오두막'), 'river': ('강가', '잔물결이 흐르는 강가'),
    'workshop': ('공방', '도구가 놓인 작은 작업대'), 'market': ('시장', '상점들이 늘어선 거리'),
}
ITEM_NAMES = {
    'ember-horns': '잿불 뿔 장식', 'sealstone-pendant': '봉인석 펜던트', 'drifting-embers': '떠도는 잿불', 'blazing-cape': '타오르는 망토',
    'snowflake-scarf': '눈꽃 목도리', 'aurora-cape': '오로라 망토', 'snowfall': '흩날리는 눈송이', 'frost-crown': '서리 왕관',
    'moonflower-crown': '달빛 화관', 'dewdrop-necklace': '이슬방울 목걸이', 'butterfly-cape': '나비 망토', 'firefly-orbit': '반딧불 무리',
    'pearl-pendant': '진주 조개 펜던트', 'tide-cape': '물결 망토', 'bubble-orbit': '심해 물방울', 'coral-tiara': '산호 진주 왕관',
    'gear-goggles': '태엽 고글', 'clockwork-locket': '회중시계 목걸이', 'brass-cape': '황동 톱니 망토', 'gear-orbit': '작은 태엽 무리',
}


def walk_view(core, status):
    wild, treasure, story = status['encounter'], status['walk_choice'], status['journey']
    if wild:
        token = wild.get('choice_id')
        if not token:
            # Old encounters did not carry an ID. Their immutable start snapshot also works across restarts.
            seed = json.dumps([art.pet_identity(core), wild, status['memories']['counts'].get('walk', 0)], sort_keys=True)
            token = hashlib.sha256(seed.encode()).hexdigest()[:32]
        return dict(kind='wild', choiceId=token, title=wild['species'],
                    description=f"{wild['element']} 속성 · 레벨 {wild['level']}")
    if treasure:
        return dict(kind='treasure', choiceId=treasure['choice_id'], title='길에서 발견한 경험치',
                    description=f"경험치 {treasure['reward']}을 챙기거나 자리에 두고 갈 수 있어요.")
    if story and story['state'] == 'pending':
        title, place = STORIES[story['arc']]
        return dict(kind='story', choiceId=story['choice_id'], title=f"{title} 이야기 · {story['chapter'] + 1}/3",
                    description=f'{place}에 도착했어요. 먼저 살펴보거나 함께 시간을 보낼 수 있어요.')
    return dict(kind='none', choiceId='', title='', description='')


def run_view(run):
    if not run:
        return dict(id='')
    # Pre-stage saves can contain all rooms from one run. Show their actual final room.
    room = (run.get('rooms') or [{}])[-1]
    combat = room.get('combat', run)
    item = run.get('item_awarded') or ''
    key = run['dungeon_id']
    turns = [dict(round=f.get('round', i + 1), hp=f['hp_me'], enemyHp=f['hp_enemy'], damage=f.get('damage_me', 0),
                  enemyDamage=f.get('damage_enemy', 0), dodged=f.get('dodged_me', False),
                  enemyDodged=f.get('dodged_enemy', False)) for i, f in enumerate(combat.get('turns', [])[:20])]
    return dict(id=run['id'], dungeonId=key, outcome=run['outcome'], complete=run.get('complete', run['outcome']=='win'),
                roomKind=room.get('kind', 'boss'), enemy=room.get('enemy') or '', choice=run.get('choice', ''),
                roomIndex=room.get('index', 0), roomCount=run.get('room_count', 1), coins=run['coins_awarded'],
                itemId=item, itemName=ITEM_NAMES.get(item, ''), itemRarity=('희귀' if item == collectibles.REWARDS[key][-1] else '일반') if item else '',
                bossElement=run['boss_element'], trapDamage=run.get('trap_damage', 0),
                startHp=room.get('start_hp', combat['max_hp_me']), hp=combat['hp_me'], enemyHp=combat['hp_enemy'],
                maxHp=combat['max_hp_me'], maxEnemyHp=combat['max_hp_enemy'], turns=turns)


def view(core, context, status=None):
    status = status if status is not None else saved_status(core, context)
    result = evolution_view(core, status, context)
    state = status['dungeons']
    discovered = {d['id']: d for d in state['entries']}
    raw = core.get('dungeons', {})
    cleared = raw.get('cleared', []) if raw.get('date') == state['date'] else []
    entries = []
    for key in dungeons.CATALOG:
        entry = discovered.get(key, {})
        entries.append(dict(id=key, discovered=bool(entry), cleared=key in cleared, expiresAt=entry.get('expires_at', 0),
                            roomCount=entry.get('room_count', 0), bossElement=entry.get('boss_element', '')))
    ex = state['expedition']
    expedition = dict(id='')
    if ex:
        expedition = dict(id=ex['id'], dungeonId=ex['dungeon_id'], choiceId=ex['choice_id'], phase=ex['phase'],
                          eventName=ex['event'], roomIndex=ex['index'], roomCount=ex['room_count'],
                          hp=ex['hp'], maxHp=ex['max_hp'], bossElement=dungeons.boss_element(ex['dungeon_id'], ex['boss_date']))
    result.update(coins=state['coins'], walk=walk_view(core, status), dungeons=entries,
                  expedition=expedition, lastRun=run_view(state['last_run']))
    return result


def resolve(core, req, context, status, lab):
    action, token, key = req['action'], req.get('choiceId') or '', req.get('dungeonId')
    if action in ('prepare', 'evolve'):
        return resolve_evolution(core, action, req, context)
    if action == 'debug-ready':
        if type(req.get('stage')) is not int or req['stage'] != core['stage'] or not status['evolution']['next_stage']:
            return core, dict(ok=False, msg='현재 단계에서 준비할 다음 진화가 없어요.')
        from buddy_lab import make_ready
        return make_ready(core, status, context), dict(ok=True, msg='실험 공책에서 다음 진화 조건을 채웠어요.')
    if action in ('enter', 'debug-enter') and key not in dungeons.CATALOG:
        raise ValueError('던전 이름을 확인해 주세요.')
    ex = status['dungeons']['expedition']
    command, args = action, []
    walk = walk_view(core, status)
    if action in ('collect', 'leave', 'battle', 'flee'):
        kinds = ('story', 'treasure') if action in ('collect', 'leave') else ('wild',)
        if walk['kind'] not in kinds or not token or token != walk['choiceId']:
            return core, dict(ok=False, msg='이미 마친 산책 선택이에요.')
        if action in ('collect', 'leave'):
            command, args = 'walk_' + action, [token]
    elif action == 'walk':
        command = 'walk_begin'
    elif action in ('enter', 'debug-enter'):
        if action == 'debug-enter':
            from buddy_lab import unlock
            core = unlock(core, key, context, status)
        else:
            if (ex and (ex['dungeon_id'] != key or ex['phase'] != 'next' or ex['choice_id'] != token)
                    or not ex and token):
                return core, dict(ok=False, msg='던전 진행 상태가 바뀌었어요. 현재 방을 확인해 주세요.')
            if lab and ex:
                core = dict(core, walk_energy=dict(charges=status['walk_energy']['capacity'], updated_at=context.now))
        command = 'explore_' + key
    elif action in ('safe', 'risk'):
        if not ex or ex['phase'] != 'choice' or not token or token != ex['choice_id'] or (key and key != ex['dungeon_id']):
            return core, dict(ok=False, msg='이미 마친 던전 선택이에요.')
        command, args = 'dungeon_' + action, [token]

    outcome = transition(core, command, context, arguments=args)
    if outcome.result['ok'] and command == 'walk_begin' and outcome.state.get('_wild'):
        outcome.state['_wild']['choice_id'] = context.new_id()
    return outcome.state, outcome.result


def message(result, action):
    code = result.get('code')
    translated = {'walk_choice_pending':'먼저 진행 중인 산책 선택을 마쳐 주세요.', 'dungeon_locked':'먼저 산책에서 던전을 발견해 주세요.',
                  'walk_recharging':'산책 에너지가 충전 중이에요.', 'dungeon_cleared':'오늘 이미 탐험을 마친 던전이에요.',
                  'encounter_pending':'먼저 야생 친구와의 만남을 마쳐 주세요.', 'dungeon_pending':'진행 중인 던전을 먼저 마쳐 주세요.'}
    if not result['ok']:
        return translated.get(code, result['msg'])
    if action == 'walk' and result.get('dungeon_discovered'):
        return result['msg'] + ' 던전으로 가는 입구도 발견했어요!'
    if action in ('collect', 'leave') and 'journey_result' in result:
        story = result['journey_result']
        return (f"이야기를 마치고 코인 {story['coins']}개를 받았어요." if story['chapter'] == 2 else '함께한 선택을 기억에 담았어요.')
    if action in ('collect', 'leave'):
        xp = result['xp_result']['gained']
        return f'경험치 {xp}을 얻었어요.' if xp else '가던 길을 이어갔어요.'
    if action in ('enter', 'debug-enter'):
        return '방에 들어왔어요. 지나갈 길을 골라 주세요.'
    if action in ('safe', 'risk'):
        return '탐험 결과를 공책에 기록했어요.'
    return result['msg']


ACTIONS = {'prepare', 'evolve', 'train', 'walk', 'collect', 'leave', 'battle', 'flee',
           'enter', 'safe', 'risk', 'debug-ready', 'debug-enter'}


def interact(db, req, current_core, context, lab):
    action = req.get('action')
    if not isinstance(action, str) or action != 'status' and action not in ACTIONS:
        raise ValueError('지원하지 않는 모험 행동이에요.')
    if any(req.get(k) is not None and (not isinstance(req[k], str) or len(req[k]) > 64)
           for k in ('choiceId', 'routeId', 'dungeonId')):
        raise ValueError('선택한 모험 정보를 확인해 주세요.')
    if type(req.get('stage', 0)) is not int or req.get('stage', 0) not in range(5):
        raise ValueError('성장 단계를 확인해 주세요.')
    db.execute('BEGIN' if action == 'status' else 'BEGIN IMMEDIATE')
    core = current_core()
    draft_id = req['draftId']
    status = saved_status(core, context)
    accepted, line = True, ''
    if action != 'status':
        rid = req.get('requestId')
        if not isinstance(rid, str) or not re.fullmatch(r'[A-Za-z0-9:_-]{1,100}', rid):
            raise ValueError('모험 요청 번호를 확인해 주세요.')
        db.execute('''CREATE TABLE IF NOT EXISTS adventure_receipts(
            draft_id TEXT NOT NULL REFERENCES drawings(id) ON DELETE CASCADE, request_id TEXT NOT NULL,
            arguments TEXT NOT NULL, accepted INTEGER NOT NULL, line TEXT NOT NULL,
            PRIMARY KEY(draft_id,request_id))''')
        args = json.dumps([action, req.get('choiceId') or '', req.get('routeId') or '', req.get('dungeonId') or '', req.get('stage', 0)])
        key = (draft_id, rid)
        prior = db.execute('SELECT * FROM adventure_receipts WHERE draft_id=? AND request_id=?', key).fetchone()
        if prior:
            if args != prior['arguments']:
                raise ValueError('이미 다른 내용으로 사용한 요청 번호예요.')
            accepted, line = bool(prior['accepted']), prior['line']
        else:
            candidate, result = resolve(core, req, context, status, lab)
            if result.get('code') == 'invalid_state':
                raise ValueError(result['msg'])
            accepted, line = result['ok'], message(result, action)
            if accepted and candidate != core:
                core = candidate
                status = saved_status(core, context)
                db.execute('UPDATE companion SET core=? WHERE slot=1', (json.dumps(core, ensure_ascii=False, allow_nan=False),))
            db.execute('INSERT INTO adventure_receipts VALUES(?,?,?,?,?)', (*key, args, int(accepted), line))
    result = dict(ok=True, error='', accepted=accepted, line=line, adventure=view(core, context, status),
                  care=buddy_care.view(db, core, draft_id, context, status))
    db.commit()
    return result
