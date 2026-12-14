"""Versioned, offline figurine mapper for the Windows player."""
from colorsys import rgb_to_hsv
from reference_fit import subject, descriptor, closest, find_eyes, rgb, sample_colors, measure

VERSION = 2


def classify(image, mask, full, pair, catalog, element):
    w,h = image.size
    density = mask.histogram()[255]/(w*h)
    # For full-frame pictures the frame is not the subject's silhouette.
    if full:
        return 'mammal' if pair else 'ghost'
    if density < .45 and not pair:
        return 'ghost'
    score, species = closest(descriptor(image,mask), catalog['profiles'])
    if score < 4600:
        return species
    if w/h < .63:
        return 'monster' if pair else 'plant'
    if w/h > 1.48:
        return 'mammal' if pair else 'reptile'
    return 'mammal' if pair else 'plant' if element=='nature' else 'ghost'


def reference(png):
    image,mask,full = subject(png)
    return image, mask, full, find_eyes(image,mask)


def design(png, catalog, language):
    image,mask,full,pair = reference(png)
    primary,accent = sample_colors(image,mask,full)
    hue,saturation,light = rgb_to_hsv(*(c/255 for c in primary))
    if saturation < .18:
        element = 'dark' if light < .36 else 'light' if light > .7 else 'earth'
    else:
        element = ('fire','thunder','nature','nature','wind','water','dark','fire')[int(hue*8)%8]
    species = classify(image,mask,full,pair,catalog,element)
    body,head,back,tail = catalog['presets'][species]
    if species == 'machine':
        head = 'Headset'
    face = {'bird':'Beak','mammal':'ShortMuzzle','dragon':'ShortMuzzle'}.get(species,'Soft')
    animal = species == 'mammal'
    if animal:
        # Look for two separate protrusions above the head.
        w,h = mask.size
        row = list(mask.crop((0,int(.13*h),w,int(.13*h)+1)).get_flattened_data())
        tips = sum(v and not u for u,v in zip([0]+row,row))
        if full or tips>=2:
            head,tail = ('RabbitEars','BunnyTail') if not full and w/h<.72 else ('CatEars','CatTail')
    # Pigment count conveys no information about spots. Use a regional color
    # field for drawings and require directional contrast for a striped coat.
    marking = 'Plain'
    if animal and full:
        values = list(image.convert('L').resize((46,24)).get_flattened_data())
        strokes = sum(values[i]+22 < min(values[i-2],values[i+2]) for y in range(7)
                      for i in range(y*46+11,y*46+34))
        if strokes>=5:
            marking = 'Stripes'
    dark = rgb(tuple(int(c*.52) for c in primary))
    like = dict(posture='Compact',face=face,fringe='None',whiskers='Fine' if animal else 'None',
                irisColor='#59423B',detailColor=rgb(accent),markColor=dark)
    model = dict(baseBody=body,headPart=head,backPart=back,tailPart=tail,marking=marking,
                 primaryColor=rgb(primary),accentColor=rgb(accent),likeness=like)
    model['fit'] = measure((image,mask,full,pair),model)
    return ('Pebble' if language=='en' else '조약돌'),species,element,model
