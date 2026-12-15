import json
import sqlite3
from contextlib import closing
from io import BytesIO
import tempfile
import unittest
from pathlib import Path
from unittest.mock import Mock

from PIL import Image
from test_buddy_service import assert_reloaded_notebook, drawing, recipe, service
import modular_catalog


class ModularCatalogTests(unittest.TestCase):
    def test_pixel_hints_ignore_paper_ink_and_transparency(self):
        im = Image.new('RGBA', (32, 32), 'white')
        im.paste('#10203000', (0, 0, 32, 10))
        im.paste('#020302', (0, 10, 32, 18))
        im.paste('#42B190', (0, 18, 32, 26))
        im.paste('#E38939', (3, 26, 25, 32))
        buf = BytesIO()
        im.save(buf, 'PNG')
        self.assertEqual(modular_catalog.pigment_hints(buf.getvalue()), ['#42B190', '#E38939'])
        im = Image.new('RGB', (10, 10), 'white')
        im.paste('black', (1, 1, 5, 5))
        buf = BytesIO()
        im.save(buf, 'PNG')
        self.assertEqual(modular_catalog.pigment_hints(buf.getvalue()), [])

    def test_fitting_and_gear_follow_confirmed_species_after_restart(self):
        with tempfile.TemporaryDirectory() as folder:
            service.handle(folder, dict(op="set-ai", provider="claude"))
            ai = Mock(return_value=json.dumps(recipe()))
            draft = service.handle(folder, dict(op='analyze',image=drawing()), ai)
            self.assertIn('Local pigment hints: #0000FF', ai.call_args.args[2])
            self.assertIn('QuadrupedCute', ai.call_args.args[2])
            self.assertEqual(set(service.rules()['species']),set(modular_catalog.catalog()['presets']))
            born = service.handle(folder,dict(op='birth',draftId=draft['draftId'],species='machine',
                                              element='fire',name='Gear'), ai)
            self.assertTrue(born['adventure']['wardrobe']['hasHand'])
            assert_reloaded_notebook(self, born, lambda: service.handle(folder, dict(op='load'), ai))
            self.assertEqual(('machine','fire'),(born['species'],born['element']))
            original = json.loads(born['recipeJson'])['modular']
            self.assertEqual((original['sourceSpecies'],original['baseBody']), ('ghost','RoundMascot'))
            ai.assert_called_once()

    def test_v1_catalog_draft_can_be_upgraded_once_without_replacing_its_art(self):
        import hashlib
        with tempfile.TemporaryDirectory() as folder:
            service.handle(folder, dict(op="set-ai", provider="claude"))
            ai = Mock(return_value=json.dumps(recipe()))
            created = service.handle(folder, dict(op='analyze', image=drawing()), ai)
            with closing(sqlite3.connect(Path(folder)/service.DB_NAME, isolation_level=None)) as db:
                old = modular_catalog.checked(recipe())
                del old['likeness']
                raw = json.dumps(old, separators=(',', ':'))
                db.execute('UPDATE modular_figurines SET design=?, design_hash=?',
                           (raw, hashlib.sha256(raw.encode()).hexdigest()))
            previous = service.handle(folder, dict(op='load'), ai)
            self.assertTrue(previous['canRemap'])
            refresh = dict(op='refresh-design', draftId=previous['draftId'], notebookId=previous['notebookId'])
            upgraded = service.handle(folder, refresh, ai)
            self.assertEqual(upgraded['image'], created['image'])
            self.assertFalse(upgraded['canRemap'])
            self.assertEqual(json.loads(upgraded['recipeJson'])['modular']['likeness'], recipe()['likeness'])
            self.assertEqual(upgraded, service.handle(folder, refresh, ai))
            self.assertEqual(ai.call_count, 2)

    def test_new_generation_requires_a_complete_reference_profile(self):
        from appearance import parse_analysis
        for key, value in [('posture','CoilXYZ'), ('face',None), ('irisColor','gray')]:
            model = recipe()
            model['likeness'][key] = value
            with self.assertRaises(ValueError):
                parse_analysis(json.dumps(model), service.rules())
        legacy = recipe()
        del legacy['likeness']
        self.assertNotIn('likeness', modular_catalog.checked(legacy))
        with self.assertRaises(ValueError):
            parse_analysis(json.dumps(legacy), service.rules())

    def test_old_ai_draft_requires_explicit_conversion_and_keeps_its_original(self):
        with tempfile.TemporaryDirectory() as folder:
            service.handle(folder, dict(op="set-ai", provider="claude"))
            ai = Mock(return_value=json.dumps(recipe()))
            draft = service.handle(folder, dict(op='analyze',image=drawing()), ai)
            service.handle(folder, dict(op='load'))
            with closing(sqlite3.connect(Path(folder)/service.DB_NAME, isolation_level=None)) as db:
                db.execute('DELETE FROM modular_figurines')
            old = service.handle(folder,dict(op='load'), ai)
            self.assertTrue(old['canRemap'])
            self.assertFalse(old['needsAiDesign'])
            self.assertEqual(json.loads(old['recipeJson'])['designSource'],'ai-reference-v1')
            refresh = dict(op='refresh-design',draftId=old['draftId'],notebookId=old['notebookId'])
            new = service.handle(folder,refresh,ai)
            self.assertFalse(new['canRemap'])
            self.assertEqual(new['image'],old['image'])
            self.assertEqual(new['draftId'],draft['draftId'])
            self.assertEqual(json.loads(new['recipeJson'])['designSource'],'modular-v1')
            self.assertEqual(service.handle(folder,refresh,ai),new)
            self.assertEqual(ai.call_count,2)
