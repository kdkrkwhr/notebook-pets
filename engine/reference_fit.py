"""Bounded observations of shape and color, independent of filenames and storage."""
from base64 import b64decode, b64encode
from io import BytesIO
from statistics import median


def limit(value, low, high):
    return max(low, min(high, value))


def subject(png):
    from PIL import Image, ImageChops, ImageFilter
    with Image.open(BytesIO(png)) as source:
        image = source.convert('RGBA')
    bounds = image.getchannel('A').getbbox()
    if not bounds:
        raise ValueError('Empty drawing')
    image = image.crop(bounds)
    image.thumbnail((160, 160), Image.Resampling.LANCZOS)
    w, h = image.size
    alpha = image.getchannel('A')
    image = image.convert('RGB')
    opaque = alpha.getextrema()[0] >= 240
    mask = alpha.point(lambda a: 255 if a >= 30 else 0)
    if opaque:
        border = [image.getpixel((x,y)) for x in range(w) for y in (0,h-1)]
        border += [image.getpixel((x,y)) for y in range(h) for x in (0,w-1)]
        paper = tuple(round(median(c)) for c in zip(*border))
        if sum(max(abs(a-b) for a,b in zip(paper, rgb)) < 22 for rgb in border) > .72*len(border):
            diff = ImageChops.difference(image, Image.new('RGB', image.size, paper))
            r,g,b = diff.split()
            mask = ImageChops.lighter(ImageChops.lighter(r,g),b).point(lambda v: 255 if v > 30 else 0)
            clean = mask.filter(ImageFilter.MedianFilter(3))
            if clean.getbbox() and clean.histogram()[255] > mask.histogram()[255]*.70:
                mask = clean
    box = mask.getbbox()
    if not box:
        mask = alpha.point(lambda a: 255 if a else 0)
        box = mask.getbbox()
    full = opaque and mask.histogram()[255] >= w*h*.965
    return image.crop(box), mask.crop(box), full


def descriptor(image, mask):
    from PIL import Image, ImageFilter, ImageOps
    def sample(im):
        return im.resize((16,16), Image.Resampling.BOX).tobytes()
    gray = ImageOps.autocontrast(image.convert('L'), cutoff=1, mask=mask)
    gray = gray.resize((80,80), Image.Resampling.BILINEAR)
    edges = gray.filter(ImageFilter.FIND_EDGES)
    inner = mask.resize((80,80)).filter(ImageFilter.MinFilter(5))
    edges = Image.composite(edges, Image.new('L',edges.size),inner)
    return sample(mask) + sample(edges.point(lambda v: min(255,v*3)))


def closest(vector, centers):
    def distance(center):
        return sum((a-b)**2 for a,b in zip(vector,b64decode(center))) / len(vector)
    return min((distance(center),species) for species,center in centers.items())

# Ratios are applied to the catalog surface, never to the movement root.
RATIOS = ('width','head','depth','eyes','spacing','ears','tail','legs')
COLORS = ('leftIris','rightIris','paws','earTint')


def rgb(value):
    return '#%02X%02X%02X' % tuple(value)


def sample_colors(image, mask, full):
    from PIL import Image
    swatch = image.resize((72,72),Image.Resampling.BOX)
    area = mask.resize((72,72))
    if full:
        swatch = swatch.crop((12,9,60,61))
        area = area.crop((12,9,60,61))
    pixels = [p for p,m in zip(swatch.get_flattened_data(),area.get_flattened_data()) if m>=150]
    if not pixels:
        pixels = [p for p,m in zip(image.get_flattened_data(),mask.get_flattened_data()) if m]
    colors = Image.new('RGB',(len(pixels),1))
    colors.putdata(pixels)
    q = colors.quantize(colors=10, dither=Image.Dither.NONE)
    palette = q.getpalette()
    ranked = [(n,tuple(palette[i*3:i*3+3])) for n,i in q.getcolors()]
    # A few highlights, pencil edges or a cream belly shouldn't set the main dye.
    def weight(pair):
        n,p = pair
        return (n ** .6) * (1 + (max(p)-min(p))/80)
    primary = max(ranked,key=weight)[1]
    accent = next((p for n,p in sorted(ranked,reverse=True)
                   if max(abs(a-b) for a,b in zip(p,primary))>=62),
                  tuple(round(.55*c+.45*(240 if sum(primary)<485 else 48)) for c in primary))
    return primary, accent


