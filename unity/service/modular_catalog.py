"""Versioned look selections shared by the renderer, notebook and wardrobe."""
from functools import lru_cache
from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path
import re
import sys

FIELDS = ('baseBody', 'headPart', 'backPart', 'tailPart')


@lru_cache(maxsize=1)
def catalog():
    root = Path(sys._MEIPASS) if getattr(sys, 'frozen', False) else Path(__file__).resolve().parents[1] / 'Assets/Resources'
    return json.loads((root / 'ModularBuddyCatalog.json').read_text('utf-8'))


def checked(item):
    library = catalog()
    result = {}
    for field, options in [('baseBody', library['bodies']), *((key, library[key]) for key in FIELDS[1:])]:
        value = item.get(field)
        if not isinstance(value, str) or value not in options:
            raise ValueError('Invalid catalog selection: ' + field)
        result[field] = value
    for key in ('primaryColor', 'accentColor'):
        value = item.get(key)
        if not isinstance(value, str) or not re.fullmatch(r'#[0-9a-fA-F]{6}', value):
            raise ValueError('Invalid figurine pigment.')
        result[key] = value.upper()
    marking = item.get('marking', 'Plain')
    if marking not in library['marking']:
        raise ValueError('Invalid coat marking.')
    result['marking'] = marking
    if 'likeness' in item:
        profile = item['likeness']
        if not isinstance(profile, dict):
            raise ValueError('Invalid likeness profile.')
        clean = {}
        for key, options in library['likeness'].items():
            value = profile.get(key)
            if value not in options:
                raise ValueError('Invalid likeness feature: ' + key)
            clean[key] = value
        for key in ('irisColor', 'detailColor', 'markColor'):
            color = profile.get(key)
            if not isinstance(color, str) or not re.fullmatch(r'#[0-9a-fA-F]{6}', color):
                raise ValueError('Invalid feature color: ' + key)
            clean[key] = color.upper()
        result['likeness'] = clean
    return result


def choices():
    library = catalog()
    fields = dict(baseBody=list(library['bodies']), **{k: library[k] for k in (*FIELDS[1:], 'marking')})
    fields['likeness'] = library['likeness']
    return json.dumps(fields, separators=(',', ':'))


def pigment_hints(png):
    from PIL import Image
    with Image.open(BytesIO(png)) as image:
        rgba = image.convert('RGBA')
        rgba.thumbnail((128, 128), Image.Resampling.NEAREST)
    pixels = [(r, g, b) for r, g, b, a in rgba.get_flattened_data()
              if a >= 128 and not (min(r, g, b) >= 239 or max(r, g, b) <= 35)]
    if not pixels:
        return []
    sample = Image.new('RGB', (len(pixels), 1))
    sample.putdata(pixels)
    quantized = sample.quantize(colors=12, dither=Image.Dither.NONE)
    palette = quantized.getpalette()
    ranked = [palette[i*3:i*3+3] for _, i in sorted(quantized.getcolors(), reverse=True)]
    primary = ranked[0]
    accent = next((c for c in ranked[1:] if sum((a-b)**2 for a,b in zip(c,primary)) >= 44**2), None)
    return ['#%02X%02X%02X' % tuple(c) for c in (primary, accent) if c]


def compatible_recipe(name, model):
    # Older players read this bounded volume and the actual walking joints. The modular
    # renderer reads its continuous body profile and all ornaments from the versioned catalog.
    body = catalog()['bodies'][model['baseBody']]
    rings = body['rings']
    height = rings[-1][0] - rings[0][0]
    parts = [dict(name='Body', joint='body', shape='oval', color=model['primaryColor'],
                  p=[0, (rings[-1][0]+rings[0][0])/2, 0],
                  s=[2*max(r[1] for r in rings), height, 2*max(r[2] for r in rings)])]
    for limb in body['limbs']:
        x, y, z = limb['p']
        parts.append(dict(limb, p=[x,y,-z], shape='oval', color=model['primaryColor']))
    return dict(name=name, gait=body['gait'], parts=parts)


def save(db, draft):
    model = checked(draft['modular'])
    raw = json.dumps(model, separators=(',', ':'))
    if draft.get('mapperVersion'):
        db.execute('''CREATE TABLE IF NOT EXISTS basic_figurines(
            draft_id TEXT PRIMARY KEY REFERENCES drawings(id) ON DELETE CASCADE,
            design TEXT NOT NULL, design_hash TEXT NOT NULL, mapper_version INTEGER NOT NULL)''')
        db.execute('INSERT OR REPLACE INTO basic_figurines VALUES(?,?,?,?)',
                   (draft['id'], raw, sha256(raw.encode()).hexdigest(), draft['mapperVersion']))
        return
    if db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name='basic_figurines'").fetchone():
        db.execute('DELETE FROM basic_figurines WHERE draft_id=?', (draft['id'],))
    db.execute('''CREATE TABLE IF NOT EXISTS modular_figurines(
        draft_id TEXT PRIMARY KEY REFERENCES drawings(id) ON DELETE CASCADE,
        design TEXT NOT NULL, design_hash TEXT NOT NULL)''')
    db.execute('INSERT OR REPLACE INTO modular_figurines VALUES(?,?,?)',
               (draft['id'], raw, sha256(raw.encode()).hexdigest()))


def load_entry(db, draft_id):
    for table, version in (('modular_figurines', '0'), ('basic_figurines', 'mapper_version')):
        if db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name=?", (table,)).fetchone():
            row = db.execute(f'SELECT design,design_hash,{version} FROM {table} WHERE draft_id=?', (draft_id,)).fetchone()
            if row:
                raw, signature, mapper = row
                if sha256(raw.encode()).hexdigest() != signature or (table == 'basic_figurines' and mapper != 1):
                    raise ValueError('저장된 3D 도안의 무결성을 확인할 수 없어요.')
                return checked(json.loads(raw)), mapper
    return None, 0


def load(db, draft_id):
    return load_entry(db, draft_id)[0]
