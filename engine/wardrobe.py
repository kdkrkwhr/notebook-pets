"""Reusable, non-consuming body-slot equipment. Catalog and fit come from the host."""
from domain import GameError
import collectibles


ACTIONS = frozenset(('buy', 'equip', 'unequip'))


def inventory(core, entries):
    saved = core.get('unity_wardrobe', {'purchased': [], 'equipped': {}})
    if not isinstance(saved, dict) or set(saved) != {'purchased', 'equipped'}:
        raise ValueError('옷장 저장 기록을 확인할 수 없어요.')
    purchased, equipped = saved['purchased'], saved['equipped']
    shop_ids = {item['id'] for item in entries if item['source'] == 'coins'}
    if (not isinstance(purchased, list) or any(not isinstance(k, str) or k not in shop_ids for k in purchased)
            or len(purchased) != len(set(purchased)) or not isinstance(equipped, dict)):
        raise ValueError('옷장의 구매 기록을 확인할 수 없어요.')
    owned = set(collectibles.view(core)) | set(purchased) | {i['id'] for i in entries if i['source'] == 'gift'}
    slots = {i['id']: i['slot'] for i in entries}
    if any(not isinstance(k, str) or k not in owned or slots.get(k) != slot for slot, k in equipped.items()):
        raise ValueError('옷장의 착용 기록을 확인할 수 없어요.')
    return owned, dict(equipped)


def apply(core, action, item_id, entries, available_slots, prices):
    """Apply to the caller's private candidate, preserving the separate portrait transaction."""
    if action not in ACTIONS:
        raise GameError('invalid_arguments', '옷장의 행동을 확인해 주세요.')
    item = next((i for i in entries if i['id'] == item_id), None)
    if not item:
        raise GameError('wardrobe_unknown', '도감에서 아이템을 확인해 주세요.')
    owned, equipped = inventory(core, entries)
    purchased = list(core.get('unity_wardrobe', {}).get('purchased', []))
    slot = item['slot']
    if action == 'buy':
        if item_id in owned:
            raise GameError('wardrobe_unavailable', '지금 구매할 수 없는 아이템이에요.')
        price = prices[item['rarity']]
        if type(price) is not int or price <= 0:
            raise ValueError('아이템의 가격을 확인할 수 없어요.')
        coins = core.get('coins', 0)
        if coins < price:
            raise GameError('wardrobe_coins', '코인이 부족해요.')
        if item_id in collectibles.IDS:
            # Guardians and the shop share ownership of the same regional accessory.
            core.setdefault('collectibles', {})[item_id] = 1
        else:
            purchased.append(item_id)
        core['coins'] = coins - price
        line = f"옷장에 추가했어요 · {item['name']}"
    elif action == 'equip':
        if item_id not in owned:
            raise GameError('wardrobe_unowned', '먼저 획득해야 착용할 수 있어요.')
        if slot not in available_slots:
            raise GameError('wardrobe_fit', '이 도안에는 장식을 고정할 부위가 없어요.')
        equipped[slot] = item_id
        line = f"{item['name']} 착용"
    else:
        if equipped.get(slot) != item_id:
            raise GameError('wardrobe_stale', '현재 착용 중인 아이템을 다시 확인해 주세요.')
        del equipped[slot]
        line = f"{item['name']} 해제"
    core['unity_wardrobe'] = dict(purchased=purchased, equipped=equipped)
    return dict(ok=True, msg=line)