def find_eyes(image, mask):
    """Pair compact dark regions by similar size, height and bilateral placement."""
    gray = image.convert('L')
    w,h = gray.size
    if min(w,h)<16:
        return None
    floor = gray.getextrema()[0]
    threshold = min(88, floor+48)
    grid = gray.load()
    valid = mask.load()
    points = {(x,y) for y in range(int(.08*h),int(h*.72)) for x in range(w)
              if valid[x,y] and grid[x,y]<threshold}
    features = []
    for seed in sorted(points):
        if seed not in points:
            continue
        part = [seed]
        points.remove(part[0])
        for x,y in part:
            for p in ((x-1,y),(x+1,y),(x,y-1),(x,y+1)):
                if p in points:
                    points.remove(p)
                    part.append(p)
        if len(part)<max(4,.00055*w*h):
            continue
        xs,ys = zip(*part)
        dx,dy = max(xs)-min(xs)+1,max(ys)-min(ys)+1
        x,y = (min(xs)+max(xs))/2,(min(ys)+max(ys))/2
        if .19*h<y<.65*h and .15*w<x<.85*w and .24<=dx/dy<2 and dx<.25*w and dy<.29*h:
            features.append((x,y,dx,dy,len(part)))
    best, pair = 0, None
    for a in features:
        for b in features:
            if not (.16*w<b[0]-a[0]<.62*w and abs(a[1]-b[1])<.105*h):
                continue
            similarity = min(a[4],b[4])/max(a[4],b[4])
            if similarity<.22:
                continue
            score = min(a[4],b[4])**.65 * similarity**.4 / (
                1+12*abs(a[1]-b[1])/h+3*abs(a[0]+b[0]-w)/w)
            if score>best:
                best,pair = score,(a,b)
    return pair


def iris(image, eye, default):
    x,y,dx,dy,_ = eye
    r = max(2, round(max(dx,dy)*.78))
    patch = image.crop((round(x)-r,round(y)-r,round(x)+r,round(y)+r))
    colors = [p for p in patch.get_flattened_data() if 52<max(p)<213 and max(p)-min(p)>26]
    if not colors:
        return default
    # Favor colored iris pixels over neighboring fur and the pupil.
    colors = sorted(colors,key=lambda p:max(p)-min(p)+.35*max(p), reverse=True)
    return rgb(tuple(int(median(v)) for v in zip(*colors[:max(3,len(colors)//4)])))


def measure(observed, model, options=None):
    from PIL import Image, ImageFilter
    image, mask, full, pair = observed
    w,h = image.size
    primary = bytes.fromhex(model['primaryColor'][1:])
    like = model['likeness']
    coverage = mask.histogram()[255]/(w*h)
    ink = coverage < .45 and not pair and not full
    widths = []
    for y in range(h):
        box = mask.crop((0,y,w,y+1)).getbbox()
        widths.append((box[2]-box[0])/w if box else 0)
    def band(start,end):
        return median(widths[int(h*start):max(int(h*start)+1,int(h*end))])
    top, center, bottom = band(.04,.21),band(.25,.48),band(.61,.85)
    fit = dict(width=1 if full else (w/h)**.45, head=1.08 if full else 1+.38*(center-bottom),
               depth=1 if full else .8+.31*coverage, eyes=1, spacing=1,
               ears=1 if full else 1.16-.36*top, tail=1 if full else .82+.32*bottom,
               legs=1 if full else 1.15-.25*band(.84,.98))
    if pair:
        a,b = pair
        fit['spacing'] = (b[0]-a[0])/w/.32
        fit['eyes'] = .76+(a[3]+b[3])/h*1.12
    fit = {k:round(limit(v,.8,1.2),3) for k,v in fit.items()}
    tone = like['irisColor']
    fit.update(leftIris=tone,rightIris=tone,paws=model['primaryColor'],earTint=model['primaryColor'])
    if pair and options is None:
        fit.update(leftIris=iris(image,pair[0],tone),rightIris=iris(image,pair[1],tone))
    if not full and not ink and w>=12 and h>=12:
        # Isolate light toes from the rest of the coat and the page.
        toes = [image.getpixel((x,y)) for x in range(w//5,4*w//5)
                for y in range(int(.84*h),int(.96*h)) if mask.getpixel((x,y))]
        if toes:
            feet = tuple(int(median(v)) for v in zip(*toes))
            if min(feet) > 160 and sum(feet) > sum(primary)+110:
                fit['paws'] = rgb(feet)
    if options is not None:
        fit.update(options)
    # A small pigment field, not a photo of a second face. Remove the eyes, silhouette
    # exterior and mouth. Line art is kept as a contrasting chest motif instead.
    paint = Image.new('RGB',image.size,tuple(primary))
    if ink:
        contrast = tuple(round(.28*c+.72*(251 if sum(primary)<510 else 37)) for c in primary)
        paint.paste(contrast,(0,0,w,h),mask)
    else:
        paint.paste(image,mask=mask)
        if pair:
            from PIL import ImageDraw
            brush = ImageDraw.Draw(paint)
            for x,y,dx,dy,_ in pair:
                r = max(dx,dy)*.90
                brush.ellipse((x-r,y-r,x+r,y+r),fill=tuple(primary))
        paint = paint.filter(ImageFilter.GaussianBlur(max(w,h)*(.022 if full else .006)))
    field = paint.resize((40,40),Image.Resampling.BILINEAR)
    # Only small corrections to each ring. Keep joints inside the skin.
    sections = [band(i/8,(i+1)/8) for i in range(8)]
    baseline = median(sections)
    fit['contour'] = [1.0 if full else round(limit(1+(v-baseline)*.32,.88,1.12),3)
                      for v in reversed(sections)]
    fit.update(version=2, pigment=b64encode(field.tobytes()).decode(), ink=ink,
               portrait=full, eyeLine=round(sum(e[1] for e in pair)/(2*h),3) if pair else .4)
    return fit
