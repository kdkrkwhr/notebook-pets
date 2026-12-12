"""Verify English and Korean in the installed player using an isolated notebook."""
import argparse
import importlib.util
import json
from pathlib import Path

spec = importlib.util.spec_from_file_location("onboarding", Path(__file__).with_name("Smoke-Onboarding.py"))
onboarding = importlib.util.module_from_spec(spec)
spec.loader.exec_module(onboarding)


class LanguageSmoke(onboarding.OnboardingSmoke):
    def language(self, code, control="settings.language"):
        state = self.state()
        if state["language"] != code:
            opened = not state["settingsOpen"]
            if opened:
                self.press("settings.open")
            self.press(control)
            self.observe(lambda s: s["language"] == code and not s["working"], code)
            if opened:
                self.press("settings.close")
                self.observe(lambda s: not s["settingsOpen"], "language settings closed")
        return self.state()

    def label(self, control, code):
        def matches(state):
            labels = {c["id"]: c.get("label", "") for c in state["controls"]}
            label = labels.get(control, "")
            if not label:
                return False
            if code == "ko":
                return any("가" <= c <= "힣" for c in label)
            return any("a" <= c.lower() <= "z" for c in label) and not any("가" <= c <= "힣" for c in label)
        return self.observe(matches, f"{code} text on {control}")

    def run(self):
        self.select_regular_profile("language")
        self.launch("empty")
        self.language("en")
        self.label("tutorial.next", "en")
        self.capture("english-sketchbook")
        self.press("tutorial.skip")
        state = self.label("brush", "en")
        canvas = self.hit(state, "canvas")
        x, y = canvas["x"] + canvas["w"] / 2, canvas["y"] + canvas["h"] / 2
        for dx, events in [(0, [(0x200, 0), (0x201, 1)]), (14, [(0x200, 1)]), (26, [(0x200, 1), (0x202, 0)])]:
            self.pointer(state, x + dx, y, events)
        self.observe(lambda s: s["hasInk"] and s["canUndo"], "unsaved drawing")
        self.press("settings.open")
        # The snapshot updates less often than pointer events. Wait for the modal
        # before language() decides whether it should open and close it itself.
        self.observe(lambda s: s["settingsOpen"], "language settings opened")
        self.language("ko", "settings.language")
        self.label("settings.save", "ko")
        self.language("en", "settings.language")
        self.label("settings.save", "en")
        self.press("settings.save")
        self.observe(lambda s: not s["settingsOpen"] and s["hasInk"] and s["canUndo"], "drawing after language switch")
        self.stop()

        onboarding.seed_drawing(self.profile, born=True)
        home = self.launch("born")
        assert home["language"] == "en" and home["name"] == "공책별"
        self.label("care.feed", "en")
        self.capture("english-home")
        self.journal()
        self.press("growth.catalog")
        self.page("catalog")
        self.label("catalog.filter.owned", "en")
        self.capture("english-catalog")
        self.press("catalog.back")
        self.press("adventure.home")
        self.language("ko")
        self.label("care.feed", "ko")
        self.capture("korean-home")
        self.stop()
        reopened = self.launch("born")
        assert reopened["language"] == "ko"
        assert (home["draftId"], home["name"]) == (reopened["draftId"], reopened["name"])
        self.stop()
        print(json.dumps({"result": "pass", "languages": ["en", "ko"], "launches": self.launches}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    game = LanguageSmoke(args.player, args.out)
    try:
        game.run()
    finally:
        try:
            game.stop()
        finally:
            game.desktop.restore()
