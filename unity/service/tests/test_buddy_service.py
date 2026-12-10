import base64
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
from io import BytesIO
import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import sys
import tempfile
from threading import Event
import unittest
from unittest.mock import Mock

from PIL import Image

SERVICE = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SERVICE))
import buddy_service as service


def drawing(color='blue'):
    image = Image.new('RGB', (16, 16), 'white')
    image.paste(color, (3, 4, 12, 13))
    stream = BytesIO()
    image.save(stream, format='PNG')
    return base64.b64encode(stream.getvalue()).decode('ascii')


def recipe():
    return dict(name='구름이', species='ghost', element='wind', gait='hover', parts=[
        dict(name='몸', shape='drop', joint='body', color='#3366ff', p=[0, 1, 0], s=[1, 2, 1]),
        dict(name='입', shape='stroke', joint='body', color='#112233', points=[
            [-.1, 1, .45], [0, .97, .49], [.1, 1, .45]], radius=.02)])


class BuddyTests(unittest.TestCase):
    def setUp(self):
        self.scratch = tempfile.TemporaryDirectory()
        self.addCleanup(self.scratch.cleanup)
        self.root = Path(self.scratch.name)
        self.infer = Mock(return_value=json.dumps(recipe(), ensure_ascii=False))
        self.request = dict(op='analyze', image=drawing(), provider='claude')

    def call(self, request):
        return service.handle(self.root, request, self.infer)

    def child(self, request, fixture_path=None):
        exe = os.environ.get('BUDDY_SERVICE_TEST_EXE')
        cmd = [exe] if exe else [sys.executable, str(SERVICE / 'buddy_service.py')]
        # Even a regression that attempts another inference cannot discover
        # the developer's real CLI installation or account in this test.
        env = dict(os.environ, PATH=str(self.root), USERPROFILE=str(self.root), HOME=str(self.root))
        if fixture_path:
            env['PATH'] = fixture_path
        proc = subprocess.run([*cmd, '--store', str(self.root)], capture_output=True, timeout=30,
                              input=json.dumps(request, ensure_ascii=False).encode('utf-8'), check=True, env=env)
        lines = proc.stdout.decode('utf-8').splitlines()
        self.assertEqual(len(lines), 1, proc.stderr)
        return json.loads(lines[0])

    def confirm(self, draft):
        return dict(op='birth', draftId=draft['draftId'], name='별콩', species='plant', element='nature')

    def test_restart_and_lost_birth_response(self):
        self.assertEqual(self.child({'op': 'load'})['phase'], 'empty')
        draft = self.call(self.request)
        self.assertEqual(draft['image'], self.request['image'])
        self.assertEqual(draft, self.child(dict(op='load')))
        self.assertEqual(self.child(self.request), draft)  # No CLI required, uses the saved analysis.
        self.assertEqual(self.infer.call_count, 1)
        confirm = self.confirm(draft)
        born = self.child(confirm)
        self.assertTrue(born['ok'], born['error'])
        self.assertEqual((born['phase'], born['name'], born['species'], born['element']),
                         ('born', '별콩', 'plant', 'nature'))
        self.assertEqual(born, self.child(confirm))
        self.assertFalse(self.child(dict(confirm, element='dark'))['ok'])
        self.assertFalse(self.child(dict(confirm, draftId='stale'))['ok'])
        move = dict(op='position', draftId=draft['draftId'], zone='room', x=0.25, z=0.5)
        ack = self.child(move)
        self.assertTrue(ack['ok'])
        self.assertEqual((ack['image'], ack['recipeJson']), ('', ''))
        self.assertEqual(ack['draftId'], draft['draftId'])
        self.assertFalse(self.child(dict(move, draftId='other'))['ok'])
        self.assertFalse(self.child(dict(move, x=100))['ok'])
        self.assertFalse(self.child(dict(move, z=float('nan')))['ok'])
        saved = self.child(dict(op='load'))
        self.assertEqual((saved['zone'], saved['x'], saved['z']), ('room', 0.25, 0.5))
        self.assertEqual(saved['recipeJson'], draft['recipeJson'])
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            core = json.loads(db.execute('SELECT core FROM companion').fetchone()[0])
        receipt = core['processed_requests']['birth:' + draft['draftId']]
        self.assertEqual(receipt['result']['image']['pet_id'], core['pet_id'])
        self.assertEqual(receipt['result']['image']['species'], 'plant')
        self.assertEqual(receipt['result']['image']['element'], 'nature')
        self.assertEqual(len([h for h in core['history'] if h['event'] == 'hatched']), 1)
        self.assertFalse(self.child(dict(self.request, image=drawing('red')))['ok'])
        self.assertEqual(saved, self.child(dict(op='load')))

    def test_invalid_analysis_preserves_existing_draft(self):
        saved = self.call(self.request)
        bad = dict(self.request, image=drawing('green'))
        for item in [dict(recipe(), element='unregistered'), dict(recipe(), parts=[]),
                     dict(recipe(), parts=[dict(recipe()['parts'][0], p=[0, float('nan'), 0])]),
                     dict(recipe(), parts=[dict(recipe()['parts'][1], radius=-1)])]:
            self.infer.return_value = json.dumps(item)
            calls = self.infer.call_count
            with self.assertRaises(ValueError):
                self.call(bad)
            self.assertEqual(self.infer.call_count, calls + 1)
            self.assertEqual(self.call({'op': 'load'}), saved)
        for invalid in [dict(self.request, image='not-base64!'), dict(self.request, image=drawing('white')),
                        dict(self.request, provider='invalid'), dict(self.confirm(saved), species='alien')]:
            calls = self.infer.call_count
            with self.assertRaises(ValueError):
                self.call(invalid)
            self.assertEqual(calls, self.infer.call_count)
        self.assertEqual(self.call({'op': 'load'}), saved)

    def test_two_processes_cannot_replace_or_reroll_existing_birth(self):
        first = self.call(self.request)
        second = self.call(dict(self.request, image=drawing('green')))
        self.assertNotEqual(first['draftId'], second['draftId'])
        self.assertFalse(self.child(self.confirm(first))['ok'])
        # Previously accepted artwork is still cached.
        self.assertEqual(first, self.call(self.request))
        self.assertEqual(self.infer.call_count, 2)
        with ThreadPoolExecutor(2) as pool:
            results = list(pool.map(self.child, [self.confirm(first)] * 2))
        self.assertTrue(all(r['ok'] for r in results))
        self.assertEqual(results[0], results[1])

    def test_overlapping_analyze_requests_share_one_model_call(self):
        started, proceed = Event(), Event()

        def infer(*args):
            started.set()
            self.assertTrue(proceed.wait(3))
            return json.dumps(recipe())

        self.infer.side_effect = infer
        with ThreadPoolExecutor(2) as pool:
            first = pool.submit(self.call, self.request)
            self.assertTrue(started.wait(3))
            second = pool.submit(self.call, self.request)
            try:
                self.assertEqual(self.call({'op': 'load'})['phase'], 'empty')
            finally:
                proceed.set()
            self.assertEqual(first.result(), second.result())
        self.assertEqual(1, self.infer.call_count)

    def test_failed_birth_commit_rolls_back_then_retries_locally(self):
        draft = self.call(self.request)
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute("CREATE TRIGGER disk_fault BEFORE UPDATE OF core ON companion "
                       "BEGIN SELECT RAISE(ABORT, 'simulated save failure'); END")
        self.assertFalse(self.child(self.confirm(draft))['ok'])
        self.assertEqual(self.child({'op': 'load'}), draft)
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute('DROP TRIGGER disk_fault')
        born = self.child(self.confirm(draft))
        self.assertEqual(born['phase'], 'born')
        self.assertEqual(born['draftId'], draft['draftId'])
        self.assertEqual(1, self.infer.call_count)

    def test_completed_analysis_recovers_after_database_write_failure(self):
        first = self.call(self.request)
        # Simulate an interruption after the model has returned a valid
        # result, before SQLite accepts its transaction.
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute("CREATE TRIGGER disk_fault BEFORE INSERT ON drawings "
                       "BEGIN SELECT RAISE(ABORT, 'simulated save failure'); END")
        later = dict(self.request, image=drawing('orange'))
        with self.assertRaises(sqlite3.IntegrityError):
            self.call(later)
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            self.assertEqual(db.execute('SELECT draft_id FROM companion').fetchone()[0], first['draftId'])
            db.execute('DROP TRIGGER disk_fault')
        self.infer.side_effect = AssertionError('Recovery must never call the provider.')
        recovered = self.child({'op': 'load'})
        self.assertTrue(recovered['ok'], recovered['error'])
        self.assertEqual(recovered['image'], later['image'])
        self.assertNotEqual(first['draftId'], recovered['draftId'])
        self.assertEqual(self.call(later), recovered)
        self.assertFalse(self.child(self.confirm(first))['ok'])
        self.assertEqual(2, self.infer.call_count)

    @unittest.skipUnless(os.name == 'nt' and shutil.which('node'), 'Windows npm CLI fixture')
    def test_packaged_vision_transports_with_local_cli_fixtures(self):
        # Exercise both normal Windows CLI discovery/wire formats without
        # accounts or network. The npm shims are recognized but never run.
        folder = self.root / 'fixture-cli'
        folder.mkdir()
        calls = folder / 'calls.txt'
        path = os.pathsep.join((str(folder), str(Path(shutil.which('node')).parent)))
        for provider, entry, color in [('claude', '@anthropic-ai/claude-code/cli.js', 'red'),
                                       ('codex', '@openai/codex/bin/codex.js', 'green')]:
            (folder / (provider + '.cmd')).write_text('exit /b 1', 'ascii')
            js = folder / 'node_modules' / entry
            js.parent.mkdir(parents=True)
            js.write_text("const fixture = " + json.dumps(recipe()) + ";\nconst calls = "
                          + json.dumps(str(calls)) + ";\n" + r"""
const fs = require('node:fs');
const args = process.argv.slice(2);
if (args.includes('--help')) {
  console.log('--safe-mode --restricted --strict-mcp-config --permission-prompts --setting-sources '
    + '--no-session-persistence --input-format --ignore-user-config --ignore-rules --ephemeral');
} else if (args.includes('auth')) {
  console.log(JSON.stringify({loggedIn:true, authMethod:'claude.ai', apiProvider:'firstParty'}));
} else if (args.includes('login')) {
  console.log('Logged in using ChatGPT');
} else {
  if (args[args.indexOf('--model') + 1] !== 'test-vision') process.exit(4);
  const input = fs.readFileSync(0, 'utf8');
  let png, prompt;
  if (args.includes('--image')) {
    png = fs.readFileSync(args[args.indexOf('--image') + 1]); prompt = input;
    fs.writeFileSync(args[args.indexOf('--output-last-message') + 1], JSON.stringify(fixture));
  } else {
    const [image, text] = JSON.parse(input).message.content;
    png = Buffer.from(image.source.data, 'base64'); prompt = text.text;
    console.log(JSON.stringify({type:'result', result:JSON.stringify(fixture)}));
  }
  if (png.readUInt32BE(0) !== 0x89504e47 || !prompt.includes('Species keys:')) process.exit(3);
  fs.appendFileSync(calls, 'one\n');
}
""", 'utf-8')
            profile = dict(provider=provider, cliPath=str(folder / (provider + '.cmd')), model='test-vision')
            self.assertTrue(self.child(dict(op='check-ai', **profile), path)['ok'])
            self.assertTrue(self.child(dict(op='set-ai', **profile), path)['ok'])
            req = dict(op='analyze', image=drawing(color))
            draft = self.child(req, path)
            self.assertTrue(draft['ok'], draft['error'])
            self.assertEqual(draft['phase'], 'draft')
            self.assertEqual(self.child(req, path), draft)
        self.assertEqual(calls.read_text('utf-8').splitlines(), ['one', 'one'])

    def test_settings_survive_restart_and_do_not_replace_existing_buddy(self):
        draft = self.call(self.request)
        born = self.child(self.confirm(draft))
        self.assertTrue(self.child(dict(op='set-ai', provider='codex', model='model-01'))['ok'])
        self.assertFalse(self.child(dict(op='set-ai', provider='claude', model='--bad'))['ok'])
        self.assertFalse(self.child(dict(op='set-ai', provider='claude', cliPath='missing.exe'))['ok'])
        saved = self.child(dict(op='load'))
        self.assertEqual(saved['settings']['codex']['model'], 'model-01')
        self.assertEqual(saved['settings']['active'], 'codex')
        self.assertEqual(saved['image'], born['image'])
        self.assertEqual(saved['draftId'], born['draftId'])
        self.assertEqual(saved['phase'], 'born')
        swapped = self.child(dict(op='set-ai', provider='claude', model='sonnet'))
        self.assertEqual(swapped['settings']['active'], 'claude')
        self.assertEqual(swapped['settings']['codex']['model'], 'model-01')
        self.assertEqual(self.infer.call_count, 1)

    def test_upload_orientation_alpha_and_size_without_analysis(self):
        for fmt in ('PNG', 'JPEG', 'WEBP'):
            with self.subTest(fmt=fmt):
                src = Image.new('RGBA', (3000, 600), (150, 180, 45, 0))
                src.paste((12, 32, 233, 255), (200, 100, 900, 400))
                data = BytesIO()
                if fmt == 'JPEG':
                    exif = Image.Exif()
                    exif[274] = 6
                    src.convert('RGB').save(data, format=fmt, exif=exif)
                else:
                    src.save(data, format=fmt)
                prepared = self.child(dict(op='prepare-image', image=base64.b64encode(data.getvalue()).decode()))
                self.assertTrue(prepared['ok'], prepared)
                png = base64.b64decode(prepared['image'])
                with Image.open(BytesIO(png)) as img:
                    self.assertEqual(img.format, 'PNG')
                    self.assertLessEqual(len(png), 4 * 1024 * 1024)
                    self.assertEqual(img.size, (410, 2048) if fmt == 'JPEG' else (2048, 410))
                    if fmt != 'JPEG':
                        self.assertEqual(img.getpixel((0, 0))[3], 0)
        self.assertFalse(self.child(dict(op='prepare-image', image='!!!!'))['ok'])
        self.assertEqual(self.child(dict(op='load'))['phase'], 'empty')
        self.infer.assert_not_called()

    def test_checksums_and_foreign_save(self):
        self.call(self.request)
        with closing(sqlite3.connect(self.root / service.DB_NAME, isolation_level=None)) as db:
            db.execute("UPDATE drawings SET recipe_hash='altered'")
        self.assertFalse(self.child({'op': 'load'})['ok'])
        with self.assertRaises(ValueError):
            self.call(dict(self.request, image=drawing('red')))
        self.assertEqual(self.infer.call_count, 1)
        foreign = self.root / 'other'
        foreign.mkdir()
        with closing(sqlite3.connect(foreign / service.DB_NAME, isolation_level=None)) as db:
            db.execute('CREATE TABLE existing(v TEXT)')
            db.execute("INSERT INTO existing VALUES('preserved')")
        with self.assertRaises(ValueError):
            service.handle(foreign, {'op': 'load'}, self.infer)
        with closing(sqlite3.connect(foreign / service.DB_NAME, isolation_level=None)) as db:
            self.assertEqual(db.execute('SELECT v FROM existing').fetchone()[0], 'preserved')


if __name__ == '__main__':
    unittest.main()
