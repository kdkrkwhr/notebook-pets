import base64
from copy import deepcopy
from contextlib import redirect_stdout
from io import BytesIO, StringIO
from pathlib import Path
import runpy
from types import SimpleNamespace
import tempfile
import unittest

from PIL import Image


driver = runpy.run_path(str(Path(__file__).resolve().parents[1]/'Smoke-Player.py'))
Smoke = driver['Smoke']
upload_evidence = driver['upload_evidence']


class InputRecorder(Smoke):
    def __init__(self, root):
        self.out = root
        self.checkpoint, self.actions = {}, []
        self.checkpoint_file = root/'checkpoint.json'
        self.upload = root/'fixture.png'
        self.analyze_clicks = 0
        self.args = SimpleNamespace(provider='claude', cli_path=Path(__file__), model='selected-model')
        self.saved = dict(configured=False, active='claude', claude=dict(path='', model=''), codex=dict(path='', model=''))
        self.data = dict(provider='claude', settingsOpen=False, working='', settingsStatus='', uploadMode=False,
                         uploadReady=False, hasInk=False, canUndo=False)
        self.proc = SimpleNamespace(pid=10)
        self.desktop = SimpleNamespace(replace_text=self.type_value, select_file=self.choose_file)

    def state(self):
        return dict(self.data)

    def persisted(self):
        return dict(settings=deepcopy(self.saved), phase='empty')

    def select(self, provider):
        p = self.saved[provider]
        self.data.update(settingsProvider=provider, settingsModel=p['model'], settingsPath=p['path'])

    def click(self, key):
        self.actions.append(key)
        if key == 'settings.open':
            self.data['settingsOpen'] = True
            self.select(self.saved['active'])
        elif key == 'settings.close':
            self.data['settingsOpen'] = False
        elif key in ('settings.claude', 'settings.codex'):
            self.select(key.split('.')[1])
        elif key in ('settings.path', 'settings.model'):
            self.focus = 'settingsPath' if key.endswith('path') else 'settingsModel'
        elif key == 'settings.save':
            provider = self.data['settingsProvider']
            self.saved[provider] = dict(path=self.data['settingsPath'], model=self.data['settingsModel'])
            self.saved.update(configured=True, active=provider)
            self.data.update(provider=provider, settingsOpen=False)
        elif key == 'settings.check':
            self.data['settingsStatus'] = '로그인 확인 완료'
        elif key == 'mode.upload':
            self.data['uploadMode'] = True
        elif key == 'upload.edit':
            self.data.update(uploadMode=False, hasInk=True, canUndo=True)
        elif key == 'undo':
            self.data.update(hasInk=False, canUndo=False)
        elif key != 'import':
            raise AssertionError('Unexpected input: ' + key)

    def type_value(self, text):
        self.data[self.focus] = text

    def choose_file(self, pid, path, wait):
        assert pid == self.proc.pid and path == self.upload
        self.actions.append('native-open')
        self.data['uploadReady'] = True

    def observe(self, predicate, label, timeout=35):
        assert predicate(self.data), label
        return dict(self.data)

    def capture(self, label):
        self.actions.append('capture.' + label)

    def stop(self):
        self.actions.append('stop')

    def launch(self, phase):
        self.actions.append('launch.' + phase)
        self.data.update(provider=self.saved['active'], settingsOpen=False)
        return dict(self.data)


class SourceAndProfileTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.smoke = InputRecorder(self.root)

    def test_upload_is_an_independent_input_even_after_editing_copy(self):
        self.smoke.prepare_upload()
        self.assertEqual(self.smoke.actions.count('native-open'), 1)
        self.assertIn('upload.edit', self.smoke.actions)
        self.assertFalse(self.smoke.data['hasInk'])
        self.assertTrue(self.smoke.data['uploadReady'] and self.smoke.data['uploadMode'])
        self.assertNotIn('analyze', self.smoke.actions)

    def test_settings_cancel_check_restart_and_final_active_selection(self):
        self.smoke.configure()
        self.assertEqual(self.smoke.actions.count('settings.check'), 1)
        self.assertEqual(self.smoke.actions.count('settings.save'), 2)
        self.assertEqual(self.smoke.actions.count('launch.empty'), 2)
        self.assertEqual(self.smoke.saved['codex']['model'], 'qa-stored-model')
        self.assertEqual(self.smoke.saved['claude'], dict(path=str(Path(__file__).resolve()), model='selected-model'))
        self.assertEqual(self.smoke.saved['active'], 'claude')
        self.assertNotIn('analyze', self.smoke.actions)

    def test_explicit_analysis_uses_only_the_selected_input(self):
        for mode in ('drawing', 'upload'):
            with self.subTest(mode=mode):
                smoke = InputRecorder(self.root)
                smoke.args.resume = False
                smoke.args.timeout = 1
                smoke.configure = lambda: None
                if mode == 'upload':
                    Image.new('RGBA', (71, 53), (40, 48, 61, 100)).save(smoke.upload)
                else:
                    smoke.upload = None
                smoke.draw = lambda: smoke.data.update(hasInk=True)
                original_click = smoke.click
                def click(control):
                    if control == 'mode.draw':
                        smoke.data['uploadMode'] = False
                    elif control == 'analyze':
                        smoke.actions.append(control)
                        smoke.data.update(phase='draft', draftId='record', preview=True)
                    else:
                        original_click(control)
                smoke.click = click
                smoke.persisted = lambda: dict(phase='draft', draftId='record')
                with redirect_stdout(StringIO()):
                    smoke.analyze_once()
                self.assertEqual(smoke.actions.count('analyze'), 1)
                ready = smoke.checkpoint['analysisInput']
                self.assertEqual(ready['canvasHasInk'], mode == 'drawing')
                self.assertEqual(ready['uploadReady'], mode == 'upload')

    def test_non_square_upload_verifies_every_rgba_pixel_even_when_resuming(self):
        src = Image.new('RGBA', (179, 63), (34, 52, 87, 55))
        src.putpixel((23, 27), (200, 18, 23, 220))
        src.save(self.smoke.upload)
        expected = upload_evidence(self.smoke.upload)
        self.assertEqual(expected['size'], [179, 63])
        self.smoke.remember(input=expected)
        buf = BytesIO()
        src.save(buf, format='PNG', compress_level=0)
        raw = dict(image=base64.b64encode(buf.getvalue()).decode(), draftId='fixture', recipeJson='{}')
        self.smoke.upload = None
        self.smoke.verify_drawing(raw)
        src.putpixel((23, 27), (200, 18, 23, 219))
        buf = BytesIO()
        src.save(buf, format='PNG')
        raw['image'] = base64.b64encode(buf.getvalue()).decode()
        with self.assertRaisesRegex(AssertionError, 'RGBA pixels'):
            self.smoke.verify_drawing(raw)

    def test_exif_rotation_changes_expected_upload_shape(self):
        path = self.root/'camera.jpg'
        exif = Image.Exif()
        exif[274] = 6
        Image.new('RGB', (213, 131), (114, 17, 67)).save(path, exif=exif)
        expected = upload_evidence(path)
        self.assertEqual(expected['sourceSize'], [213, 131])
        self.assertEqual(expected['size'], [131, 213])


if __name__ == '__main__':
    unittest.main()
