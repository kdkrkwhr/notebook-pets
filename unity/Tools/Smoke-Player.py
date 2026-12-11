"""Drive the actual Windows player with native mouse/keyboard input and photograph its frames."""
import argparse
import base64
import ctypes as C
from ctypes import wintypes as W
import hashlib
from io import BytesIO
import json
import math
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time
from datetime import datetime


class Mouse(C.Structure):
    _fields_ = [('dx', W.LONG), ('dy', W.LONG), ('data', W.DWORD), ('flags', W.DWORD),
                ('time', W.DWORD), ('extra', C.c_size_t)]


class Key(C.Structure):
    _fields_ = [('vk', W.WORD), ('scan', W.WORD), ('flags', W.DWORD),
                ('time', W.DWORD), ('extra', C.c_size_t)]


class InputData(C.Union):
    _fields_ = [('mouse', Mouse), ('key', Key)]


class NativeInput(C.Structure):
    _fields_ = [('kind', W.DWORD), ('data', InputData)]


class Desktop:
    def __init__(self):
        self.u = C.WinDLL('user32', use_last_error=True)
        self.callback = C.WINFUNCTYPE(W.BOOL, W.HWND, W.LPARAM)
        for name, result, args in [
            ('EnumWindows', W.BOOL, [self.callback, W.LPARAM]),
            ('EnumChildWindows', W.BOOL, [W.HWND, self.callback, W.LPARAM]),
            ('GetDlgItem', W.HWND, [W.HWND, C.c_int]),
            ('SendMessageW', W.LPARAM, [W.HWND, W.UINT, W.WPARAM, W.LPARAM]),
            ('GetWindowThreadProcessId', W.DWORD, [W.HWND, C.POINTER(W.DWORD)]),
            ('IsWindowVisible', W.BOOL, [W.HWND]), ('GetForegroundWindow', W.HWND, []),
            ('SetForegroundWindow', W.BOOL, [W.HWND]), ('ShowWindow', W.BOOL, [W.HWND, C.c_int]),
            ('AttachThreadInput', W.BOOL, [W.DWORD, W.DWORD, W.BOOL]),
            ('GetClassNameW', C.c_int, [W.HWND, W.LPWSTR, C.c_int]),
            ('ClientToScreen', W.BOOL, [W.HWND, C.POINTER(W.POINT)]),
            ('GetClientRect', W.BOOL, [W.HWND, C.POINTER(W.RECT)]),
            ('GetWindowRect', W.BOOL, [W.HWND, C.POINTER(W.RECT)]),
            ('SetWindowPos', W.BOOL, [W.HWND, W.HWND, C.c_int, C.c_int, C.c_int, C.c_int, W.UINT]),
            ('GetCursorPos', W.BOOL, [C.POINTER(W.POINT)]),
            ('SetCursorPos', W.BOOL, [C.c_int, C.c_int]), ('WindowFromPoint', W.HWND, [W.POINT]),
            ('GetAncestor', W.HWND, [W.HWND, W.UINT]), ('GetSystemMetrics', C.c_int, [C.c_int]),
            ('PostMessageW', W.BOOL, [W.HWND, W.UINT, W.WPARAM, W.LPARAM]),
            ('SendInput', W.UINT, [W.UINT, C.POINTER(NativeInput), C.c_int])
        ]:
            fn = getattr(self.u, name)
            fn.restype, fn.argtypes = result, args
        if hasattr(self.u, 'SetProcessDpiAwarenessContext'):
            self.u.SetProcessDpiAwarenessContext(C.c_void_p(-4))
        self.initial_focus = self.u.GetForegroundWindow()
        self.initial_pointer = W.POINT()
        self.u.GetCursorPos(C.byref(self.initial_pointer))

    def restore(self):
        self.u.SetCursorPos(self.initial_pointer.x, self.initial_pointer.y)
        if self.initial_focus:
            self.u.SetForegroundWindow(self.initial_focus)

    def player_window(self, pid):
        found = []
        def inspect(hwnd, _):
            owner = W.DWORD()
            self.u.GetWindowThreadProcessId(hwnd, C.byref(owner))
            if owner.value == pid and self.u.IsWindowVisible(hwnd):
                class_name = C.create_unicode_buffer(128)
                self.u.GetClassNameW(hwnd, class_name, 128)
                if class_name.value == 'UnityWndClass':
                    found.append(hwnd)
            return True
        self.u.EnumWindows(self.callback(inspect), 0)
        return next(iter(found), None)

    def focus(self, hwnd):
        if self.u.GetForegroundWindow() == hwnd:
            return
        self.u.ShowWindow(hwnd, 9)
        foreground = self.u.GetForegroundWindow()
        other = self.u.GetWindowThreadProcessId(foreground, None) if foreground else 0
        here = C.windll.kernel32.GetCurrentThreadId()
        joined = other and other != here and self.u.AttachThreadInput(here, other, True)
        try:
            self.u.SetForegroundWindow(hwnd)
        finally:
            if joined:
                self.u.AttachThreadInput(here, other, False)
        time.sleep(0.15)
        if self.u.GetForegroundWindow() == hwnd:
            return
        # A process launched by an installer may lack foreground activation
        # rights. Activate its own visible title bar with a native click.
        bounds = W.RECT()
        self.u.GetWindowRect(hwnd, C.byref(bounds))
        origin = W.POINT(0, 0)
        self.u.ClientToScreen(hwnd, C.byref(origin))
        point = W.POINT((bounds.left + bounds.right) // 2, (origin.y + bounds.top) // 2)
        flags = 0x0001 | 0x0002 | 0x0010
        self.u.SetWindowPos(hwnd, -1, 0, 0, 0, 0, flags)
        try:
            self.u.SetCursorPos(point.x, point.y)
            time.sleep(.15)
            if self.u.GetAncestor(self.u.WindowFromPoint(point), 2) == hwnd:
                self.mouse(True)
                self.mouse(False)
                time.sleep(.25)
        finally:
            self.u.SetWindowPos(hwnd, -2, 0, 0, 0, 0, flags)
        if self.u.GetForegroundWindow() != hwnd:
            raise RuntimeError('Could not focus the visible player window.')

    def move(self, hwnd, state, x, y):
        rect = W.RECT()
        if not self.u.GetClientRect(hwnd, C.byref(rect)):
            raise C.WinError(C.get_last_error())
        point = W.POINT(round(x*rect.right/state['width']), round(y*rect.bottom/state['height']))
        if not (0 <= point.x < rect.right and 0 <= point.y < rect.bottom):
            raise RuntimeError(f'Control is outside the player viewport: {point.x}, {point.y}')
        self.u.ClientToScreen(hwnd, C.byref(point))
        hovered = self.u.GetAncestor(self.u.WindowFromPoint(point), 2)
        if hovered != hwnd or self.u.GetForegroundWindow() != hwnd:
            raise RuntimeError('Another window covers the player. Input stopped.')
        if not self.u.SetCursorPos(point.x, point.y):
            raise C.WinError(C.get_last_error())

    def send(self, event):
        if self.u.SendInput(1, C.byref(event), C.sizeof(event)) != 1:
            raise C.WinError(C.get_last_error())

    def mouse(self, down):
        self.send(NativeInput(0, InputData(mouse=Mouse(flags=2 if down else 4))))

    def key(self, vk, up=False, char=0):
        self.send(NativeInput(1, InputData(key=Key(vk, char, (2 if up else 0) | (4 if char else 0)))))

    def replace_text(self, value):
        self.key(0x11)
        try:
            self.key(0x41)
            self.key(0x41, up=True)
        finally:
            self.key(0x11, up=True)
        time.sleep(0.1)
        if not value:
            self.key(0x08)
            self.key(0x08, up=True)
            return
        utf16 = value.encode('utf-16-le')
        for i in range(0, len(utf16), 2):
            unit = int.from_bytes(utf16[i:i+2], 'little')
            self.key(0, char=unit)
            self.key(0, up=True, char=unit)
            time.sleep(0.05)

    def file_dialog(self, pid):
        found = []
        @self.callback
        def inspect(hwnd, _):
            owner = W.DWORD()
            self.u.GetWindowThreadProcessId(hwnd, C.byref(owner))
            if owner.value == pid and self.u.IsWindowVisible(hwnd):
                name = C.create_unicode_buffer(128)
                self.u.GetClassNameW(hwnd, name, len(name))
                if name.value == '#32770' and self.u.GetDlgItem(hwnd, 1):
                    found.append(hwnd)
            return True
        self.u.EnumWindows(inspect, 0)
        return found[0] if len(found) == 1 else None

    def file_edit(self, hwnd):
        edits = []
        @self.callback
        def collect(child, _):
            cls = C.create_unicode_buffer(64)
            self.u.GetClassNameW(child, cls, len(cls))
            if cls.value == 'Edit' and self.u.IsWindowVisible(child):
                edits.append(child)
            return True
        self.u.EnumChildWindows(hwnd, collect, 0)
        return edits[-1] if edits else None

    def select_file(self, pid, path, wait):
        dialog = wait(lambda: self.file_dialog(pid), 'owned native file chooser', 20)
        self.focus(dialog)
        edit = wait(lambda: self.file_edit(dialog), 'native filename field', 10)
        if self.file_dialog(pid) != dialog:
            raise RuntimeError('The file chooser changed before selection.')
        filename = C.create_unicode_buffer(str(path))
        self.u.SendMessageW(edit, 0x000C, 0, C.addressof(filename))
        actual = C.create_unicode_buffer(len(filename) + 1)
        self.u.SendMessageW(edit, 0x000D, len(actual), C.addressof(actual))
        if actual.value != str(path):
            raise RuntimeError('The native chooser did not accept the exact fixture path.')
        button = self.u.GetDlgItem(dialog, 1)
        bounds = W.RECT()
        if not button or not self.u.GetWindowRect(button, C.byref(bounds)):
            raise RuntimeError('The native Open button is unavailable.')
        point = W.POINT((bounds.left + bounds.right)//2, (bounds.top + bounds.bottom)//2)
        if self.file_dialog(pid) != dialog or self.u.WindowFromPoint(point) != button:
            raise RuntimeError('Another window covers the file chooser.')
        self.u.SetCursorPos(point.x, point.y)
        time.sleep(.06)
        self.mouse(True)
        try:
            time.sleep(.08)
        finally:
            self.mouse(False)


def upload_evidence(path):
    """Compute the prepared orientation, size and RGBA pixels independently of the player."""
    from PIL import Image, ImageOps
    content = path.read_bytes()
    if len(content) > 16 * 1024 * 1024:
        raise ValueError('Upload fixture exceeds 16 MiB.')
    with Image.open(BytesIO(content), formats=('PNG', 'JPEG', 'WEBP')) as src:
        if max(src.size) > 4096 or getattr(src, 'is_animated', False):
            raise ValueError('Use a still upload fixture of at most 4096 pixels per side.')
        source_size = list(src.size)
        rgba = ImageOps.exif_transpose(src).convert('RGBA')
    rgba.thumbnail((2048, 2048), Image.Resampling.LANCZOS)
    while True:
        buf = BytesIO()
        rgba.save(buf, format='PNG')
        if buf.tell() <= 4 * 1024 * 1024:
            break
        rgba.thumbnail(tuple(max(1, n * 3 // 4) for n in rgba.size), Image.Resampling.LANCZOS)
    return dict(kind='upload', file=path.name, sourceSize=source_size, size=list(rgba.size),
                sourceSha256=hashlib.sha256(content).hexdigest(), rgbaSha256=hashlib.sha256(rgba.tobytes()).hexdigest())


class Smoke:
    def __init__(self, args):
        self.args = args
        self.upload = args.upload.resolve(strict=True) if getattr(args, 'upload', None) else None
        self.player = args.player.resolve(strict=True)
        self.out = args.out.resolve()
        self.profile = self.out / 'profile'
        if args.resume and not self.profile.is_dir():
            raise ValueError('--resume needs an existing QA output directory with a saved profile.')
        if not args.resume and self.out.exists() and any(self.out.iterdir()):
            raise ValueError('Use a new or empty --out directory. Each run uses a fresh isolated notebook.')
        self.out.mkdir(parents=True, exist_ok=True)
        self.run_dir = self.out / ('resume-' + datetime.now().strftime('%Y%m%d-%H%M%S-%f')) if args.resume else self.out
        self.frames = self.run_dir / 'frames'
        self.frames.mkdir(parents=True)
        self.checkpoint_file = self.out/'smoke-checkpoint.json'
        self.checkpoint = json.loads(self.checkpoint_file.read_text('utf-8')) if self.checkpoint_file.exists() else {}
        self.analyze_clicks = 0
        self.service = self.player.parent / (self.player.stem + '_Data') / 'StreamingAssets' / 'BuddyService.exe'
        if not self.service.is_file():
            raise FileNotFoundError(self.service)
        self.desktop = Desktop()
        self.proc = self.hwnd = None
        self.launches = 0
        self.env = dict(os.environ, NOTEBUDDY_UNITY_QA=str(self.frames), NOTEBUDDY_UNITY_STORE=str(self.profile))

    def wait(self, check, message, timeout=35):
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            if self.proc and self.proc.poll() is not None:
                raise RuntimeError(f'Player exited with {self.proc.returncode} while waiting for {message}')
            result = check()
            if result:
                return result
            time.sleep(0.12)
        raise TimeoutError(message)

    def state(self):
        try:
            value = json.loads((self.frames/'ui.json').read_text('utf-8-sig'))
        except (OSError, json.JSONDecodeError):
            return {}
        if value['error']:
            raise RuntimeError('Player: ' + value['error'])
        return value

    def observe(self, predicate, message, timeout=35):
        def read():
            state = self.state()
            return state if state and predicate(state) else None
        return self.wait(read, message, timeout)

    def launch(self, phase):
        self.launches += 1
        (self.frames/'ui.json').unlink(missing_ok=True)
        width = min(1280, self.desktop.u.GetSystemMetrics(0) - 52)
        height = min(800, self.desktop.u.GetSystemMetrics(1) - 100)
        if width < 650 or height < 390:
            raise RuntimeError('An interactive desktop of at least 702 × 490 pixels is required.')
        command = [str(self.player), '-notebuddy-smoke', '-screen-fullscreen', '0', '-screen-width', str(width),
                   '-screen-height', str(height), '-logFile', str(self.run_dir / f'player-{self.launches}.log')]
        self.proc = subprocess.Popen(command, cwd=self.player.parent, env=self.env)
        self.hwnd = self.wait(lambda: self.desktop.player_window(self.proc.pid), 'visible player window', 100)
        state = self.observe(lambda s: s['phase'] == phase and not s['working'] and s['controls'], phase, 100)
        self.desktop.focus(self.hwnd)
        return state

    def stop(self):
        if self.proc and self.proc.poll() is None:
            if self.hwnd:
                self.desktop.u.PostMessageW(self.hwnd, 0x0010, 0, 0)
            try:
                self.proc.wait(timeout=15)
            except subprocess.TimeoutExpired:
                self.proc.terminate()
                self.proc.wait(timeout=10)
                raise RuntimeError('Player did not close cleanly.')
        self.proc = self.hwnd = None

    def capture(self, label):
        dest = self.frames / (label + '.png')
        tmp = self.frames / 'capture.request.tmp'
        tmp.write_text(label, encoding='ascii')
        tmp.replace(self.frames / 'capture.request')
        self.wait(lambda: dest.exists(), 'rendered frame ' + label, 35)
        if dest.read_bytes()[:8] != b'\x89PNG\r\n\x1a\n':
            raise ValueError('Invalid captured frame: ' + str(dest))
        print(f'  {label}.png', flush=True)

    def hit(self, state, control):
        for box in state.get('controls', []):
            if box['id'] == control:
                return box
        raise RuntimeError(f'Expected UI control {control} in {state.get("phase")}')

    def click_at(self, state, x, y):
        self.desktop.focus(self.hwnd)
        self.desktop.move(self.hwnd, state, x, y)
        time.sleep(0.035)
        self.desktop.mouse(True)
        try:
            time.sleep(0.075)
        finally:
            self.desktop.mouse(False)
        time.sleep(0.1)

    def click(self, control):
        state = self.observe(lambda s:any(b['id'] == control for b in s['controls']), 'visible control ' + control, 10)
        box = self.hit(state, control)
        self.click_at(state, box['x'] + box['w']/2, box['y'] + box['h']/2)

    def stroke(self, points):
        state = self.state()
        box = self.hit(state, 'canvas')
        def move(p):
            self.desktop.move(self.hwnd, state, box['x']+box['w']*p[0], box['y']+box['h']*p[1])
        self.desktop.focus(self.hwnd)
        move(points[0])
        time.sleep(0.04)
        self.desktop.mouse(True)
        try:
            time.sleep(0.055)
            for p in points[1:]:
                move(p)
                time.sleep(0.034)
        finally:
            self.desktop.mouse(False)
        time.sleep(0.075)

    def ellipse(self, cx, cy, rx, ry):
        # Overlapping back-and-forth pen strokes; every mark goes through the real drawing canvas.
        points = []
        rows = max(3, math.ceil(2*ry/0.030))
        for i in range(rows+1):
            v = -1 + 2*i/rows
            dx = rx * math.sqrt(max(0, 1-v*v))
            ends = [-dx, dx] if i % 2 == 0 else [dx, -dx]
            points.extend((cx + t, cy + ry*v) for t in ends)
        self.stroke(points)

    def draw(self):
        self.stroke([(.08, .08), (.15, .1)])
        self.observe(lambda s:s['hasInk'] and s['canUndo'], 'first stroke')
        self.click('undo')
        self.observe(lambda s:not s['hasInk'], 'undo back to blank')
        self.click('eraser')
        self.observe(lambda s:s['erasing'], 'eraser')
        self.click('brush')
        self.click('size.2')
        self.click('color.3')
        self.observe(lambda s:not s['erasing'] and s['color'] == 3 and s['size'] == 2, 'orange brush')
        self.stroke([(.59,.76),(.67,.77),(.74,.73),(.79,.63),(.78,.55),(.74,.61),(.70,.67),(.63,.70)])
        self.ellipse(.49,.68,.142,.129)
        self.stroke([(.34,.40),(.29,.225),(.43,.325),(.335,.30),(.37,.39)])
        self.stroke([(.56,.33),(.70,.225),(.66,.405),(.65,.30),(.60,.375)])
        self.ellipse(.495,.466,.19,.146)
        self.click('color.4')
        self.ellipse(.491,.517,.108,.053)
        self.click('color.1')
        self.stroke([(.391,.779),(.373,.825),(.409,.828)])
        self.stroke([(.56,.78),(.578,.825),(.611,.826)])
        self.click('color.6')
        self.stroke([(.36,.585),(.412,.612),(.51,.624),(.589,.6),(.626,.577)])
        self.stroke([(.585,.612),(.619,.684),(.635,.716)])
        self.click('color.0')
        self.click('size.1')
        self.stroke([(.405,.438),(.405,.453)])
        self.stroke([(.581,.438),(.581,.453)])
        self.stroke([(.479,.493),(.504,.493),(.491,.512),(.479,.493)])
        self.click('size.0')
        self.stroke([(.491,.515),(.485,.536),(.466,.543)])
        self.stroke([(.491,.515),(.50,.536),(.517,.54)])

    def persisted(self):
        completed = subprocess.run([str(self.service), '--store', str(self.profile)],
            input=b'{"op":"load"}', capture_output=True, timeout=40, cwd=self.service.parent)
        result = json.loads(completed.stdout.decode('utf-8-sig'))
        if not result.get('ok'):
            raise RuntimeError('Profile read: ' + str(result.get('error')))
        return result

    def walk(self, zone):
        start = self.observe(lambda s:s['zone'] == zone and s['walkTarget'], 'reachable ' + zone + ' ground')
        self.click_at(start, start['walkX'], start['walkY'])
        end = self.observe(lambda s:s['zone'] == zone and s['walkTarget'] and
                           math.hypot(s['x']-start['x'], s['z']-start['z']) > .65, zone + ' movement', 35)
        def saved():
            rec = self.persisted()
            return rec if rec['zone'] == zone and math.hypot(rec['x']-end['x'], rec['z']-end['z']) < .06 else None
        return self.wait(saved, 'saved position in ' + zone, 35)

    @staticmethod
    def require(condition, message):
        if not condition:
            raise AssertionError(message)

    def remember(self, **values):
        self.checkpoint.update(values)
        tmp = self.checkpoint_file.with_suffix('.tmp')
        tmp.write_text(json.dumps(self.checkpoint, ensure_ascii=False, indent=2), encoding='utf-8')
        tmp.replace(self.checkpoint_file)

    def open_settings(self):
        self.click('settings.open')
        return self.observe(lambda s:s['settingsOpen'], 'open AI settings')

    def close_settings(self):
        self.click('settings.close')
        return self.observe(lambda s:not s['settingsOpen'], 'closed AI settings')

    def type_setting(self, control, field, value):
        self.click(control)
        self.desktop.replace_text(value)
        self.observe(lambda s:s[field] == value, 'text in ' + control, 8)

    def edit_profile(self, key, path, model):
        self.click('settings.' + key)
        self.observe(lambda s:s['settingsProvider'] == key, 'editing ' + key)
        self.type_setting('settings.path', 'settingsPath', path)
        self.type_setting('settings.model', 'settingsModel', model)

    def save_profile(self, key, path, model):
        self.click('settings.save')
        self.observe(lambda s:not s['settingsOpen'] and not s['working'] and s['provider'] == key, 'saved ' + key)
        settings = self.persisted()['settings']
        self.require(settings['active'] == key and settings['configured'] and settings[key] == dict(path=path, model=model),
                     'Saved provider profile differs from the edited fields.')
        return settings

    def configure(self):
        initial = self.persisted()['settings']
        previous = initial['active']
        other = 'codex' if previous == 'claude' else 'claude'
        self.open_settings()
        self.capture('01-settings')
        self.edit_profile(other, str(self.out/'cancel-only.exe'), 'cancel-only-model')
        self.require(self.state()['provider'] == previous, 'Unsaved selection changed the active provider.')
        self.capture('01a-settings-unsaved')
        closed = self.close_settings()
        self.require(closed['provider'] == previous and self.persisted()['settings'] == initial,
                     'Closing AI settings saved a discarded edit.')

        self.open_settings()
        self.edit_profile(other, '', 'qa-stored-model')
        changed = self.save_profile(other, '', 'qa-stored-model')
        self.stop()
        restored = self.launch('empty')
        self.require(restored['provider'] == other and self.persisted()['settings'] == changed,
                     'The alternate profile did not persist after restarting the player.')

        desired = self.args.provider
        cli = getattr(self.args, 'cli_path', None)
        if cli:
            cli = str(Path(cli).resolve(strict=True))
        else:
            candidate = shutil.which(desired)
            native = Path.home()/'.local'/'bin'/f'{desired}.exe'
            cli = str(Path(candidate).resolve()) if candidate else (str(native) if native.is_file() else '')
        model = getattr(self.args, 'model', '')
        self.open_settings()
        self.edit_profile(desired, cli, model)
        self.click('settings.check')
        checked = self.observe(lambda s:not s['working'] and '로그인 확인 완료' in s['settingsStatus'],
                               'non-inference CLI login check', 95)
        self.require(checked['provider'] == other and self.persisted()['settings'] == changed and self.analyze_clicks == 0,
                     'Connection check changed the saved selection or requested analysis.')
        self.capture('01b-settings-checked')
        active = self.save_profile(desired, cli, model)
        self.stop()
        restored = self.launch('empty')
        self.require(restored['provider'] == desired and self.persisted()['settings'] == active,
                     'Chosen profile did not survive player restart.')
        dialog = self.open_settings()
        self.require(dialog['settingsPath'] == cli and dialog['settingsModel'] == model and dialog['settingsProvider'] == desired,
                     'Reopened settings do not contain the saved CLI path and model.')
        self.capture('01c-settings-restored')
        self.close_settings()
        self.remember(settingsChecks=dict(cancel=True, change=True, loginWithoutGeneration=True,
                                          restart=True, active=desired, model=model, cli=Path(cli).name if cli else 'auto'))

    def settings_access(self, phase, frame):
        before = self.open_settings()
        self.require(before['phase'] == phase and before['settingsProvider'] == before['provider'],
                     'Settings did not open on the active provider during ' + phase)
        self.capture(frame)
        after = self.close_settings()
        self.require(after['phase'] == phase and before['provider'] == after['provider'],
                     'Closing settings changed the current companion or provider.')

    def prepare_upload(self):
        self.click('mode.upload')
        self.observe(lambda s:s['uploadMode'] and not s['uploadReady'] and not s['hasInk'], 'empty upload mode')
        self.click('import')
        self.desktop.select_file(self.proc.pid, self.upload, self.wait)
        self.observe(lambda s:s['uploadMode'] and s['uploadReady'] and not s['hasInk'] and not s['working'],
                     'selected fixture, with a blank drawing canvas', 100)
        self.capture('02a-upload-selected')
        self.click('upload.edit')
        self.observe(lambda s:not s['uploadMode'] and s['hasInk'] and s['canUndo'], 'editable upload copy')
        self.capture('02b-upload-edit-copy')
        self.click('undo')
        self.observe(lambda s:not s['hasInk'], 'undo imported working copy')
        self.click('mode.upload')
        self.observe(lambda s:s['uploadMode'] and s['uploadReady'] and not s['hasInk'], 'original upload ready for generation')
        self.capture('02c-upload-for-analysis')

    def analyze_once(self):
        self.require(not self.args.resume, 'Resumed runs cannot request analysis.')
        self.launch('empty')
        self.capture('01-studio')
        evidence = upload_evidence(self.upload) if self.upload else dict(kind='drawing', size=[512, 512])
        self.remember(input=evidence)
        self.configure()
        self.click('mode.draw')
        self.observe(lambda s:not s['uploadMode'] and not s['hasInk'], 'blank drawing mode')
        if self.upload:
            self.prepare_upload()
        else:
            self.draw()
            self.observe(lambda s:not s['uploadMode'] and s['hasInk'], 'finished drawing')
            self.capture('02-drawing')
        ready = self.state()
        self.require(ready['provider'] == self.args.provider, 'The selected AI profile changed before figurine creation.')
        self.remember(analysisInput=dict(provider=ready['provider'], uploadMode=ready['uploadMode'],
                                         uploadReady=ready['uploadReady'], canvasHasInk=ready['hasInk']))
        print('Requesting one 3D design from the active AI', flush=True)
        self.click('analyze')
        self.analyze_clicks += 1
        self.remember(provider=self.args.provider, analyzeClicks=1)
        state = self.observe(lambda s:s['working'] == 'analyze' or s['phase'] == 'draft', 'analysis started')
        if state['working'] == 'analyze':
            self.capture('03-analyzing')
        draft = self.observe(lambda s:s['phase'] == 'draft' and not s['working'], 'analysis result', self.args.timeout)
        self.require(draft['preview'], 'The reviewed 3D model has no rendered preview.')
        self.capture('04-preview')
        raw = self.persisted()
        self.require(raw['phase'] == 'draft' and raw['draftId'] == draft['draftId'], 'Draft did not persist.')
        return raw

    def verify_drawing(self, raw):
        original = base64.b64decode(raw['image'], validate=True)
        evidence = self.checkpoint.get('input')
        if getattr(self, 'upload', None):
            current = upload_evidence(self.upload)
            self.require(not evidence or current == evidence, 'Upload fixture differs from the evidence recorded before analysis.')
            evidence = current
        evidence = evidence or dict(kind='drawing', size=[512, 512])
        size = [int.from_bytes(original[16:20], 'big'), int.from_bytes(original[20:24], 'big')]
        self.require(original[:8] == b'\x89PNG\r\n\x1a\n' and size == evidence['size'],
                     f'Archived PNG dimensions {size} do not match the expected {evidence["size"]}.')
        if evidence['kind'] == 'upload':
            from PIL import Image
            with Image.open(BytesIO(original)) as decoded:
                rgba_hash = hashlib.sha256(decoded.convert('RGBA').tobytes()).hexdigest()
            self.require(rgba_hash == evidence['rgbaSha256'], 'Archived RGBA pixels differ from the selected upload.')
        archive = self.out/'drawing.png'
        if archive.exists():
            self.require(archive.read_bytes() == original, 'Archived drawing changed. Existing evidence was preserved.')
        else:
            with archive.open('xb') as f:
                f.write(original)
        for key, value in {'draftId':raw['draftId'], 'pngSha256':hashlib.sha256(original).hexdigest(),
                           'recipeSha256':hashlib.sha256(raw['recipeJson'].encode()).hexdigest()}.items():
            self.require(key not in self.checkpoint or self.checkpoint[key] == value, 'Saved evidence mismatch: ' + key)
            self.checkpoint[key] = value
        self.remember(input=evidence)

    def review(self, raw):
        draft = self.launch('draft')
        self.require(draft['draftId'] == raw['draftId'] and draft['preview'], 'Saved preview did not reopen.')
        self.remember(suggested={k:draft[k] for k in ('name', 'species', 'element')})
        self.capture('05-reopened-draft')
        self.settings_access('draft', '05a-draft-settings')
        self.click('species.next')
        self.click('element.next')
        self.click('name')
        self.desktop.replace_text(self.args.name)
        try:
            edited = self.observe(lambda s:s['name'] == self.args.name, 'edited name', 3)
        except TimeoutError:
            # Some IMEs ignore VK_PACKET. Send the text to the same focused native editor as WM_CHAR.
            self.desktop.focus(self.hwnd)
            self.desktop.key(0x11)
            try:
                self.desktop.key(0x41)
                self.desktop.key(0x41, up=True)
            finally:
                self.desktop.key(0x11, up=True)
            time.sleep(.1)
            encoded = self.args.name.encode('utf-16-le')
            for i in range(0, len(encoded), 2):
                self.desktop.u.PostMessageW(self.hwnd, 0x0102, int.from_bytes(encoded[i:i+2], 'little'), 1)
                time.sleep(.05)
            edited = self.observe(lambda s:s['name'] == self.args.name, 'edited name through native editor', 6)
        self.require(edited['species'] != draft['species'] and edited['element'] != draft['element'],
                     'Review choices did not change.')
        self.capture('06-reviewed')
        self.remember(confirmed={k:edited[k] for k in ('name', 'species', 'element')})
        self.click('confirm')
        born = self.observe(lambda s:s['phase'] == 'born' and s['zone'] == 'yard' and not s['working'], 'born in yard')
        self.require(born['name'] == self.args.name and born['species'] == edited['species'] and
                     born['element'] == edited['element'], 'Confirmed birth differs from the reviewed fields.')
        return born

    def run(self):
        if self.args.resume:
            raw = self.persisted()
            self.require(raw['phase'] in ('draft', 'born'), 'No saved draft or companion. Resume never invokes AI.')
            print('Resuming saved ' + raw['phase'] + ' without analysis.', flush=True)
        else:
            raw = self.analyze_once()
            self.stop()
        self.verify_drawing(raw)
        if raw['phase'] == 'draft':
            born = self.review(raw)
        else:
            born = self.launch('born')
            self.require(born['draftId'] == raw['draftId'] and born['zone'] == raw['zone'] and
                         math.hypot(born['x']-raw['x'], born['z']-raw['z']) < .06,
                         'Existing companion did not reopen at its saved position.')
            self.capture('00-resumed-existing')
        confirmed = self.checkpoint.get('confirmed') or {k:raw[k] for k in ('name', 'species', 'element')}
        self.require(all(born[k] == v for k, v in confirmed.items()), 'Saved companion differs from reviewed choices.')
        self.settings_access('born', '07a-home-settings')
        if born['zone'] == 'room' and 'yardPosition' not in self.checkpoint:
            self.click('door')
            born = self.observe(lambda s:s['zone'] == 'yard', 'return to yard', 50)
        if born['zone'] == 'yard':
            self.capture('07-yard')
            yard = self.walk('yard')
            self.remember(yardPosition=[yard['x'], yard['z']])
            self.capture('08-yard-walk')
            self.click('door')
            self.observe(lambda s:s['zone'] == 'room', 'walk to the door and enter the room', 50)
        self.capture('09-room')
        room = self.walk('room')
        self.capture('10-room-walk')
        self.stop()
        resumed = self.launch('born')
        saved = self.persisted()
        self.require(resumed['zone'] == 'room' and math.hypot(resumed['x']-room['x'], resumed['z']-room['z']) < .06,
                     'Room or final walking position failed to resume.')
        self.require(saved['draftId'] == raw['draftId'] and all(saved[k] == v for k,v in confirmed.items()) and
                     saved['recipeJson'] == raw['recipeJson'] and saved['image'] == raw['image'],
                     'The companion identity, original drawing, recipe, or confirmed choices changed after restart.')
        self.capture('11-resumed')
        self.stop()
        report = {
            'result': 'pass', 'provider': self.checkpoint.get('provider'), 'resumedFrom': raw['phase'] if self.args.resume else None,
            'analyzeClicksThisRun': self.analyze_clicks, 'analyzeClicksRecorded': self.checkpoint.get('analyzeClicks'),
            'launches': self.launches, 'draftId': raw['draftId'], 'pngSha256': self.checkpoint['pngSha256'],
            'suggested': self.checkpoint.get('suggested'), 'confirmedReviewRecorded': 'confirmed' in self.checkpoint,
            'confirmed': {k:saved[k] for k in ('name', 'species', 'element')},
            'input': self.checkpoint.get('input'), 'analysisInput': self.checkpoint.get('analysisInput'),
            'settingsChecks': self.checkpoint.get('settingsChecks'),
            'yardPosition': self.checkpoint['yardPosition'], 'resumedRoomPosition': [resumed['x'], resumed['z']],
            'frames': [p.name for p in sorted(self.frames.glob('*.png'))],
        }
        (self.run_dir/'report.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
        print('Player smoke passed: ' + str(self.run_dir/'report.json'), flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--player', type=Path, required=True, help='Built Unity Windows game .exe')
    parser.add_argument('--out', type=Path, required=True, help='QA directory for the profile, frames and report')
    parser.add_argument('--resume', action='store_true', help='Continue from a saved QA draft or companion; no AI requests')
    parser.add_argument('--provider', choices=('claude', 'codex'), default='claude')
    parser.add_argument('--upload', type=Path, help='Select this PNG, JPEG or WebP in the native picker; requires Pillow for pixel verification')
    parser.add_argument('--cli-path', type=Path, help='Explicit executable for the provider profile; defaults to the detected installation')
    parser.add_argument('--model', default='', help='Provider model ID; the empty default uses the CLI default')
    parser.add_argument('--name', default='잉크별', help='Name typed into the real review form')
    parser.add_argument('--timeout', type=int, default=350, help='Seconds to wait for the active AI to design the figurine')
    args = parser.parse_args()
    if sys.platform != 'win32':
        parser.error('The Windows desktop player requires Windows.')
    smoke = Smoke(args)
    try:
        smoke.run()
    except Exception as error:
        if smoke.proc and smoke.proc.poll() is None and (smoke.frames/'ui.json').exists():
            try:
                smoke.capture('failed-frame')
            except Exception as capture_error:
                print('Frame capture: ' + str(capture_error), file=sys.stderr)
        (smoke.run_dir/'failure.txt').write_text(str(error), encoding='utf-8')
        raise
    finally:
        try:
            smoke.stop()
        finally:
            smoke.desktop.restore()


if __name__ == '__main__':
    main()
