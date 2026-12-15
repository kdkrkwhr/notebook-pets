import base64
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime
from io import BytesIO
from pathlib import Path
import json
import os
import subprocess
import tempfile
import unittest
from unittest.mock import patch, Mock

from test_buddy_service import drawing, service


class ChecklistTests(unittest.TestCase):
    def setUp(self):
        folder=tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path=Path(folder.name)
        self.ai=Mock(side_effect=AssertionError('unexpected model call'))
        pic=service.handle(self.path,dict(op='analyze',image=drawing()))
        buddy=service.handle(self.path,dict(op='birth',name='별',draftId=pic['draftId'],
                                           species=pic['species'],element=pic['element']))
        self.base=dict(op='office',draftId=buddy['draftId'],notebookId=buddy['notebookId'],language='ko')
        clock=patch('office_journal.local_time')
        self.clock=clock.start()
        self.addCleanup(clock.stop)
        self.on('2026-12-18')

    def on(self,day):
        self.clock.return_value=datetime.fromisoformat(day+'T09:15')

    def call(self,action='list',**kwargs):
        return service.handle(self.path,dict(self.base,action=action,**kwargs),work=self.ai)

    def make(self,**kwargs):
        args=dict(requestId='batch',message='주간보고',details='실적 정리\n리스크 검토',repeatRule='weekly',day='2026-12-18')
        return self.call('list-save',**{**args,**kwargs})['office']

    def finish(self,row):
        return self.call('save',itemId=row['itemId'],revision=row['revision'],choiceId='done',
                         message=row['title'],requestId='finish'+row['itemId'])['office']

    def test_weekly_carry_alarm_history_and_no_repeat_on_concurrent_reads(self):
        with ThreadPoolExecutor(2) as pool:
            logs=list(pool.map(lambda _:self.make(),range(2)))
        self.assertEqual([len(v['entries']) for v in logs],[2,2])
        self.assertEqual(logs[0]['lists'][0]['nextAt'],'2026-12-25')
        self.assertEqual(len(logs[0]['lists']),1)
        current=self.finish(logs[0]['entries'][0])
        self.assertIn('주간보고',current['report'])
        self.assertEqual(sum(i['state']=='done' for i in current['lists'][0]['items']),1)
        self.call('alarm',requestId='alarm',alarmTime='09:00')
        self.on('2026-12-25')
        self.assertEqual(self.call('ring')['officeCounts'],[1,1,0])
        with ThreadPoolExecutor(2) as pool:
            rows=list(pool.map(lambda _:self.call()['office']['entries'],range(2)))
        self.assertEqual(rows[0],rows[1])
        self.assertEqual([r['due'] for r in rows[0]],['2026-12-18','2026-12-25'])
        self.assertEqual(len(self.call(offset=-1)['office']['entries']),2)
        self.on('2027-02-19')
        later=self.call()['office']
        self.assertEqual(len(later['entries']),2)
        self.assertEqual(later['lists'][0]['nextAt'],'2027-02-26')
        self.ai.assert_not_called()

    def test_weekdays_month_end_and_clamping(self):
        results=[('weekdays','2026-12-19','2026-12-21'),('monthEnd','2026-12-18','2026-12-31'),
                 ('monthly','2027-01-31','2027-01-31'),('daily','2026-12-18','2026-12-19')]
        for rule,anchor,expected in results:
            log=self.make(requestId=rule,message=rule,repeatRule=rule,day=anchor,details='확인')
            self.assertEqual(next(l['nextAt'] for l in log['lists'] if l['title']==rule),expected)
        self.on('2027-01-31')
        self.assertEqual(next(l['nextAt'] for l in self.call()['office']['lists'] if l['title']=='monthly'),'2027-02-28')
        self.on('2027-02-28')
        self.assertEqual(next(l['nextAt'] for l in self.call()['office']['lists'] if l['title']=='monthly'),'2027-03-31')
        self.on('2028-02-01')
        self.assertEqual(next(l['nextAt'] for l in self.call()['office']['lists'] if l['title']=='monthEnd'),'2028-02-29')

    def test_edit_pause_resume_delete_and_isolation(self):
        log=self.make(repeatRule='daily')
        row=log['lists'][0]
        ref=dict(itemId=row['itemId'],revision=row['revision'])
        paused=self.call('list-pause',requestId='p',**ref)['office']['lists'][0]
        self.assertTrue(paused['paused'])
        with self.assertRaises(ValueError):
            self.call('list-remove',requestId='stale',**ref)
        self.finish(log['entries'][0])
        self.on('2026-12-21')
        self.assertEqual(len(self.call()['office']['entries']),1)
        ref['revision']=paused['revision']
        resumed=self.call('list-resume',requestId='r',**ref)['office']
        self.assertEqual(len(resumed['entries']),2)
        ref['revision']=resumed['lists'][0]['revision']
        edit=self.make(requestId='e',repeatRule='daily',details='실적 정리\n리스크 검토\n프로젝트 전달',**ref)
        self.assertEqual(len(edit['lists'][0]['items']),3)
        lab=self.path/'adventure-lab'
        other=service.handle(lab,dict(op='lab-open',sourceStore=str(self.path)),lab=True)
        view=service.handle(lab,dict(self.base,action='list',notebookId=other['notebookId'],draftId=other['draftId']),lab=True)
        self.assertEqual(view['office']['lists'],[])
        ref['revision']=edit['lists'][0]['revision']
        log=self.call('list-remove',requestId='remove',**ref)['office']
        self.assertFalse(log['lists'])
        self.assertEqual(edit['entries'],log['entries'])
        self.on('2027-03-01')
        self.assertEqual(len(log['entries']),len(self.call()['office']['entries']))

    def test_resume_after_completion_on_same_day_and_missed_weeks(self):
        saved=self.make(details='고객 진행 상황')
        item=saved['lists'][0]
        self.finish(saved['entries'][0])
        for i,action in enumerate(('list-pause','list-resume')):
            item=self.call(action,itemId=item['itemId'],revision=item['revision'],
                           requestId='toggle'+str(i))['office']['lists'][0]
        self.assertEqual(item['items'][0]['state'],'done')
        self.on('2027-01-12')
        after=self.call()['office']
        self.assertEqual([e['due'] for e in after['entries']],['2026-12-25'])
        self.assertEqual(after['lists'][0]['nextAt'],'2027-01-15')
        self.assertEqual(self.call(mode='day',offset=-22)['office']['entries'],[])

    @unittest.skipUnless(os.environ.get('BUDDY_SERVICE_TEST_EXE'), 'Requires packaged Windows service')
    def test_installed_schedule_across_process_restarts(self):
        def invoke(**kwargs):
            result=subprocess.run([os.environ['BUDDY_SERVICE_TEST_EXE'],'--store',str(self.path)],
                                  input=json.dumps(dict(self.base,**kwargs)).encode(),
                                  capture_output=True,timeout=45,check=True)
            value=json.loads(result.stdout)
            self.assertTrue(value['ok'],value.get('error'))
            return value['office']
        request=dict(action='list-save',requestId='restart',message='프로젝트',details='자료 확인',
                     repeatRule='daily',day=datetime.now().date().isoformat())
        before=invoke(**request)
        self.assertEqual(invoke(**request),before)
        self.assertEqual(invoke(action='list'),before)
        task=before['entries'][0]
        invoke(action='save',requestId='finish',choiceId='done',itemId=task['itemId'],
               message=task['title'],revision=task['revision'])
        self.assertEqual(invoke(action='list')['lists'][0]['items'][0]['state'],'done')

    def test_one_off_and_validation(self):
        for change in [dict(details='a\na'),dict(repeatRule='hourly'),dict(day='2026-02-30'),
                       dict(details='x'*180),dict(details=''),dict(message='')]:
            with self.assertRaises(ValueError):
                self.make(**change)
        self.assertFalse(self.call()['office']['entries'])
        log=self.make(repeatRule='once',day='')
        self.assertFalse(log['lists'][0]['nextAt'])
        self.assertFalse(log['entries'][0]['due'])
        self.finish(log['entries'][0])
        self.on('2027-01-05')
        self.assertEqual(len(self.call()['office']['entries']),1)
        self.assertEqual(sum(i['state']=='done' for i in self.call()['office']['lists'][0]['items']),1)


