"""Bake the canonical stage-one illustrations into rounded, textured Unity figures."""
import hashlib
import io
import json
from pathlib import Path
import struct
import uuid

import numpy as np
from PIL import Image
from scipy import ndimage
from skimage.measure import marching_cubes


ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / "assets/starters-v1"
OUTPUT = ROOT / "unity/Assets/Resources/WildReferences"
SIZE = 400
GRID = 58


def artwork(path):
    with Image.open(path) as original:
        rgba = original.convert("RGBA").resize((SIZE, SIZE), Image.Resampling.LANCZOS)
    image = Image.new("RGB", rgba.size, "white")
    image.paste(rgba, mask=rgba.getchannel("A"))
    pixels = np.asarray(image).astype(np.int16)
    # Keep coloured linework and the whites enclosed by it. A neutral contact
    # shadow belongs to the illustration's paper; the mesh casts a new one.
    mask = (pixels.max(2) - pixels.min(2) > 14) | (pixels.max(2) < 171)
    if rgba.getchannel("A").getextrema()[0] == 0:
        mask &= np.asarray(rgba.getchannel("A")) > 80
    # Some floating figures have a coloured oval shadow only a pixel below the
    # body. Remove that separate component before closing gaps in the linework.
    groups, _ = ndimage.label(mask)
    low = np.where(mask)[0].max() - SIZE*.14
    for i, (ys, xs) in enumerate(ndimage.find_objects(groups), 1):
        if ys.start > low and xs.stop-xs.start > max(SIZE*.15, 2.8*(ys.stop-ys.start)):
            mask[ys, xs] &= groups[ys, xs] != i
    mask = ndimage.binary_closing(mask, iterations=2)
    filled = ndimage.binary_fill_holes(mask)
    gaps, num_gaps = ndimage.label(filled & ~mask)
    sizes = np.bincount(gaps.ravel())
    means = ndimage.mean(pixels.mean(2), gaps, np.arange(1, num_gaps+1))
    # Keep highlights inside the figure, but cut out sizeable patches of blank paper
    # enclosed between wings and ears or inside a curled tail.
    for i in np.flatnonzero((sizes[1:] > SIZE*SIZE*.0013) & (means > 251)):
        filled[gaps == i+1] = False
    # A pale horizontal shadow can touch the toes. Remove its exposed lateral
    # fringes where the space a few pixels above is demonstrably paper.
    above = ndimage.maximum_filter(filled, size=(1,5))
    above = np.roll(above, 7, axis=0)
    lower = np.arange(SIZE)[:,None] > np.where(filled)[0].max() - SIZE*.13
    paper_shadow = lower & ~above & (np.ptp(pixels, axis=2)<36) & (pixels.min(2)>164)
    mask = filled & ~paper_shadow
    labels, count = ndimage.label(mask)
    components = ndimage.find_objects(labels)
    areas = np.bincount(labels.ravel(), minlength=count+1)
    biggest = int(np.argmax(areas[1:])) + 1
    main_bottom = components[biggest-1][0].stop
    for i, (ys, xs) in enumerate(components, 1):
        h, w = ys.stop - ys.start, xs.stop - xs.start
        is_floor = ys.start > main_bottom - SIZE * .06 and w > h * 2.5
        if i != biggest and (areas[i] < 18 or is_floor):
            mask[ys, xs] &= labels[ys, xs] != i
    ys, xs = np.where(mask)
    if len(xs) < SIZE * SIZE * .08:
        raise ValueError(f"Missing subject in {path.name}")
    side = int(max(np.ptp(xs), np.ptp(ys)) + 1) + 14
    x0, y0 = (xs.min()+xs.max()-side)//2, (ys.min()+ys.max()-side)//2
    crop = (x0, y0, x0+side, y0+side)
    alpha = Image.fromarray(mask).crop(crop).resize((SIZE, SIZE), Image.Resampling.NEAREST)
    mask = np.asarray(alpha).astype(bool)
    pixels = np.asarray(image.crop(crop).resize((SIZE, SIZE), Image.Resampling.LANCZOS))
    # Carry paint under the silhouette, so grazing-angle texture filtering never samples paper.
    interior = ndimage.binary_erosion(mask, iterations=1)
    nearest = ndimage.distance_transform_edt(~interior, return_distances=False, return_indices=True)
    pigment = pixels[tuple(nearest)]
    return pigment, mask


