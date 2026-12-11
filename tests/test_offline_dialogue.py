from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'engine'))
from offline_dialogue import answer, lines


class OfflineDialogueTests(unittest.TestCase):
    def test_elements_stages_history_and_two_languages(self):
        care = dict(history=[], fullness=90, bond=30)
        for language in ('ko', 'en'):
            for element in ('fire', 'water', 'wind', 'earth', 'thunder', 'nature', 'light', 'dark'):
                for stage in range(1, 5):
                    core = dict(element=element, stage=stage)
                    first = answer(core, care, 'hello', language)
                    self.assertIn(first, lines()[element][language])
                    self.assertNotEqual(first, answer(core, dict(care, history=[dict(reply=first)]), 'hello', language))
                    self.assertIn(answer(core, care, '진화?', language), lines()[f'stage{stage}'][language])

    def test_reads_only_recorded_events_and_current_needs(self):
        core = dict(element='nature', stage=2)
        care = dict(history=[], fullness=20, bond=80)
        for message, topic in [('walk?', 'walk_new'), ('던전', 'dungeon_new'), ('밥', 'hungry'), ('friend?', 'close')]:
            self.assertIn(answer(core, care, message, 'ko'), lines()[topic]['ko'])
        core.update(unity_last_wild=dict(outcome='greet'), dungeons=dict(last_run=dict(outcome='loss')))
        original = deepcopy(core)
        self.assertIn(answer(core, care, '산책', 'en'), lines()['walk_greet']['en'])
        self.assertIn(answer(core, care, 'dungeon?', 'en'), lines()['dungeon_loss']['en'])
        self.assertEqual(core, original)
