#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Shared authoritative rules, with lazy compatibility entry points for the CLI.

Portable hosts use game_api.transition with explicit execution inputs. Importing
these rules performs no filesystem or environment access. execute/main retain
the existing local adapter contract; LLM narration never decides game rewards.
"""
import copy, json, math, re
from contextvars import ContextVar
from datetime import date, datetime, timedelta
from domain import KST, GameError, validate_user_id
from ports import ContextMapping, current, random, time, uuid
import art
import dungeons
import village_affinity
import collectibles
import equipment
import journeys
import personality
import home
import evolution
import memories

G = ContextMapping('rules')
_pending_save = ContextVar('pending_save', default=None)

def __getattr__(name):
    if name in {'BASE','DATA_ROOT','STATE_DIR','ACCESS','ADMIN_IDS','MISSING','read_json','atomic_write_json','store_lock','game_clock'}:
        import local_runtime
        return getattr(local_runtime, name)
    raise AttributeError(name)

def game_date():
    bound = current()
    if bound:
        return datetime.fromtimestamp(bound[0].now, KST).date()
    from runtime import game_date as local_date
    return local_date()


def state_path(uid):
    from local_runtime import state_path as run
    return run(uid)

def load_state(uid):
    bound = current()
    if bound:
        if bound[1] is None:
            raise ValueError('A transition candidate is required')
        value = bound[1].read(uid)
        return None if value is None else migrate_state(value, uid)
    from local_runtime import read_state
    return read_state(uid)


def legacy_stage(level):
    return 1 if level <= 30 else 2 if level <= 50 else 3 if level <= 80 else 4

def migrate_state(source, uid):
    """Validate old rules first; preserve identity/XP/receipts and upgrade in memory.

    Reads never persist migration. The next successful mutation saves version 5
    atomically with the action; old engines reject that version instead of reverting it.
    """
    validate_state(source, uid)
    st = copy.deepcopy(source)
    if st['version'] < 5:
        if st['version'] == 2:
            st['sleep_bonus_dates'] = []
            st['daily'].pop('sleep_buff', None)
        # Keep already achieved stages and pin legacy identity before an element
        # can change. Upgrading a save must never silently evolve a companion.
        st['pet_id'] = art.pet_identity(st)
        st['version'] = 5
    st.setdefault('last_decay_date', None)
    validate_state(st, uid)
    return st


def save_state(st):
    validate_state(st, st.get("user_id"))
    memories.retain(st)
    pending = _pending_save.get()
    if pending is not None:
        pending.append(st)
        return
    bound = current()
    if bound:
        if bound[1] is None:
            raise ValueError('A transition candidate is required')
        bound[1].write(st)
    else:
        from local_runtime import write_state
        write_state(st)

def today(): return game_date().isoformat()


def validate_state(st, uid):
    """Reject incompatible/corrupt saves without overwriting them."""
    validate_user_id(uid)
    def require(condition):
        if not condition:
            raise ValueError("Invalid save field")
    try:
        require(isinstance(st, dict) and st["user_id"] == uid)
        dungeons.validate(st)
        village_affinity.validate(st)
        collectibles.validate(st)
        equipment.validate(st)
        journeys.validate(st)
        personality.validate(st)
        home.validate(st)
        evolution.validate(st)
        memories.validate(st)
        require(type(st["version"]) is int and st["version"] in (2, 3, 4, 5))
        require(isinstance(st["name"], str))
        if "pet_id" in st:
            art.pet_identity(st)
        require(st["species"] in G["species"] and st["element"] in G["elements"])
        for key in ("level", "stage", "xp", "satiety", "intimacy"):
            require(type(st[key]) is int)
        require(1 <= st["level"] <= G["max_level"])
        require(1 <= st['stage'] <= stage_of(st['level'])[0] if st['version']==5 else st['stage'] == (stage_of(st['level'])[0] if st['version']==4 else legacy_stage(st['level'])))
        require(st["xp"] >= 0 and 0 <= st["satiety"] <= 100 and 0 <= st["intimacy"] <= 100)
        for key in ("daily", "inventory", "record", "cooldowns", "stats"):
            require(isinstance(st[key], dict))
        bonuses = st.get("training_bonus", {})
        require(isinstance(bonuses, dict))
        for key, value in bonuses.items():
            require(key in ("hp", "atk", "def") and type(value) is int and value >= 0)
        receipts = st.get("processed_requests", {})
        require(isinstance(receipts, dict))
        for key, receipt in receipts.items():
            require(isinstance(key, str) and re.fullmatch(r"[A-Za-z0-9:_-]{1,128}", key) is not None)
            require(isinstance(receipt, dict) and isinstance(receipt["command"], str))
            require(isinstance(receipt["arguments"], list) and all(isinstance(v, str) for v in receipt["arguments"]))
            require(isinstance(receipt["result"], dict) and type(receipt["result"]["ok"]) is bool)
        date.fromisoformat(st["daily"]["date"])
        for key, value in st["daily"].items():
            if key not in ("date", "sleep_buff"):
                require(type(value) is int and value >= 0)
        require(st["daily"].get("quest_claimed", 0) in (0, 1))
        if st.get('_walk_choice') is not None:
            choice = st['_walk_choice']
            require(isinstance(choice, dict) and set(choice) == {'choice_id', 'reward'})
            require(isinstance(choice['choice_id'], str) and re.fullmatch(r'[a-f0-9]{32}', choice['choice_id']) is not None)
            require(type(choice['reward']) is int and choice['reward'] in G['commands']['walk']['xp_rewards'])
            require(st.get('_wild') is None)
        if "walk_energy" in st:
            energy = st["walk_energy"]
            require(isinstance(energy, dict))
            require(type(energy["charges"]) is int and 0 <= energy["charges"] <= G["commands"]["walk"]["capacity"])
            require(type(energy["updated_at"]) in (int, float) and math.isfinite(energy["updated_at"]) and energy["updated_at"] >= 0)
        for value in st["cooldowns"].values():
            require(type(value) in (int, float) and math.isfinite(value) and value >= 0)
        for key in ("normal_feed", "rare_feed"):
            require(type(st["inventory"][key]) is int and st["inventory"][key] >= 0)
        for key in ("win", "lose"):
            require(type(st["record"][key]) is int and st["record"][key] >= 0)
        require(type(st["record"].get("draw", 0)) is int and st["record"].get("draw", 0) >= 0)
        require(isinstance(st["history"], list) and all(isinstance(h, dict) for h in st["history"]))
        require(st["evolution_branch"] in (None, "light", "dark"))
        wild = st.get("_wild")
        if wild is not None:
            require(isinstance(wild, dict))
            require(wild["species_key"] in G["species"] and wild["element_key"] in G["elements"])
            require(type(wild["level"]) is int and wild["level"] > 0)
            require(isinstance(wild["species"], str) and isinstance(wild["element"], str))
        if st.get("last_decay_date") is not None:
            date.fromisoformat(st["last_decay_date"])
        if st["version"] >= 3:
            require(isinstance(st["sleep_bonus_dates"], list))
            for value in st["sleep_bonus_dates"]:
                date.fromisoformat(value)
    except (KeyError, TypeError, ValueError, OverflowError) as exc:
        raise GameError("invalid_state", "세이브 형식이 올바르지 않습니다. 원본을 보존하고 관리자에게 문의해 주세요.") from exc

def fresh_daily(st):
    if st["daily"]["date"] != today():
        st["daily"] = {"date": today(), "train": 0, "battle": 0, "snack": 0,
                       "walk": 0, "attendance": 0, "sleep": 0}
    st["daily"].pop("sleep_buff", None)
    st["sleep_bonus_dates"] = [d for d in st.get("sleep_bonus_dates", []) if d >= today()]

def xp_needed(lv):
    # Growth milestones and XP costs are deliberately independent.
    return next(band['xp'] for band in reversed(G['xp_level_bands']) if lv >= band['min_lv'])


def stage_of(lv):
    for st in G["stages"]:
        if st["min_lv"] <= lv <= st["max_lv"]: return st["stage"], st["label"]
    return 4, "완전체"

def type_mult(atk_el, def_el):
    c = G["type_chart"].get(atk_el, {})
    if def_el in c.get("strong_vs", []): return 1.5
    if def_el in c.get("weak_vs", []):   return 0.67
    return 1.0

def berserk(st):
    """괴수족 폭주: 친밀도가 종족 임계 미만이면 공격↑·편차↑(제어 어려움). game_data 기반."""
    sp = G["species"][st["species"]]
    return "berserk_below" in sp and st["intimacy"] < sp["berserk_below"]

# ponytail: 칭호 규칙은 코드 내 표. 기획팀이 자주 바꾸면 game_data로 이동.
def titles(st):
    """전적·레벨·진화·친밀도에서 파생되는 칭호 목록 (순수 함수)."""
    got = []
    w = st["record"]["win"]
    if st["level"] >= G["max_level"] and st['stage']==4: got.append("완전체 마스터")
    if st["stage"] >= 4:
        got.append("나만의 완전체" if st.get('evolution',{}).get('records') else "빛의 성체" if st.get("evolution_branch") == "light" else "어둠의 성체")
    if w >= 50: got.append("전설의 조련사")
    elif w >= 10: got.append("백전노장")
    elif w >= 1: got.append("초보 트레이너")
    if st["intimacy"] >= 90: got.append("단짝")
    return got

def add_xp(st, amount):
    if type(amount) is not int or amount < 0:
        raise GameError("invalid_xp", "경험치 값이 올바르지 않습니다.")
    bonus = G["commands"]["sleep"]["buff_next_day_pct"] if today() in st.get("sleep_bonus_dates", []) else 0
    amount = amount * (100 + bonus) // 100
    if st["level"] >= G["max_level"]:
        st["xp"] = 0
        return {"gained": 0, "evolutions": [], "leveled_to": st["level"]}
    st["xp"] += amount
    evolutions = []
    while st["level"] < G["max_level"] and st["xp"] >= xp_needed(st["level"]):
        st["xp"] -= xp_needed(st["level"])
        st["level"] += 1
    if st["level"] == G["max_level"]:
        st["xp"] = 0
    result = {"gained": amount, "evolutions": evolutions, "leveled_to": st["level"]}
    if evolutions:
        result["image"] = art.describe(st)
    return result

def stat_total(st):
    g = G["species"][st["species"]]["growth"]
    base = 10 + st["level"] * 0.8
    return {k: round(base * v) + st.get("training_bonus", {}).get(k, 0) for k, v in g.items()}

def check_limit(st, key):
    lim = G["commands"].get(key, {}).get("daily_limit")
    if lim is not None and st["daily"].get(key, 0) >= lim:
        return False, f"오늘은 더 이상 못 해 ({lim}회 소진)"
    cd = G["commands"].get(key, {}).get("cooldown_min")
    if cd:
        last = st["cooldowns"].get(key, 0)
        remain = int(last + cd * 60 - time.time())
        if remain > 0:
            return False, f"쿨타임 {remain//60+1}분 남음"
    return True, ""

def mark(st, key):
    journeys.record(st, key)
    lim = G["commands"].get(key, {}).get("daily_limit")
    quest_actions = {item["command"] for item in G["daily_quest"]["requirements"]}
    if lim is not None or key in quest_actions:
        st["daily"][key] = st["daily"].get(key, 0) + 1
    cd = G["commands"].get(key, {}).get("cooldown_min")
    if cd: st["cooldowns"][key] = time.time()

def out(ok, msg, **extra):
    r = {"ok": ok, "msg": msg}; r.update(extra); return r

# ---------- 커맨드 ----------


def is_admin(uid):
    from local_runtime import is_admin as run
    return run(uid)

def load_access():
    from local_runtime import load_access as run
    return run()


def validate_access(a):
    """Validate stored access settings without reading or modifying a store."""
    if not isinstance(a, dict) or not isinstance(a.get("owner_id"), str) or not isinstance(a.get("owner_name"), str):
        raise GameError("invalid_access", "접근 설정이 올바르지 않습니다. 관리자에게 문의해 주세요.")
    if a["owner_id"]:
        try:
            validate_user_id(a["owner_id"])
        except GameError as exc:
            raise GameError("invalid_access", "접근 설정이 올바르지 않습니다. 관리자에게 문의해 주세요.") from exc
    return a

def save_access(a):
    from local_runtime import save_access as run
    return run(a)

def access_check(uid):
    from local_runtime import access_check as run
    return run(uid)

def cmd_set_owner(uid, target, name):
    from local_runtime import cmd_set_owner as run
    return run(uid, target, name)

def cmd_clear_owner(uid):
    from local_runtime import cmd_clear_owner as run
    return run(uid)

def cmd_reset(uid, target, name):
    from local_runtime import cmd_reset as run
    return run(uid, target, name)

def cmd_start(uid, name, replace=False):
    if not replace and load_state(uid): return out(False, "이미 키우는 몬스터가 있어. (!상태 로 확인)")
    sp = random.choice(list(G["species"].keys()))
    el = random.choice(list(G["elements"].keys()))
    st = {
        "version": 5, "user_id": uid, "name": name, "pet_id": uuid.uuid4().hex,
        "species": sp, "element": el, "stage": 1, "level": 1, "xp": 0,
        "stats": {}, "training_bonus": {}, "processed_requests": {}, "intimacy": 50, "satiety": 80,
        "record": {"win": 0, "lose": 0, "draw": 0},
        "cooldowns": {}, "daily": {"date": today(), "train": 0, "battle": 0, "snack": 0, "walk": 0, "attendance": 0, "sleep": 0},
        "sleep_bonus_dates": [], "last_decay_date": None,
        "inventory": {"normal_feed": 3, "rare_feed": 0},
        "evolution_branch": None,
        "history": [{"ts": time.time(), "event": "hatched"}],
        "_wild": None
    }
    save_state(st)
    s, l = stage_of(1)
    return out(True, f"{name} 탄생!", species=G["species"][sp]["name_kr"], element=G["elements"][el]["name_kr"],
               level=1, needs_image=True, image_key=art.describe(st)["key"], image=art.describe(st))

def cmd_status(st):
    t = stat_total(st)
    return out(True, "", name=st["name"], species=G["species"][st["species"]]["name_kr"],
               element=G["elements"][st["element"]]["name_kr"], stage_label=dict((s["stage"], s["label"]) for s in G["stages"])[st["stage"]],
               level=st["level"], xp=st["xp"], xp_next=xp_needed(st["level"]),
               stats=t, intimacy=st["intimacy"], satiety=st["satiety"], encounter=st.get("_wild"), image=art.describe(st),
               walk_choice=copy.deepcopy(st.get("_walk_choice")), record=st["record"], walk_energy={k: v for k, v in walk_energy(st).items() if k != "updated_at"}, quest=daily_quest(st), title=(titles(st)[0] if titles(st) else "새내기"),
               attended=bool(st['daily'].get('attendance')), personality=personality.view(st),
               memories=journeys.context(st), journey=copy.deepcopy(st.get("journey", {}).get("current")),
               dungeons=dungeons.view(st, today(), type_mult), collectibles=collectibles.view(st), collectible_discoveries=sorted(collectibles.discovered(st)), equipment=equipment.view(st), evolution=evolution.view(st),
               mood=("배고픔" if st["satiety"] < 30 else ("심심함" if st["intimacy"] < 40 else "평온")))

def cmd_personality(st, raw):
    result = personality.establish(st, raw)
    save_state(st)
    return out(True, 'Your companion has found their voice.', personality=result)


def cmd_equipment(st, command, raw):
    result=equipment.request(st,command,raw)
    save_state(st)
    return result

def cmd_evolution(st, command, raw):
    result=evolution.request(st,command,raw)
    save_state(st)
    return result

def cmd_home(st, command, arguments):
    if command == 'home':return out(True, '', home=home.view(st), home_candidates=home.candidates(st))
    result = home.request(st, command, arguments[0])
    save_state(st)
    return result

def cmd_titles(st):
    return out(True, "", titles=titles(st), record=st["record"])

def cmd_care(st, key):
    ok, why = check_limit(st, key)
    if not ok: return out(False, why)
    c = G["commands"][key]
    rare_used = False
    if key == "feed":
        if st["inventory"]["normal_feed"] <= 0: return out(False, "사료가 없어. 출석 보급이나 배틀 보상으로 모아.")
        st["inventory"]["normal_feed"] -= 1
        st["satiety"] = min(100, st["satiety"] + c["satiety"])
    elif key == "play":
        gain = round(c["intimacy"] * G["species"][st["species"]]["intimacy_rate"])
        st["intimacy"] = min(100, st["intimacy"] + gain)
        st["satiety"] = max(0, st["satiety"] - c["satiety_cost"])
    elif key == "pet":
        st["intimacy"] = min(100, st["intimacy"] + c["intimacy"])
    elif key == "snack":
        st["intimacy"] = min(100, st["intimacy"] + c["intimacy"])
        if st["inventory"].get("rare_feed", 0) > 0:  # 맛있는 사료: 있으면 자동 소비 → XP 부스트
            st["inventory"]["rare_feed"] -= 1
            rare_used = True
    elif key == "sleep":
        tomorrow = (date.fromisoformat(today()) + timedelta(days=1)).isoformat()
        st["sleep_bonus_dates"] = sorted(set(st.get("sleep_bonus_dates", []) + [tomorrow]))
    if st["satiety"] < 30 and c["xp"] > 0: c_xp = max(1, c["xp"] // 2)   # XP 없는 행동은 0 유지
    else: c_xp = c["xp"]
    if rare_used: c_xp += c.get("rare_xp_bonus", 0)
    mark(st, key); x = add_xp(st, c_xp)
    save_state(st)
    return out(True, f"{key} 완료", xp_result=x, evolution=x["evolutions"], used_rare_feed=rare_used)

def cmd_train(st):
    ok, why = check_limit(st, "train")
    if not ok: return out(False, why)
    if st["satiety"] < 20: return out(False, "너무 배고파서 훈련을 못 해. !밥줘 먼저.")
    st["satiety"] -= G["commands"]["train"]["satiety_cost"]
    t = stat_total(st)
    pick = random.choice(list(t.keys()))
    gain = G["commands"]["train"]["stat_gain"]
    bonuses = st.setdefault("training_bonus", {})
    bonuses[pick] = bonuses.get(pick, 0) + gain
    mark(st, "train"); x = add_xp(st, G["commands"]["train"]["xp"])
    save_state(st)
    return out(True, f"{pick} 훈련 완료", trained_stat=pick, stat_gain=gain, stats_after=stat_total(st), xp_result=x)

def walk_energy(st, now=None):
    """Project regeneration without writing on reads; full capacity never banks time."""
    now = time.time() if now is None else now
    rules = G["commands"]["walk"]
    capacity, interval = rules["capacity"], rules["recharge_seconds"]
    stored = st.get("walk_energy", {"charges": capacity, "updated_at": now})
    anchor = stored["updated_at"]
    elapsed = max(0, now - anchor)
    recovered = int(elapsed // interval)
    charges = min(capacity, stored["charges"] + recovered)
    anchor = now if charges == capacity else anchor + recovered * interval
    remaining = 0 if charges == capacity else max(1, math.ceil(anchor + interval - now))
    return {"charges": charges, "capacity": capacity, "updated_at": anchor,
            "recharge_seconds": interval, "next_in_seconds": remaining}


def cmd_walk(st, interactive=False):
    if st.get('_walk_choice') or journeys.pending(st):
        return out(False, 'Choose how to finish your walk first.', code='walk_choice_pending')
    if st.get("_wild") is not None:
        return out(False, "만난 몬스터가 기다리고 있어. 배틀·도망 중 하나를 먼저 선택해.",
                   code="encounter_pending", encounter=st["_wild"])
    energy = walk_energy(st)
    if not energy["charges"]:
        return out(False, "산책 횟수를 충전하고 있어요.", code="walk_recharging", walk_energy=energy)
    st["walk_energy"] = {"charges": energy["charges"] - 1, "updated_at": energy["updated_at"]}
    mark(st, "walk")
    rules = G["commands"]["walk"]
    roll = random.random()
    outcome = "encounter" if roll < rules["encounter_chance"] else ("xp" if roll < rules["encounter_chance"] + rules["xp_chance"] else "quiet")
    reward = random.choice(rules["xp_rewards"]) if outcome == "xp" else 0
    if interactive and outcome == 'xp':
        st['_walk_choice'] = {'choice_id': uuid.uuid4().hex, 'reward': reward}
    if interactive and outcome == 'quiet':
        journeys.begin(st)
    x = add_xp(st, 0 if interactive else reward)
    encounter = None
    if outcome == "encounter":
        wsp = random.choice(list(G["species"].keys())); wel = random.choice(list(G["elements"].keys()))
        wlv = min(G["max_level"], max(1, st["level"] + random.randint(-3, 3)))
        encounter = {"species": G["species"][wsp]["name_kr"], "element": G["elements"][wel]["name_kr"],
                     "species_key": wsp, "element_key": wel, "level": wlv}
        st["_wild"] = encounter
    # Hosts can only advertise entrances for which they have a playable scene and commands.
    discovered = dungeons.discover(st, today(), random, G.get('dungeon_regions', dungeons.BASE_REGIONS))
    save_state(st)
    messages = {"quiet": "별일 없이 느긋하게 산책했어요.", "xp": "산책 중 경험치를 발견했어요!", "encounter": "산책 중 몬스터를 만났어요!"}
    r = out(True, messages[outcome], walk_outcome=outcome, walk_energy=walk_energy(st), xp_result=x, encounter=bool(encounter), wild=encounter, dungeon_discovered=discovered)
    return r

def cmd_walk_choice(st, collect, token):
    current = st.get('journey', {}).get('current')
    if current and current['choice_id'] == token:
        if current['state'] == 'pending':
            journeys.resolve(st, token, 0 if collect else 1)
            current['xp'] = add_xp(st, G['journey_choice_xp'])['gained']
            save_state(st)
        return out(True, 'Your shared experience became a memory.', journey_result=copy.deepcopy(current))
    pending = st.get('_walk_choice')
    if not pending or token != pending['choice_id']:
        return out(False, 'This walk choice is no longer pending.', code='walk_choice_stale')
    reward = pending['reward'] if collect else 0
    st.pop('_walk_choice')
    journeys.record(st, 'collect' if collect else 'leave')
    result = add_xp(st, reward)
    save_state(st)
    return out(True, 'Walk choice complete.', xp_result=result)


def cmd_explore(st, key):
    if st.get('_walk_choice') or journeys.pending(st):
        return out(False, 'Finish the pending walk first.', code='walk_choice_pending')
    state = dungeons.daily(st, today())
    ex = state.get('expedition', {})
    if ex and ex['phase'] == 'choice':
        return out(True, 'Choose a route to continue.', dungeon_visit=copy.deepcopy(ex))
    if key in state['cleared']:
        return out(False, 'Already cleared.', code='dungeon_cleared')
    if key not in state['discovered']:
        return out(False, 'Discover this dungeon first.', code='dungeon_locked')
    if ex and ex['dungeon_id'] != key:
        return out(False, 'Finish your current expedition first.', code='dungeon_pending')
    if st.get('_wild') is not None:
        return out(False, 'Resolve the waiting encounter.', code='encounter_pending')
    energy = walk_energy(st)
    if not energy['charges']:
        return out(False, 'Walk energy is recharging.', code='walk_recharging')
    if not ex:
        bonus = dungeons.BONUS_PERCENT if st['species'] in dungeons.CATALOG[key]['species'] else 0
        maximum = stat_total(st)['hp']
        maximum += max(1, round(maximum * bonus / 100)) if bonus else 0
        boss_date = dungeons.discovery_day(state, key)
        ex = {'id':uuid.uuid4().hex, 'dungeon_id':key, 'boss_date':boss_date,
              'index':0, 'room_count':len(dungeons.room_plan(key,boss_date)),
              'hp':float(maximum), 'max_hp':maximum, 'bonus_percent':bonus}
    room = dungeons.room_plan(key, ex['boss_date'])[ex['index']]
    token = uuid.uuid4().hex
    event = dungeons.room_event(key, room, token)
    ex.update(phase='choice', choice_id=token, event=event)
    st['walk_energy'] = {'charges':energy['charges']-1, 'updated_at':energy['updated_at']}
    state['expedition'] = ex
    st['dungeons'] = state
    save_state(st)
    return out(True, 'Stage entered. Choose your route.', dungeon_visit=copy.deepcopy(ex))


def cmd_dungeon_choice(st, choice, token, *, direct=False):
    state = dungeons.daily(st, today())
    ex = state.get('expedition', {})
    if not ex or ex['phase'] != 'choice' or token != ex['choice_id'] or 'field' in ex:
        return out(False, 'This choice is no longer pending. Refresh.', code='dungeon_choice_stale')
    # An already paid stage remains resolvable after expiry. Further entry does not.
    key, index = ex['dungeon_id'], ex['index']
    room = dungeons.room_plan(key, ex['boss_date'])[index]
    fighter = copy.deepcopy(st)
    fighter['training_bonus'] = dict(st.get('training_bonus', {}))
    if ex['bonus_percent']:
        for stat, value in stat_total(st).items():
            fighter['training_bonus'][stat] = fighter['training_bonus'].get(stat, 0) + max(1, round(value * ex['bonus_percent'] / 100))
    # Keep expedition HP consistent even if care/training changed stats between stages.
    fighter['training_bonus']['hp'] = fighter['training_bonus'].get('hp',0) + ex['max_hp'] - stat_total(fighter)['hp']
    event = ex['event'] if choice == 'risk' else ''
    if event == 'provisions' and not st['inventory']['normal_feed']:
        return out(False, '일반 사료 1개가 필요해요.', code='event_feed')
    if event == 'altar' and ex['hp'] <= max(1, round(ex['max_hp']*.15, 2)):
        return out(False, '제단에 바칠 체력이 부족해요.', code='event_hp')
    trap_hit = event in ('fork', 'trap', 'thorns') and random.random() < .5
    damage = round(ex['max_hp']*.15, 2) if trap_hit or event == 'altar' else 0
    hp = max(min(1, ex['hp']), round(ex['hp']-damage,2))
    damage = round(ex['hp']-hp,2)
    route_coins = 2 if event in ('shrine', 'sanctuary') or (event in ('fork', 'trap', 'thorns') and not trap_hit) else 0
    feed_delta = 0
    if event == 'provisions':
        feed_delta = -1
        hp = min(ex['max_hp'], round(hp + ex['max_hp']*.30, 2))
    elif event == 'thorns' and not trap_hit:
        feed_delta = 1
    elif event == 'altar':
        fighter['training_bonus']['atk'] = fighter['training_bonus'].get('atk', 0) + max(1, round(stat_total(fighter)['atk']*.25))
    elif event == 'shrine':
        fighter['training_bonus']['def'] = fighter['training_bonus'].get('def', 0) - max(1, round(stat_total(fighter)['def']*.25))
    st['inventory']['normal_feed'] += feed_delta
    if direct:
        # Costs belong to the selected route. Payout happens only after clearing the field.
        import dungeon_field
        affinity = dungeons.boss_element(key, ex['boss_date'])
        scale = dungeons.opponent_scale(key, room) * (1.25 if event == 'trial' else 1)
        ex['field'] = dungeon_field.begin(
            ex, room, choice, hp, damage, route_coins, feed_delta, stat_total(fighter),
            st['level'], type_mult(st['element'], affinity), type_mult(affinity, st['element']), scale)
        ex['hp'] = hp
        st['dungeons'] = state
        save_state(st)
        return out(True, 'Field ready.')
    entry = {**room, 'start_hp':hp}
    if room['kind']=='rest':
        hp = round(min(ex['max_hp'], hp+ex['max_hp']*(.2 if choice=='risk' else .5)),2)
        entry['hp_me'] = hp
        combat = {'outcome':'win', 'hp_me':hp,'max_hp_me':ex['max_hp'], 'hp_enemy':0,'max_hp_enemy':0,'turns':[],'rounds':0}
    else:
        opponent = {'species_key':'mammal','element_key':dungeons.boss_element(key,ex['boss_date']),
                    'level':st['level'], '_dungeon_hp':hp, '_dungeon_scale':dungeons.opponent_scale(key, room)}
        if event == 'trial':
            opponent['_dungeon_scale'] *= 1.25
        combat = simulate_battle(fighter,opponent)
        entry['combat'] = combat
    return _settle_dungeon_room(st, state, choice, entry, combat, damage, route_coins, feed_delta)


def cmd_field_step(st, token, tick, commands):
    import dungeon_field
    state = dungeons.daily(st, today())
    ex = state.get('expedition') or {}
    field = ex.get('field')
    if not field or token != ex['choice_id'] or tick != field['tick']:
        return out(False, 'Stale field.', code='dungeon_choice_stale')
    dungeon_field.replay(field, commands)
    if not field['done']:
        ex['hp'] = field['hp'] / 100
        st['dungeons'] = state
        save_state(st)
        return out(True, 'Field saved.')
    room = dungeons.room_plan(ex['dungeon_id'], ex['boss_date'])[ex['index']]
    combat = dungeon_field.combat(field)
    entry = {**room, 'start_hp':field['startHp']/100, 'field_ticks':field['tick']}
    if field['rest']:
        entry['hp_me'] = combat['hp_me']
    else:
        entry['combat'] = combat
    del ex['field']
    return _settle_dungeon_room(st, state, field['choice'], entry, combat, field['trap']/100,
                               field['coins'], field['feed'])


def _settle_dungeon_room(st, state, choice, entry, combat, damage, route_coins, feed_delta):
    """One reward path for classic replay and verified direct play."""
    ex = state['expedition']
    key, index = ex['dungeon_id'], ex['index']
    event = ex['event'] if choice == 'risk' else ''
    complete = entry['kind']=='boss' and combat['outcome']=='win'
    rare_feed = int(event == 'trial' and combat['outcome'] == 'win')
    st['inventory']['rare_feed'] += rare_feed
    reward = route_coins + (dungeons.REWARD if complete else 0)
    run = {**combat, 'format':'stage-v1', 'id':uuid.uuid4().hex,'dungeon_id':key,'date':today(),
           'boss_date':ex['boss_date'],'boss_element':dungeons.boss_element(key,ex['boss_date']),
           'bonus_percent':ex['bonus_percent'], 'room_count':ex['room_count'], 'rooms':[entry],
           'choice':choice,'event':ex['event'],'trap_damage':damage,'route_coins':route_coins,
           'coins_awarded':reward,'complete':complete, 'feed_delta':feed_delta, 'rare_feed':rare_feed}
    st['coins'] = st.get('coins',0)+reward
    if complete:
        memories.guardian_victory(st, key, time.time())
        run['item_awarded'] = collectibles.award(st, key)
        if key not in state['cleared']: state['cleared'].append(key)
        if key in state['discovered']: state['discovered'].remove(key)
        state['expires_at'].pop(key,None)
    if combat['outcome']=='win' and not complete and key in state['discovered']:
        ex.update(phase='next',index=index+1,hp=combat['hp_me'])
        state['expedition'] = ex
    else:
        state['expedition'] = {}
    state['last_run'] = run
    st['dungeons'] = state
    journeys.record(st, choice)
    save_state(st)
    return out(True, 'Stage completed.', dungeon_run=copy.deepcopy(run))


def cmd_flee(st):
    if st.get("_wild") is None:
        return out(False, "떠날 조우가 없어.", code="no_encounter")
    st["_wild"] = None
    journeys.record(st, 'flee')
    save_state(st)
    return out(True, "야생 몬스터와 헤어졌어. 다시 산책할 수 있어.")


def battle_damage(st, w, rng=None):
    """One exchange: each defender supplies defense and independently dodges."""
    rng = rng or random
    my_t = stat_total(st)
    enemy_t = stat_total({"species": w["species_key"], "level": w["level"]})
    if '_dungeon_scale' in w:
        enemy_t = {k:max(1, v*w['_dungeon_scale']) for k,v in enemy_t.items()}
    bers = berserk(st)
    sp = G["species"][st["species"]]
    rules = G["commands"]["battle"]
    atk_var = rng.uniform(0.6, 1.4) if bers else rng.uniform(0.9, 1.1)
    atk_mult = sp.get("berserk_atk_mult", 1.0) if bers else 1.0
    my_atk = my_t["atk"] * type_mult(st["element"], w["element_key"]) * atk_var * atk_mult
    enemy_atk = enemy_t["atk"] * type_mult(w["element_key"], st["element"]) * rng.uniform(0.9, 1.1)
    def dodge_rate(species):
        return rules["dodge_by_species"].get(species, rules["dodge_default"])
    enemy_dodged = rng.random() < dodge_rate(w["species_key"])
    i_dodged = rng.random() < dodge_rate(st["species"])
    my_dmg = 0 if enemy_dodged else max(0, my_atk - enemy_t["def"] * rules["defense_factor"])
    en_dmg = 0 if i_dodged else max(0, enemy_atk - my_t["def"] * rules["defense_factor"])
    return my_dmg, en_dmg, enemy_dodged, i_dodged


def simulate_battle(st, w, rng=None):
    """Bounded simultaneous rounds; HP is local to this battle, never persisted."""
    my_max = stat_total(st)["hp"]
    enemy_max = stat_total({"species": w["species_key"], "level": w["level"]})["hp"]
    enemy_max = max(1, round(enemy_max * w.get('_dungeon_scale', 1), 2))
    my_hp, enemy_hp = float(w.get('_dungeon_hp', my_max)), float(enemy_max)
    total_me = total_enemy = 0.0
    turns = []
    dodges_me = dodges_enemy = 0
    max_rounds = 8 if "_dungeon_scale" in w else G["commands"]["battle"]["max_rounds"]
    for rounds in range(1, max_rounds + 1):
        outgoing, incoming, enemy_dodged, dodged = battle_damage(st, w, rng)
        outgoing, incoming = min(enemy_hp, outgoing), min(my_hp, incoming)
        enemy_hp, my_hp = max(0.0, enemy_hp - outgoing), max(0.0, my_hp - incoming)
        turns.append({'round': rounds, 'hp_me': round(my_hp, 2), 'hp_enemy': round(enemy_hp, 2),
                      'damage_me': round(incoming, 2), 'damage_enemy': round(outgoing, 2),
                      'dodged_me': dodged, 'dodged_enemy': enemy_dodged})
        total_me += outgoing
        total_enemy += incoming
        dodges_me += int(dodged)
        dodges_enemy += int(enemy_dodged)
        if my_hp == 0 or enemy_hp == 0:
            break
    # At the round cap compare HP fractions, not absolute HP across species.
    my_ratio, enemy_ratio = my_hp / my_max, enemy_hp / enemy_max
    if math.isclose(my_ratio, enemy_ratio, abs_tol=1e-9):
        outcome = "draw"
    else:
        outcome = "win" if my_ratio > enemy_ratio else "lose"
    return {"outcome": outcome, "rounds": rounds, "turns": turns,
            "hp_me": round(my_hp, 2), "hp_enemy": round(enemy_hp, 2),
            "max_hp_me": my_max, "max_hp_enemy": enemy_max,
            "dmg_me": round(total_me, 2), "dmg_enemy": round(total_enemy, 2),
            "dodges_me": dodges_me, "dodges_enemy": dodges_enemy}


def cmd_battle(st):
    ok, why = check_limit(st, "battle")
    if not ok: return out(False, why)
    w = st.get("_wild")
    if not w: return out(False, "야생 몬스터가 없어. !산책 으로 조우부터.")
    bers = berserk(st)
    combat = simulate_battle(st, w)
    win = combat["outcome"] == "win"
    mark(st, "battle")
    if win:
        st["record"]["win"] += 1
        reward_feed = random.random() < 0.5
        if reward_feed: st["inventory"]["normal_feed"] += 1
        reward_rare = random.random() < 0.15
        if reward_rare: st["inventory"]["rare_feed"] += 1
        xp = random.randint(G["commands"]["battle"]["xp_win_min"], G["commands"]["battle"]["xp_win_max"])
        x = add_xp(st, xp)
        msg = f"{w['species']}({w['element']}) Lv{w['level']} 격파!"
        loot = {"normal_feed": int(reward_feed), "rare_feed": int(reward_rare)}
    elif combat["outcome"] == "lose":
        st["record"]["lose"] += 1
        x = add_xp(st, G["commands"]["battle"]["xp_lose"])
        msg = f"{w['species']}({w['element']})에게 패배..."
        loot = {}
    else:
        st["record"]["draw"] = st["record"].get("draw", 0) + 1
        x = add_xp(st, G["commands"]["battle"]["xp_draw"])
        msg = f"{w['species']}와 무승부!"
        loot = {}
    st["_wild"] = None
    save_state(st)
    return out(True, msg, won=win, xp_result=x, loot=loot, berserk=bers,
               enemy_dodged=combat["dodges_enemy"] > 0, dodged=combat["dodges_me"] > 0, opponent=copy.deepcopy(w), **combat)

def cmd_attendance(st):
    ok, why = check_limit(st, "attendance")
    if not ok: return out(False, "오늘 출석 이미 했어.")
    mark(st, "attendance"); x = add_xp(st, G["commands"]["attendance"]["xp"])
    supplies = G["commands"]["attendance"]["normal_feed"]
    st["inventory"]["normal_feed"] += supplies
    save_state(st)
    return out(True, "출석 보너스", xp_result=x, loot={"normal_feed": supplies})

def cmd_album(st):
    current = art.describe(st)
    entries = []
    for stage in G['stages']:
        number = stage['stage']
        reached = number <= st['stage']
        recorded_at = None
        for event in st['history']:
            matches = (number == 1 and event.get('event') == 'hatched') or (
                event.get('event') == 'evolved' and event.get('stage') == number)
            timestamp = event.get('ts')
            if matches and type(timestamp) in (int, float) and math.isfinite(timestamp):
                try:
                    recorded_at = datetime.fromtimestamp(timestamp, KST).isoformat()
                    break
                except (ValueError, OverflowError, OSError):
                    pass
        spec = None
        if reached:
            spec = {**current, 'stage': number, 'branch': current['branch'] if number == 4 else None}
            # Later element choices never rewrite the old album's identity.
            for record in reversed(st.get('evolution',{}).get('records',[])):
                if record['stage'] > number: spec['element']=record['from_element']
            spec['key'] = art.image_key(spec['species'], spec['element'], number, spec['branch'])
        entries.append({'stage': number, 'label': stage['label'], 'min_level': stage['min_lv'],
                        'reached': reached, 'current': number == st['stage'],
                        'achieved_at': recorded_at if reached else None, 'image': spec})
    return out(True, '처음 만난 너와 함께한 성장 앨범', album={
        'name': st['name'], 'species': G['species'][st['species']]['name_kr'],
        'element': G['elements'][st['element']]['name_kr'], 'level': st['level'],
        'branch': st.get('evolution_branch'), 'current_image': current, 'entries': entries})


def daily_quest(st):
    """Read-only view of today's successful actions; callers refresh the KST day."""
    definition = G["daily_quest"]
    tasks = []
    for item in definition["requirements"]:
        progress = min(st["daily"].get(item["command"], 0), item["target"])
        tasks.append({**item, "progress": progress, "complete": progress >= item["target"]})
    claimed = st["daily"].get("quest_claimed", 0) == 1
    return {"date": st["daily"]["date"], "tasks": tasks, "claimed": claimed,
            "ready": all(item["complete"] for item in tasks) and not claimed,
            "reward": copy.deepcopy(definition["reward"])}


