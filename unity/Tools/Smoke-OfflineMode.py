"""Exercise basic mode on a private Windows desktop with separate Korean and English notebooks."""
import argparse
from contextlib import closing
import hashlib
import json
import os
from pathlib import Path
import runpy
import shutil
import sqlite3
import subprocess
import tempfile
import uuid

from PIL import Image


run_player = runpy.run_path(str(Path(__file__).with_name('Smoke-HudPhoto.py')))['run_on_private_desktop']


def check_commissions(player, profile, language, env):
    executable = player.parent / 'NoteBuddy Atelier_Data/StreamingAssets/BuddyService.exe'

    def call(op, **values):
        request = dict(language=language, op=op, **values)
        proc = subprocess.run([str(executable), '--store', str(profile)], input=json.dumps(request).encode(),
                              env=env, capture_output=True, check=True, timeout=30,
                              creationflags=subprocess.CREATE_NO_WINDOW)
        result = json.loads(proc.stdout)
        assert result['ok'], result.get('error')
        return result

    born = call('load')
    identity = {key: born[key] for key in ('notebookId','draftId')}
    assert born['settings']['mode'] == 'basic'
    for job, feedback in [('sort','insight'), ('letter','empathy'), ('trail','courage')]:
        ready = call('work', action='run', requestId=job, jobId=job, **identity)
        assert ready['work']['result'] and ready['work']['state'] == 'ready'
        grade = dict(action='rate', requestId='rate-'+job, workId=job, feedback=feedback, rating='positive', **identity)
        assert call('work', **grade)['awardedNow'] and not call('work', **grade)['awardedNow']
    saved = call('load')
    assert {a['id']:a['points'] for a in saved['adventure']['aptitudes']} == dict(insight=2,empathy=2,courage=2)
    desk = next(i for i in saved['housing']['items'] if i['id']=='oliver-writing-table')
    assert not desk['locked']
    purchase = call('housing', action='buy', itemId=desk['id'], zone='room', revision=saved['housing']['revision'], **identity)
    assert purchase['accepted']
    assert next(i['count'] for i in call('load')['housing']['items'] if i['id']==desk['id']) == 1


def exercise(player, output, photo, language, kind):
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='notebuddy-offline-') as directory:
        profile = Path(directory)
        token = uuid.uuid4().hex
        (profile / 'hud-check.owner').write_text(token, 'ascii')
        images = profile / 'captures'
        env = dict(os.environ, PATH=directory, HOME=directory, USERPROFILE=directory,
                   NOTEBUDDY_UNITY_STORE=directory, NOTEBUDDY_UNITY_LAB='0',
                   NOTEBUDDY_HUD_TOKEN=token, NOTEBUDDY_HUD_OUTPUT=str(images))
        args = [str(player), '-force-d3d11', '-screen-fullscreen', '0', '-popupwindow', '-screen-width', '1920',
                '-screen-height', '1080', '-notebuddy-offline-check', '-notebuddy-check-' + language]
        if kind == 'photo':
            with Image.open(photo) as frame:
                frame.convert('RGB').save(profile / 'reference.jpg', quality=95)
            args.append('-notebuddy-photo-input')
        launches = {'first': ['-notebuddy-save-draft'], 'continue': ['-notebuddy-continue-draft'],
                    'resume': ['-notebuddy-resume']}
        if kind == 'drawing':
            launches.update({f'close-probe-{i}': ['-notebuddy-quit-during-probe'] for i in range(3)})
        for launch, flags in launches.items():
            log = output / (launch + '.log')
            command = args + flags + ['-logFile', str(log)]
            code = run_player(command, player.parent, env, 150)
            if code or 'Packaged basic mode passed.' not in log.read_text('utf-8', errors='replace'):
                raise RuntimeError(f'Player exited with {code}. See {log}')
        with closing(sqlite3.connect((profile / 'buddy-unity-v1.sqlite3').as_uri() + '?mode=ro', uri=True)) as db:
            assert db.execute('PRAGMA quick_check').fetchone() == ('ok',)
            image, image_hash, model, version = db.execute('''SELECT image,image_hash,design,mapper_version
                FROM drawings JOIN basic_figurines ON drawings.id=basic_figurines.draft_id
                JOIN companion ON companion.draft_id=drawings.id WHERE companion.slot=1''').fetchone()
            assert hashlib.sha256(image).hexdigest() == image_hash and version == 2
            conversations = db.execute("SELECT basic_reply,accepted,line FROM buddy_interactions WHERE op='chat'").fetchall()
            assert len(conversations) == 1 and conversations[0][:2] == (1, 1)
            dialogue = json.loads((Path(__file__).resolve().parents[2] / 'data/offline_dialogue.json').read_text('utf-8'))
            assert conversations[0][2] in dialogue['walk_new'][language]
            assert db.execute("SELECT accepted FROM buddy_interactions WHERE op='care'").fetchall() == [(1,)]
            (output / 'input.png').write_bytes(image)
            (output / 'design.json').write_text(json.dumps(json.loads(model), indent=2), 'utf-8')
        check_commissions(player, profile, language, env)
        views = set()
        for name in ('settings', 'settings-guide', 'original', 'draft-0', 'draft-90', 'draft-180', 'fit-compare', 'back-to-drawing', 'home'):
            frame = images / (name + '.png')
            with Image.open(frame) as rendered:
                assert rendered.size == (1920, 1080)
                if name.startswith('draft-'):
                    views.add(rendered.crop((250, 225, 980, 915)).tobytes())
            shutil.copyfile(frame, output / frame.name)
        assert len(views) == 3, 'Turntable did not rotate'
    print(f'{language}/{kind}: birth, drawing edits, draft restart, three views, care, chat, local commissions, blueprint purchase and restart verified', flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for flag in ('player', 'photo', 'out'):
        parser.add_argument('--' + flag, type=Path, required=True)
    options = parser.parse_args()
    for lang in ('ko', 'en'):
        for source in ('drawing', 'photo'):
            exercise(options.player.resolve(strict=True), options.out.resolve() / lang / source,
                     options.photo.resolve(strict=True), lang, source)
