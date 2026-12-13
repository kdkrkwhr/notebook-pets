"""Fixed checks run on the proposed bytes before applying them. Never run a command from Markdown."""
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

from spec_paths import component
from specforge import DIFF_CHECK, NODE_TEST, PYTHON_TEST


def snapshot(folder, files):
    for name, data in files.items():
        for part in name.split('/'):
            component(part)
            if part.startswith('.'):
                raise ValueError
        path = folder / name
        path.parent.mkdir(exist_ok=True, parents=True)
        path.write_bytes(data)


def whitespace(root, before, after, timeout):
    env = {k: v for k, v in os.environ.items() if not k.startswith('GIT_')}
    env.update(GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM='1')
    def git(*args):
        return subprocess.run(['git', *args], cwd=root, env=env, stdin=subprocess.DEVNULL,
                              capture_output=True, timeout=timeout,
                              creationflags=subprocess.CREATE_NO_WINDOW if os.name == 'nt' else 0)
    git('init', '-q', '--template=').check_returncode()
    git('config', '--local', 'core.whitespace', 'cr-at-eol').check_returncode()
    snapshot(root, before)
    git('add', '--', '.').check_returncode()
    snapshot(root, after)
    git('add', '--intent-to-add', '--', '.').check_returncode()
    return git('diff', '--check').returncode


def stage_python(directory):
    """Use a local interpreter and stdlib only. Never include site packages or Python startup scripts."""
    exe = shutil.which('python.exe') if getattr(sys, 'frozen', False) else sys._base_executable
    if not exe:
        raise FileNotFoundError
    runtime = Path(exe).resolve().parent
    library = runtime / 'Lib'
    if not (library / 'unittest').is_dir():
        raise FileNotFoundError
    for pattern in ('python.exe', 'python3*.dll', 'vcruntime*.dll'):
        for file in runtime.glob(pattern):
            shutil.copyfile(file, directory / file.name)
    (directory / 'DLLs').mkdir()
    for file in (runtime / 'DLLs').iterdir():
        if file.suffix.lower() in ('.dll', '.pyd'):
            shutil.copyfile(file, directory / 'DLLs' / file.name)
    with zipfile.ZipFile(directory / 'stdlib.zip', 'w') as archive:
        for root, dirs, names in os.walk(library):
            dirs[:] = [name for name in dirs if name not in ('site-packages', '__pycache__', 'test', 'tests', 'idlelib')]
            for name in names:
                if name.endswith('.py') and name not in ('sitecustomize.py', 'usercustomize.py'):
                    path = Path(root) / name
                    archive.write(path, path.relative_to(library))
    (directory / 'python._pth').write_text('stdlib.zip\nDLLs\nproject\n', 'ascii')
    return directory / 'python.exe'


def run(command, before, after, workspace, *, timeout=45):
    if command not in (PYTHON_TEST, NODE_TEST, DIFF_CHECK):
        raise ValueError('Unknown check')
    result = dict(testCommand=command, testsRan=False, testsPassed=False, testExitCode=-1, testTimedOut=False)
    try:
        with tempfile.TemporaryDirectory(prefix='atelier-verify-') as directory:
            temp = Path(directory).resolve()
            if temp.is_relative_to(workspace):
                raise ValueError('Project cannot contain the verification directory.')
            root = temp / 'project'
            root.mkdir()
            if command == DIFF_CHECK:
                result['testExitCode'] = whitespace(root, before, after, timeout)
            elif os.name == 'nt':
                from spec_check_windows import appcontainer
                snapshot(root, after)
                if command == PYTHON_TEST:
                    exe = stage_python(temp)
                    args = [str(exe), *PYTHON_TEST.split()[1:]]
                else:
                    node = shutil.which('node.exe')
                    if not node:
                        raise FileNotFoundError
                    exe = temp / 'node.exe'
                    shutil.copyfile(node, exe)
                    # The staging tree contains regular files only. Avoid resolving inaccessible parent drives.
                    # Node 22 requires the original spelling, also accepted by newer Node versions.
                    # Keep the reviewed command in saved specs stable and adapt only the fixed argv.
                    node_test = NODE_TEST.replace('--test-isolation=none', '--experimental-test-isolation=none')
                    args = [str(exe), *node_test.split()[1:]]
                exit_code, log = appcontainer(temp, args, root, timeout)
                if command == PYTHON_TEST:
                    ran = bool(re.search(rb'(?m)^Ran [1-9]\d* tests? in ', log))
                    complete = b'skipped=' not in log and b'expected failures=' not in log
                else:
                    ran = bool(re.search(rb'(?m)tests [1-9]\d*\s*$', log))
                    complete = not re.search(rb'(?:skipped|todo) [1-9]', log)
                result.update(testExitCode=exit_code, testsRan=ran,
                              testsPassed=ran and complete and exit_code == 0)
    except subprocess.TimeoutExpired:
        result['testTimedOut'] = True
    except (OSError, subprocess.SubprocessError):
        # A missing interpreter or sandbox is never an invitation to run unsandboxed.
        pass
    return result