def cmd_quests(st):
    return out(True, "오늘의 퀘스트", quest=daily_quest(st))


def cmd_claimquest(st):
    quest = daily_quest(st)
    if quest["claimed"]:
        return out(False, "오늘의 퀘스트 보상은 이미 받았어.", code="quest_already_claimed", quest=quest)
    if not quest["ready"]:
        return out(False, "아직 오늘의 목표를 다 채우지 못했어. !퀘스트로 확인해 줘.", code="quest_incomplete", quest=quest)
    reward = quest["reward"]
    st["daily"]["quest_claimed"] = 1
    st["inventory"]["rare_feed"] += reward["rare_feed"]
    st["coins"] = st.get("coins", 0) + reward["coins"]
    xp = add_xp(st, reward["xp"])
    save_state(st)
    return out(True, "오늘의 퀘스트 완료! 함께해 줘서 고마워.", quest=daily_quest(st),
               xp_result=xp, loot={"rare_feed": reward["rare_feed"], "coins": reward["coins"]})

def cmd_rank():
    from local_runtime import cmd_rank as run
    return run()

def cmd_help():
    return out(True, "커맨드 목록", commands=list(G["commands"].keys()) + list(dungeons.COMMANDS) + sorted(dungeons.CHOICES) + ["status", "quests", "claimquest", "album", "titles", "rank", "help"])

