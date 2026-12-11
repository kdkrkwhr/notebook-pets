from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'engine'))
import offline_dialogue
import village_affinity as village


class VillageTests(unittest.TestCase):
    def test_greeting_is_daily_and_old_notebooks_stay_unchanged_on_read(self):
        core = {}
        self.assertTrue(all(r['points'] == 0 for r in village.residents_view(core, 'en')))
        self.assertEqual(core, {})
        for npc in village.RESIDENTS:
            for day in ('2026-12-11','2026-12-11','2026-12-12'):
                village.visit(core, npc, day)
            self.assertEqual(village.points(core, npc), 2)
            self.assertEqual(village.blueprint_owner(village.RESIDENTS[npc][0]), npc)
        village.validate(core)
        with self.assertRaises(ValueError):
            village.validate({'work_aptitudes': {'courage': -1}})

    def test_feedback_changes_the_next_greeting_in_both_languages(self):
        for trait in village.TRAITS:
            core = {'element':'water'}
            village.record_rating(core, trait, 'negative')
            village.record_rating(core, trait, 'positive')
            self.assertEqual(village.aptitude(core, trait), 3)
            for language in ('ko','en'):
                line = offline_dialogue.answer(core, dict(fullness=60,bond=20,history=[]), 'hello', language)
                self.assertIn(line, offline_dialogue.lines()['work_'+trait][language])
