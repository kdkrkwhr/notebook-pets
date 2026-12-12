"""Review and run one approved change set. The CLI proposes edits and never receives write tools."""
import hashlib
import json
import os
from pathlib import Path
import secrets
import time

from buddy_locale import spec_text
import spec_checks
import spec_edits
import specforge
from spec_paths import digest, identity, ordinary, source, target
import vision_cli


class StopExecution(ValueError):
    def __init__(self, issue):
        super().__init__(spec_text(issue))
        self.issue = issue


def runner(data, root):
    try:
        cmd = vision_cli.command(data['provider'], data['cliPath'], spec=True)
        signatures = []
        for arg in cmd:
            path = Path(arg).resolve(strict=True)
            if not path.is_file() or path.is_relative_to(root):
                raise ValueError
            with path.open('rb') as file:
                info = os.fstat(file.fileno())
                signatures.append([str(path), info.st_dev, info.st_ino, hashlib.file_digest(file, 'sha256').hexdigest()])
        return '\n'.join(cmd), signatures
    except (OSError, ValueError, RuntimeError) as exc:
        raise vision_cli.CliUnavailable(spec_text('cli')) from exc


def inputs(root, save, data, message):
    if not data['verifyPassed'] or data['warnings']:
        raise StopExecution('review')
    git = root / '.git'
    if not git.exists():
        raise StopExecution('repository')
    ordinary(git, directory=git.is_dir())
    # Never activate project-defined plugins, tool servers or login hooks as part of a spec request.
    for config in ('.codex', '.claude', '.mcp.json'):
        if os.path.lexists(root / config):
            raise StopExecution('configuration')
    context = specforge.scan_context(root, message, save)
    reviewed = specforge.verify_spec(data['specMarkdown'], root, context, save)
    if not reviewed['verifyPassed'] or any(data.get(key) != value for key, value in reviewed.items()):
        raise StopExecution('changed')
    names = list(data['targetFiles']) + data['referenceFiles']
    # The local test sandbox gets a bounded source snapshot. Only the reviewed sources go in the prompt.
    if data['testCommand'] != specforge.DIFF_CHECK:
        names += [entry['path'] for entry in context['files']]
    files, keys = {}, {}
    for name in dict.fromkeys(names):
        create = name in data['newFiles']
        path = target(root, name, new=create)
        keys[name] = [identity(path.parent)]
        if create:
            continue
        content = source(path)
        info = ordinary(path)
        key = digest(content)
        if key != data['stamps'].get(name, data['references'].get(name, key)):
            raise StopExecution('changed')
        keys[name].extend([info.st_dev, info.st_ino, key])
        files[name] = content
    check = dict(root=identity(root), keys=keys, spec=data['specMarkdown'], save=str(save),
                 provider=data['provider'], model=data['model'], cliPath=data['cliPath'])
    return files, digest(json.dumps(check, sort_keys=True).encode())


def prepare(root, save, data, message):
    before, fingerprint = inputs(root, save, data, message)
    spec_edits.prompt(data, before)  # Validate the size before showing a runnable review.
    resolved, signature = runner(data, root)
    token = secrets.token_hex(24)
    data['approval'] = dict(token=digest(token.encode()), expires=time.time() + 300, inputs=fingerprint,
                            cli=signature, resolved=resolved)
    return dict(approvalId=token, resolvedCli=resolved)


def matches_challenge(req, data):
    token = req.get('approvalId')
    return (isinstance(token, str) and 'approval' in data and
            secrets.compare_digest(data['approval']['token'], digest(token.encode())))


def approved(req, data):
    approval = data.get('approval')
    if (not matches_challenge(req, data) or req.get('approved') is not True
            or req.get('resolvedCli') != approval['resolved'] or time.time() > approval['expires']):
        raise StopExecution('approval')


def validate(root, save, data, message, *, launched=None):
    approved = data['approval']
    before, fingerprint = inputs(root, save, data, message)
    if fingerprint != approved['inputs']:
        raise StopExecution('changed')
    resolved, signature = runner(data, root)
    if (signature != approved['cli'] or resolved != approved['resolved']
            or (launched is not None and '\n'.join(launched) != resolved)):
        raise StopExecution('changed')
    return before


def propose(root, data, before, before_launch):
    prompt = spec_edits.prompt(data, before)
    try:
        answer = vision_cli.request(data['provider'], prompt, data['cliPath'], data['model'],
                                    work_mode='spec', workspace=root, before_launch=before_launch)
    except StopExecution:
        raise
    except vision_cli.CliUnavailable as exc:
        raise StopExecution('cli') from exc
    except vision_cli.SpecTimeout as exc:
        raise StopExecution('timeout') from exc
    except (ValueError, OSError) as exc:
        raise StopExecution('execution') from exc
    try:
        return spec_edits.proposal(answer, data, before)
    except (ValueError, RecursionError, TypeError, KeyError) as exc:
        raise StopExecution('edits') from exc


def check(data, root, before, proposed):
    result = spec_checks.run(data['testCommand'], before, {**before, **proposed}, root)
    data.update(result)
    if result['testTimedOut']:
        raise StopExecution('check_timeout')
    if result['testExitCode'] < 0:
        raise StopExecution('check_missing')
    if result['testExitCode'] or (data['testCommand'] != specforge.DIFF_CHECK and not result['testsPassed']):
        raise StopExecution('check')
