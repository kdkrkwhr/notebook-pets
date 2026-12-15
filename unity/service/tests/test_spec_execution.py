"""The only real processes these contract tests launch are isolated fixtures on temporary Git repositories."""
import json
import os
from pathlib import Path
import shutil
import sys
import unittest
from unittest.mock import patch

from test_specforge import SPEC, SpecFixture, link_dir, service
import vision_cli

TEST = """import unittest
from calc import add
class Example(unittest.TestCase):
    def test_sum(self):
        self.assertEqual(add(2, 3), 5)
        self.assertEqual(add(0, -4), -4)
"""

EDITS = [{'path': 'calc.py', 'before': 'return x - y', 'after': 'return x + y'},
         {'path': 'tests/test_add.py', 'before': '', 'after': TEST}]


class ExecutionTests(SpecFixture):
    def setUp(self):
        super().setUp()
        self.call(self.folders)
        self.source = self.root / 'calc.py'
        self.new = self.root / 'tests/test_add.py'
        self.original = self.source.read_bytes()
        self.log = self.base / 'calls'
        self.runner = self.base / 'cli_fixture.py'
        self.cli()
        find = patch.object(vision_cli, 'command', return_value=[sys.executable, str(self.runner)])
        self.discover = find.start()
        self.addCleanup(find.stop)

    def cli(self, edits=EDITS, before='', startup=''):
        self.runner.write_text(f"""import json, pathlib, sys, time
a = sys.argv[1:]
if '--help' in a:
    print('--safe-mode --restricted --strict-mcp-config --permission-prompts --setting-sources '
          '--no-session-persistence --input-format --ignore-user-config --ignore-rules --ephemeral')
elif 'auth' in a or 'login' in a:
    {startup or 'pass'}
    print(json.dumps(dict(loggedIn=True, authMethod='claude.ai', apiProvider='firstParty')) if 'auth' in a else 'ChatGPT')
else:
    with pathlib.Path({str(self.log)!r}).open('a') as out:
        out.write('model\\n')
    data = sys.stdin.buffer.read().decode('utf-8')
    assert 'Add integers' in data and 'return x - y' in data
    assert 'PRIVATE_TEXT' not in data and 'Willow' not in data
    assert pathlib.Path.cwd() == pathlib.Path({str(self.root)!r})
    assert not set(a).intersection(['--ignore-rules','--skip-git-repo-check','--permission-mode',
        '--dangerously-skip-permissions','--dangerously-bypass-approvals-and-sandbox'])
    assert not any('approval_policy' in arg for arg in a)
    {before or 'pass'}
    reply = {json.dumps(dict(edits=edits))!r}
    if 'exec' in a:
        assert pathlib.Path(a[a.index('-C') + 1]) == pathlib.Path.cwd()
        assert a[a.index('--sandbox') + 1] == 'read-only' and 'shell_tool' in a and 'hooks' in a
        pathlib.Path(a[a.index('--output-last-message') + 1]).write_text(reply, encoding='utf-8')
    else:
        assert a[a.index('--tools') + 1] == '' and '--strict-mcp-config' in a
        print(json.dumps(dict(type='result', result=reply)))
""", encoding='utf-8')

    def plan(self, key='plan'):
        spec = self.generate(requestId=key)
        return dict(self.save_request(spec), action='prepare_spec', provider=spec['provider'], model=spec['model'])

    def approve(self, plan=None):
        plan = plan or self.plan()
        prepared = self.call(plan)
        self.assertFalse(prepared['awardedNow'])
        self.assertEqual(prepared['spec']['state'], 'spec_ready')
        approval = prepared['approval']
        self.assertIn(str(self.runner), approval['resolvedCli'])
        return dict(plan, action='execute_spec', requestId='execute', approved=True, **approval)

    def status(self):
        return self.call(dict(self.task, action='spec_status'))

    def untouched(self, model=False):
        self.assertEqual(self.source.read_bytes(), self.original)
        self.assertFalse(self.new.exists())
        self.assertEqual(self.call(dict(op='load'))['work']['coins'], 0)
        if not model:
            self.assertFalse(self.log.exists())

    def test_verification_does_not_authorize_and_only_last_explicit_challenge_works(self):
        plan = self.plan()
        with self.assertRaises(ValueError):
            self.call(dict(plan, action='execute_spec', approved=True))
        stale = self.approve(plan)
        request = self.approve(plan)
        self.assertNotIn('approval', self.status())
        self.assertNotIn(request['approvalId'], json.dumps(self.status()))
        for change in (dict(approved=1), dict(approved=False), dict(approvalId=stale['approvalId']),
                       dict(provider='claude'), dict(model='new'), dict(resolvedCli='changed'),
                       dict(workspacePath=str(self.base)), dict(specMarkdown=SPEC + ' '),
                       dict(notebookId='stale'), dict(specId='old')):
            with self.subTest(change=change), self.assertRaises(ValueError):
                self.call(dict(request, **change))
        with patch('time.time', return_value=1e12), self.assertRaises(ValueError):
            self.call(request)
        self.untouched()

    def test_warning_cannot_be_overridden_by_client(self):
        self.answer = SPEC.replace(':: `add`', ':: `missing`')
        with self.assertRaises(ValueError):
            self.call(dict(self.plan(), verifyPassed=True))
        self.untouched()

    def test_cancel_revokes_the_pending_challenge_even_for_the_same_project(self):
        req = self.approve()
        self.call(dict(req, action='cancel_spec', approved=False))
        with self.assertRaises(ValueError):
            self.call(req)
        self.assertEqual(self.status()['spec']['state'], 'spec_ready')
        self.untouched()

    def test_changed_profile_project_target_or_tests_block_dispatch(self):
        plan = self.plan()
        for path in (self.source, self.new, self.root / 'tests/test_zero.py', self.runner):
            old = path.read_bytes() if path.exists() else None
            with self.subTest(path=path):
                request = self.approve(plan)
                path.write_text('# user change', encoding='utf-8')
                with self.assertRaises(ValueError):
                    self.call(request)
                self.assertEqual(path.read_text('utf-8'), '# user change')
                if old is None:
                    path.unlink()
                else:
                    path.write_bytes(old)
        request = self.approve(plan)
        self.call(dict(op='set-ai', provider='claude'))
        with self.assertRaises(ValueError):
            self.call(request)
        self.call(dict(op='set-ai', provider='codex'))
        request = self.approve(plan)
        self.call(dict(self.folders, specSavePath=str(self.base / 'other')))
        with self.assertRaises(ValueError):
            self.call(request)
        self.untouched()

    def test_saved_spec_or_junction_changed_after_confirmation(self):
        plan = self.plan()
        saved = Path(self.call(dict(plan, action='save_spec'))['spec']['savedPath'])
        request = self.approve(plan)
        saved.write_text('other', encoding='utf-8')
        with self.assertRaises(ValueError):
            self.call(request)
        saved.write_bytes(SPEC.encode())
        request = self.approve(plan)
        (self.root / 'tests').rename(self.base / 'old')
        link_dir(self.root / 'tests', self.base / 'old')
        with self.assertRaises(ValueError):
            self.call(request)
        self.untouched()

    def test_no_approval_for_local_project_tools_or_git_metadata_redirects(self):
        plan = self.plan()
        for folder in ('.codex', '.claude'):
            (self.root / folder).mkdir()
            with self.assertRaises(ValueError):
                self.approve(plan)
            (self.root / folder).rmdir()
        (self.root / '.git').rename(self.base / 'metadata')
        with self.assertRaises(ValueError):
            self.approve(plan)
        link_dir(self.root / '.git', self.base / 'metadata')
        with self.assertRaises(ValueError):
            self.approve(plan)
        self.untouched()

    def test_failure_during_multifile_apply_rolls_back_only_our_writes(self):
        import spec_edits
        apply_write = spec_edits.write_checked
        count = 0
        def fail_second(file, content):
            nonlocal count
            count += 1
            if count == 2:
                raise OSError('full')
            return apply_write(file, content)
        with patch.object(spec_edits, 'write_checked', fail_second), self.assertRaises(OSError):
            spec_edits.apply(self.root, {'calc.py': self.original},
                             {'calc.py': b'changed\n', 'tests/test_add.py': b'new\n'})
        self.assertEqual(count, 3)
        self.untouched()

    def test_simultaneous_requests_only_dispatch_once(self):
        from concurrent.futures import ThreadPoolExecutor
        from threading import Barrier
        self.new.with_name('test_zero.py').unlink()
        self.answer = SPEC.replace('python -m unittest discover -s tests -v', 'git diff --check')
        req = self.approve()
        both = Barrier(2)
        def run(i):
            both.wait()
            try:
                return self.call(dict(req, requestId='parallel-' + str(i)))
            except service.GameError as exc:
                # The second dispatch can hit the shared two-second work lock
                # before it gets to the consumed-approval check.
                self.assertEqual(exc.code, 'busy')
                return {}
            except (ValueError, OSError):
                return {}
        with ThreadPoolExecutor(max_workers=2) as pool:
            results = list(pool.map(run, (1, 2)))
        self.assertEqual(sum(bool(r.get('awardedNow')) for r in results), 1, results)
        self.assertEqual(self.log.read_text().splitlines(), ['model'])
        self.assertFalse(self.status()['awardedNow'])

    def test_recheck_after_cli_login_and_before_project_writes(self):
        for step in ('startup', 'before'):
            with self.subTest(step=step):
                self.cli(**{step: f"pathlib.Path({str(self.new)!r}).write_text('someone else')"})
                request = self.approve(self.plan(step))
                report = self.call(request)
                self.assertEqual(report['spec']['state'], 'execution_failed')
                self.assertEqual(self.log.exists(), step == 'before')
                self.assertEqual(self.new.read_text(), 'someone else')
                self.new.unlink()
                self.untouched(model=True)

    def test_unapproved_paths_and_ambiguous_edits_never_touch_source(self):
        for i, edits in enumerate([[], EDITS + [dict(path='tests/test_zero.py', before='import', after='')],
                                   [dict(EDITS[0], path='../calc.py')], [dict(EDITS[0], before=' ')],
                                   [dict(EDITS[1], before='bogus')], [dict(EDITS[0], after='return x - y')],
                                   [dict(EDITS[0], after='password="not-a-real-secret"')]]):
            with self.subTest(edits=edits):
                self.cli(edits)
                response = self.call(self.approve(self.plan('bad-' + str(i))))
                self.assertEqual(response['spec']['state'], 'execution_failed')
                self.assertFalse(response['spec']['modifiedFiles'])
                self.assertEqual(response['spec']['testExitCode'], -1)
                self.untouched(model=True)

    def test_missing_failed_and_timed_out_processes_cannot_be_replayed(self):
        for i, fault in enumerate(('missing', 'sys.exit(17)', 'time.sleep(10)')):
            with self.subTest(fault=fault):
                self.cli(before='' if not i else fault)
                req = self.approve(self.plan('fail-' + str(i)))
                if i == 0:
                    self.discover.side_effect = vision_cli.MissingCli('not installed')
                with patch.object(vision_cli, 'SPEC_TIMEOUT', .6):
                    response = self.call(req)
                self.discover.side_effect = None
                spec = response['spec']
                self.assertEqual(spec['state'], 'execution_failed')
                self.assertTrue(spec['issue'])
                self.assertFalse(spec['testsPassed'] or response['awardedNow'])
                replay = self.call(dict(req, requestId='repeat'))
                self.assertEqual(replay['spec'], spec)
                self.assertFalse(replay['awardedNow'])
                self.assertEqual(len(self.log.read_text().splitlines()) if self.log.exists() else 0, i)
                self.untouched(model=True)

    def test_diff_only_reports_test_not_run(self):
        (self.root / 'tests/test_zero.py').unlink()
        self.answer = SPEC.replace('python -m unittest discover -s tests -v', 'git diff --check')
        self.cli()
        result = self.call(self.approve())
        spec = result['spec']
        self.assertEqual((spec['state'], spec['testCommand'], spec['testExitCode']),
                         ('execution_done', 'git diff --check', 0))
        self.assertFalse(spec['testsRan'] or spec['testsPassed'])
        self.assertTrue(result['awardedNow'])

    if os.name == 'nt' and shutil.which('python.exe'):
        def test_failed_real_tests_leave_no_edits_or_rewards(self):
            self.cli([dict(EDITS[0], after='return x * y'), EDITS[1]])
            req = self.approve()
            spec = self.call(req)['spec']
            self.assertEqual(spec['state'], 'execution_failed')
            self.assertEqual(spec['testExitCode'], 1)
            self.assertTrue(spec['testsRan'])
            self.assertFalse(spec['testsPassed'])
            self.assertFalse(self.call(req)['awardedNow'])
            self.untouched(model=True)

        def test_exact_approved_bytes_actual_diff_and_single_wallet_receipt(self):
            for name in ('.env', 'notes.txt', 'AGENTS.md', 'README.md', 'other.py'):
                (self.root / name).write_text('PRIVATE_TEXT', 'utf-8')
            windows_bytes = b'\xef\xbb\xbf' + self.original.replace(b'\r\n', b'\n').replace(b'\n', b'\r\n')
            self.source.write_bytes(windows_bytes)
            for provider in ('codex', 'claude'):
                with self.subTest(provider=provider):
                    self.call(dict(op='set-ai', provider=provider))
                    request = self.approve(self.plan(provider))
                    old = self.call(dict(op='load'))['work']['coins']
                    result = self.call(request)
                    spec = result['spec']
                    self.assertEqual(spec['state'], 'execution_done', spec)
                    self.assertEqual(spec['modifiedFiles'], ['calc.py', 'tests/test_add.py'])
                    self.assertEqual(spec['changes'], [dict(path='calc.py', added=1, deleted=1, isNew=False),
                                     dict(path='tests/test_add.py', added=6, deleted=0, isNew=True)])
                    self.assertTrue(spec['testsRan'] and spec['testsPassed'])
                    self.assertEqual((spec['testCommand'], spec['testExitCode']),
                                     ('python -m unittest discover -s tests -v', 0))
                    self.assertEqual(self.source.read_bytes(), b'\xef\xbb\xbfdef add(x, y):\r\n    return x + y\r\n')
                    self.assertEqual(self.new.read_bytes(), TEST.encode())
                    self.assertTrue(result['awardedNow'])
                    self.assertGreater(result['awardedCoins'], 0)
                    self.assertGreater(result['awardedXp'], 0)
                    replay = self.call(dict(request, requestId='retry'))
                    self.assertFalse(replay['awardedNow'] or self.status()['awardedNow'])
                    self.assertEqual(self.status()['spec'], spec)
                    self.assertEqual(self.call(dict(op='load'))['work']['coins'], old + result['awardedCoins'])
                    self.new.unlink()
                    self.source.write_bytes(windows_bytes)
            self.assertEqual(len(self.log.read_text().splitlines()), 2)
