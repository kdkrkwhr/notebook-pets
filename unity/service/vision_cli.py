"""Restricted CLI transports based on desktop/{claude,codex}.py at ac1eb746.

One explicit analysis or conversation starts at most one model request. Authentication
stays inside the installed official CLI. No keys, sessions or settings files
are copied into the game save.
"""
import base64
import json
import os
from pathlib import Path
import shutil
import signal
import subprocess
import tempfile

from appearance import MAX_REPLY

SPEC_TIMEOUT = 150


class CliUnavailable(ValueError):
    """Preflight failed before any model process started."""


class MissingCli(CliUnavailable):
    pass


class SignInRequired(CliUnavailable):
    pass


class SpecTimeout(ValueError):
    pass


def command(provider, executable='', *, spec=False):
    found = executable or shutil.which(provider)
    if not found and provider == 'claude':
        native = Path.home() / '.local/bin' / ('claude.exe' if os.name == 'nt' else 'claude')
        if native.is_file():
            found = native
    if not found:
        raise MissingCli(f'{provider} CLI를 설치하고 로그인해 주세요.')
    path = Path(found).resolve()
    if not path.is_file():
        raise MissingCli('설정한 CLI 실행 파일을 찾을 수 없어요.')
    if spec and (path.stem.lower() != provider or path.suffix.lower() not in ('', '.exe', '.cmd', '.bat', '.ps1')):
        raise MissingCli('CLI')
    if path.suffix.lower() not in ('.cmd', '.bat', '.ps1'):
        return [str(path)]
    js = {'claude': '@anthropic-ai/claude-code/cli.js', 'codex': '@openai/codex/bin/codex.js'}
    entry = path.parent / 'node_modules' / js[provider]
    node = shutil.which('node')
    if not node or not entry.is_file():
        raise ValueError(f'{provider} 공식 CLI와 Node.js 설치를 확인해 주세요.')
    if spec and provider == 'codex' and os.name == 'nt':
        # Pin the installed npm package's native executable when available. No shell or package runner.
        import platform
        arch = {'AMD64': ('x64', 'x86_64'), 'ARM64': ('arm64', 'aarch64')}.get(platform.machine().upper())
        if arch:
            native = (entry.parents[1] / 'node_modules/@openai' / f'codex-win32-{arch[0]}' / 'vendor'
                      / f'{arch[1]}-pc-windows-msvc/bin/codex.exe')
            if native.is_file():
                return [str(native.resolve())]
    return [node, str(entry)]


def environment():
    return {k: v for k, v in os.environ.items()
            if not k.startswith(('ANTHROPIC_', 'ORCA_', 'CODEX_THREAD', 'CODEX_TURN', 'OPENAI_',
                                 'CLAUDE_CODE_USE_', 'CLAUDE_CODE_OAUTH_', 'CLAUDE_CODE_API_'))
            and k not in ('CLAUDECODE', 'CODEX_API_KEY')}


def signed_in(provider, cmd, work, *, env=None):
    opts = dict(capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=8,
                cwd=work, env=environment() if env is None else env, stdin=subprocess.DEVNULL)
    if os.name == 'nt':
        opts['creationflags'] = subprocess.CREATE_NO_WINDOW
    if provider == 'claude':
        help_text = subprocess.run([*cmd, '--help'], **opts).stdout
        required = ('--safe-mode', '--restricted', '--strict-mcp-config', '--permission-prompts',
                    '--setting-sources', '--no-session-persistence', '--input-format')
        if any(flag not in help_text for flag in required):
            raise ValueError('최신 Claude Code로 업데이트해 주세요.')
        auth = subprocess.run([*cmd, '--safe-mode', '--setting-sources', '', 'auth', 'status', '--json'], **opts)
        status = json.loads(auth.stdout) if auth.returncode == 0 else {}
        if (status.get('loggedIn') is not True or status.get('authMethod') != 'claude.ai'
                or status.get('apiProvider') != 'firstParty'):
            raise SignInRequired('Claude Code에 Claude 계정으로 로그인해 주세요.')
    else:
        help_text = subprocess.run([*cmd, 'exec', '--help'], **opts).stdout
        if any(flag not in help_text for flag in ('--ignore-user-config', '--ignore-rules', '--ephemeral')):
            raise ValueError('최신 Codex CLI로 업데이트해 주세요.')
        auth = subprocess.run([*cmd, 'login', 'status'], **opts)
        if auth.returncode or 'chatgpt' not in (auth.stdout + auth.stderr).lower():
            raise SignInRequired('codex login 명령으로 ChatGPT 계정에 로그인해 주세요.')


