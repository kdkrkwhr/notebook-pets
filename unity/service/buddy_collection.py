"""Unity wearable ownership and fitting over the saved drawing and guardian rewards."""
from functools import lru_cache
from hashlib import sha256
import json
from pathlib import Path

import wardrobe as wardrobe_rules
from buddy_locale import language, text


@lru_cache(maxsize=2)
def catalog(locale='ko'):
    return json.loads(Path(__file__).with_name(f'catalog_{locale}.json').read_text('utf-8'))


def recipe_for(db, draft_id):
    row = db.execute('SELECT recipe,recipe_hash FROM drawings WHERE id=?', (draft_id,)).fetchone()
    if not row or sha256(row['recipe'].encode()).hexdigest() != row['recipe_hash']:
        raise ValueError('저장된 3D 도안의 무결성을 확인할 수 없어요.')
    return json.loads(row['recipe'])


def available_slots(recipe):
    slots = {'aura'}
    if any(part['joint'] == 'body' for part in recipe['parts']):
        slots.update(('head', 'neck', 'back'))
    if any(part['joint'] in ('armL', 'armR') and 'wing' not in part['name'].casefold()
           and '날개' not in part['name'] for part in recipe['parts']):
        slots.add('hand')
    return slots


def wardrobe(core, recipe, rules):
    entries = catalog(language())['items']
    prices = rules['wardrobe_prices']
    owned, equipped = wardrobe_rules.inventory(core, entries, prices)
    slots = available_slots(recipe)
    items = []
    for entry in entries:
        key, slot = entry['id'], entry['slot']
        compatible = slot in slots
        items.append(dict(entry, price=prices.get(key, 0), owned=key in owned,
                          equipped=equipped.get(slot) == key, compatible=compatible,
                          fitReason='' if compatible else text('이 도안에는 장식을 고정할 몸통 관절이 없어요.')))
    return dict(items=items, equippedIds=[i['id'] for i in items if i['equipped']], hasHand='hand' in slots)
