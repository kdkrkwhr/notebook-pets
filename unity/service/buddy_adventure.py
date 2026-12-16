"""Small Unity projections over the shared engine and transactional action receipts."""
import hashlib
import json
import atelier_life
import re

import art
import buddy_care
import buddy_collection
import buddy_routines
from buddy_locale import language, text
import collectibles
import dungeons
import engine
import evolution
import memories
import village_affinity as village
import copy
from game_api import transition, wardrobe_transition, dungeon_field_transition
from ports import execution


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
        title, description = route_text(key, prose)
        options.append(dict(id=key, element=entry['element'], title=title, description=description))

    records = {r['stage']: r for r in state['records']}
    dates = {r.get('stage', 1): r['at'] or 0 for r in memories.view(core) if r['kind'] in ('met', 'evolved')}
    album = []
    original_element = state['records'][0]['from_element'] if records else core['element']
    element = original_element
    for stage in context.rules['stages']:
        index, label = stage['stage'], text(stage['label'])
        record = records.get(index)
        reached = index <= core['stage']
        title = label if reached else ''
        description = text('공책에서 처음 만난 모습이에요.') if index == 1 else ''
        if record:
            element = record['element']
            title, description = route_text(record['route_id'], record['prose'] or {})
        album.append(dict(stage=index, label=label, reached=reached, element=element if reached else '',
                          title=title, description=description, achievedAt=dates.get(index, 0)))

    counts = status['memories']['counts']
    values = dict(level=status['level'], care=sum(counts.get(k, 0) for k in ('feed', 'snack', 'play', 'sleep')),
                  train=counts.get('train', 0), walk=counts.get('walk', 0), stories=status['memories']['completed'])
    required = {r['key']: r for r in state['requirements']}
    requirements = [required.get(k, dict(key=k, current=v, target=0, complete=True)) for k, v in values.items()]
    return dict(stage=core['stage'], element=core['element'], ready=state['ready'], blocked=state['blocked'],
                requirements=requirements, choiceId=pending.get('id', ''), options=options, album=album)


def route_text(key, prose):
    en_title, ko_title, en_description, ko_description = evolution.ROUTES[key]
    title = prose.get('title', ko_title)
    description = prose.get('appearance', ko_description)
    # Only the built-in routes have translated counterparts. Keep personalized prose verbatim.
    if language() == 'en' and (title, description) == (ko_title, ko_description):
        return en_title, en_description
    return title, description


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
                   for k in pending['ids'][:3]]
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


def walk_view(core, status, context):
    wild, treasure, story = status['encounter'], status['walk_choice'], status['journey']
    if wild:
        token = wild.get('choice_id')
        if not token:
            # Old encounters did not carry an ID. Their immutable start snapshot also works across restarts.
            seed = json.dumps([art.pet_identity(core), wild, status['memories']['counts'].get('walk', 0)], sort_keys=True)
            token = hashlib.sha256(seed.encode()).hexdigest()[:32]
        description = (f"{text(wild['element'])} · Level {wild['level']}" if language() == 'en'
                       else f"{wild['element']} 속성 · 레벨 {wild['level']}")
        with execution(context):
            outgoing = engine.type_mult(core['element'], wild['element_key'])
            incoming = engine.type_mult(wild['element_key'], core['element'])
        return dict(kind='wild', choiceId=token, title=text(wild['species']), description=description,
                    species=wild['species_key'], element=wild['element_key'], level=wild['level'],
                    attackMultiplier=outgoing, enemyMultiplier=incoming)
    if treasure:
        description = (f"Collect {treasure['reward']} XP or leave it here." if language() == 'en'
                       else f"경험치 {treasure['reward']}을 챙기거나 자리에 두고 갈 수 있어요.")
        return dict(kind='treasure', choiceId=treasure['choice_id'], title=text('길에서 발견한 경험치'), description=description)
    if story and story['state'] == 'pending':
        return dict(kind='story', **buddy_routines.story_view(story))
    return dict(kind='none', choiceId='', title='', description='')


def combat_turns(combat):
    return [dict(round=f.get('round', i + 1), hp=f['hp_me'], enemyHp=f['hp_enemy'], damage=f.get('damage_me', 0),
                 enemyDamage=f.get('damage_enemy', 0), dodged=f.get('dodged_me', False),
                 enemyDodged=f.get('dodged_enemy', False)) for i, f in enumerate(combat.get('turns', [])[:20])]


