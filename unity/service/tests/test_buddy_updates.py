"""The updater uses a fixed GitHub release and never runs the installer."""
import copy
import hashlib
import io
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import buddy_updates as updates


class UpdateTests(unittest.TestCase):
    def setUp(self):
        d = tempfile.TemporaryDirectory()
        self.addCleanup(d.cleanup)
        self.store = Path(d.name)
        self.setup = b"MZ" + b"test installer" * 20
        self.digest = hashlib.sha256(self.setup).hexdigest()
        self.sha = (self.digest + "  NoteBuddy-Atelier-Setup.exe\n").encode()
        self.url = "https://github.com/kdkrkwhr/notebook-pets/releases/download/v0.10.0/NoteBuddy-Atelier-Setup.exe"
        self.files = {self.url: self.setup, self.url + ".sha256": self.sha}
        self.release = {
            "draft": False, "prerelease": False, "tag_name": "v0.10.0",
            "body": "## 우리 집\n- **별빛**을 모아요.\n\n## Our home\n- Collect starlight.",
            "assets": [dict(name=url.split("/")[-1], size=len(payload), state="uploaded",
                            digest="sha256:" + hashlib.sha256(payload).hexdigest(),
                            browser_download_url=url) for url, payload in self.files.items()],
        }
        self.calls = []

    def open(self, url):
        self.calls.append(url)
        if url == "https://api.github.com/repos/kdkrkwhr/notebook-pets/releases/latest":
            return io.BytesIO(json.dumps(self.release).encode())
        return io.BytesIO(self.files[url])

    def invoke(self, action="check", version="0.9.0", **kwargs):
        req = dict(op="update", action=action, currentVersion=version, updateVersion="0.10.0", updateHash=self.digest)
        return updates.handle(self.store, {**req, **kwargs}, "en", self.open)["update"]

    def test_compares_three_components_and_only_checks_metadata_on_open(self):
        check = self.invoke()
        self.assertEqual(check["status"], "available")
        self.assertIn("starlight", check["notes"])
        self.assertNotIn("별빛", check["notes"])
        self.assertEqual(len(self.calls), 1)
        self.assertEqual(self.invoke(version="0.10.0")["status"], "current")
        self.assertEqual(self.invoke(version="0.11.0")["status"], "development")
        self.assertFalse(list(self.store.iterdir()))

    def test_incomplete_misrouted_prerelease_or_ambiguous_assets_are_rejected(self):
        original = copy.deepcopy(self.release)
        for change in (dict(draft=True), dict(prerelease=True), dict(tag_name="v0.10.0-alpha"),
                       dict(assets=[]), dict(assets=original["assets"] * 2)):
            self.release = {**original, **change}
            self.assertEqual(self.invoke()["status"], "unavailable")
        for bad in ("https://example.com/mirror.exe", self.url.replace("https:", "http:"), self.url + "?q=x"):
            self.release = copy.deepcopy(original)
            self.release["assets"][0]["browser_download_url"] = bad
            self.assertEqual(self.invoke("download")["status"], "unavailable")
        self.assertFalse(list(self.store.iterdir()))

    def test_network_error_and_stale_approval_do_not_download(self):
        def fail(_):
            raise TimeoutError
        state = updates.handle(self.store, dict(action="check", currentVersion="0.9.0"), "ko", fail)
        self.assertEqual(state["update"]["status"], "offline")
        self.assertEqual(self.invoke("download", updateVersion="0.9.1")["status"], "changed")
        self.assertEqual(self.invoke("download", updateHash="0" * 64)["status"], "changed")
        self.assertEqual(self.invoke("download", version="0.10.1")["status"], "development")
        self.assertFalse(any(url in self.files for url in self.calls))
        self.assertFalse(list(self.store.iterdir()))

    def test_download_publishes_exact_bytes_only_after_both_hash_checks(self):
        self.assertEqual(self.invoke("download")["status"], "saved")
        exe, = self.store.rglob("*.exe")
        self.assertEqual(exe.read_bytes(), self.setup)
        self.files[self.url] = self.setup[:-1] + b"!"
        self.assertEqual(self.invoke("download")["status"], "invalid")
        self.assertEqual(exe.read_bytes(), self.setup)
        self.assertFalse(list(self.store.rglob("*.part")))

    def test_truncated_or_mismatched_payload_cannot_be_opened(self):
        for suffix in ("", ".sha256"):
            original = self.files[self.url + suffix]
            self.files[self.url + suffix] = original[:10]
            self.assertEqual(self.invoke("download")["status"], "invalid")
            self.assertFalse(list(self.store.rglob("*.exe")))
            self.assertFalse(list(self.store.rglob("*.part")))
            self.files[self.url + suffix] = original

    def test_only_github_release_redirects_are_allowed(self):
        self.assertTrue(updates.permitted("https://release-assets.githubusercontent.com/a?sig=xyz"))
        for bad in ("https://github.com.invalid/a", "http://github.com/a",
                    "https://example.com@github.com/a", "file:///C:/bad", "https://github.com:80/a"):
            self.assertFalse(updates.permitted(bad))
