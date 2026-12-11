"""Persistent village friendships and work aptitudes in a companion's core."""
from datetime import date

RESIDENTS = {
    'oliver': ('oliver-writing-table', '올리버의 편지 책상', "Oliver’s letter desk"),
    'luna': ('luna-quilt', '루나의 달빛 퀼트', "Luna’s moon quilt"),
    'tori': ('tori-tool-rack', '토리의 공구 선반', "Tori’s tool rack"),
    'bram': ('bram-lantern', '브람의 탐사 등불', "Bram’s trail lantern"),
}
BLUEPRINT_POINTS = 5
TRAITS = ('insight', 'empathy', 'courage')
TRAIT_NAMES = {'insight': ('지능', 'Insight'), 'empathy': ('감성', 'Empathy'), 'courage': ('모험심', 'Courage')}
TRAIT_ROUTES = {'insight': 'scholar', 'empathy': 'befriender', 'courage': 'pathfinder'}
ROUTE_POINTS = 3


def points(core, resident):
    return core.get('village', {}).get(resident, {}).get('points', 0)


def residents_view(core, locale):
    return [dict(id=npc, points=points(core, npc), target=BLUEPRINT_POINTS,
                 blueprint=names[2 if locale == 'en' else 1]) for npc, names in RESIDENTS.items()]


def visit(core, resident, day):
    entry = core.setdefault('village', {}).setdefault(resident, {})
    if entry.get('greeted') != day:
        entry['greeted'] = day
        earn(core, resident, 1)


def earn(core, resident, amount):
    entry = core.setdefault('village', {}).setdefault(resident, {})
    entry['points'] = min(999, entry.get('points', 0) + amount)


def blueprint_owner(key):
    return next((npc for npc, (item, _, _) in RESIDENTS.items() if key == item), None)


def aptitude(core, key):
    return core.get('work_aptitudes', {}).get(key, 0)


def record_rating(core, key, rating):
    stats = core.setdefault('work_aptitudes', {})
    stats[key] = min(999, aptitude(core, key) + (2 if rating == 'positive' else 1))
    earn(core, 'oliver', 2)


def validate(core):
    residents = core.get('village', {})
    traits = core.get('work_aptitudes', {})
    if not isinstance(residents, dict) or not set(residents) <= RESIDENTS.keys():
        raise ValueError('Invalid village friendships')
    for entry in residents.values():
        if (not isinstance(entry, dict) or not set(entry) <= {'points','greeted'} or
                type(entry.get('points')) is not int or not 0 <= entry['points'] <= 999):
            raise ValueError('Invalid friendship progress')
        if 'greeted' in entry:
            date.fromisoformat(entry['greeted'])
    if (not isinstance(traits, dict) or not set(traits) <= set(TRAITS) or
            any(type(v) is not int or not 0 <= v <= 999 for v in traits.values())):
        raise ValueError('Invalid work aptitudes')
