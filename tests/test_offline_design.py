from io import BytesIO
from pathlib import Path
import sys
import unittest

from PIL import Image, ImageDraw
ROOT = Path(__file__).resolve().parents[1]
sys.path[:0] = [str(ROOT / 'engine'), str(ROOT / 'unity/service')]
from modular_catalog import catalog
from offline_design import design


# Cover exactly the mapper input used by the packaged player, including shape_profiles.
CATALOG = catalog()


class OfflineDesignTests(unittest.TestCase):
    def image(self, size, outline=False, paper='white', color='black'):
        image = Image.new('RGBA', (160, 160), paper)
        draw = ImageDraw.Draw(image)
        box = (10, 10, 10+size[0], 10+size[1])
        draw.rectangle(box, outline=color, fill=None if outline else color, width=2)
        stream = BytesIO()
        image.save(stream, 'PNG')
        return stream.getvalue()

    def test_unmatched_silhouettes_use_the_version_two_fallback(self):
        cases = [((70, 70), False, 'ghost'), ((32, 85), False, 'plant'),
                 ((90, 40), True, 'ghost'), ((90, 40), False, 'reptile')]
        for size, outline, kind in cases:
            png = self.image(size, outline)
            _, species, element, model = design(png, CATALOG, 'ko')
            self.assertEqual(species, kind)
            self.assertEqual(model['baseBody'], CATALOG['presets'][species][0])
            self.assertEqual(element, 'dark')
            self.assertEqual(model, design(png, CATALOG, 'en')[3])

    def test_reference_profiles_cover_all_four_catalog_bodies(self):
        cases = [('ghost', 'RoundMascot'), ('dragon', 'ChibiBiped'),
                 ('bird', 'WingedFloater'), ('mammal', 'QuadrupedCute')]
        self.assertEqual(set(CATALOG['bodies']), {body for _, body in cases})
        for expected, body in cases:
            png = (ROOT / 'assets/starters-v1' / f'{expected}_dark_stage1.png').read_bytes()
            _, species, _, model = design(png, CATALOG, 'ko')
            self.assertEqual(species, expected)
            self.assertEqual(model['baseBody'], body)
            self.assertEqual(CATALOG['presets'][species][0], body)
            self.assertNotEqual(model['primaryColor'], model['accentColor'])
            for field in ('headPart', 'backPart', 'tailPart', 'marking'):
                self.assertIn(model[field], CATALOG[field])
            self.assertEqual(model, design(png, CATALOG, 'en')[3])

    def test_padding_and_transparency_keep_foreground_colors(self):
        for paper in ('white', (22, 55, 87, 0)):
            _, _, element, model = design(self.image((34, 70), paper=paper, color='#339443'), CATALOG, 'en')
            self.assertEqual((element, model['primaryColor']), ('nature', '#339443'))
