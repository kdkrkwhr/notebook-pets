"""Copy versioned game assets and engine files into the self-contained Anna app."""
from pathlib import Path
import shutil
import hashlib
import json

APP = Path(__file__).resolve().parents[1]
ROOT = APP.parent
ART = APP / 'bundle' / 'assets'
CORE = APP / 'executas' / 'notebuddy' / 'game_core'
ART.mkdir(parents=True, exist_ok=True)
catalog=json.loads((APP/'locales'/'catalog.json').read_text(encoding='utf-8'))
catalog.update(json.loads((APP/'locales'/'overrides.json').read_text(encoding='utf-8')))
(APP/'bundle'/'locale-data.mjs').write_text('// Generated from locales/catalog.json; no runtime translation service.\nexport const catalog='+json.dumps(catalog,ensure_ascii=False,indent=2)+';\n',encoding='utf-8')
(APP/'executas'/'notebuddy'/'localization_data.py').write_text('# Generated from locales/catalog.json; presentation only.\nCATALOG='+repr(catalog)+'\n',encoding='utf-8')
shutil.copytree(ROOT / 'assets' / 'home-v1', ART / 'home-v1', dirs_exist_ok=True)
shutil.copytree(ROOT / 'assets' / 'home-v2', ART / 'home-v2', dirs_exist_ok=True)
# A versioned path prevents browsers from reusing the old sample artwork.
starters = ROOT / 'assets' / 'starters-v1'
rules = json.loads((ROOT / 'data' / 'game_data.json').read_text(encoding='utf-8'))
expected = {f'{species}_{element}_stage1.png'
            for species in rules['species'] for element in rules['elements']}
records = json.loads((starters / 'manifest.json').read_text(encoding='utf-8'))
if {record['file'] for record in records} != expected or len(records) != len(expected):
    raise ValueError('Starter manifest must cover every species and element exactly once')
for record in records:
    source = starters / record['file']
    if hashlib.sha256(source.read_bytes()).hexdigest() != record['sha256']:
        raise ValueError(f'Starter checksum mismatch: {source.name}')
(ART / 'starters-v1').mkdir(parents=True, exist_ok=True)
for name in sorted(expected):
    shutil.copy2(starters / name, ART / 'starters-v1' / name)
# The game environments are bundled locally; entering a dungeon never generates art.
(ART / 'dungeons-v2').mkdir(parents=True, exist_ok=True)
for name in ['hellgate.png', 'icekingdom.png', 'dreamforest.png', 'guardians.png',
             'sunkenpalace.png', 'clockworkcity.png', 'guardians-expansion-v1.png']:
    shutil.copy2(ROOT / 'assets' / 'dungeons-v2' / name, ART / 'dungeons-v2' / name)
# Item illustrations are catalog assets, never generated while browsing the book.
(ART / 'items-v1').mkdir(parents=True, exist_ok=True)
for path in (ROOT / 'assets' / 'items-v1').glob('*.png'):
    shutil.copy2(path, ART / 'items-v1' / path.name)
# Remove obsolete generated starter copies, never personal storage or source art.
for path in ART.glob('*_stage1.png'):
    path.unlink()
for path in (ROOT / 'assets' / 'anchored_evolution').glob('*.png'):
    if not path.name.endswith('_stage1.png'):
        shutil.copy2(path, ART / path.name)
for directory, names in [('engine', ['engine.py', 'runtime.py', 'domain.py', 'ports.py', 'game_api.py', 'repositories.py', 'local_runtime.py', 'art.py', 'dungeons.py', 'collectibles.py', 'equipment.py', 'wardrobe.py', 'journeys.py', 'personality.py','home.py','home_world.py','evolution.py','memories.py']),
                          ('data', ['game_data.json', 'image_prompts.json'])]:
    (CORE / directory).mkdir(parents=True, exist_ok=True)
    for name in names:
        shutil.copy2(ROOT / directory / name, CORE / directory / name)
print('Prepared game rules and', len(list(ART.rglob('*.png'))), 'game images.')
