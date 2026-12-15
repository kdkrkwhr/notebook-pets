import base64
from concurrent.futures import ThreadPoolExecutor
from threading import Event
from datetime import date
from io import BytesIO
import json
import os
import shutil
import subprocess
import sqlite3
from contextlib import closing
from pathlib import Path
import tempfile
import unittest
from unittest.mock import Mock, patch
from zipfile import ZipFile

from test_buddy_service import drawing, service


class OfficeTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.path = Path(temp.name)
        self.ai = Mock(side_effect=AssertionError('unexpected AI request'))
        designed = service.handle(self.path,dict(op='analyze',image=drawing()))
        buddy = service.handle(self.path,dict(op='birth',name='별',draftId=designed['draftId'],
                                            species=designed['species'],element=designed['element']))
        self.base = dict(op='office',draftId=buddy['draftId'],notebookId=buddy['notebookId'],language='ko')

    def call(self, action, **kwargs):
        req = dict(self.base,action=action,**kwargs)
        return service.handle(self.path,req,work=self.ai)

    def save(self, rid='a', **kwargs):
        args = dict(choiceId='waiting',message='견적서 회신',details='고객별 비공개 메모',day='2026-12-18')
        return self.call('save',requestId=rid,**{**args,**kwargs})['office']

    def test_week_boundary_reports_and_edits(self):
        with patch('office_journal.today',return_value=date(2026,12,11)):
            self.assertEqual(self.save()['entries'][0]['revision'],1)
            self.save('b',choiceId='done',message='계획서 제출')
        with patch('office_journal.today',return_value=date(2026,12,14)):
            current = self.call('list')['office']
            self.assertEqual(len(current['entries']),1)
            self.assertIn('회신 대기',current['report'])
            self.assertNotIn('비공개',current['report'])
            self.assertNotIn('제출',current['report'])
            self.save('c',itemId='a',revision=1,choiceId='done')
            self.assertIn('완료',self.call('list',mode='day')['office']['report'])
            last = self.call('list',offset=-1)['office']
            self.assertIn('계획서 제출',last['report'])
            self.assertIn('회신 대기',last['report'])
            self.assertIn('2026-12-18',last['report'])
            with self.assertRaises(ValueError):
                self.save('stale',itemId='a',revision=1)
            self.call('delete',requestId='d',itemId='a',revision=2)
            self.assertFalse(self.save()['entries'])
            self.assertNotIn('회신 대기',self.call('list',offset=-1)['office']['report'])

    def test_concurrent_save_and_lab_isolation(self):
        with ThreadPoolExecutor(2) as pool:
            results = list(pool.map(lambda _:self.save(),range(2)))
        self.assertTrue(all(len(r['entries'])==1 for r in results))
        for changed in (dict(message='other'),dict(draftId='other'),dict(notebookId='other'),dict(day='2026-02-30')):
            with self.assertRaises(ValueError):
                self.save('a' if 'message' in changed else 'x',**changed)
        lab = self.path/'adventure-lab'
        new = service.handle(lab,dict(op='lab-open',sourceStore=str(self.path)),lab=True)
        restored = service.handle(lab,dict(self.base,action='list',notebookId=new['notebookId'],draftId=new['draftId']),lab=True)
        self.assertEqual(restored['office']['entries'],[])
        self.assertEqual(len(self.call('list')['office']['entries']),1)

    def test_reset_keeps_previous_log_in_archive_only(self):
        self.save()
        reset = service.handle(self.path,dict(self.base,op='reset',expectedPhase='born'))
        with closing(sqlite3.connect(self.path/'backups'/reset['backupName'])) as archive:
            self.assertEqual(archive.execute('SELECT title FROM office_entries').fetchone()[0],'견적서 회신')
        with closing(sqlite3.connect(self.path/service.DB_NAME)) as live:
            for table in ('office_entries','office_requests'):
                self.assertEqual(live.execute('SELECT count(*) FROM '+table).fetchone()[0],0)
        with self.assertRaises(ValueError):
            self.save('retry')

    def test_failed_ai_is_never_retried_or_persisted_as_a_note(self):
        service.handle(self.path,dict(op='set-ai',provider='codex',mode='ai'))
        self.ai=Mock(side_effect=TimeoutError())
        args=dict(requestId='first',message='요약',details='상담 내용',provider='codex',approved=True)
        for _ in range(2):
            with self.assertRaises(ValueError):
                self.call('assist',**args)
        self.ai.assert_called_once()
        self.assertEqual(self.call('list')['office']['entries'],[])

    def test_ai_work_lock_does_not_block_notes_or_dispatch_twice(self):
        started, release = Event(), Event()
        def perform(*args):
            started.set()
            self.assertTrue(release.wait(20))
            return '완료'
        self.ai = Mock(side_effect=perform)
        service.handle(self.path,dict(op='set-ai',provider='codex',mode='ai'))
        args=dict(requestId='work',message='요약',details='상담 내용',provider='codex',approved=True)
        with ThreadPoolExecutor(1) as pool:
            pending=pool.submit(self.call,'assist',**args)
            try:
                self.assertTrue(started.wait(10))
                self.assertEqual(len(self.save()['entries']),1)
                with self.assertRaises(service.GameError) as blocked:
                    self.call('assist',**args)
                self.assertEqual(blocked.exception.code,'busy')
            finally:
                release.set()
            self.assertEqual(pending.result()['officeText'],'완료')
        self.ai.assert_called_once()
        self.assertEqual(len(self.call('list')['office']['entries']),1)

    def test_consent_minimization_and_retry(self):
        self.save()
        args = dict(requestId='ai',message='요약',details='전송 대상',provider='codex',approved=True)
        with self.assertRaises(ValueError):
            self.call('assist',**args)
        service.handle(self.path,dict(op='set-ai',provider='codex',mode='ai'))
        for changed in (dict(approved=False),dict(provider='claude')):
            with self.assertRaises(ValueError):
                self.call('assist',**{**args,**changed})
        self.ai = Mock(return_value='요약 결과')
        self.assertEqual('요약 결과',self.call('assist',**args)['officeText'])
        self.assertNotIn('비공개',self.ai.call_args.args[1])
        self.assertIn('전송 대상',self.ai.call_args.args[1])
        with self.assertRaises(ValueError):
            self.call('assist',**args)
        self.ai.assert_called_once()
        self.assertNotIn('요약 결과',json.dumps(self.call('list'),ensure_ascii=False))

    @unittest.skipUnless(os.name=='nt' and os.environ.get('BUDDY_SERVICE_TEST_EXE') and shutil.which('node'),
                         'Requires packaged Windows service and Node')
    def test_packaged_office_transports(self):
        self.save()
        temp = self.path/'transport'
        temp.mkdir()
        env = dict(os.environ, HOME=str(temp), USERPROFILE=str(temp),
                   PATH=os.pathsep.join([str(temp),str(Path(shutil.which('node')).parent)]))

        def call(req):
            result = subprocess.run([os.environ['BUDDY_SERVICE_TEST_EXE'],'--store',str(self.path)],
                                    input=json.dumps(req).encode(),capture_output=True,timeout=45,env=env,check=True)
            return json.loads(result.stdout)
        for provider,entry in (('codex','@openai/codex/bin/codex.js'),('claude','@anthropic-ai/claude-code/cli.js')):
            shim = temp/(provider+'.cmd')
            shim.write_text('exit /b 1','ascii')
            js = temp/'node_modules'/entry
            js.parent.mkdir(parents=True)
            js.write_text(r"""
const fs = require("node:fs");
const args = process.argv.slice(2);
if (args.includes("--help")) console.log("--ignore-user-config --ignore-rules --ephemeral --safe-mode --restricted --strict-mcp-config --permission-prompts --setting-sources --no-session-persistence --input-format");
else if (args.includes("login")) console.log("Logged in using ChatGPT");
else if (args.includes("auth")) console.log(JSON.stringify({loggedIn:true, authMethod:"claude.ai", apiProvider:"firstParty"}));
else {
    const raw = fs.readFileSync(0,"utf8");
    const codex = args.includes("exec");
    const body = codex ? raw : JSON.parse(raw).message.content[0].text;
    const payload = JSON.parse(body.split("\n").pop());
    if (JSON.stringify(payload)!==JSON.stringify({task:"견적 요약",reference:"공개할 부분"})) process.exit(5);
    if (body.includes("비공개") || body.includes("secret.xlsx")) process.exit(6);
    if (codex) fs.writeFileSync(args[args.indexOf("--output-last-message")+1],"검토용 초안");
    else console.log(JSON.stringify({type:"result",result:"검토용 초안"}));
}
""","utf8")
            self.assertTrue(call(dict(op='set-ai',mode='ai',provider=provider,cliPath=str(shim)))['ok'])
            task = dict(self.base,action='assist',requestId=provider,provider=provider,approved=True,
                        message='견적 요약',details='공개할 부분',filename='secret.xlsx')
            self.assertFalse(call(dict(task,approved=False))['ok'])
            response = call(task)
            self.assertTrue(response['ok'],response.get('error'))
            self.assertEqual(response['officeText'],'검토용 초안')
            self.assertFalse(call(task)['ok'])

    def preview(self,ext,raw):
        return service.handle(self.path,dict(op='office-preview',extension=ext,language='en',
                              fileData=base64.b64encode(raw).decode('ascii')),work=self.ai)

    def test_local_document_formats(self):
        from openpyxl import Workbook
        book = Workbook()
        sheet = book.active
        sheet.append(['Name','Total'])
        sheet.append(['A',120])
        sheet.append(['B',45])
        book.create_sheet('hidden').sheet_state='hidden'
        output = BytesIO()
        book.save(output)
        result = self.preview('xlsx',output.getvalue())['officeText']
        self.assertIn('165',result)
        self.assertNotIn('hidden',result)
        self.assertIn('1,200',self.preview('csv','항목,비용\n교통,700\n식비,500'.encode('cp949'))['officeText'])
        for ext,name in [('docx','word/document.xml'),('pptx','ppt/slides/slide1.xml')]:
            buf = BytesIO()
            with ZipFile(buf,'w') as z:
                z.writestr(name,'<p xmlns="urn:test"><t>담당자 확인</t></p>')
            self.assertIn('담당자 확인',self.preview(ext,buf.getvalue())['officeText'])
        self.assertTrue(self.preview('md',b'a'*17000)['officeTruncated'])
        for ext in ('pdf','xlsx','exe'):
            with self.assertRaises(ValueError):
                self.preview(ext,b'bad')
        self.ai.assert_not_called()
        text=self.preview('txt','한글 업무 메모'.encode('utf-16'))['officeText']
        self.assertEqual(text,'한글 업무 메모')
        large=self.preview('csv',('Cost\n'+'50\n'*250).encode())['officeText']
        self.assertIn('omitted',large)
        self.assertNotIn('total',large)
        out=BytesIO()
        with ZipFile(out,'w') as doc:
            doc.writestr('word/document.xml','<!DOCTYPE p><p xmlns="urn:test"><t>x</t></p>')
        with self.assertRaises(ValueError):
            self.preview('docx',out.getvalue())
