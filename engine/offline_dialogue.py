"""Read-only conversation choices for a notebook without a model connection."""
from functools import lru_cache
import json
from pathlib import Path
import re
import sys


@lru_cache(maxsize=1)
def lines():
    root = Path(sys._MEIPASS) if getattr(sys, 'frozen', False) else Path(__file__).resolve().parents[1]
    return json.loads((root / 'data/offline_dialogue.json').read_text('utf-8'))


def answer(core, care, message, language):
    words = set(re.findall(r'[a-z]+', message.casefold()))
    def asks(english, korean):
        return bool(words.intersection(english.split())) or any(k in message for k in korean.split())
    recent = {turn['reply'] for turn in care['history'][-3:]}
    topics = []
    if asks('dungeon guardian battle fight', '던전 가디언 전투'):
        run = core.get('dungeons', {}).get('last_run') or {}
        topics.append({'win': 'dungeon_win', 'loss': 'dungeon_loss', 'lose': 'dungeon_loss'}.get(
            run.get('outcome'), 'dungeon_visit' if run else 'dungeon_new'))
    elif asks('walk stroll outside trail', '산책 밖에 나들이'):
        wild = core.get('unity_last_wild') or {}
        journey = core.get('journey', {})
        walked = wild or core.get('unity_last_story') or journey.get('counts', {}).get('walk', 0)
        topics.append({'greet': 'walk_greet', 'flee': 'walk_flee', 'win': 'walk_win'}.get(
            wild.get('outcome'), 'walk_return' if walked else 'walk_new'))
    elif asks('hungry food eat snack meal', '배고 밥 간식 먹'):
        topics.append('hungry' if care['fullness'] < 40 else 'full')
    elif asks('friend love like happy', '친구 사랑 좋아 친해'):
        topics.append('close' if care['bond'] >= 60 else 'friend')
    elif asks('grow grown evolve evolution stage', '성장 진화 컸'):
        topics.append('stage' + str(core.get('stage', 1)))
    else:
        if care['fullness'] < 35:
            topics.append('hungry')
        if care['bond'] >= 60:
            topics.append('close')
        stats = core.get('work_aptitudes', {})
        if stats:
            topics.append('work_' + max(sorted(stats), key=stats.get))
        topics.extend([core['element'], 'stage' + str(core.get('stage', 1)), 'friend'])
    pool = [line for topic in topics for line in lines()[topic][language]]
    return next((line for line in pool if line not in recent), pool[0])