def run_view(run):
    if not run:
        return dict(id='')
    # Pre-stage saves can contain all rooms from one run. Show their actual final room.
    room = (run.get('rooms') or [{}])[-1]
    combat = room.get('combat', run)
    item = run.get('item_awarded') or ''
    key = run['dungeon_id']
    return dict(id=run['id'], dungeonId=key, outcome=run['outcome'], complete=run.get('complete', run['outcome']=='win'),
                roomKind=room.get('kind', 'boss'), enemy=room.get('enemy') or '', choice=run.get('choice', ''),
                roomIndex=room.get('index', 0), roomCount=run.get('room_count', 1), coins=run['coins_awarded'],
                feedDelta=run.get('feed_delta', 0), rareFeed=run.get('rare_feed', 0), itemId=item, itemName=next((i['name'] for i in buddy_collection.catalog(language())['items'] if i['id'] == item), ''),
                itemIsRare=item == collectibles.REWARDS[key][-1],
                itemRarity=text('희귀' if item == collectibles.REWARDS[key][-1] else '일반') if item else '',
                bossElement=run['boss_element'], trapDamage=run.get('trap_damage', 0),
                startHp=room.get('start_hp', combat['max_hp_me']), hp=combat['hp_me'], enemyHp=combat['hp_enemy'],
                maxHp=combat['max_hp_me'], maxEnemyHp=combat['max_hp_enemy'], turns=combat_turns(combat))


def room_offer(ex):
    """Localize a saved encounter without drawing another event or changing its effects."""
    key, event = ex['dungeon_id'], ex['event']
    if key == 'abandonedlab' and event == 'thorns':
        return ('잠긴 표본함', 'Sealed Sample Case',
                '절반의 확률로 2코인과 사료 1개를 찾아요. 실패하면 방전으로 최대 체력의 15%를 잃어요.',
                'A 50% chance of 2 coins and 1 feed. Otherwise a discharge costs 15% of max HP.')
    offer = dungeons.ROOM_EVENTS.get(event, ('', '', '', ''))
    if key == 'abandonedlab' and event == 'altar':
        return ('비상 전원', 'Backup Power', *offer[2:])
    if key == 'dragonnest' and event == 'trial':
        return ('고룡의 시험', 'Ancient Dragon’s Trial', *offer[2:])
    return offer


def view(core, context, status, recipe):
    result = evolution_view(core, status, context)
    state = status['dungeons']
    discovered = {d['id']: d for d in state['entries']}
    raw = core.get('dungeons', {})
    cleared = raw.get('cleared', []) if raw.get('date') == state['date'] else []
    entries = []
    for key, region in dungeons.CATALOG.items():
        entry = discovered.get(key, {})
        entries.append(dict(id=key, discovered=bool(entry), cleared=key in cleared, expiresAt=entry.get('expires_at', 0),
                            nextRewardId=collectibles.next_reward(core, key) or '',
                            roomCount=entry.get('room_count', len(region.get('route', ()))),
                            bossElement=entry.get('boss_element', '')))
    ex = state['expedition']
    expedition = dict(id='')
    if ex:
        details = room_offer(ex)
        lang = int(language() == 'en')
        expedition = dict(eventTitle=details[lang], eventDetail=details[lang+2], id=ex['id'], dungeonId=ex['dungeon_id'], choiceId=ex['choice_id'], phase=ex['phase'],
                          eventName=ex['event'], roomIndex=ex['index'], roomCount=ex['room_count'],
                          hp=ex['hp'], maxHp=ex['max_hp'], bossElement=dungeons.boss_element(ex['dungeon_id'], ex['boss_date']))
        if 'field' in ex:
            expedition['field'] = {k:v for k, v in ex['field'].items() if k != 'history'}
    result['residents'] = village.residents_view(core, language())
    result['aptitudes'] = [dict(id=trait, points=village.aptitude(core, trait), target=village.ROUTE_POINTS,
                               path=route_text(route, {})[0]) for trait, route in village.TRAIT_ROUTES.items()]
    result.update(**buddy_routines.view(core, status, context.rules),
                  coins=state['coins'], wardrobe=buddy_collection.wardrobe(core, recipe, context.rules),
                  walk=walk_view(core, status, context), lastWild=core.get('unity_last_wild'), dungeons=entries,
                  expedition=expedition, lastRun=run_view(state['last_run']))
    return result


