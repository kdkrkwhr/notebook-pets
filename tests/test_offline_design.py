from io import BytesIO
import json
from pathlib import Path
import sys
import unittest

from PIL import Image, ImageDraw
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'engine'))
from offline_design import design


CATALOG = json.loads((Path(__file__).resolve().parents[1] /
                      'unity/Assets/Resources/ModularBuddyCatalog.json').read_text('utf-8'))


class OfflineDesignTests(unittest.TestCase):
    def image(self, size, outline=False, paper='white', color='black'):
        image = Image.new('RGBA', (160, 160), paper)
        draw = ImageDraw.Draw(image)
        box = (10, 10, 10+size[0], 10+size[1])
        draw.rectangle(box, outline=color, fill=None if outline else color, width=2)
        stream = BytesIO()
        image.save(stream, 'PNG')
        return stream.getvalue()

    def test_silhouette_uses_all_four_catalog_bodies(self):
        cases = [((70, 70), False, 'RoundMascot'), ((32, 85), False, 'ChibiBiped'),
                 ((90, 40), True, 'WingedFloater'), ((90, 40), False, 'QuadrupedCute')]
        for size, outline, body in cases:
            png = self.image(size, outline)
            _, species, element, model = design(png, CATALOG, 'ko')
            self.assertEqual(model['baseBody'], body)
            self.assertEqual(CATALOG['presets'][species][0], body)
            self.assertEqual(element, 'dark')
            self.assertNotEqual(model['primaryColor'], model['accentColor'])
            for field in ('headPart', 'backPart', 'tailPart', 'marking'):
                self.assertIn(model[field], CATALOG[field])
            self.assertEqual(model, design(png, CATALOG, 'en')[3])

    def test_padding_and_transparency_keep_foreground_colors(self):
        for paper in ('white', (22, 55, 87, 0)):
            _, _, element, model = design(self.image((34, 70), paper=paper, color='#339443'), CATALOG, 'en')
            self.assertEqual((element, model['primaryColor']), ('nature', '#339443'))
