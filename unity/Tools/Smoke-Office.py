"""Run the installed work log on a private Windows desktop, never on the user's notebook."""
import argparse
import base64
from io import BytesIO
from zipfile import ZipFile
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import tempfile
import uuid

private_player = runpy.run_path(str(Path(__file__).with_name('Smoke-HudPhoto.py')))['run_on_private_desktop']


def fixtures():
    # Synthetic, local samples only. No personal document is opened by the smoke runner.
    yield 'txt', b'Atelier'
    yield 'csv', b'Category,Amount\nAtelier,40\nOffice,50'
    for ext,part in (('docx','word/document.xml'),('pptx','ppt/slides/slide1.xml')):
        stream=BytesIO()
        with ZipFile(stream,'w') as z:
            z.writestr(part,'<p xmlns="urn:test"><t>Atelier</t></p>')
        yield ext,stream.getvalue()
    from openpyxl import Workbook
    book=Workbook()
    book.active.append(['Atelier','Amount'])
    book.active.append(['A',40])
    book.active.append(['B',50])
    stream=BytesIO()
    book.save(stream)
    yield 'xlsx',stream.getvalue()
    # One text-only page with a standard PDF font and a complete cross-reference table.
    text=b'BT /F1 14 Tf 25 100 Td (Atelier) Tj ET'
    objects=[b'<< /Type /Catalog /Pages 2 0 R >>',b'<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
             b'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>',
             b'<< /Length %d >>\nstream\n'%len(text)+text+b'\nendstream',
             b'<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>']
    data=b'%PDF-1.4\n'
    table=b'xref\n0 6\n0000000000 65535 f \n'
    for i,obj in enumerate(objects,1):
        table+=b'%010d 00000 n \n'%len(data)
        data+=b'%d 0 obj\n'%i+obj+b'\nendobj\n'
    yield 'pdf',data+table+b'trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n%d\n'%len(data)+b'%%EOF\n'


def run(player, output, lang):
    with tempfile.TemporaryDirectory(prefix='atelier-office-') as temp:
        root = Path(temp)
        token = uuid.uuid4().hex
        (root/'hud-check.owner').write_text(token,'ascii')
        env = dict(os.environ,NOTEBUDDY_UNITY_STORE=temp,NOTEBUDDY_HUD_TOKEN=token,
                   NOTEBUDDY_HUD_OUTPUT=str(root/'shots'),NOTEBUDDY_UNITY_LAB='1',PATH=temp,HOME=temp,USERPROFILE=temp)
        cmd = [str(player),'-force-d3d11','-screen-fullscreen','0','-screen-width','1280','-screen-height','800',
               '-notebuddy-lab','-notebuddy-hud-check','-notebuddy-office-check',f'-notebuddy-check-{lang}']
        for stage in ('start','resume'):
            log = output/f'office-{lang}-{stage}.log'
            args = [] if stage=='start' else ['-notebuddy-office-resume']
            code = private_player(cmd+args+['-logFile',str(log)],player.parent,env,160)
            for image in (root/'shots').glob('*.png'):
                shutil.copy2(image,output/image.name)
            if code or f'Packaged office checks passed ({lang}).' not in log.read_text('utf-8',errors='replace'):
                raise RuntimeError(f'Office check failed ({code}): {log}')
        tool = player.parent/(player.stem+'_Data')/'StreamingAssets'/'BuddyService.exe'
        for ext,raw in fixtures():
            req = dict(op='office-preview',extension=ext,fileData=base64.b64encode(raw).decode('ascii'))
            call = subprocess.run([str(tool),'--store',temp],env=env,capture_output=True,check=True,
                                  input=json.dumps(req).encode(),timeout=25)
            value = json.loads(call.stdout)
            assert value['ok'] and 'Atelier' in value['officeText'],(ext,value.get('error'))
        docs = [dict(extension=ext,fileData=base64.b64encode(raw).decode('ascii'))
                for ext,raw in fixtures() if ext!='txt']
        call = subprocess.run([str(tool),'--store',temp],env=env,capture_output=True,check=True,
                              input=json.dumps(dict(op='office-compare',officeFiles=docs,language=lang)).encode(),timeout=25)
        comparison = json.loads(call.stdout)
        assert comparison['ok'] and '[E]' in comparison['officeCombined'],comparison.get('error')
        print(f'{lang}: checklists, multi-drop, comparison, meeting tasks, reminders, restart and reports verified',flush=True)


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--player',type=Path,required=True)
    parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args()
    dest=args.out.resolve()
    dest.mkdir(parents=True,exist_ok=True)
    for language in ('ko','en'):
        run(args.player.resolve(strict=True),dest,language)