# ---------- main ----------
ALIASES = {
    "공책시작": "start", "상태": "status", "밥줘": "feed", "간식줘": "snack",
    "놀아줘": "play", "재워줘": "sleep", "잘자": "sleep", "훈련": "train",
    "산책": "walk", "배틀": "battle", "출석": "attendance",
    "앨범": "album", "진화앨범": "album", "칭호": "titles", "랭킹": "rank", "도움말": "help",
    "소유주": "owner", "개방": "clearowner", "소유주해제": "clearowner",
    "도망": "flee",
    "퀘스트": "quests", "일일퀘스트": "quests", "퀘스트보상": "claimquest",
}
BASE_COMMANDS = frozenset({'start','feed','snack','play','sleep','pet','train','walk','battle','flee','attendance'})
COMMANDS = (equipment.COMMANDS | {'evolution_prepare','evolution_options','evolve','home','home_buy','home_apply','home_undo','personality','walk_begin','walk_collect','walk_leave'} | BASE_COMMANDS |
            set(dungeons.COMMANDS) | dungeons.CHOICES |
            {'status','quests','claimquest','album','titles','rank','help','owner','clearowner','reset'})
PLAYER_COMMANDS = COMMANDS - {"owner", "clearowner", "reset"}
READ_COMMANDS = frozenset({"home","status", "quests", "album", "titles", "rank", "help"})


