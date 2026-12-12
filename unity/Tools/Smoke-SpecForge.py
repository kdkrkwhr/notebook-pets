"""Exercise the actual editor and Windows player with a disposable Git project and lab.

Requires pywin32, Pillow, Git and a locally authenticated Codex CLI. Every run uses a fresh
profile. No files, Git metadata, or task descriptions from the developer checkout are submitted.
"""
import argparse
import csv
import importlib.util
import json
import os
from pathlib import Path
import re
import sqlite3
import subprocess
import sys
import tempfile
import time
import traceback
import uuid


def driver(name):
    spec = importlib.util.spec_from_file_location(name, Path(__file__).with_name('Smoke-' + name + '.py'))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def fixture(parent):
    root = parent / 'project'
    (root / 'tests').mkdir(parents=True)
    (root / 'calc.py').write_text('def add(x, y):\n    return x - y\n', encoding='utf-8')
    (root / 'tests/test_add.py').write_text(
        'import unittest\nfrom calc import add\n\nclass SumTest(unittest.TestCase):\n'
        '    def test_sum(self):\n        self.assertEqual(add(2, 3), 5)\n', encoding='utf-8')
    for args in (['init', '--quiet', '--template='], ['add', '--', 'calc.py', 'tests/test_add.py'],
                 ['-c', 'user.name=NoteBuddy QA', '-c', 'user.email=lab@example.invalid',
                  '-c', 'commit.gpgSign=false', 'commit', '-qm', 'Seed arithmetic fixture']):
        subprocess.run(['git', *args], cwd=root, check=True,
                       env={k: v for k, v in os.environ.items() if not k.startswith('GIT_')} |
                           {'GIT_CONFIG_NOSYSTEM': '1', 'GIT_CONFIG_GLOBAL': os.devnull})
    return root


def editor_check(editor, output, execute):
    project = Path(__file__).resolve().parents[1]
    with tempfile.TemporaryDirectory(prefix='atelier-spec-') as directory:
        profile = Path(directory)
        root = fixture(profile)
        token = uuid.uuid4().hex
        (profile / 'spec-check.owner').write_text(token, encoding='ascii')
        env = dict(os.environ, NOTEBUDDY_UNITY_LAB='1', NOTEBUDDY_SPEC_TOKEN=token,
                   NOTEBUDDY_UNITY_STORE=str(profile), NOTEBUDDY_SPEC_OUTPUT=str(output),
                   NOTEBUDDY_SPEC_EXECUTE='1' if execute else '0')
        log = output / 'playmode.log'
        code = driver('HudPhoto').run_on_private_desktop(
            [str(editor.resolve(strict=True)), '-force-d3d11', '-projectPath', str(project),
             '-notebuddy-spec-check', '-executeMethod', 'NoteBuddy.UnityGame.BirthScreen.RunSpecBookChecks',
             '-logFile', str(log)], project, env, 630)
        text = log.read_text(encoding='utf-8', errors='replace')
        db = profile / 'adventure-lab' / 'buddy-unity-v1.sqlite3'
        if db.exists():
            records = sqlite3.connect(db.as_uri() + '?mode=ro', uri=True)
            try:
                if records.execute("SELECT 1 FROM sqlite_master WHERE name='buddy_specs'").fetchone():
                    row = records.execute('SELECT data FROM buddy_specs ORDER BY rowid DESC LIMIT 1').fetchone()
                    if row:
                        (output / 'reviewed.md').write_text(json.loads(row[0]).get('specMarkdown', ''), 'utf-8')
            finally:
                records.close()
        if code or 'SpecForge Play Mode checks passed.' not in text or re.search(r'(?:error|warning) CS\d+|Exception:', text):
            raise RuntimeError(f'SpecForge Play Mode failed ({code}). See {log}')
        changes = subprocess.check_output(['git', 'diff', '--name-only'], cwd=root).splitlines()
        assert changes == ([b'calc.py'] if execute else [])
        print('SpecForge Play Mode passed.', flush=True)


