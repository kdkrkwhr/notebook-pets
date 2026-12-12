"""Regional cosmetic ownership shared by guardian rewards and the Unity wardrobe."""
import copy

# Three standard rewards, then the rare regional reward. No random rerolls.
REWARDS = {
    'hellgate': ('ember-horns', 'sealstone-pendant', 'drifting-embers', 'blazing-cape'),
    'icekingdom': ('snowflake-scarf', 'aurora-cape', 'snowfall', 'frost-crown'),
    'dreamforest': ('moonflower-crown', 'dewdrop-necklace', 'butterfly-cape', 'firefly-orbit'),
    'sunkenpalace': ('pearl-pendant', 'tide-cape', 'bubble-orbit', 'coral-tiara'),
    'clockworkcity': ('gear-goggles', 'clockwork-locket', 'brass-cape', 'gear-orbit'),
    'forestruins': ('acorn-cap', 'sundial-pendant', 'ivy-orbit', 'owl-mantle'),
    'abandonedlab': ('ion-orbit', 'sample-vial', 'circuit-coat', 'prism-goggles'),
    'dragonnest': ('starwing-mantle', 'moon-egg-locket', 'comet-orbit', 'astral-diadem'),
}
IDS = frozenset(item for region in REWARDS.values() for item in region)


def validate(st):
    owned = st.get('collectibles', {})
    if (not isinstance(owned, dict) or not set(owned) <= IDS or
            any(type(count) is not int or count != 1 for count in owned.values())):
        raise ValueError('Invalid cosmetic ownership')


    history = st.get('collectible_discoveries', [])
    if not isinstance(history, list) or any(x not in IDS for x in history) or len(history) != len(set(history)):
        raise ValueError('Invalid collection history')


def discovered(st):
    return set(st.get('collectible_discoveries', [])) | set(st.get('collectibles', {}))


def view(st):
    return copy.deepcopy(st.get('collectibles', {}))


def next_reward(st, region):
    """The map and the award transaction must agree, including items bought from the tailor."""
    owned = st.get('collectibles', {})
    return next((key for key in REWARDS[region] if key not in owned), None)


def award(st, region):
    """The caller commits ownership, coins and the clear receipt together."""
    validate(st)
    item = next_reward(st, region)
    if item:
        st.setdefault('collectibles', {})[item] = 1
    return item
