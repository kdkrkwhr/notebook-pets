"""Validate the x64 Windows package by running its own offline service in an isolated store."""
import argparse
import hashlib
import json
import os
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
        managers = player.parent / 'NoteBuddy Atelier_Data' / 'globalgamemanagers'
        if not managers.is_file():
            raise FileNotFoundError(managers)
    verify_x64(service)
    runtime = service.parent / 'BuddyRuntime'
    for asset in ('ModularBuddyCatalog.json', 'HousingGrid.json', 'catalog_ko.json', 'catalog_en.json', 'data/game_data.json', 'data/image_prompts.json',
                  'data/offline_dialogue.json', 'data/offline_work.json'):
        if not (runtime / asset).is_file():
            raise FileNotFoundError(runtime / asset)
    assets = player.parent / 'NoteBuddy Atelier_Data' if player else runtime
    if any(assets.rglob('*.sqlite3*')) or (service.parent/'buddy-unity-v1.sqlite3').exists():
        raise ValueError(f'A notebook database was found alongside the runtime in {assets}')

    # Launch from outside the bundle, with spaces and non-ASCII characters in the data path.
    temp_root = Path(tempfile.gettempdir()).resolve()
    # Python's cleanup must also be able to remove archives past MAX_PATH.
    cleanup_root = temp_root
    if os.name == 'nt' and not str(temp_root).startswith('\\\\?\\'):
        name = str(temp_root)
        cleanup_root = Path('\\\\?\\UNC\\' + name[2:] if name.startswith('\\\\') else '\\\\?\\' + name)
    with tempfile.TemporaryDirectory(prefix='NoteBuddy 검증 ', dir=cleanup_root) as tmp:
        work = temp_root / Path(tmp).name
        store = work / ('개인 공책 # ' + '긴 이름 ' * 12 + '아틀리에')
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
        regions = {entry['id'] for entry in first['adventure']['dungeons']}
        if (len(regions) != 8 or len(things) != 36 or len({item['id'] for item in things}) != 36
                or not first['adventure']['daily']['tasks']):
            raise ValueError('Equipment catalog or daily objectives are missing')
        for region in regions | {'common'}:
            if {i['slot'] for i in things if i['region'] == region} != {'head', 'neck', 'back', 'aura'}:
                raise ValueError(f'Incomplete outfit in {region}')
        english = call(dict(request, language='en'), True)
        for key in ('name', 'image', 'draftId', 'notebookId', 'species', 'element', 'recipeJson'):
            if english[key] != first[key]:
                raise ValueError(f'Changing the display language changed {key}')
        en_names = {i['id']: i['name'] for i in english['adventure']['wardrobe']['items']}
        ko_names = {i['id']: i['name'] for i in things}
        if en_names.keys() != ko_names.keys() or any(not n or any('가' <= c <= '힣' for c in n)
                                                     for n in en_names.values()) or en_names == ko_names:
            raise ValueError('The installed English catalog is missing or unreadable')
        action = dict(op='adventure', action='equip', itemId='traveler-hat', requestId='package-check',
                      notebookId=first['notebookId'], draftId=first['draftId'])
        if not call(action, True)['accepted']:
            raise ValueError('Could not equip the starter gift')
        saved = call(request, True)
        if saved['adventure']['wardrobe']['equippedIds'] != ['traveler-hat'] or not (lab / primary.name).is_file():
            raise ValueError('Equipment did not survive a service restart')
        if len(first['housing']['items']) != 52:
            raise ValueError('Housing catalog is incomplete')
        identity = dict(notebookId=first['notebookId'], draftId=first['draftId'])
        move = dict(op='housing', action='place', itemId='nest', revision=first['housing']['revision'],
                    zone='room', cellX=5, cellZ=3, rotation=90, **identity)
        moved = call(move, True)
        if not moved['accepted'] or call(request, True)['housing'] != moved['housing']:
            raise ValueError('The installed service did not persist the room')
        call(dict(op='position', zone='yard', x=25.6, z=2.4, **identity), True)
        village = call(request, True)
        if (village['zone'], village['x'], village['z']) != ('yard', 25.6, 2.4) or village['housing'] != moved['housing']:
            raise ValueError('Village coordinates and original furniture failed the installed-service round trip')
        if not call(dict(op='memories', action='status', **identity), True)['memories']['milestones']:
            raise ValueError('The meeting is missing from the memory notebook')
        # Damage only this disposable lab database. The next launch must restore the same buddy and room.
        (lab / primary.name).write_bytes(b'truncated disposable QA notebook')
        restored = call(request, True)
        if not restored.get('recoveredFrom') or restored['housing'] != moved['housing'] or restored['image'] != first['image']:
            raise ValueError('Automatic recovery did not restore the verified notebook')
        if hashlib.sha256(primary.read_bytes()).digest() != original:
            raise ValueError('The lab operation changed the primary notebook')
    print('Verified x64 service, catalog, housing, memories, restart, corruption recovery and isolated stores.')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    target = parser.add_mutually_exclusive_group(required=True)
    target.add_argument('--player', type=Path)
    target.add_argument('--service', type=Path)
    options = parser.parse_args()
    service = options.service
    if options.player:
        service = options.player.parent / 'NoteBuddy Atelier_Data' / 'StreamingAssets' / 'BuddyService.exe'
    verify(service, options.player)


if __name__ == '__main__':
    main()