def resolve(core, req, context, status, lab, recipe):
    action, token, key = req['action'], req.get('choiceId') or '', req.get('dungeonId')
    if action == 'visit':
        npc = req.get('resident')
        if not isinstance(npc, str) or npc not in village.RESIDENTS:
            raise ValueError('Unknown resident')
        candidate = copy.deepcopy(core)
        village.visit(candidate, npc, status['quest']['date'])
        return candidate, dict(ok=True, msg='')
    if action in ('equip', 'unequip', 'buy'):
        outcome = wardrobe_transition(core, action, req.get('itemId'), context,
                                      entries=buddy_collection.catalog()['items'],
                                      available_slots=buddy_collection.available_slots(recipe, core['species']))
        if action == 'buy' and outcome.result['ok']:
            village.earn(outcome.state, 'luna', 2)
        return outcome.state, outcome.result
    if action in ('attendance', 'claimquest') and req.get('day') != status['quest']['date']:
        return core, dict(ok=False, msg='게임 날짜가 바뀌었어요. 오늘 일과를 다시 확인해 주세요.')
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
    walk = walk_view(core, status, context)
    if action in ('collect', 'leave', 'battle', 'flee', 'greet'):
        kinds = ('story', 'treasure') if action in ('collect', 'leave') else ('wild',)
        if walk['kind'] not in kinds or not token or token != walk['choiceId']:
            return core, dict(ok=False, msg='이미 마친 산책 선택이에요.')
        if action in ('collect', 'leave'):
            command, args = 'walk_' + action, [token]
        elif action == 'greet':
            command = 'flee'  # A friendly send-off resolves the same non-combat choice.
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

    if action in FIELD_ACTIONS:
        outcome = dungeon_field_transition(core, action, token, key, req.get('fieldTick', 0),
                                           req.get('fieldTrace') or '', context)
    else:
        outcome = transition(core, command, context, arguments=args)
    if outcome.result['ok'] and action == 'claimquest':
        for npc in village.RESIDENTS:
            village.earn(outcome.state, npc, 1)
    if outcome.result.get('dungeon_run', {}).get('complete'):
        village.earn(outcome.state, 'bram', 2)
    if outcome.result['ok'] and action in ('battle', 'flee', 'greet'):
        result = outcome.result
        loot = result.get('loot', {})
        outcome.state['unity_last_wild'] = dict(
            choiceId=token, outcome=result.get('outcome', action), xp=result.get('xp_result', {}).get('gained', 0),
            food=loot.get('normal_feed', 0), rareFood=loot.get('rare_feed', 0), maxHp=result.get('max_hp_me', 0),
            maxEnemyHp=result.get('max_hp_enemy', 0), turns=combat_turns(result))
    if outcome.result['ok'] and command == 'walk_begin' and outcome.state.get('_wild'):
        outcome.state['_wild']['choice_id'] = context.new_id()
    if (outcome.result['ok'] and command == 'walk_begin' and status['journey']
            and status['journey']['state'] == 'done' and outcome.state.get('journey', {}).get('current') != status['journey']):
        # Retain the last resolved chapter while a newer choice is pending, including old saves.
        outcome.state['unity_last_story'] = status['journey']
    return outcome.state, outcome.result


def message(result, action):
    code = result.get('code')
    translated = {'walk_choice_pending':'먼저 진행 중인 산책 선택을 마쳐 주세요.', 'dungeon_locked':'먼저 산책에서 던전을 발견해 주세요.',
                  'walk_recharging':'산책 에너지가 충전 중이에요.', 'dungeon_cleared':'오늘 이미 탐험을 마친 던전이에요.',
                  'encounter_pending':'먼저 야생 친구와의 만남을 마쳐 주세요.', 'dungeon_pending':'진행 중인 던전을 먼저 마쳐 주세요.'}
    if not result['ok']:
        if code == 'field_input':
            return '던전 조작 기록을 확인할 수 없어요. 저장된 지점에서 다시 시작해 주세요.'
        if code == 'dungeon_choice_stale':
            return '던전 진행 상태가 바뀌었어요. 현재 방을 확인해 주세요.'
        if language() == 'en' and code in ('event_feed', 'event_hp'):
            return 'You need one regular feed.' if code == 'event_feed' else 'You need more HP to make the offering.'
        return translated.get(code, result['msg'])
    if action == 'walk' and result.get('dungeon_discovered'):
        return result['msg'] + ' 던전으로 가는 입구도 발견했어요!'
    if action in ('collect', 'leave') and 'journey_result' in result:
        story = buddy_routines.story_view(result['journey_result'], 'ko')
        return f"{story['chosenLabel']} · 경험치 +{story['xp']} · 친밀도 +{story['bond']} · 코인 +{story['coins']}"
    if action in ('attendance', 'claimquest'):
        loot = result['loot']
        amounts = [f"경험치 +{result['xp_result']['gained']}"]
        for key, name in [('normal_feed','일반 사료'), ('rare_feed','맛있는 사료'), ('coins','코인')]:
            if loot.get(key):
                amounts.append(f'{name} +{loot[key]}')
        return ' · '.join(amounts)
    if action in ('collect', 'leave'):
        xp = result['xp_result']['gained']
        return f'경험치 {xp}을 얻었어요.' if xp else '가던 길을 이어갔어요.'
    if action in ('enter', 'debug-enter'):
        return '방에 들어왔어요. 지나갈 길을 골라 주세요.'
    if action in FIELD_ACTIONS:
        return '탐험 결과를 공책에 기록했어요.' if 'dungeon_run' in result else ''
    if action in ('safe', 'risk'):
        return '탐험 결과를 공책에 기록했어요.'
    return result['msg']