def dispatch_player(actor_id, command, arguments):
    if command == "rank":
        return cmd_rank()
    if command == "start":
        return cmd_start(actor_id, " ".join(arguments) or "모험가")
    st = load_state(actor_id)
    if st is None:
        return out(False, "!공책시작 으로 먼저 몬스터를 만들어.", code="not_started")
    fresh_daily(st)
    table = {
        **{key:(lambda key=key:cmd_equipment(st,key,arguments[0])) for key in equipment.COMMANDS},
        **{key:(lambda key=key:cmd_evolution(st,key,arguments[0])) for key in ('evolution_prepare','evolution_options','evolve')},
        **{key:(lambda key=key:cmd_home(st,key,arguments)) for key in ('home','home_buy','home_apply','home_undo')},
        "personality": lambda: cmd_personality(st, arguments[0]),
        "status": lambda: cmd_status(st), "feed": lambda: cmd_care(st, "feed"),
        "play": lambda: cmd_care(st, "play"), "snack": lambda: cmd_care(st, "snack"),
        "sleep": lambda: cmd_care(st, "sleep"), "pet": lambda: cmd_care(st, "pet"), "train": lambda: cmd_train(st),
        "walk_begin": lambda: cmd_walk(st, interactive=True),
        "walk_collect": lambda: cmd_walk_choice(st, True, arguments[0] if arguments else ''),
        "walk_leave": lambda: cmd_walk_choice(st, False, arguments[0] if arguments else ''),
        "walk": lambda: cmd_walk(st), "battle": lambda: cmd_battle(st),
        "flee": lambda: cmd_flee(st),
        "attendance": lambda: cmd_attendance(st),
        "album": lambda: cmd_album(st), "titles": lambda: cmd_titles(st),
        "quests": lambda: cmd_quests(st), "claimquest": lambda: cmd_claimquest(st),
    }
    if command in dungeons.COMMANDS:
        result = cmd_explore(st, dungeons.COMMANDS[command])
    elif command in dungeons.CHOICES:
        result = cmd_dungeon_choice(st, command.removeprefix('dungeon_'), arguments[0])
    else:
        result = table[command]()
    if result["ok"] and command in {item["command"] for item in G["daily_quest"]["requirements"]}:
        result["quest"] = daily_quest(st)
    return result