class CompareTests(unittest.TestCase):
    def compare(self,*files,language='ko'):
        docs=[dict(extension=ext,fileData=base64.b64encode(data if isinstance(data,bytes) else data.encode()).decode())
              for ext,data in files]
        return service.handle(Path('not-a-notebook'),dict(op='office-compare',officeFiles=docs,language=language),
                              work=Mock(side_effect=AssertionError('unexpected model call')))

    def test_csv_and_excel_totals_row_matching_and_combined_table(self):
        from openpyxl import Workbook
        book=Workbook()
        for row in [('제품','수량','금액'),('나',2,500),('가',1,1200),('다',1,300)]:
            book.active.append(row)
        book.create_sheet('private').sheet_state='hidden'
        buf=BytesIO()
        book.save(buf)
        result=self.compare(('csv','제품,금액,수량\n가,"1,000",1\n나,500,2'),('xlsx',buf.getvalue()))
        text=result['officeText']
        self.assertIn('1,500',text)
        self.assertIn('2,000',text)
        self.assertIn('+500',text)
        self.assertIn('+33.33%',text)
        self.assertIn('+200',text)
        self.assertIn('가',text)
        self.assertIn('다',text)
        self.assertNotIn('private',text)
        merged=result['officeCombined']
        self.assertIn('A\t가\t1,000\t1',merged)
        self.assertIn('B\t가\t1200\t1',merged)
        self.assertFalse(result['officeTruncated'])

    def test_document_diffs_and_meeting_collation(self):
        r=self.compare(('txt','Agreement\nDelivery in 10 days\nTax included'),('md','Agreement\nDelivery in 14 days\nTax included'),
                       ('txt','Agreement\nDelivery in 7 days'),language='en')
        for token in ['10 days','14 days','7 days','A','B','C']:
            self.assertIn(token,r['officeText'])
        self.assertNotIn('Tax included',self.compare(('txt','Old\nTax included'),('md','New\nTax included'))['officeText'])
        self.assertIn('Tax included',r['officeCombined'])
        self.assertIn('No changes',self.compare(('txt','Same'),('md','Same'),language='en')['officeText'])

    def test_zero_baseline_and_changed_sheets(self):
        result=self.compare(('csv','product,price\nitem,0'),('csv','product,price\nitem,4.99'),language='en')
        self.assertIn('+4.99',result['officeText'])
        self.assertNotIn('%',result['officeText'])
        from openpyxl import Workbook
        def book(second):
            doc=Workbook()
            doc.active.append(['name','count'])
            doc.active.append(['unchanged',20])
            extra=doc.create_sheet(second)
            extra.append(['name','count'])
            extra.append([second,1])
            buf=BytesIO()
            doc.save(buf)
            return ('xlsx',buf.getvalue())
        result=self.compare(book('orders'),book('refunds'),language='en')
        self.assertIn('orders',result['officeText'])
        self.assertIn('refunds',result['officeText'])
        self.assertIn('No changes',result['officeText'])
        self.assertIn('unchanged',result['officeCombined'])

    def test_five_files_bounded_locally_without_creating_a_notebook(self):
        with tempfile.TemporaryDirectory() as folder:
            path=Path(folder)/'notebook'
            data=base64.b64encode(('기획안\n'*2000).encode()).decode()
            files=[dict(extension='txt',fileData=data)]*5
            result=service.handle(path,dict(op='office-compare',officeFiles=files))
            self.assertFalse(path.exists())
            self.assertTrue(result['officeTruncated'])
            self.assertLessEqual(len(result['officeCombined']),16000)
            self.assertLessEqual(len(result['officeText']),16000)

    def test_incomplete_tables_unsafe_cells_and_limits(self):
        same='item,amount\nA,0\nA,2'
        out=self.compare(('csv',same),('csv','item,amount\nA,1\nA,3'),language='en')
        self.assertIn('row',out['officeText'].lower())
        data='name,amount\n=1+1,3\nx,5'
        out=self.compare(('csv',data),('csv',data))
        self.assertNotIn('\t=1+1',out['officeCombined'])
        long='id,amount\n'+'a,10\n'*202
        result=self.compare(('csv',long),('csv',long))
        self.assertTrue(result['officeTruncated'])
        for files in [[('txt','one')],[('txt','x')]*6,[('xlsx',b'bad'),('txt','legible')],
                      [('txt','x'),('unknown','y')]]:
            with self.assertRaises(ValueError):
                self.compare(*files)
        self.assertTrue(self.compare(('txt','a'*20000),('md','short'))['officeTruncated'])
