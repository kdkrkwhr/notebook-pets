"""Render catalog samples with the real Unity turntable, without a window or model request."""
import argparse
import base64
from io import BytesIO
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(PROJECT / 'service'))
import buddy_service

SAMPLES = [
    ('plant','nature','RoundMascot','SproutLeaf','None','None','BellyPatch','#80C8A4','#F2CB88'),
    ('monster','fire','ChibiBiped','BabyHorns','DragonWings','DragonTail','Blaze','#A693CD','#E3B879'),
    ('bird','wind','WingedFloater','CrestFin','AngelWings','BunnyTail','Spots','#8BAACA','#D4E6EF'),
    ('mammal','earth','QuadrupedCute','RabbitEars','Shell','FluffyTail','Stripes','#CF9B7C','#805744'),
]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--editor', required=True, type=Path)
    parser.add_argument('--out', required=True, type=Path)
    parser.add_argument('--pictures',nargs='*',type=Path,default=[])
    parser.add_argument('--record', type=Path, help='Optional additional service reply with a real modular design')
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as temp:
        scratch = Path(temp)
        captures = scratch / 'captures'
        captures.mkdir()
        for row in SAMPLES:
            design = dict(zip('species element baseBody headPart backPart tailPart marking primaryColor accentColor'.split(),row))
            design['name'] = row[2]
            design['likeness'] = dict(posture='Compact', face='Beak' if row[0]=='bird' else 'Soft',
                                      fringe='None', whiskers='None', irisColor='#4E4940',
                                      detailColor=row[-1], markColor=row[-1])
            page = Image.new('RGB',(32,32),'white')
            page.paste(row[-2],(2,3,27,27))
            page.paste(row[-1],(8,10,16,18))
            stream = BytesIO()
            page.save(stream,'PNG')
            buddy_service.handle(scratch/row[2], dict(op='set-ai', provider='claude'))
            reply = buddy_service.handle(scratch/row[2],dict(op='analyze',image=base64.b64encode(stream.getvalue()).decode()),
                                         infer=lambda *args:json.dumps(design))
            (captures/(row[2]+'.json')).write_text(json.dumps({k:reply[k] for k in ('recipeJson','species','element')}),'utf8')
        for number, picture in enumerate(args.pictures):
            data = base64.b64encode(picture.read_bytes()).decode()
            prepared = buddy_service.handle(scratch/'input',dict(op='prepare-image',image=data))
            reply = buddy_service.handle(scratch/'input',dict(op='analyze',image=prepared['image']))
            (captures/f'input-{number}.json').write_text(json.dumps({k:reply[k] for k in ('recipeJson','species','element')}),'utf8')
        if args.record:
            record = json.loads(args.record.read_text('utf8'))
            (captures/'reference.json').write_text(json.dumps({k:record[k] for k in ('recipeJson','species','element')}),'utf8')
        log = args.out.resolve()/'modular-render.log'
        env = dict(os.environ,NOTEBUDDY_CATALOG_CHECKS=str(captures),NOTEBUDDY_UNITY_STORE=str(scratch/'studio'))
        subprocess.run([str(args.editor.resolve(strict=True)), '-batchmode', '-force-d3d11', '-projectPath', str(PROJECT),
                        '-executeMethod','NoteBuddy.UnityGame.ModularFigurineChecks.Run','-logFile',str(log)],
                       env=env, creationflags=subprocess.CREATE_NO_WINDOW if os.name=='nt' else 0, check=True)
        if 'Modular figurines passed' not in log.read_text('utf8',errors='replace'):
            raise RuntimeError(f'Unity did not complete the catalog checks. See {log}')
        for frame in captures.glob('*.png'):
            shutil.copyfile(frame,args.out/frame.name)


if __name__ == '__main__':
    main()
