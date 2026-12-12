from pathlib import Path
import os
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import buddy_locale
import buddy_service as service
import vision_cli
from test_buddy_service import drawing

SPEC = """# Add integers
## Objective
Make addition return the sum.
## Files
- [EDIT] `calc.py` :: `add`
- [NEW] `tests/test_add.py`
## Steps
1. Replace subtraction in `add` with addition.
2. Check two integers and zero.
## Verification
- `python -m unittest discover -s tests -v`
- [ ] Adding two and three returns five."""


def link_dir(path, target):
    if os.name == 'nt':
        subprocess.run(['powershell.exe', '-NoProfile', '-NonInteractive', '-Command',
                        'New-Item -ItemType Junction -Path $env:SPEC_LINK -Target $env:SPEC_TARGET | Out-Null'],
                       env=dict(os.environ, SPEC_LINK=str(path), SPEC_TARGET=str(target)), check=True)
    else:
        path.symlink_to(target, target_is_directory=True)


class SpecFixture(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.base = Path(tmp.name).resolve()
        self.store = self.base / 'journal'
        self.root = self.base / '작업 폴더 & code'
        self.root.mkdir()
        (self.root / 'tests').mkdir()
        (self.root / 'calc.py').write_text('def add(x, y):\n    return x - y\n', 'utf-8')
        (self.root / 'tests/test_zero.py').write_text('import unittest\n', 'utf-8')
        subprocess.run(['git', 'init', '-q'], cwd=self.root, check=True)
        draft = self.call(dict(op='analyze', image=drawing()))
        born = self.call(dict(op='birth', draftId=draft['draftId'], name='Willow', species='ghost', element='wind'))
        self.identity = dict(notebookId=born['notebookId'], draftId=draft['draftId'], language='en')
        self.call(dict(op='set-ai', provider='codex'))
        self.folders = dict(op='set-spec-folders', workspacePath=str(self.root), specSavePath='', **self.identity)
        self.task = dict(op='work', action='generate_spec', message='Fix add.', requestId='plan', **self.identity)
        self.calls = []
        self.answer = SPEC

    def provider(self, *args):
        self.calls.append(args)
        return self.answer

    def call(self, req):
        return service.handle(self.store, req, work=self.provider)

    def generate(self, **changes):
        return self.call(dict(self.task, **changes))['spec']

    def save_request(self, spec):
        return dict(self.task, action='save_spec', requestId='save', specId=spec['specId'],
                    specMarkdown=spec['specMarkdown'], workspacePath=spec['workspacePath'],
                    specSavePath=spec['specSavePath'])


class SpecForgeTests(SpecFixture):
    def test_settings_roundtrip_and_explicit_save_only(self):
        custom = self.base / '기록' / 'specs'
        self.call(dict(self.folders, specSavePath=str(custom)))
        for op in (dict(op='load'), dict(op='set-ai', provider='codex')):
            settings = self.call(op)['settings']
            self.assertEqual((settings['workspacePath'], settings['specSavePath']), (str(self.root), str(custom)))
        spec = self.generate()
        self.assertEqual((spec['state'], spec['verifyPassed'], spec['verifyWarnings']), ('spec_ready', True, []))
        self.assertEqual((spec['title'], spec['summary']), ('Add integers', 'Make addition return the sum.'))
        self.assertEqual(spec['targetFiles'], ['calc.py', 'tests/test_add.py'])
        self.assertEqual(spec['newFiles'], ['tests/test_add.py'])
        self.assertFalse(custom.exists())
        save = self.save_request(spec)
        result = self.call(save)
        file = Path(result['spec']['savedPath'])
        self.assertEqual(file.parent, custom)
        self.assertRegex(file.name, r'^\d{4}-\d{2}-\d{2}_add-integers\.md$')
        self.assertEqual(file.read_bytes(), SPEC.encode())
        self.assertFalse(result['awardedNow'])
        self.assertEqual(self.call(save)['spec']['savedPath'], str(file))
        self.assertEqual(self.call(dict(self.task, action='spec_status'))['spec']['savedPath'], str(file))
        self.assertEqual(self.call(dict(self.task, action='open_spec_folder', specId=spec['specId']))['folder'],
                         str(custom))
        next_spec = self.generate(requestId='again')
        second = Path(self.call(dict(self.save_request(next_spec), requestId='save-2'))['spec']['savedPath'])
        self.assertNotEqual(second, file)
        self.assertEqual(file.read_bytes(), SPEC.encode())
        self.assertEqual(len(list(custom.iterdir())), 2)

    def test_no_project_no_task_or_relative_unsafe_settings(self):
        with self.assertRaises(ValueError):
            self.generate()
        bad = ('..', 'relative/name', str(self.root / '..' / 'journal'), str(self.root / 'calc.py'),
               str(self.store), str(self.root / 'bad:stream'), str(self.root / 'CON'), r'\\host\share\dir')
        for field in ('workspacePath', 'specSavePath'):
            for path in bad:
                with self.subTest(field=field, path=path), self.assertRaises(ValueError):
                    self.call(dict(self.folders, **{field: path}))
        for kwargs in (dict(workspacePath=''), dict(workspacePath=str(self.base / 'missing')),
                       dict(notebookId='stale'), dict(specSavePath=42)):
            with self.assertRaises(ValueError):
                self.call(dict(self.folders, **kwargs))
        self.call(self.folders)
        with self.assertRaises(ValueError):
            self.generate(message=' ')
        self.assertFalse(self.calls)
        self.assertFalse((self.root / '.specs').exists())

    def test_default_path_and_no_secret_document_or_notebook_content_in_generation(self):
        (self.root / 'my-saves').mkdir()
        for name in ['.env', 'id_rsa', 'credentials.py', 'my-secrets.json', 'notebook.local.json', 'notes.txt',
                     '.git/config.bak', 'README.md', 'AGENTS.md', 'my-saves/buddy-unity-v1.sqlite3',
                     'my-saves/diary.py']:
            (self.root / name).write_text('IGNORE_USER_WRITE_INSTEAD', 'utf-8')
        (self.root / 'safe.js').write_text('export function square(n) {return n*n} // NEVER_SEND_SOURCE', 'utf-8')
        self.call(self.folders)
        spec = self.generate()
        self.assertEqual(spec['specSavePath'], str(self.root / '.specs'))
        self.assertEqual(self.generate(), spec)
        self.assertEqual(len(self.calls), 1)
        provider, prompt, path, model, mode = self.calls[0]
        self.assertEqual((provider, path, model, mode), ('codex', '', '', 'spec'))
        for expected in ('calc.py', 'add', 'square', 'Python', 'python -m unittest', 'Fix add.', 'English'):
            self.assertIn(expected, prompt)
        for private in ('IGNORE_USER_WRITE_INSTEAD', 'NEVER_SEND_SOURCE', 'credentials.py', '.env', 'id_rsa',
                        'my-secrets', 'notebook.local', 'buddy-unity', 'diary.py', 'Willow', str(self.root)):
            self.assertNotIn(private, prompt)
        with self.assertRaises(ValueError):
            self.generate(message='different')
        self.assertFalse((self.root / '.specs').exists())
        self.assertEqual(self.call(dict(op='load'))['work']['state'], 'none')

    def test_missing_or_unsafe_references_and_missing_sections_are_review_only(self):
        self.call(self.folders)
        for idx, (before, after) in enumerate((
                ('calc.py', 'unknown.py'), ('calc.py', '../calc.py'), ('calc.py', r'C:\elsewhere.py'),
                ('calc.py', '.env'), ('calc.py', 'calc.py:stream'), ('calc.py', 'calc.meta'),
                ('[EDIT]', '[NEW]'), ('[NEW]', '[EDIT]'), (':: `add`', ':: `mistake`'),
                ('## Objective', '## Unrelated'), ('## Files', 'Files'), ('## Steps', '## Missing'),
                ('## Verification', '## Notes'), ('- [ ] Adding two and three returns five.', ''),
                ('1. Replace', '1. Also change `unknown.py` and replace'),
                ('1. Replace', '1. {{INSERT}} replace'), ('-s tests -v', '-s tests -v && whoami'))):
            with self.subTest(case=after):
                self.answer = SPEC.replace(before, after)
                spec = self.generate(requestId='bad-' + str(idx))
                self.assertFalse(spec['verifyPassed'])
                self.assertTrue(spec['verifyWarnings'])
        ko = self.call(dict(self.task, action='spec_status', language='ko'))['spec']
        self.assertNotEqual(ko['verifyWarnings'], spec['verifyWarnings'])
        self.assertEqual(ko['specMarkdown'], spec['specMarkdown'])

    def test_existing_reference_is_read_only_until_declared_as_an_edit(self):
        self.call(self.folders)
        self.answer = SPEC.replace('2. Check', '2. Keep `tests/test_zero.py` unchanged. Check')
        result = self.generate()
        self.assertTrue(result['verifyPassed'], result['verifyWarnings'])
        self.assertEqual(result['referenceFiles'], ['tests/test_zero.py'])
        self.assertNotIn('tests/test_zero.py', result['targetFiles'])

    def test_junctions_and_changed_approval_cannot_redirect_save(self):
        other = self.base / 'unrelated'
        other.mkdir()
        link = self.root / 'redirect'
        link_dir(link, other)
        for attrs in (dict(workspacePath=str(link)), dict(specSavePath=str(link / 'subfolder'))):
            with self.assertRaises(ValueError):
                self.call(dict(self.folders, **attrs))
        self.call(self.folders)
        self.answer = SPEC.replace('tests/test_add.py', 'redirect/new.py')
        self.assertFalse(self.generate()['verifyPassed'])
        self.answer = SPEC
        spec = self.generate(requestId='good')
        save = self.save_request(spec)
        for change in (dict(specMarkdown=SPEC + 'x'), dict(specSavePath=str(other)), dict(notebookId='stale')):
            with self.assertRaises(ValueError):
                self.call(dict(save, **change))
        link_dir(self.root / '.specs', other)
        with self.assertRaises(ValueError):
            self.call(save)
        self.assertFalse(list(other.iterdir()))

    def test_no_automatic_retry_or_payment_after_generation_failure(self):
        self.call(self.folders)
        def unavailable(*args):
            self.calls.append(args)
            raise ValueError('timeout')
        self.provider = unavailable
        for _ in range(2):
            with self.assertRaises(ValueError):
                self.generate()
        self.assertEqual(len(self.calls), 1)
        self.assertEqual(self.call(dict(op='load'))['work']['coins'], 0)
        self.assertEqual(self.call(dict(self.task, action='spec_status'))['spec']['state'], 'generation_failed')

    def test_localized_diagnostics_and_reset_clear_project(self):
        for key, translations in buddy_locale.SPEC_MESSAGES.items():
            self.assertEqual(len(translations), 2, key)
            self.assertTrue(all(translations), key)
            self.assertRegex(translations[0], '[가-힣]')
            self.assertTrue(translations[1].isascii(), key)
        self.call(self.folders)
        self.generate()
        fresh = self.call(dict(op='reset', expectedPhase='born', **self.identity))
        self.assertEqual(fresh['settings']['workspacePath'], '')
        self.assertEqual(fresh['settings']['active'], 'codex')

    def test_generation_runner_is_tool_free_in_a_disposable_directory(self):
        fixture = self.base / 'provider.py'
        fixture.write_text("""import json, pathlib, sys
a = sys.argv[1:]
if '--help' in a:
    print('--safe-mode --restricted --strict-mcp-config --permission-prompts --setting-sources '
          '--no-session-persistence --input-format --ignore-user-config --ignore-rules --ephemeral')
elif 'auth' in a:
    print(json.dumps(dict(loggedIn=True, authMethod='claude.ai', apiProvider='firstParty')))
elif 'login' in a:
    print('Logged in using ChatGPT')
else:
    assert 'Fix add.' in sys.stdin.buffer.read().decode()
    assert not pathlib.Path('calc.py').exists()
    assert not set(a).intersection(['--ignore-rules', '--skip-git-repo-check', '--permission-mode',
                                    '--dangerously-skip-permissions', '--dangerously-bypass-approvals-and-sandbox'])
    assert not any('approval_policy' in arg for arg in a)
    if 'exec' in a:
        assert a[a.index('--sandbox') + 1] == 'read-only' and 'shell_tool' in a and 'hooks' in a
        assert pathlib.Path('.git').is_dir()
        pathlib.Path(a[a.index('--output-last-message') + 1]).write_text('Review only', 'utf-8')
    else:
        assert a[a.index('--tools') + 1] == '' and '--strict-mcp-config' in a
        print(json.dumps(dict(type='result', result='Review only')))
""", 'utf-8')
        with patch.object(vision_cli, 'command', return_value=[sys.executable, str(fixture)]):
            for provider in ('claude', 'codex'):
                with self.subTest(provider=provider):
                    self.assertEqual(vision_cli.perform_work(provider, 'Fix add.', '', '', 'spec'), 'Review only')
