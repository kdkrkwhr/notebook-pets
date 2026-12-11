"""Validate the x64 Windows package by running its own offline service in an isolated store."""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import tempfile


def verify_x64(path):
    with path.open('rb') as binary:
        if binary.read(2) != b'MZ':
            raise ValueError(f'{path} is not a Windows executable')
        binary.seek(0x3c)
        offset = struct.unpack('<I', binary.read(4))[0]
        binary.seek(offset)
        if binary.read(6) != b'PE\0\0\x64\x86':
            raise ValueError(f'{path} must target Windows x64')


def verify(service, player=None):
    service = service.resolve(strict=True)
    if player:
        verify_x64(player)
        verify_x64(player.parent / 'UnityPlayer.dll')
        managers = player.parent / 'NoteBuddy_Data' / 'globalgamemanagers'
        if not managers.is_file():
            raise FileNotFoundError(managers)
    verify_x64(service)
    runtime = service.parent / 'BuddyRuntime'
    for asset in ('catalog_ko.json', 'data/game_data.json', 'data/image_prompts.json'):
        if not (runtime / asset).is_file():
            raise FileNotFoundError(runtime / asset)
    assets = player.parent / 'NoteBuddy_Data' if player else runtime
    if any(assets.rglob('*.sqlite3*')) or (service.parent/'buddy-unity-v1.sqlite3').exists():
        raise ValueError(f'A notebook database was found alongside the runtime in {assets}')

    # Launch from outside the bundle, with spaces and non-ASCII characters in the data path.
    with tempfile.TemporaryDirectory(prefix='NoteBuddy 검증 ') as tmp:
        work = Path(tmp)
        store = work / '개인 공책'
        lab = store / 'adventure-lab'
        def call(body, laboratory=False):
            args = [str(service), '--store', str(lab if laboratory else store)]
            if laboratory:
                args.append('--lab')
            run = subprocess.run(args, cwd=work, input=json.dumps(body, ensure_ascii=False).encode(),
                                 capture_output=True, timeout=60, check=True)
            reply = json.loads(run.stdout)
            if not reply.get('ok'):
                raise ValueError(reply.get('error') or 'Service returned a failed response')
            return reply

        if call({'op': 'load'})['phase'] != 'empty':
            raise ValueError('Expected a new local profile')
        primary = store / 'buddy-unity-v1.sqlite3'
        original = hashlib.sha256(primary.read_bytes()).digest()
        request = {'op': 'lab-open', 'sourceStore': str(store)}
        first = call(request, True)
        things = first['adventure']['wardrobe']['items']
        if len({item['id'] for item in things}) != 24 or not first['adventure']['daily']['tasks']:
            raise ValueError('Equipment catalog or daily objectives are missing')
        action = dict(op='adventure', action='equip', itemId='traveler-hat', requestId='package-check',
                      notebookId=first['notebookId'], draftId=first['draftId'])
        if not call(action, True)['accepted']:
            raise ValueError('Could not equip the starter gift')
        saved = call(request, True)
        if saved['adventure']['wardrobe']['equippedIds'] != ['traveler-hat'] or not (lab / primary.name).is_file():
            raise ValueError('Equipment did not survive a service restart')
        if hashlib.sha256(primary.read_bytes()).digest() != original:
            raise ValueError('The lab operation changed the primary notebook')
    print('Verified Windows x64 bundle, 24 items, daily rules, restart and isolated SQLite stores.')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    target = parser.add_mutually_exclusive_group(required=True)
    target.add_argument('--player', type=Path)
    target.add_argument('--service', type=Path)
    options = parser.parse_args()
    service = options.service
    if options.player:
        service = options.player.parent / 'NoteBuddy_Data' / 'StreamingAssets' / 'BuddyService.exe'
    verify(service, options.player)


if __name__ == '__main__':
    main()