def player_check(player, output, language, execute, reopens):
    class BookSmoke(driver('Language').LanguageSmoke):
        def control(self, key, timeout=25):
            return self.observe(lambda s: any(c['id'] == key for c in s['controls']), key, timeout)

        def field(self, key, value, state_key):
            self.press(key)
            self.observe(lambda s: s['textFocused'], 'focus ' + key)
            for char in value:
                self.desktop.u.PostMessageW(self.hwnd, 0x102, ord(char), 1)
                time.sleep(.008)
            self.observe(lambda s: s[state_key] == len(value), 'text ' + key, 8)

        def read_record(self):
            path = self.profile / 'adventure-lab' / 'buddy-unity-v1.sqlite3'
            db = sqlite3.connect(path.as_uri() + '?mode=ro', uri=True)
            try:
                row = db.execute('SELECT workspace,save_path FROM spec_folders').fetchone()
                if db.execute("SELECT 1 FROM sqlite_master WHERE name='buddy_specs'").fetchone():
                    state, data, file = db.execute('SELECT state,data,saved_path FROM buddy_specs ORDER BY rowid DESC').fetchone()
                    return row, dict(json.loads(data), state=state, savedPath=file)
                return row, {}
            finally:
                db.close()

        def open_book(self):
            self.journal()
            self.press('growth.work')
            self.observe(lambda s: s['adventurePage'] == 'work' and s['specState'] != 'status', 'work')
            self.press('work.spec')

        def reopen_results(self, receipt, coins):
            import win32api
            import win32con
            import win32process
            process = win32api.OpenProcess(win32con.PROCESS_QUERY_INFORMATION | win32con.PROCESS_VM_READ,
                                           False, self.proc.pid)
            samples = []
            try:
                for step in range(1, reopens + 1):
                    self.open_book()
                    self.control('spec.pages')
                    read = self.observe(lambda s: s['specState'] == 'execution_done', 'restored receipt')
                    assert not any(c['id'] in ('spec.execute', 'spec.confirm') for c in read['controls'])
                    assert self.read_record()[1] == receipt and read['coins'] == coins
                    self.press('spec.close')
                    self.page('')
                    if step == 1 or step % 5 == 0 or step == reopens:
                        request = self.frames / 'resources.request'
                        request.touch(exist_ok=False)
                        self.wait(lambda: not request.exists(), 'sample resources', 15)
                        with (self.frames / 'resources.csv').open(encoding='utf-8-sig', newline='') as f:
                            resources = list(csv.DictReader(f))[-1]
                        memory = win32process.GetProcessMemoryInfo(process)
                        samples.append(dict(reopen=step, commit_bytes=memory['PagefileUsage'], **resources))
                with (self.out / 'reopen.csv').open('w', newline='', encoding='utf-8') as f:
                    writer = csv.DictWriter(f, fieldnames=samples[0].keys())
                    writer.writeheader()
                    writer.writerows(samples)
                print(reopens, 'restored receipts with the same wallet and no new run', flush=True)
            finally:
                process.Close()

        def check_explorer(self, expected):
            import win32gui
            import win32con
            def find_folder():
                matches = []
                def visit(hwnd, _):
                    if (win32gui.GetClassName(hwnd) == 'CabinetWClass' and win32gui.IsWindowVisible(hwnd) and
                            expected.name in win32gui.GetWindowText(hwnd)):
                        matches.append(hwnd)
                    return True
                win32gui.EnumWindows(visit, None)
                return matches
            opened = self.wait(find_folder, 'Explorer at the saved folder', 10)
            print('Explorer opened', expected.name, flush=True)
            win32gui.PostMessage(opened[0], win32con.WM_CLOSE, 0, 0)

        def motion(self, phase, name, timeout=18):
            state = self.observe(lambda s: s['workPose'] == phase and s['workArrived'] and
                                 s['workSeconds'] > .7, name, timeout)
            assert state['zone'] == 'room' and state['workWalkable']
            assert 0 < state['petX'] < state['width'] and 0 < state['petY'] < state['height'] - 88
            print(phase, state['x'], state['z'], state['petX'], state['petY'], flush=True)
            self.capture(name + '-' + language)
            return (state['x'], state['z'])

        def exercise(self, root):
            save = root.parent / ('saved specs ' + uuid.uuid4().hex[:8])
            self.launch('born')
            self.language(language)
            self.press('settings.open')
            self.press('settings.project')
            self.field('settings.workspace', str(root), 'projectLength')
            self.field('settings.specPath', str(save), 'savePathLength')
            self.label('settings.applyProject', language)
            self.press('settings.applyProject')
            self.observe(lambda s: not s['working'] and s['projectConfigured'], 'persisted')
            self.capture('settings-' + language)
            self.press('settings.projectBack')
            self.press('settings.codex')
            self.press('settings.save')
            self.observe(lambda s: not s['settingsOpen'] and s['provider'] == 'codex', 'selected CLI')
            self.stop()
            assert self.read_record()[0] == (str(root), str(save))
            state = self.launch('born')
            assert state['language'] == language and state['projectConfigured'] and state['provider'] == 'codex'
            self.open_book()
            task = ('Fix add in calc.py to return the sum of two integers. Edit only calc.py. '
                    'Keep all tests unchanged. Describe the change in 6 detailed numbered steps '
                    'including the boundary checks, with three concrete acceptance criteria.')
            self.field('spec.input', task, 'specInputLength')
            self.label('spec.generate', language)
            self.capture('request-' + language)
            initial = self.control('spec.generate')
            self.press('spec.generate')
            self.control('spec.progress')
            desk = self.motion('generating_spec', 'writing')
            front = self.motion('spec_ready', 'present', 210)
            assert desk != front
            self.observe(lambda s: s['specState'] != 'generate_spec', 'CLI result', 210)
            state = self.control('spec.save')
            self.capture('book-' + language)
            record = self.read_record()[1]
            assert state['specVerified'] and record['verifyPassed'], record.get('warnings')
            assert record['targetFiles'] == ['calc.py'] and not record['newFiles']
            assert not save.exists() and 'x - y' in (root / 'calc.py').read_text()
            box = self.hit(state, 'spec.pages')
            # Drag the rendered scroll thumb. A private desktop does not receive global wheel input.
            x, y = box['x'] + box['w']-9, box['y'] + box['h']*.12
            self.pointer(state, x, y, [(0x200, 0), (0x201, 1)])
            for step in range(1, 11):
                self.pointer(state, x, y + box['h']*.08*step, [(0x200, 1)])
            self.pointer(state, x, y + box['h']*.8, [(0x202, 0)])
            self.observe(lambda s: s['specScroll'] > 0, 'long spec scroll', 5)
            self.capture('scroll-' + language)
            # A draft left in the input field must not capture typing on the spread.
            self.press('spec.new')
            self.field('spec.input', 'Draft', 'specInputLength')
            self.press('spec.resume')
            self.control('spec.pages')
            resumed = self.observe(lambda s: not s['textFocused'] and s['imeMode'] == 'Off',
                                   'release the hidden draft field', 5)
            assert resumed['specScroll'] > 0 and self.read_record()[1] == record
            self.press('spec.save')
            self.control('spec.folder')
            file = Path(self.read_record()[1]['savedPath'])
            assert file.parent == save and re.fullmatch(r'\d{4}-\d{2}-\d{2}_.+\.md', file.name)
            assert file.read_bytes() == record['specMarkdown'].encode('utf-8') and len(list(save.iterdir())) == 1
            (self.out / 'saved.md').write_bytes(file.read_bytes())
            self.capture('saved-' + language)
            self.press('spec.folder')
            self.observe(lambda s: s['specState'] == 'spec_ready' and not s['specNotice'], 'open folder')
            self.check_explorer(save)
            assert not subprocess.check_output(['git', 'status', '--porcelain'], cwd=root)
            if execute:
                self.label('spec.execute', language)
                self.press('spec.execute')
                self.control('spec.confirm')
                self.label('spec.confirm', language)
                self.capture('approval-' + language)
                prepared = self.read_record()[1]
                assert prepared['state'] == 'spec_ready' and 'approval' in prepared
                self.press('spec.cancel')
                # Approval also shows spec_ready. During cancellation the review controls
                # return before the service commits. Require both in the same frame.
                cancelled = self.observe(lambda s: s['specState'] == 'spec_ready' and
                                         any(c['id'] == 'spec.execute' for c in s['controls']),
                                         'cancelled approval')
                assert not cancelled['specNotice'] and cancelled['imeMode'] == 'Off'
                assert not cancelled['textFocused'] and not any(c['id'] == 'spec.confirm' for c in cancelled['controls'])
                assert 'approval' not in self.read_record()[1]
                assert not subprocess.check_output(['git', 'status', '--porcelain'], cwd=root)
                self.press('spec.execute')
                self.control('spec.confirm')
                self.press('spec.confirm')
                bench = self.motion('executing_spec', 'building')
                assert bench not in (desk, front)
                arrived = self.motion('execution_done', 'reward', 300)
                assert sum(abs(a-b) for a, b in zip(arrived, front)) < .01
                state = self.observe(lambda s: s['specState'] == 'execution_done', 'execution result', 15)
                receipt = self.read_record()[1]
                assert receipt['testsPassed'] and receipt['testsRan'] and receipt['testExitCode'] == 0, receipt
                assert receipt['modifiedFiles'] == ['calc.py'] and receipt['rewardXp'] > 0
                assert state['coins'] == initial['coins'] + receipt['rewardCoins'] and receipt['rewardCoins'] > 0
                diff = subprocess.check_output(['git', 'diff', '--numstat'], cwd=root).strip().decode()
                change = receipt['changes'][0]
                assert diff == f"{change['added']}\t{change['deleted']}\tcalc.py", diff
                assert file.read_bytes() == record['specMarkdown'].encode('utf-8')
                (self.out / 'receipt.json').write_text(json.dumps(receipt, indent=2, ensure_ascii=False), 'utf-8')
                print(diff, receipt['testCommand'], receipt['testExitCode'], 'reward',
                      receipt['rewardCoins'], receipt['rewardXp'], flush=True)
                self.capture('result-' + language)
            self.press('spec.close')
            self.page('')
            self.observe(lambda s: not s['workPose'] and s['zone'] == initial['zone'] and
                         abs(s['x'] - initial['x']) + abs(s['z'] - initial['z']) < .05, 'restored position')
            if execute:
                self.stop()
                restarted = self.launch('born')
                assert restarted['coins'] == state['coins']
                self.reopen_results(receipt, state['coins'])
            else:
                assert self.read_record()[1]['state'] == 'spec_ready'
            print('Passed', language, file.name, flush=True)

    app = BookSmoke(player, output / language)
    with tempfile.TemporaryDirectory(prefix='atelier-spec-') as folder:
        try:
            app.exercise(fixture(Path(folder)))
        except Exception:
            if app.hwnd:
                app.capture('failure')
            raise
        finally:
            app.stop()


