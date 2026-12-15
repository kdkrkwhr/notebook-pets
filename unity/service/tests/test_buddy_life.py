"""Verify the production service boundary with disposable notebooks."""
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
from dataclasses import replace
from datetime import datetime, timezone
from io import BytesIO
from pathlib import Path
import base64
import json
import sqlite3
import sys
import tempfile
import unittest
from unittest.mock import patch

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import buddy_service as service
from test_buddy_service import drawing


def picture(size=(320, 180)):
    stream = BytesIO()
    Image.new("RGB", size, "#5e7682").save(stream, "JPEG")
    return base64.b64encode(stream.getvalue()).decode("ascii")


class LifeServiceTests(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        self.store = Path(scratch.name) / "우리 공책"
        draft = service.handle(self.store, dict(op="analyze", image=drawing()))
        self.born = service.handle(self.store, dict(op="birth", draftId=draft["draftId"],
                        name="밤이", species=draft["species"], element=draft["element"]))
        self.who = dict(notebookId=self.born["notebookId"], draftId=draft["draftId"])
        self.db = self.store / service.DB_NAME

    def call(self, **params):
        return service.handle(self.store, {**self.who, "op": "life", **params})

    def status(self):
        return self.call(action="status")["life"]

    def mutate(self, action, rid, **params):
        current = self.status()
        return self.call(**dict(dict(action=action, requestId=rid, day=current["day"],
                                     revision=current["revision"]), **params))

    def core(self):
        with closing(sqlite3.connect(self.db)) as db:
            return json.loads(db.execute("SELECT core FROM companion").fetchone()[0])

    def test_future_journal_is_left_intact(self):
        core = self.core()
        core["atelierLife"] = {"version": 2, "future": "preserve"}
        with closing(sqlite3.connect(self.db)) as db:
            db.execute("UPDATE companion SET core=?", (json.dumps(core),))
            db.commit()
        with self.assertRaises(service.buddy_guard.Incompatible):
            self.call(op="load")
        self.assertEqual(self.core(), core)

    def test_read_and_invalid_requests_leave_legacy_notebook_unchanged(self):
        before = self.core()
        self.assertNotIn("atelierLife", before)
        self.assertEqual(self.status()["revision"], 0)
        for field in ("notebookId", "draftId"):
            with self.assertRaises(ValueError):
                self.call(action="status", **{field: "other"})
        for bad in (dict(day="2024-01-01"), dict(revision=-3), dict(revision=False)):
            self.assertFalse(self.mutate("read", "reject", **bad)["accepted"])
        self.assertEqual(self.core(), before)

    def test_work_log_and_diary_share_a_notebook_without_sharing_private_notes(self):
        subject, details = "견적서 회신", "Private office memo"
        request = dict(op="office", action="save", choiceId="waiting", requestId="office-first",
                       message=subject, details=details, language="ko")
        before = self.status()
        self.assertTrue(self.call(**request)["ok"])
        self.assertEqual(self.status()["revision"], before["revision"])
        self.assertTrue(self.mutate("read", "library-visit")["accepted"])
        saved = self.core()["atelierLife"]
        self.assertTrue(self.call(**request)["ok"])
        restored = service.handle(self.store, dict(op="load", language="en"))
        self.assertEqual(restored["notebookId"], self.who["notebookId"])
        self.assertEqual(restored["draftId"], self.who["draftId"])
        self.assertEqual(self.core()["atelierLife"], saved)
        diary = json.dumps(restored["life"], ensure_ascii=False)
        self.assertNotIn(subject, diary)
        self.assertNotIn(details, diary)
        work = self.call(op="office", action="list", language="en")["office"]
        self.assertIn(subject, json.dumps(work, ensure_ascii=False))

    def test_concurrent_final_find_pays_once_and_preserves_request_identity(self):
        for step in (1, 2):
            self.assertTrue(self.mutate("find", str(step), themeId="night", step=step)["accepted"])
        before = self.status()
        args = dict(action="find", requestId="third", day=before["day"], revision=before["revision"],
                    themeId="night", step=3)
        with ThreadPoolExecutor(2) as pool:
            replies = list(pool.map(lambda _: self.call(**args), range(2)))
        self.assertEqual(sum(r["awardedCoins"] for r in replies), 5)
        self.assertTrue(all(r["accepted"] for r in replies))
        self.assertEqual(self.call(**args)["awardedCoins"], 0)
        self.assertEqual(self.status()["coins"], before["coins"] + 5)
        with self.assertRaises(ValueError):
            self.call(**dict(args, themeId="hellgate"))
        self.assertEqual(service.handle(self.store, dict(op="load"))["life"]["seals"], ["night"])
        self.assertEqual(self.core()["coins"], self.status()["coins"])

    def test_pre_upgrade_greeting_can_still_complete_festival(self):
        day = self.status()
        host = day["host"]
        self.call(op="adventure", action="visit", resident=host, requestId="old")
        core = self.core()
        points = core["village"][host]["points"]
        core.pop("atelierLife")
        with closing(sqlite3.connect(self.db)) as db:
            db.execute("UPDATE companion SET core=?", (json.dumps(core),))
            db.commit()
        self.call(op="adventure", action="visit", resident=host, requestId="new")
        self.assertTrue(self.status()["visited"])
        self.assertEqual(self.core()["village"][host]["points"], points)
        self.call(op="adventure", action="visit", resident=host, requestId="again")
        self.assertEqual(self.status()["pages"][0]["count"], 1)
        if day["task"] == "pastime":
            for step in range(1, 4):
                self.mutate("find", "seek" + str(step), themeId="night", step=step)
        elif day["task"] == "garden":
            self.mutate("sow", "seed", cropId="berry")
        else:
            self.mutate(day["task"], "deed")
        result = self.mutate("festival", "win")
        self.assertEqual(result["awardedCoins"], 8)
        saved = next(npc for npc in result["life"]["residents"] if npc["id"] == host)
        self.assertEqual(saved["points"], points + 2)

    def test_actions_are_recorded_exactly_once_in_their_original_transaction(self):
        self.assertTrue(self.call(op="care", action="pet", requestId="once")["accepted"])
        self.call(op="care", action="pet", requestId="once")
        self.assertTrue(self.call(op="adventure", action="visit", resident="luna", requestId="npc")["accepted"])
        self.assertFalse(self.call(op="housing", action="place", itemId="nest", zone="room", revision=999)["accepted"])
        private = "Not a diary excerpt"
        self.call(op="chat", requestId="say", message=private)
        entry = self.status()["pages"][0]
        self.assertEqual(entry["count"], 3)
        self.assertIn("루나", entry["line"])
        self.assertNotIn(private, entry["line"])
        english = self.call(action="status", language="en")["life"]
        self.assertIn("Luna", english["pages"][0]["line"])
        self.assertEqual(english["pages"][0]["count"], 3)

    def test_photos_are_validated_and_available_only_on_explicit_page_requests(self):
        for i, bad in enumerate((picture((100, 100)), "this is not an image", "A" * 99999)):
            self.assertFalse(self.mutate("photo", "bad" + str(i), image=bad)["accepted"])
        self.assertFalse(self.status()["pages"])
        reply = self.mutate("photo", "snap", image=picture())
        day = reply["life"]["day"]
        self.assertTrue(reply["life"]["pages"][0]["hasPhoto"])
        self.assertNotIn("image", reply)
        self.assertFalse(self.call(action="page", day="1999-01-01").get("image"))
        saved = self.call(action="page", day=day)["image"]
        self.assertEqual(Image.open(BytesIO(base64.b64decode(saved))).size, (320, 180))
        before = self.core()
        self.assertEqual(self.mutate("photo", "repeat", image=picture(), automatic=True)["accepted"], False)
        self.assertEqual(self.core(), before)

    def test_live_clock_crosses_shop_opening_without_altering_the_notebook(self):
        before = self.core()
        at = datetime(2026, 12, 14, 0, 59, 59, tzinfo=timezone.utc).timestamp()
        context = service.game_context()

        def read(now):
            with patch.object(service, "game_context", return_value=replace(context, now=now)):
                return service.handle(self.store, dict(op="load"))["life"]

        first = read(at)
        second = read(at + 1)
        self.assertEqual(first["minute"], 9 * 60 + 59)
        self.assertEqual(second["minute"], 10 * 60)
        self.assertEqual(second, dict(first, minute=600))
        self.assertEqual(self.core(), before)

    def test_damaged_thumbnail_keeps_the_day_readable_and_can_be_replaced(self):
        self.mutate("read", "read-book")
        snap = self.mutate("photo", "snapshot", image=picture())["life"]
        core = self.core()
        core["atelierLife"]["days"][0]["photo"] = "damaged!"
        with closing(sqlite3.connect(self.db)) as db:
            db.execute("UPDATE companion SET core=?", (json.dumps(core),))
            db.commit()
        result = self.call(action="page", day=snap["day"])
        self.assertEqual(result["image"], "")
        self.assertEqual(result["life"]["pages"][0]["line"], snap["pages"][0]["line"])
        self.assertEqual(self.core(), core)
        self.assertTrue(self.mutate("photo", "new-snapshot", image=picture())["accepted"])
        self.assertTrue(self.call(action="page", day=snap["day"])["image"])

    def test_lost_reply_and_stale_revision_do_not_move_day_or_garden_forward(self):
        before = self.status()
        planted = self.mutate("sow", "plant", cropId="carrot")
        stale = self.call(action="water", revision=before["revision"], day=before["day"], requestId="water")
        self.assertFalse(stale["accepted"])
        self.assertEqual(stale["life"]["garden"], planted["life"]["garden"])
        self.assertEqual(self.mutate("water", "fresh")["life"]["garden"]["stage"], "sprout")
        self.assertFalse(self.mutate("harvest", "early")["accepted"])

    def test_restored_backup_retains_diary_and_receipts(self):
        self.mutate("gaze", "stars")
        first = self.status()
        self.db.write_bytes(b"simulated damaged notebook")
        loaded = service.handle(self.store, dict(op="load"))
        self.assertTrue(loaded["recoveredFrom"])
        self.assertEqual(loaded["life"]["pages"], first["pages"])
        self.assertEqual(self.call(action="gaze", day=first["day"], revision=0,
                                   requestId="stars")["life"]["revision"], first["revision"])
