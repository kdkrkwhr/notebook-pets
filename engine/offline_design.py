"""Deterministic first figurine from a validated notebook image and its catalog."""
from colorsys import rgb_to_hsv
from io import BytesIO
from statistics import median

VERSION = 1


def foreground(image):
    from PIL import Image
    image = image.convert('RGBA')
    bounds = image.getchannel('A').getbbox()
    if not bounds:
        raise ValueError('Empty drawing')
    image = image.crop(bounds)
    image.thumbnail((160, 160), Image.Resampling.LANCZOS)
    w, h = image.size
    alpha_floor = max(1, min(32, image.getchannel('A').getextrema()[1]))
    rgba = image.load()
    samples = [(x, y, rgba[x, y][:3]) for y in range(h) for x in range(w) if rgba[x, y][3] >= alpha_floor]
    if not samples:
        raise ValueError('Empty drawing')
    border = [rgb for x, y, rgb in samples if x in (0, w-1) or y in (0, h-1)]
    if len(border) >= (w + h) and image.getchannel('A').getextrema()[0] >= 240:
        paper = tuple(median(c) for c in zip(*border))
        def distance(rgb):
            return max(abs(a-b) for a, b in zip(rgb, paper))
        # Only subtract a consistent border. A full-bleed photograph has no blank page.
        if sum(distance(c) <= 20 for c in border) >= len(border) * .8:
            ink = [p for p in samples if distance(p[2]) > 24]
            if ink:
                return ink
    return samples


def design(png, catalog, language):
    from PIL import Image
    with Image.open(BytesIO(png)) as image:
        samples = foreground(image)
    xs, ys, pixels = zip(*samples)
    width, height = max(xs)-min(xs)+1, max(ys)-min(ys)+1
    density = len(samples) / (width * height)
    swatch = Image.new('RGB', (len(pixels), 1))
    swatch.putdata(pixels)
    quantized = swatch.quantize(colors=8, dither=Image.Dither.NONE)
    palette = quantized.getpalette()
    ranked = [tuple(palette[i*3:i*3+3]) for count, i in sorted(quantized.getcolors(), reverse=True)]
    primary = ranked[0]
    light = sum(a*b for a, b in zip(primary, (.2126, .7152, .0722))) / 255
    alternate = 235 if light < .55 else 46
    accent = next((c for c in ranked[1:] if max(abs(a-b) for a,b in zip(c, primary)) >= 45),
                  tuple(round(.52*c + .48*alternate) for c in primary))
    hue, saturation, _ = rgb_to_hsv(*(c / 255 for c in primary))
    if saturation < .18:
        element = 'dark' if light < .36 else 'light' if light > .7 else 'earth'
    else:
        element = ('fire', 'thunder', 'nature', 'nature', 'wind', 'water', 'dark', 'fire')[int(hue*8) % 8]
    ratio = width / height
    if ratio >= 1.22:
        species = ('fairy' if element == 'nature' else 'bird') if density < .55 else (
            'reptile' if element in ('water', 'earth') else 'mammal')
    elif ratio < .8:
        species = 'machine' if saturation < .18 else 'dragon' if element == 'fire' else 'monster'
    else:
        species = 'plant' if element == 'nature' or light >= .55 else 'ghost'
    body, head, back, tail = catalog['presets'][species]
    marking = 'Blaze' if density < .35 else 'Spots' if len(ranked) >= 5 else 'BellyPatch' if len(ranked) > 1 else 'Plain'
    model = dict(baseBody=body, headPart=head, backPart=back, tailPart=tail, marking=marking,
                 primaryColor='#%02X%02X%02X' % primary, accentColor='#%02X%02X%02X' % accent)
    return ('Pebble' if language == 'en' else '조약돌'), species, element, model
