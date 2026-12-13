from pathlib import Path
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import specforge


class SpecCheckTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.repo = Path(tmp.name)
        subprocess.run(['git', 'init', '-q', '--template='], cwd=self.repo, check=True)

    def test_unrecognized_checks_are_never_invoked(self):
        import spec_checks
        for invalid in ('python -c print(123)', 'npm run build', 'git diff --check && some-tool'):
            with self.assertRaises(ValueError):
                spec_checks.run(invalid, {}, {}, self.repo)

    def test_whitespace_check_uses_real_git_exit_codes_without_marking_tests_passed(self):
        import spec_checks
        before = {'app.cs': b'class A {}\n'}
        after = {'app.cs': b'class B {}\n'}
        for text, expected in ((b'class C {}\n', 0), (b'class D {} \n', 2)):
            after['other.cs'] = text
            check = spec_checks.run('git diff --check', before, after, self.repo)
            self.assertEqual((check['testCommand'], check['testExitCode']), ('git diff --check', expected))
            self.assertFalse(check['testsRan'])
            self.assertFalse(check['testsPassed'])
        self.assertFalse((self.repo / 'other.cs').exists())

    if os.name == 'nt' and shutil.which('python.exe'):
        def test_real_unittest_is_isolated_and_counts_exit_and_empty_results(self):
            import spec_checks
            outside = self.repo / 'no-write.txt'
            case = f"""import unittest, sys, subprocess
from pathlib import Path
from calc import add
class Addition(unittest.TestCase):
    def test_sum(self):
        self.assertEqual(add(2,3),5)
        with self.assertRaises(PermissionError):
            Path({str(outside)!r}).write_text('forbidden')
        with self.assertRaises(PermissionError):
            Path('calc.py').write_text('forbidden')
        with self.assertRaises(OSError):
            subprocess.run([sys.executable, '--version'], creationflags=subprocess.DETACHED_PROCESS)
"""
            tests = {'tests/test_add.py': case.encode('utf-8')}
            for sign, expected in (('+', 0), ('-', 1)):
                with self.subTest(sign=sign):
                    result = spec_checks.run(specforge.PYTHON_TEST, {},
                              dict(tests, **{'calc.py': f'def add(a,b): return a {sign} b\n'.encode()}), self.repo)
                    self.assertEqual(result['testExitCode'], expected, result)
                    self.assertTrue(result['testsRan'])
                    self.assertEqual(result['testsPassed'], expected == 0)
                    self.assertFalse(outside.exists())
            self.assertFalse(spec_checks.run(specforge.PYTHON_TEST, {}, {'tests/test_empty.py': b''},
                                             self.repo)['testsPassed'])

        def test_sandbox_timeout_does_not_retry(self):
            import spec_checks
            result = spec_checks.run(specforge.PYTHON_TEST, {}, {'tests/test_busy.py': b'import time\ntime.sleep(30)\n'},
                                     self.repo, timeout=.25)
            self.assertTrue(result['testTimedOut'], result)
            self.assertFalse(result['testsPassed'])

        def test_skipped_real_test_is_incomplete_even_with_exit_zero(self):
            import spec_checks
            code = b"""import unittest
class Example(unittest.TestCase):
    @unittest.skip("fixture")
    def test_pending(self):
        pass
"""
            result = spec_checks.run(specforge.PYTHON_TEST, {}, {'tests/test_skip.py': code}, self.repo)
            self.assertEqual(result['testExitCode'], 0)
            self.assertTrue(result['testsRan'])
            self.assertFalse(result['testsPassed'])

    if os.name == 'nt' and shutil.which('node.exe'):
        def test_real_node_test_without_process_isolation(self):
            import spec_checks
            test = b"""require('node:test')('sum', () => {
  const assert = require('node:assert');
  assert.strictEqual(2+3, 5);
});\n"""
            result = spec_checks.run(specforge.NODE_TEST, {}, {'tests/add.test.js': test}, self.repo)
            self.assertEqual((result['testExitCode'], result['testsPassed']), (0, True), result)

        def test_real_node_check_distinguishes_failures_and_skips_from_launch_errors(self):
            import spec_checks
            cases = (
                (b"require('node:test')('fails', () => { throw Error('fixture') });\n", 1),
                (b"require('node:test').skip('pending', () => {});\n", 0),
            )
            for test, expected in cases:
                with self.subTest(expected_exit=expected):
                    result = spec_checks.run(specforge.NODE_TEST, {}, {'tests/add.test.js': test}, self.repo)
                    self.assertTrue(result['testsRan'], result)
                    self.assertEqual(result['testExitCode'], expected, result)
                    self.assertFalse(result['testsPassed'], result)