def isolated_player(player, output, language, execute, reopens):
    # The controller has no window of its own. Verify the desktop inside the child, before launching Unity.
    import win32con
    import win32event
    import win32process
    import win32service
    name = 'NoteBuddySpec_' + uuid.uuid4().hex
    desktop = win32service.CreateDesktop(name, 0, win32con.GENERIC_ALL, None)
    try:
        info = win32process.STARTUPINFO()
        info.lpDesktop = name
        command = [sys.executable, '-X', 'utf8', str(Path(__file__).resolve()), '--player', str(player.resolve()),
                   '--out', str(output), '--language', language, '--private', name]
        if execute:
            command.extend(['--execute', '--reopens', str(reopens)])
        proc, thread, _, _ = win32process.CreateProcess(command[0], subprocess.list2cmdline(command), None, None,
            False, win32con.CREATE_NO_WINDOW, None, str(Path.cwd()), info)
        try:
            if win32event.WaitForSingleObject(proc, 1200000) == win32event.WAIT_TIMEOUT:
                raise TimeoutError('SpecForge player check exceeded 20 minutes.')
            return win32process.GetExitCodeProcess(proc)
        finally:
            thread.Close()
            proc.Close()
    finally:
        desktop.CloseDesktop()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    target = parser.add_mutually_exclusive_group(required=True)
    target.add_argument('--editor', type=Path)
    target.add_argument('--player', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--language', choices=['ko', 'en', 'both'], default='both')
    parser.add_argument('--execute', action='store_true', help='Also approve and execute on the temporary arithmetic fixture')
    parser.add_argument('--reopens', type=int, default=1, help='Read-only repeat checks after player restart')
    parser.add_argument('--private', help=argparse.SUPPRESS)
    args = parser.parse_args()
    if not 1 <= args.reopens <= 60:
        parser.error('--reopens must be between 1 and 60')
    output = args.out.resolve()
    output.mkdir(parents=True, exist_ok=True)
    if args.editor:
        editor_check(args.editor, output, args.execute)
        return
    if args.private:
        with (output / 'player.log').open('w', encoding='utf-8', buffering=1) as log:
            sys.stdout = sys.stderr = log
            try:
                import win32api
                import win32con
                import win32service
                desktop = win32service.GetThreadDesktop(win32api.GetCurrentThreadId())
                assert win32service.GetUserObjectInformation(desktop, win32con.UOI_NAME) == args.private
                for language in (('ko', 'en') if args.language == 'both' else (args.language,)):
                    player_check(args.player.resolve(), output, language, args.execute, args.reopens)
            except Exception:
                traceback.print_exc()
                raise SystemExit(1)
        return
    code = isolated_player(args.player, output, args.language, args.execute, args.reopens)
    print((output / 'player.log').read_text(encoding='utf-8'))
    raise SystemExit(code)


if __name__ == '__main__':
    main()
