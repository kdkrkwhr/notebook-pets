import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import Mock

from test_buddy_service import SERVICE, drawing, recipe, service
import buddy_collection
import buddy_locale
import buddy_routines


class LanguageTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.store = Path(folder.name) / 'notebook'
        self.lab = self.store / 'adventure-lab'

    def lab_call(self, body, **kwargs):
        return service.handle(self.lab, body, lab=True, **kwargs)

    def test_switching_languages_reads_same_notebook_and_replays_without_changes(self):
        open_lab = dict(op='lab-open', sourceStore=str(self.store))
        ko = self.lab_call(open_lab)
        en = self.lab_call(dict(open_lab, language='en'))
        self.assertEqual(ko, self.lab_call(dict(open_lab, language='ko')))
        for key in ('draftId', 'notebookId', 'species', 'element', 'name', 'image', 'recipeJson'):
            self.assertEqual(ko[key], en[key])
        self.assertEqual('새싹이', en['name'])
        self.assertEqual('Content', en['care']['mood'])
        self.assertEqual('Sprout', en['adventure']['album'][0]['label'])
        self.assertEqual(['Feed', 'Train', 'Walk'], [t['label'] for t in en['adventure']['daily']['tasks']])
        self.assertEqual('Resting nest', en['housing']['items'][0]['label'])
        for key in ('adventure', 'housing', 'care'):
            self.assertNotRegex(json.dumps(en[key], ensure_ascii=False), '[가-힣]')
        ids = dict(draftId=en['draftId'], notebookId=en['notebookId'])
        feed = dict(op='care', action='feed', requestId='first-meal', **ids)
        first = self.lab_call(feed)
        replay = self.lab_call(dict(feed, language='en'))
        self.assertEqual(first['care']['feedCount'], replay['care']['feedCount'])
        self.assertEqual('Mmm, that was delicious. Thanks!', replay['line'])
        self.assertRegex(self.lab_call(dict(feed, requestId='second-meal', language='en'))['line'], 'Try again in')
        equip = dict(op='adventure', action='equip', itemId='traveler-hat', requestId='hat', language='en', **ids)
        self.assertEqual('Equipped · Little Traveler’s Hat', self.lab_call(equip)['line'])
        self.assertRegex(self.lab_call(dict(equip, language='ko'))['line'], '착용')
        ready = self.lab_call(dict(op='adventure', action='debug-ready', stage=1, requestId='ready', **ids))
        self.assertTrue(ready['adventure']['ready'])
        select = dict(op='adventure', action='prepare', stage=1, requestId='prepare-paths', **ids)
        options = self.lab_call(select)['adventure']
        paths = self.lab_call(dict(select, language='en'))['adventure']
        self.assertEqual(options['choiceId'], paths['choiceId'])
        self.assertEqual('Grow into your own light', paths['options'][0]['title'])
        self.assertNotRegex(json.dumps(paths, ensure_ascii=False), '[가-힣]')
        evolve = dict(op='adventure', action='evolve', stage=1, requestId='evolve', **ids,
                      choiceId=options['choiceId'], routeId=options['options'][0]['id'])
        self.lab_call(evolve)
        album = self.lab_call(dict(op='load', language='en'))['adventure']['album']
        self.assertEqual(paths['options'][0]['description'], album[1]['description'])

    def test_chat_and_analysis_use_request_language_and_original_lines_survive(self):
        # Deliberately choose a chat reply that also exists in the system dictionary.
        # A global string-replacement filter would alter this player's saved line.
        line = '코인이 부족해요.'
        infer = Mock(return_value=json.dumps(recipe()))
        request = dict(op='analyze', image=drawing(), language='en')
        service.handle(self.store, dict(op='set-ai', provider='claude'))
        draft = service.handle(self.store, request, infer=infer)
        self.assertIn('a short English name', infer.call_args.args[2])
        service.handle(self.store, dict(request, language='ko'), infer=infer)
        infer.assert_called_once()
        out = service.handle(self.store, dict(op='birth', draftId=draft['draftId'], name='평온',
                                              species='ghost', element='dark', language='en'))
        self.assertEqual(out['name'], '평온')
        ids = dict(notebookId=out['notebookId'], draftId=out['draftId'])
        chat = Mock(return_value=line)
        msg = dict(op='chat', message='How are you?', requestId='greeting', language='en', **ids)
        first = service.handle(self.store, msg, chat=chat)
        self.assertIn('natural English sentences', chat.call_args.args[1])
        self.assertEqual(line, first['line'])
        replay = service.handle(self.store, dict(msg, language='ko'), chat=chat)
        self.assertEqual(line, replay['line'])
        chat.assert_called_once()
        memory = service.handle(self.store, dict(op='memories', action='save', turnId='greeting', speaker='buddy',
                                                 language='en', **ids))
        self.assertEqual(line, memory['memories']['quotes'][0]['text'])

    def test_all_story_choices_and_saved_feedback_have_matching_english(self):
        for arc, data in buddy_collection.catalog('en')['stories'].items():
            for index, chapter in enumerate(data['chapters']):
                for choice, prepared, ending_index in [(0, True, 0), (0, False, 1), (1, False, 2)]:
                    event = dict(arc=arc, chapter=index, choice_id='a'*32, previous_choice=1 if index else None,
                                 prepared=prepared, state='done', choice=choice, intimacy=1, coins=0, variant=2,
                                 evidence=dict(actions=['feed'], missing=['train'], support_used=True), selection='first')
                    ko = buddy_routines.story_view(event, 'ko')
                    en = buddy_routines.story_view(event, 'en')
                    self.assertNotRegex(json.dumps(en, ensure_ascii=False), '[가-힣]')
                    self.assertEqual(en['title'], chapter['title'])
                    self.assertEqual(en['setting'], data['settings'][2])
                    self.assertTrue(en['ending'].startswith(chapter['endings'][ending_index]))
                    with buddy_locale.request_language({'language': 'en'}):
                        self.assertEqual(en['chosenLabel'] + ' · Bond +1',
                                         buddy_locale.feedback(ko['chosenLabel'] + ' · 친밀도 +1'))

    def test_json_protocol_preserves_specific_errors_in_both_languages(self):
        executable = os.environ.get('BUDDY_SERVICE_TEST_EXE')
        cmd = [executable] if executable else [sys.executable, str(SERVICE / 'buddy_service.py')]
        for req, error in [({'op': 'check-ai', 'provider': 'unknown', 'language': 'en'}, 'Check your AI connection settings.'),
                           ({'op': 'check-ai', 'provider': 'unknown'}, 'AI 연결 설정을 확인해 주세요.')]:
            proc = subprocess.run([*cmd, '--store', str(self.store)], input=json.dumps(req).encode(),
                                  capture_output=True, timeout=30, check=True)
            self.assertEqual(json.loads(proc.stdout)['error'], error)