FIELD_ACTIONS = {'field-safe', 'field-risk', 'field-step'}
ACTIONS = FIELD_ACTIONS | {'visit', 'attendance', 'claimquest', 'equip', 'unequip', 'buy', 'prepare', 'evolve', 'train', 'walk', 'collect', 'leave', 'battle', 'flee', 'greet',
           'enter', 'safe', 'risk', 'debug-ready', 'debug-enter'}


def interact(db, req, current_core, context, lab):
    action = req.get('action')
    if not isinstance(action, str) or action != 'status' and action not in ACTIONS:
        raise ValueError('지원하지 않는 모험 행동이에요.')
    if any(req.get(k) is not None and (not isinstance(req[k], str) or len(req[k]) > 64)
           for k in ('choiceId', 'routeId', 'dungeonId', 'itemId', 'day')):
        raise ValueError('선택한 모험 정보를 확인해 주세요.')
    if type(req.get('stage', 0)) is not int or req.get('stage', 0) not in range(5):
        raise ValueError('성장 단계를 확인해 주세요.')
    db.execute('BEGIN' if action == 'status' else 'BEGIN IMMEDIATE')
    core = current_core()
    draft_id = req['draftId']
    recipe = buddy_collection.recipe_for(db, draft_id)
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
        arguments = [action, req.get('choiceId') or '', req.get('routeId') or '', req.get('dungeonId') or '', req.get('stage', 0)]
        if action in ('equip', 'unequip', 'buy'):
            arguments.append(req.get('itemId'))
        if action in ('attendance', 'claimquest'):
            arguments.append(req.get('day'))
        if action == 'visit':
            arguments.append(req.get('resident'))
        if action in FIELD_ACTIONS:
            trace, tick = req.get('fieldTrace', ''), req.get('fieldTick', 0)
            if not isinstance(trace, str) or not trace.isascii() or len(trace) > 9600 or type(tick) is not int:
                raise ValueError('선택한 모험 정보를 확인해 주세요.')
            # Bound ledger growth. Reusing a receipt with different input is still a conflict.
            arguments.extend([tick, hashlib.sha256(trace.encode('ascii')).hexdigest()])
        args = json.dumps(arguments)
        key = (draft_id, rid)
        prior = db.execute('SELECT * FROM adventure_receipts WHERE draft_id=? AND request_id=?', key).fetchone()
        if prior:
            if args != prior['arguments']:
                raise ValueError('이미 다른 내용으로 사용한 요청 번호예요.')
            accepted, line = bool(prior['accepted']), prior['line']
        else:
            candidate, result = resolve(core, req, context, status, lab, recipe)
            if result.get('code') == 'invalid_state':
                raise ValueError(result['msg'])
            accepted, line = result['ok'], message(result, action)
            # The old player may already have granted today's friendship without a journal.
            if accepted and action == 'visit':
                day = atelier_life.page(atelier_life.state(core), atelier_life.date_key(context.now)) or {}
                event = 'visit_' + req['resident']
                if event not in day.get('events', {}):
                    atelier_life.record(candidate, context.now, event)
            if accepted and candidate != core:
                core = candidate
                event = {'walk': 'walk', 'enter': 'dungeon', 'train': 'train', 'evolve': 'evolve',
                         'claimquest': 'quest', 'buy': 'buy'}.get(action)
                if event:
                    atelier_life.record(core, context.now, event)
                status = saved_status(core, context)
                db.execute('UPDATE companion SET core=? WHERE slot=1', (json.dumps(core, ensure_ascii=False, allow_nan=False),))
            db.execute('INSERT INTO adventure_receipts VALUES(?,?,?,?,?)', (*key, args, int(accepted), line))
    result = dict(ok=True, error='', accepted=accepted, line=line, adventure=view(core, context, status, recipe),
                  care=buddy_care.view(db, core, draft_id, context, status))
    db.commit()
    return result
