import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import Mock
from contextlib import closing
import sqlite3
import hashlib

from test_buddy_service import drawing, recipe, service
import modular_catalog
import offline_design


class ReferenceTests(unittest.TestCase):
    def setUp(self):
        scratch = TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        self.store = Path(scratch.name)
        self.no_ai = Mock(side_effect=AssertionError('unexpected model call'))

    def call(self, op, **kwargs):
        return service.handle(self.store, dict(op=op, **kwargs), self.no_ai)

    def test_independent_subject_shape_and_spatial_pigments(self):
        from PIL import Image
        from io import BytesIO
        def observe(size, left):
            img = Image.new('RGBA',size,'white')
            img.paste('#984020',(1,1,size[0]-1,size[1]-1))
            start = 1 if left else size[0]-10
            img.paste('#2076BB',(start,8,start+9,20))
            stream = BytesIO()
            img.save(stream,'PNG')
            return offline_design.design(stream.getvalue(),modular_catalog.catalog(),'en')[3]
        a,b = (observe((54,48),left) for left in [True,False])
        self.assertTrue(a['fit']['pigment'] != b['fit']['pigment'])
        self.assertNotEqual(a['fit']['width'],observe((29,54),False)['fit']['width'])
        self.assertNotEqual(a['marking'],'Spots')

    def test_measured_ai_draft_bounds_and_confirm_once(self):
        self.call('set-ai',provider='claude')
        data = recipe()
        data['proportions'] = dict(width=42,eyes=1.2,leftIris='#ffBB01',rightIris='#257811',legs=-1)
        infer = Mock(return_value=json.dumps(data))
        saved = service.handle(self.store,dict(op='analyze',image=drawing()),infer)
        fit = json.loads(saved['recipeJson'])['modular']['fit']
        self.assertEqual((fit['eyes'],fit['leftIris'],fit['rightIris']),(1.2,'#FFBB01','#257811'))
        self.assertLessEqual(fit['width'],1.2)
        self.assertGreaterEqual(fit['legs'],.8)
        self.assertEqual(self.call('load')['recipeJson'],saved['recipeJson'])
        infer.assert_called_once()

    def test_tuning_is_atomic_and_does_not_change_the_original_art(self):
        draft = self.call('analyze',image=drawing())
        choice = dict(draftId=draft['draftId'],name='One',species=draft['species'],element=draft['element'])
        for invalid in [dict(headPart=1+len(modular_catalog.catalog()["headPart"])),dict(eyes=-1),dict(width=True),dict(coins=10),dict(style=1.5)]:
            with self.assertRaises(ValueError):
                self.call('birth',**choice,appearanceTuning=json.dumps(invalid))
        self.assertEqual(self.call('load')['recipeJson'],draft['recipeJson'])
        value = dict(style=1,headPart=3,tailPart=2,paint=1,eyes=3,width=4)
        choice['appearanceTuning'] = json.dumps(value)
        born = self.call('birth',**choice)
        self.assertEqual(born['image'],draft['image'])
        self.assertEqual(json.loads(born['recipeJson'])['modular']['tuning'],value)
        self.assertEqual(self.call('birth',**choice)['recipeJson'],born['recipeJson'])
        self.assertEqual(self.call('load')['recipeJson'],born['recipeJson'])
        with self.assertRaises(ValueError):
            self.call('birth',**dict(choice,appearanceTuning='{}'))

    def test_confirmed_v1_does_not_change_when_reopened(self):
        draft = self.call('analyze',image=drawing())
        with closing(sqlite3.connect(self.store/service.DB_NAME)) as db,db:
            old = json.loads(db.execute('SELECT design FROM basic_figurines').fetchone()[0])
            del old['fit'],old['likeness']
            raw = json.dumps(old)
            db.execute('UPDATE basic_figurines SET design=?,design_hash=?,mapper_version=1',
                       (raw,hashlib.sha256(raw.encode()).hexdigest()))
        legacy = self.call('load')
        self.assertTrue(legacy['canRemap'])
        before = legacy['recipeJson']
        self.call('birth',draftId=draft['draftId'],name='First',species=draft['species'],element=draft['element'])
        self.assertEqual(self.call('load')['recipeJson'],before)
        self.assertEqual(self.call('load')['mapperVersion'],1)
        self.assertFalse(self.call('load')['canRemap'])
