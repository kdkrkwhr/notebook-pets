"""Check the Windows wild catalog without requiring Unity or the art baking tools."""
import hashlib
import json
from pathlib import Path
import struct
import unittest


class WildReferenceTests(unittest.TestCase):
    def test_every_notebook_encounter_has_its_own_baked_figure(self):
        root = Path(__file__).resolve().parents[3]
        sources = root / "assets/starters-v1"
        resources = root / "unity/Assets/Resources/WildReferences"
        manifest = json.loads((sources / "manifest.json").read_text(encoding="utf-8"))
        keys = {entry["request"]["key"] for entry in manifest}
        self.assertEqual(72, len(keys))
        self.assertEqual(keys, {p.stem for p in resources.glob("*.bytes")})
        for entry in manifest:
            with self.subTest(reference=entry["file"]):
                source = sources / entry["file"]
                digest = hashlib.sha256(source.read_bytes()).hexdigest()
                self.assertEqual(entry["sha256"], digest)
                asset = resources / (source.stem + ".bytes")
                with asset.open("rb") as f:
                    magic, origin, image_bytes, vertices, indices = struct.unpack("<4s32sIII", f.read(48))
                    self.assertEqual((b"NWF1", digest), (magic, origin.hex()))
                    self.assertEqual(b"\xff\xd8", f.read(2))
                self.assertGreater(vertices, 200)
                self.assertEqual(indices % 3, 0)
                self.assertEqual(asset.stat().st_size, 48 + image_bytes + vertices*10 + indices*2)
