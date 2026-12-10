"""Convert the authored static hideout GLBs to native Unity mesh streams.

Run: python convert_hideout.py PATH_TO_BUDDY_3D_DIST
Requires NumPy only at conversion time. The Windows player reads the bundled
streams directly and has no glTF, Python or package-server dependency for them.
"""
import argparse
import io
import json
import struct
from pathlib import Path

import numpy as np


def convert(source, target):
    raw = source.read_bytes()
    magic, version, size, json_size, kind = struct.unpack_from("<4sIII4s", raw)
    assert (magic, version, size, kind) == (b"glTF", 2, len(raw), b"JSON")
    model = json.loads(raw[20:20 + json_size])
    blob = memoryview(raw)[28 + json_size:]
    output = io.BytesIO()

    def write(fmt, *values):
        output.write(struct.pack("<" + fmt, *values))

    def array(index):
        a = model["accessors"][index]
        view = model["bufferViews"][a["bufferView"]]
        dtype = {5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]]
        width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
        stride = view.get("byteStride", np.dtype(dtype).itemsize * width)
        return np.ndarray((a["count"], width), dtype, buffer=blob,
                          offset=view.get("byteOffset", 0) + a.get("byteOffset", 0),
                          strides=(stride, np.dtype(dtype).itemsize))

    output.write(b"NBW1")
    textures = model["textures"]
    write("i", len(textures))
    for tex in textures:
        image = model["images"][tex["source"]]
        assert image["mimeType"] == "image/png"
        view = model["bufferViews"][image["bufferView"]]
        sampler = model["samplers"][tex["sampler"]]
        assert sampler["wrapS"] == sampler["wrapT"]
        write("Bi", int(sampler["wrapS"] == 10497), view["byteLength"])
        offset = view.get("byteOffset", 0)
        output.write(blob[offset:offset + view["byteLength"]])

    materials = model["materials"]
    write("i", len(materials))
    for mat in materials:
        tex = mat["pbrMetallicRoughness"].get("baseColorTexture", {})
        write("iBf", tex.get("index", -1), {"OPAQUE": 0, "MASK": 1, "BLEND": 2}
              [mat.get("alphaMode", "OPAQUE")], mat.get("alphaCutoff", .5))

    pieces = []

    def visit(index, parent, path):
        node = model["nodes"][index]
        assert not any(key in node for key in ("rotation", "scale", "translation"))
        transform = parent @ np.array(node.get("matrix", np.eye(4))).reshape(4, 4).T
        name = node.get("name")
        path = (*path, name) if name else path
        if "mesh" in node:
            for prim in model["meshes"][node["mesh"]]["primitives"]:
                assert prim.get("mode", 4) == 4
                pieces.append(("/".join(path), transform, prim))
        for child in node.get("children", []):
            visit(child, transform, path)

    # Mirror Z into Unity world space. Treat node transforms, surface normals
    # and winding consistently, including authored reflected props.
    for index in model["scenes"][model.get("scene", 0)]["nodes"]:
        visit(index, np.diag([1., 1., -1., 1.]), ())
    write("i", len(pieces))
    triangles = 0
    for path, transform, prim in pieces:
        att = prim["attributes"]
        pos = array(att["POSITION"]) @ transform[:3, :3].T + transform[:3, 3]
        normal = array(att["NORMAL"]) @ np.linalg.inv(transform[:3, :3])
        normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-12)
        uv = array(att["TEXCOORD_0"]).copy() if "TEXCOORD_0" in att else np.zeros((len(pos), 2))
        pbr = materials[prim["material"]]["pbrMetallicRoughness"]
        mapping = pbr.get("baseColorTexture", {}).get("extensions", {}).get("KHR_texture_transform", {})
        assert not mapping.get("rotation")
        uv *= mapping.get("scale", [1, 1])
        uv += mapping.get("offset", [0, 0])
        uv[:, 1] = 1 - uv[:, 1]
        color = np.ones((len(pos), 4))
        if "COLOR_0" in att:
            col = array(att["COLOR_0"])
            color[:, :col.shape[1]] = col
        color *= pbr.get("baseColorFactor", [1, 1, 1, 1])
        rgb = color[:, :3]
        color[:, :3] = np.where(rgb <= .0031308, 12.92 * rgb, 1.055 * rgb ** (1 / 2.4) - .055)
        indices = array(prim["indices"]).reshape(-1, 3)
        if np.linalg.det(transform[:3, :3]) < 0:
            indices = indices[:, [0, 2, 1]]
        assert len(pos) <= 65535 and indices.max() < len(pos)
        name = path.encode("utf8")
        write("i", len(name))
        output.write(name)
        is_portrait = "나의 첫 그림" in path and "TEXCOORD_0" in att
        write("iBii", prim["material"], int(is_portrait), len(pos), indices.size)
        for channel in (pos, normal, uv):
            output.write(channel.astype("<f4").tobytes())
        output.write(np.rint(np.clip(color, 0, 1) * 255).astype("u1").tobytes())
        output.write(indices.astype("<u2").tobytes())
        triangles += len(indices)
    target.write_bytes(output.getvalue())
    print(f"{target.name}: {len(pieces)} meshes, {triangles} triangles, {len(textures)} textures")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dist", type=Path)
    args = parser.parse_args()
    out = Path(__file__).resolve().parents[2] / "Assets" / "Resources" / "Hideout"
    out.mkdir(parents=True, exist_ok=True)
    for glb, zone in (("garden", "yard"), ("room", "room")):
        convert(args.dist / f"hideout-{glb}.glb", out / f"{zone}.bytes")
