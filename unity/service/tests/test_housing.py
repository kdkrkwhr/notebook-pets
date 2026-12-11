from contextlib import closing
import json
from pathlib import Path
import sqlite3
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import buddy_service as service
from test_buddy_service import drawing, recipe


class HousingTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.store = Path(temp.name)
        draft = service.handle(self.store, dict(op='analyze', image=drawing()), lambda *args: json.dumps(recipe()))
        self.born = service.handle(self.store, dict(op='birth', draftId=draft['draftId'], name='구름이', species='ghost', element='wind'))
        self.request = dict(op='housing', notebookId=self.born['notebookId'], draftId=draft['draftId'])

    def act(self, action, key='nest', rev=0, zone='room', **kwargs):
        return service.handle(self.store, dict(self.request, action=action, itemId=key, revision=rev, zone=zone, **kwargs))

    def test_place_rotate_restore_and_reject_stale_writes(self):
        catalog = self.born['housing']['items']
        self.assertEqual([sum(i['zone'] == zone for i in catalog) for zone in ('room','yard')], [12,36])
        self.assertEqual(sum(item['count'] for item in catalog), 1)
        self.assertFalse(self.act('place', cellX=0, cellZ=0, rotation=0)['accepted'])
        self.assertFalse(self.act('place', cellX=5, cellZ=3, rotation=45)['accepted'])
        self.assertFalse(self.act('place', cellX=True, cellZ=3, rotation=0)['accepted'])
        self.assertFalse(self.act('place', zone='yard', cellX=5, cellZ=3, rotation=0)['accepted'])
        self.assertFalse(self.act('place', key='desk', cellX=5, cellZ=3, rotation=0)['accepted'])
        moved = self.act('place', cellX=5, cellZ=3, rotation=90)
        self.assertTrue(moved['accepted'])
        self.assertFalse(self.act('store')['accepted'])
        reopened = service.handle(self.store, {'op':'load'})
        self.assertEqual(reopened['housing'], moved['housing'])
        self.assertTrue(self.act('store', rev=1)['accepted'])
        self.assertEqual(self.act('status')['housing']['placements'], [])

    def test_shared_purchase_and_footprint(self):
        self.assertFalse(self.act('buy', 'bookshelf')['accepted'])
        with closing(sqlite3.connect(self.store/service.DB_NAME)) as db, db:
            core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
            core['coins'] = 15
            db.execute('UPDATE companion SET core=?', (json.dumps(core),))
        paid = self.act('buy', 'bookshelf')
        self.assertEqual(paid['housing']['coins'], 7)
        self.assertFalse(self.act('buy', 'bookshelf')['accepted'])
        self.assertFalse(self.act('place', 'bookshelf', 1, cellX=1, cellZ=8, rotation=90)['accepted'])
        self.assertTrue(self.act('place', 'bookshelf', 1, cellX=5, cellZ=3, rotation=90)['accepted'])
        self.assertTrue(self.act('buy', 'yard-daisies', 2, 'yard')['accepted'])
        self.assertTrue(self.act('place', 'yard-daisies', 3, 'yard', cellX=15, cellZ=13, rotation=270)['accepted'])
        homes = service.handle(self.store, {'op':'load'})['housing']
        self.assertEqual((homes['coins'], homes['revision'], len(homes['placements'])), (4,4,3))
        self.assertFalse(self.act('store', 'desk', 4)['accepted'])

    def test_village_checkpoints_reopen_with_legacy_housing(self):
        draft = self.born['draftId']
        with closing(sqlite3.connect(self.store / service.DB_NAME)) as db, db:
            core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
            core['coins'] = 15
            db.execute('UPDATE companion SET core=?', (json.dumps(core),))
        self.assertTrue(self.act('place', cellX=5, cellZ=3, rotation=90)['accepted'])
        self.assertTrue(self.act('buy', 'yard-daisies', 1, 'yard')['accepted'])
        self.assertTrue(self.act('place', 'yard-daisies', 2, 'yard', cellX=15, cellZ=13, rotation=270)['accepted'])
        previous = service.handle(self.store, {'op': 'load'})
        for zone, x, z in [('room', -0.25, 2.12), ('yard', -0.88, 2.46),
                           ('yard', 8.12, 1.32), ('yard', 16.25, -0.75),
                           ('yard', 27.2, 1.65), ('yard', -0.88, 2.46)]:
            with self.subTest(zone=zone, x=x, z=z):
                checkpoint = dict(op='position', draftId=draft, zone=zone, x=x, z=z)
                self.assertTrue(service.handle(self.store, checkpoint)['ok'])
                with closing(sqlite3.connect(self.store / service.DB_NAME)) as db:
                    self.assertEqual(db.execute('SELECT zone,x,z FROM companion').fetchone(), (zone,x,z))
                reopened = service.handle(self.store, {'op': 'load'})
                for key in ('draftId', 'notebookId', 'image', 'recipeJson', 'housing'):
                    self.assertEqual(reopened[key], previous[key])
                self.assertEqual((reopened['zone'], reopened['x'], reopened['z']), (zone,x,z))
        for zone, x, z in [('yard', 8, -2), ('yard', 32, 0), ('room', 16, 0)]:
            with self.subTest(zone=zone, x=x, z=z), self.assertRaises(ValueError):
                service.handle(self.store, dict(op='position', draftId=draft, zone=zone, x=x, z=z))
        self.assertEqual(service.handle(self.store, {'op': 'load'}), reopened)
