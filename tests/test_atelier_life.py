"""Daily life rules and economic boundaries without Unity, AI, or a real clock."""
from datetime import datetime
import copy
import json
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "engine"))
import atelier_life as life
from domain import KST


class LifeTests(unittest.TestCase):
    def setUp(self):
        self.core = {"name": "빛", "coins": 40, "intimacy": 60}
        self.now = datetime(2026, 12, 14, 12, tzinfo=KST).timestamp()

    def view(self, lang="ko"):
        return life.view(self.core, self.now, lang)

    def act(self, action, **kw):
        return life.perform(self.core, self.now, action, **kw)

    def test_read_legacy_and_swapping_language_never_changes_progress(self):
        before = copy.deepcopy(self.core)
        self.assertEqual(self.view()["pages"], [])
        self.assertEqual(self.view("en")["day"], "2026-12-14")
        self.assertEqual(self.core, before)
        life.record(self.core, self.now, "pet")
        before = copy.deepcopy(self.core)
        self.assertIn("쓰다듬", self.view()["pages"][0]["line"])
        self.assertIn("pet", self.view("en")["pages"][0]["line"].lower())
        self.assertEqual(self.core, before)

    def test_seven_notebooks_each_need_three_finds_but_only_one_daily_coin_grant(self):
        themes = json.loads((ROOT / "unity/Assets/Resources/NotebookThemes.json").read_text("utf8"))
        self.assertEqual([x["id"] for x in self.view()["progress"]], [x["id"] for x in themes])
        for item in themes:
            for step in range(1, 4):
                self.act("find", theme=item["id"], step=step)
            with self.assertRaises(life.Invalid):
                self.act("find", theme=item["id"], step=3)
        self.assertEqual(self.core["coins"], 45)
        self.assertEqual(len(self.view()["seals"]), 7)
        self.assertIn("눈사람", self.view()["pages"][0]["line"])
        self.now += 86400
        self.assertEqual(sum(p["count"] for p in self.view()["progress"]), 0)
        for step in range(1, 4):
            self.act("find", theme="icekingdom", step=step)
        self.assertEqual(self.core["coins"], 50)
        self.assertEqual(len(self.view()["seals"]), 7)

    def test_unknown_theme_skipped_step_and_clock_rollback_do_not_award(self):
        for theme, step in (("winter", 1), ("night", 2), ("night", True)):
            with self.assertRaises(life.Invalid):
                self.act("find", theme=theme, step=step)
        self.act("find", theme="night", step=1)
        self.now -= 86400
        before = copy.deepcopy(self.core)
        with self.assertRaises(life.Invalid):
            self.act("find", theme="night", step=1)
        self.assertEqual(self.core, before)

    def test_crop_requires_water_and_real_time_then_one_harvest_per_day(self):
        with self.assertRaises(life.Invalid):
            self.act("sow", crop="wrong")
        self.act("sow", crop="carrot")
        self.assertEqual(self.view()["garden"]["stage"], "seed")
        with self.assertRaises(life.Invalid):
            self.act("harvest")
        self.act("water")
        self.now += 44
        self.assertEqual(self.view()["garden"]["waitSeconds"], 1)
        with self.assertRaises(life.Invalid):
            self.act("harvest")
        self.now += 1
        self.assertEqual(self.view()["garden"]["stage"], "ripe")
        self.assertEqual(self.act("harvest"), 3)
        self.assertEqual(self.view()["garden"]["stage"], "rest")
        with self.assertRaises(life.Invalid):
            self.act("sow", crop="berry")
        self.now += 86400
        self.assertEqual(self.view()["garden"]["stage"], "empty")
        self.act("sow", crop="berry")
        self.assertEqual(self.view()["garden"]["count"], 1)

    def test_four_hosts_require_a_real_visit_and_daily_activity(self):
        hosts = set()
        for _ in range(4):
            status = self.view()
            host = status["host"]
            hosts.add(host)
            with self.assertRaises(life.Invalid):
                self.act("festival")
            task = status["task"]
            if task == "pastime":
                for i in range(1, 4):
                    self.act("find", theme="night", step=i)
            elif task == "garden":
                self.act("sow", crop="sunflower")
            else:
                self.act(task)
            self.assertTrue(self.view()["taskDone"])
            with self.assertRaises(life.Invalid):
                self.act("festival")
            life.record(self.core, self.now, "visit_" + host)
            before = self.core["coins"]
            self.assertEqual(self.act("festival"), 8)
            self.assertTrue(self.view()["claimed"])
            self.assertEqual(self.core["coins"], before + 8)
            self.assertEqual(self.core["village"][host]["points"], 2)
            with self.assertRaises(life.Invalid):
                self.act("festival")
            self.now += 86400
        self.assertEqual(hosts, {"tori", "bram", "luna", "oliver"})

    def test_korean_midnight_does_not_overwrite_yesterday_or_reset_crop(self):
        self.now += 12 * 3600 - 1
        self.act("sow", crop="carrot")
        self.act("water")
        self.now += 1
        self.assertEqual(self.view()["day"], "2026-12-15")
        self.assertEqual(self.view()["garden"]["waitSeconds"], 44)
        self.act("read")
        self.assertEqual([p["day"] for p in self.view()["pages"]], ["2026-12-15", "2026-12-14"])

    def test_book_is_bounded_and_missing_photo_does_not_erase_text(self):
        for i in range(33):
            self.act("read")
            self.act("photo", photo="abc" + str(i))
            self.now += 86400
        pages = self.view()["pages"]
        self.assertEqual(len(pages), 28)
        self.assertEqual(sum(p["hasPhoto"] for p in pages), 7)
        self.assertTrue(all(p["line"] for p in pages))
        self.assertTrue(all("photo" not in p for p in pages))