def connection_status(provider, executable):
    """Probe only discovery and authentication. Never submit model input."""
    try:
        with tempfile.TemporaryDirectory(prefix='buddy-check-') as work:
            signed_in(provider, command(provider, executable), work)
        return dict(ok=True, connectionStatus='ready')
    except (ValueError, OSError, subprocess.TimeoutExpired) as exc:
        status = 'missing' if isinstance(exc, MissingCli) else 'signed-out' if isinstance(exc, SignInRequired) else 'error'
        return dict(ok=False, connectionStatus=status, error=str(exc) if isinstance(exc, ValueError)
                    else 'CLI 설치 경로와 로그인 상태를 확인해 주세요.')


def analyze(provider, png, prompt, executable='', model=''):
    return request(provider, prompt, executable, model, png)


def converse(provider, prompt, executable='', model=''):
    return request(provider, prompt, executable, model)


def perform_work(provider, prompt, executable, model, mode):
    return request(provider, prompt, executable, model, work_mode=mode)


def request(provider, prompt, executable, model, png=None, *, work_mode=None, workspace=None,
            source_root=None, before_launch=None):
    if provider not in ('claude', 'codex'):
        raise ValueError('사용할 CLI를 선택해 주세요.')
    task = '작업' if work_mode else '그림 분석' if png is not None else '대화'
    effort = 'high' if work_mode == 'thorough' else 'low'
    is_spec = work_mode == 'spec'
    if workspace is not None and (not is_spec or before_launch is None):
        raise ValueError('Missing project review.')
    env = environment()
    if is_spec:
        from buddy_locale import spec_text
        # Apply the same environment policy to discovery probes, Git and inference.
        env = {k: v for k, v in env.items() if not k.upper().startswith(('GIT_', 'NODE_OPTIONS', 'NODE_PATH'))}
    with tempfile.TemporaryDirectory(prefix='buddy-cli-') as directory:
        work = Path(directory)
        try:
            cmd = command(provider, executable, spec=True) if is_spec else command(provider, executable)
            # Even --help and login checks must never run a project-supplied launcher.
            project = workspace or source_root
            if is_spec and project and any(Path(arg).resolve(strict=True).is_relative_to(project) for arg in cmd):
                raise CliUnavailable(spec_text('cli'))
            signed_in(provider, cmd, work, env=env)
        except ValueError as exc:
            if is_spec:
                raise CliUnavailable(spec_text('cli')) from exc
            raise CliUnavailable(str(exc)) from exc
        except (OSError, subprocess.TimeoutExpired) as exc:
            if is_spec:
                raise CliUnavailable(spec_text('cli')) from exc
            raise CliUnavailable('CLI 설치 경로와 로그인 상태를 확인해 주세요.') from exc
        cwd = workspace or work
        output = work / 'reply.txt'
        if provider == 'claude':
            args = [*cmd, '--print', '--safe-mode', '--restricted', '--setting-sources', '',
                    '--strict-mcp-config', '--mcp-config', '{"mcpServers":{}}', '--tools', '',
                    '--disable-slash-commands', '--no-chrome', '--no-session-persistence',
                    '--input-format', 'stream-json', '--output-format', 'stream-json',
                    '--verbose', '--effort', effort, '--system-prompt']
            if not is_spec:
                args[-1:-1] = ['--permission-mode', 'dontAsk', '--permission-prompts', 'none']
            content = [{'type': 'text', 'text': prompt}]
            if png is not None:
                args.append('You are the visual component of a fictional game. Use only the attached '
                            'drawing. Do not use tools. Return the requested JSON.')
                content.insert(0, {'type': 'image', 'source': {'type': 'base64', 'media_type': 'image/png',
                               'data': base64.b64encode(png).decode('ascii')}})
            elif work_mode:
                args.append('Write the requested deliverable using the text in this request only. '
                            'You have no tools, files, or external access. Return the deliverable as plain text.')
            else:
                args.append('Speak as the fictional pet in this notebook. Use the response language specified '
                            'in the prompt. Return only short dialogue.')
            request = (json.dumps({'type': 'user', 'message': {'role': 'user', 'content': content}})
                       + '\n').encode('utf-8')
        else:
            args = [*cmd, '--no-daemon', 'exec', '--ignore-user-config', '--ephemeral',
                    '--sandbox', 'read-only', '--json', '--output-last-message', str(output), '-C', str(cwd),
                    '-c', 'web_search="disabled"', '-c', 'project_doc_max_bytes=0',
                    '-c', 'features.skip_host_skill_discovery=true', '-c', f'model_reasoning_effort="{effort}"']
            if is_spec and workspace is None:
                # A disposable repo keeps Git checks enabled without exposing project files to the planner.
                try:
                    subprocess.run(['git', 'init', '--quiet', '--template='], cwd=work, stdin=subprocess.DEVNULL,
                                   env=env,
                                   capture_output=True, timeout=8, check=True,
                                   creationflags=subprocess.CREATE_NO_WINDOW if os.name == 'nt' else 0)
                except (OSError, subprocess.SubprocessError) as exc:
                    raise CliUnavailable(spec_text('git')) from exc
            elif not is_spec:
                args += ['--ignore-rules', '--skip-git-repo-check', '-c', 'approval_policy="never"']
            for feature in ('shell_tool', 'unified_exec', 'shell_snapshot', 'apps', 'hooks', 'plugins',
                            'remote_plugin', 'multi_agent', 'view_image', 'browser_use',
                            'browser_use_external', 'browser_use_full_cdp_access', 'computer_use',
                            'in_app_browser', 'in_app_local_automation', 'image_generation'):
                args += ['--disable', feature]
            if png is not None:
                image = work / 'drawing.png'
                image.write_bytes(png)
                args += ['--image', str(image)]
            args.append('-')
            request = prompt.encode('utf-8')
        if model:
            # Put options before the Codex stdin marker, or after Claude's options.
            offset = len(args) - 1 if provider == 'codex' else len(args)
            args[offset:offset] = ['--model', model]
        opts = dict(cwd=cwd, env=env, stdin=subprocess.PIPE, stderr=subprocess.DEVNULL)
        if os.name == 'nt':
            opts['creationflags'] = subprocess.CREATE_NO_WINDOW | subprocess.CREATE_NEW_PROCESS_GROUP
        else:
            opts['start_new_session'] = True
        if before_launch:
            before_launch(cmd)
        with tempfile.TemporaryFile() as events, subprocess.Popen(args, stdout=events, **opts) as proc:
            try:
                proc.communicate(request, timeout=SPEC_TIMEOUT if is_spec else 150 if work_mode else 75 if png is not None else 35)
            except subprocess.TimeoutExpired as exc:
                if os.name == 'nt':
                    subprocess.run(['taskkill', '/PID', str(proc.pid), '/T', '/F'],
                                   capture_output=True, creationflags=subprocess.CREATE_NO_WINDOW)
                else:
                    os.killpg(proc.pid, signal.SIGKILL)
                proc.communicate()
                if is_spec:
                    raise SpecTimeout(spec_text('timeout')) from exc
                raise ValueError(f'{task} 시간이 초과되었습니다. 자동 재요청은 하지 않았습니다.') from exc
            if proc.returncode:
                if is_spec:
                    raise ValueError(spec_text('execution' if workspace else 'failed'))
                raise ValueError(f'{provider} {task}에 실패했습니다. 로그인 및 사용량을 확인해 주세요.')
            if provider == 'claude':
                # The official event stream includes the request echo. Check the total
                # before reading individual lines even if a CLI produced malformed output.
                if os.fstat(events.fileno()).st_size > max(len(request) * 4, MAX_REPLY * 8):
                    raise ValueError(f'{task} 결과가 너무 큽니다.')
                events.seek(0)
                for line in events:
                    # The echoed image can be larger than the recipe.
                    if len(line) > MAX_REPLY * 4:
                        continue
                    try:
                        event = json.loads(line)
                    except ValueError:
                        continue
                    if (isinstance(event, dict) and event.get('type') == 'result'
                            and not event.get('is_error') and isinstance(event.get('result'), str)):
                        return event['result']
            elif output.is_file() and output.stat().st_size <= MAX_REPLY * 4:
                return output.read_text('utf-8')
    if is_spec:
        raise ValueError(spec_text('execution' if workspace else 'failed'))
    raise ValueError(f'CLI의 {task} 결과를 읽을 수 없습니다. 자동 재요청은 하지 않았습니다.')