def mesh(pigment, mask):
    distance = ndimage.distance_transform_edt(mask) - ndimage.distance_transform_edt(~mask)
    sample = np.linspace(0, SIZE-1, GRID)
    yy, xx = np.meshgrid(sample, sample, indexing="ij")
    field = ndimage.map_coordinates(distance, [yy, xx], order=1) / max(1, distance.max())
    # A signed distance field keeps thin wings and horns thinner than the body.
    # One image supplies a front surface. The convex back uses broad coat colours.
    y = yy / (SIZE-1)
    neck = np.exp(-((y-.575)/.088)**2)
    head = np.exp(-((y-.39)/.20)**2)
    toes = np.exp(-((y-.89)/.075)**2)
    middle = (-.075*head + .028*(1-head) - .105*toes) * np.clip(field*5, 0, 1)
    # Separate the rounded head, narrower neck, belly and feet in profile while
    # keeping every visible outline fixed to this particular source.
    z = np.linspace(-.44, .39, 49)
    offset = z[:,None,None] - middle[None,:,:]
    thickness = np.where(offset<0, .25+.025*head, .305) * (1-.31*neck)
    surface = field[None,:,:] - (offset / thickness)**2
    vertices, faces, _, _ = marching_cubes(surface, level=0, allow_degenerate=False)
    zi, yi, xi = vertices.T
    depth = np.interp(zi, np.arange(len(z)), z)
    u, v = xi/(GRID-1), yi/(GRID-1)
    xyz = np.column_stack([u, -v, depth])
    triangles = xyz[faces]
    volume = np.einsum("ij,ij->i", triangles[:,0], np.cross(triangles[:,1], triangles[:,2])).sum()
    if volume < 0:
        faces = faces[:,::-1]
    paint = pigment.astype(np.float32)
    # Broad local coat tones wrap around the back. Exclude eyes and white paper
    # from that estimate so the side of the head has no second pair of eyes.
    weight = np.clip(np.ptp(paint,axis=2)/45, .06, 1) * np.clip(paint.max(2)/90, .12, 1) * mask
    sigma = SIZE*.065
    back = ndimage.gaussian_filter(paint*weight[:,:,None], (sigma,sigma,0))
    back /= np.maximum(.0001, ndimage.gaussian_filter(weight, sigma)[:,:,None])
    samples = (np.rint(v*(SIZE-1)).astype(int), np.rint(u*(SIZE-1)).astype(int))
    # The artwork wraps across the crest. Fade into the inferred back before the face can repeat.
    radius = np.sqrt(np.maximum(.001, ndimage.map_coordinates(
        np.maximum(field, 0), [yi, xi], order=1)))
    offset = depth - ndimage.map_coordinates(middle, [yi, xi], order=1)
    blend = np.clip((.12 - offset/radius)/.23, 0, 1)
    blend = blend*blend*(3-2*blend)
    encoded = np.empty(len(vertices), dtype=[("uv", "<u2", 2), ("z", "<i2"), ("rgba", "u1", 4)])
    encoded["uv"] = np.rint(np.column_stack([u, 1-v])*65535)
    encoded["z"] = np.rint(depth*32767)
    encoded["rgba"][:,:3] = np.rint(back[samples])
    encoded["rgba"][:,3] = np.rint(255*blend)
    if len(vertices)>65535:
        raise ValueError("Reference mesh exceeds 16-bit indices")
    return encoded, faces.astype("<u2")


def bake(row):
    request = row["request"]
    key = f'{request["species"]}_{request["element"]}_stage1'
    path = SOURCE / (key+".png")
    sha = hashlib.sha256(path.read_bytes()).digest()
    if row["file"] != path.name or request["stage"] != 1 or row["sha256"] != sha.hex():
        raise ValueError(f"Source metadata mismatch for {key}")
    pigment, mask = artwork(path)
    vertices, faces = mesh(pigment, mask)
    photo = io.BytesIO()
    Image.fromarray(pigment).save(photo, format="JPEG", quality=94, subsampling=0, optimize=True)
    jpg = photo.getvalue()
    target = OUTPUT / (key+".bytes")
    header = struct.pack("<4s32sIII", b"NWF1", sha, len(jpg), len(vertices), faces.size)
    target.write_bytes(header + jpg + vertices.tobytes() + faces.tobytes())
    meta = target.with_suffix(".bytes.meta")
    if not meta.exists():
        guid = uuid.uuid5(uuid.NAMESPACE_URL, "notebuddy/wild/starter-v1/"+key).hex
        meta.write_text(f"fileFormatVersion: 2\nguid: {guid}\nTextScriptImporter:\n  externalObjects: {{}}\n"
                        "  userData:\n  assetBundleName:\n  assetBundleVariant:\n", encoding="utf-8")


if __name__ == "__main__":
    OUTPUT.mkdir(parents=True, exist_ok=True)
    rows = json.loads((SOURCE/"manifest.json").read_text(encoding="utf-8"))
    if len({row["file"] for row in rows}) != 72:
        raise ValueError("Expected all 9 species × 8 elements")
    for row in rows:
        bake(row)
    print(f"Baked {len(rows)} reference figures from {SOURCE}")