def execute_once(actor_id, command, arguments, request_id):
    """Called under the store lock. Commit reward and receipt in ONE save."""
    st = load_state(actor_id)
    receipt = st.get("processed_requests", {}).get(request_id) if st else None
    if receipt is not None:
        if receipt["command"] != command or receipt["arguments"] != list(arguments):
            return out(False, "이미 다른 명령으로 처리한 메시지입니다.", code="request_conflict")
        return copy.deepcopy(receipt["result"])
    pending = []
    token = _pending_save.set(pending)
    try:
        result = dispatch_player(actor_id, command, arguments)
    finally:
        _pending_save.reset(token)
    if pending:
        saved = pending[-1]
        if len(pending) != 1 or saved["user_id"] != actor_id:
            raise GameError("invalid_transaction", "저장 대상을 확인해 주세요.")
        saved.setdefault("processed_requests", {})[request_id] = {
            "command": command, "arguments": list(arguments), "result": copy.deepcopy(result),
        }
        save_state(saved)
    return result


def execute(actor_id, command, arguments=(), *, request_id=None):
    from local_runtime import execute as run
    return run(actor_id, command, arguments, request_id=request_id)


def main():
    from local_runtime import main as run
    return run()

if __name__ == "__main__":
    random.seed()  # 실행마다 다른 시드 — 판정 로직 자체는 결정론적 규칙 적용
    main()
