"""Regression checks for the smoke driver's read-only resume entry point."""
import base64
from contextlib import redirect_stdout
from io import StringIO
import json
from pathlib import Path
import runpy
import tempfile
from types import SimpleNamespace
import unittest


Smoke = runpy.run_path(str(Path(__file__).resolve().parents[1] / 'Smoke-Player.py'))['Smoke']
PNG = b'\x89PNG\r\n\x1a\n' + b'\x00\x00\x00\rIHDR' + (512).to_bytes(4, 'big') * 2


class RecordedDesktop(Smoke):
    def __init__(self, root, phase):
        self.out = root
        self.run_dir = root/'resume-attempt'
        self.frames = self.run_dir/'frames'
        self.frames.mkdir(parents=True)
        self.checkpoint_file = root/'smoke-checkpoint.json'
        self.checkpoint = {}
        self.args = SimpleNamespace(resume=True, name='잉크별')
        self.analyze_clicks = self.launches = 0
        self.actions = []
        self.data = dict(phase=phase, draftId='saved-draft', name='보리', species='mammal', element='fire',
                         settingsOpen=False, settingsProvider='claude', provider='claude',
                         preview=True, x=1, z=1, zone='room' if phase == 'born' else 'yard',
                         recipeJson='saved recipe', image=base64.b64encode(PNG).decode())
        self.desktop = SimpleNamespace(replace_text=lambda value: self.data.update(name=value))

    def persisted(self):
        return dict(self.data)

    def launch(self, phase):
        assert self.data['phase'] == phase
        self.launches += 1
        self.actions.append('launch.' + phase)
        return dict(self.data)

    def stop(self):
        pass

    def observe(self, predicate, message, timeout=35):
        self.data['working'] = ''
        assert predicate(self.data), message
        return dict(self.data)

    def capture(self, label):
        (self.frames/(label + '.png')).write_bytes(PNG)

    def click(self, control):
        self.actions.append(control)
        if control == 'analyze':
            raise AssertionError('Resume must never click Analyze.')
        if control in ('settings.open', 'settings.close'):
            self.data['settingsOpen'] = control == 'settings.open'
        if control == 'species.next':
            self.data['species'] = 'bird'
        if control == 'element.next':
            self.data['element'] = 'water'
        if control == 'confirm':
            self.data.update(phase='born', zone='yard')
        if control == 'door':
            self.data['zone'] = 'room' if self.data['zone'] == 'yard' else 'yard'

    def walk(self, zone):
        assert self.data['zone'] == zone
        self.data['x'] += 1.3
        return dict(self.data)


class SmokeResumeTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        (self.root/'frames').mkdir()
        (self.root/'frames'/'04-preview.png').write_bytes(b'original captured frame')
        (self.root/'drawing.png').write_bytes(PNG)

    def test_draft_and_born_resume_without_analyzing_or_replacing_prior_evidence(self):
        for phase in ('draft', 'born'):
            with self.subTest(phase=phase):
                root = self.root/phase
                root.mkdir()
                smoke = RecordedDesktop(root, phase)
                (root/'drawing.png').write_bytes(PNG)
                (root/'frames').mkdir()
                old_frame = root/'frames'/'04-preview.png'
                old_frame.write_bytes(b'original captured frame')
                with redirect_stdout(StringIO()):
                    smoke.run()
                report = json.loads((smoke.run_dir/'report.json').read_text('utf-8'))
                self.assertEqual(report['analyzeClicksThisRun'], 0)
                self.assertEqual(report['resumedFrom'], phase)
                self.assertEqual(smoke.actions.count('confirm'), int(phase == 'draft'))
                self.assertEqual(report['confirmedReviewRecorded'], phase == 'draft')
                self.assertEqual((root/'drawing.png').read_bytes(), PNG)
                self.assertEqual(old_frame.read_bytes(), b'original captured frame')

    def test_empty_resume_stops_before_opening_player(self):
        smoke = RecordedDesktop(self.root, 'empty')
        with self.assertRaisesRegex(AssertionError, 'Resume never invokes AI'):
            smoke.run()
        self.assertFalse(smoke.actions)

    def test_mismatched_drawing_aborts_and_preserves_archive(self):
        smoke = RecordedDesktop(self.root, 'draft')
        archive = self.root/'drawing.png'
        archive.write_bytes(b'previous evidence')
        with self.assertRaisesRegex(AssertionError, 'Archived drawing changed'):
            smoke.run()
        self.assertEqual(archive.read_bytes(), b'previous evidence')
        self.assertFalse(smoke.actions)


if __name__ == '__main__':
    unittest.main()
