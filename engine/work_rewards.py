"""Buddy Work rewards for completed, player-evaluated tasks."""
import engine
from ports import execution


TIP_COINS = 3
# Each band starts at 0, 15, or 45 seconds of actual execution.
POSITIVE = {
    'quick': ((30, 12), (35, 18), (40, 24)),
    'thorough': ((40, 24), (45, 32), (50, 40)),
}


def grant(core, context, *, mode, elapsed, rating, tip=False):
    if mode not in POSITIVE or type(elapsed) is not int or elapsed < 0 or rating not in ('positive', 'negative'):
        raise ValueError('Invalid completed work record')
    if tip:
        if rating != 'positive':
            raise ValueError('Only positively rated work earns a tip')
        coins, base_xp = TIP_COINS, 0
    elif rating == 'negative':
        coins, base_xp = 5, 2
    else:
        band = int(elapsed >= 15) + int(elapsed >= 45)
        coins, base_xp = POSITIVE[mode][band]
    with execution(context):
        updated = engine.migrate_state(core, '1')
        updated['coins'] = updated.get('coins', 0) + coins
        gained = engine.add_xp(updated, base_xp)['gained'] if base_xp else 0
        engine.validate_state(updated, '1')
    return updated, coins, gained
