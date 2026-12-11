"""Verify the three-step first-run guide in the installed Windows player with synthetic regular notebooks."""
import argparse
import hashlib
import importlib.util
import json
from pathlib import Path
import sys
import tempfile

from PIL import Image

spec = importlib.util.spec_from_file_location('adventure_smoke', Path(__file__).with_name('Smoke-Adventure.py'))
driver = importlib.util.module_from_spec(spec)
spec.loader.exec_module(driver)


def seed_drawing(profile, born=False):
    # The player stays closed while the test service records its fixed, offline drawing fixture.
    sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'service' / 'tests'))
    from test_buddy_service import drawing, recipe, service
    draft = service.handle(profile, dict(op='analyze', image=drawing()),
                           infer=lambda *args: json.dumps(recipe(), ensure_ascii=False))
    if born:
        service.handle(profile, dict(op='birth', draftId=draft['draftId'], name='공책별',
                                     species=draft['species'], element=draft['element']))


class OnboardingSmoke(driver.AdventureSmoke):
    def select_regular_profile(self, label):
        # Unique paths give these ordinary notebooks independent first-run preferences on repeated QA runs.
        self.profile = Path(tempfile.mkdtemp(prefix=label + '-', dir=self.out / 'profile'))
        self.env.update(NOTEBUDDY_UNITY_STORE=str(self.profile), NOTEBUDDY_UNITY_LAB='0')

    def guide(self, phase, visible):
        anchor = {'empty':'mode.draw', 'draft':'confirm', 'born':'care.feed'}[phase]

        def ready(state):
            ids = {entry['id'] for entry in state['controls']}
            controls = {'tutorial.next', 'tutorial.skip'}
            shown = controls.issubset(ids) if visible else controls.isdisjoint(ids)
            return state['phase'] == phase and not state['working'] and not state['settingsOpen'] and anchor in ids and shown

        return self.observe(ready, f'{phase} with guide {"visible" if visible else "hidden"}')

    def next_label(self, state, label):
        # Verify the actual rendered Next/AI Settings/Done labels differ using only the public button rectangle.
        self.capture(label)
        box = self.hit(state, 'tutorial.next')
        with Image.open(self.frames / (label + '.png')) as frame:
            if frame.size != (state['width'], state['height']):
                raise AssertionError('The screenshot dimensions differ from the player viewport.')
            bounds = (round(box['x'] + box['w'] * .06), round(box['y'] + box['h'] * .17),
                      round(box['x'] + box['w'] * .94), round(box['y'] + box['h'] * .83))
            if not (0 <= bounds[0] < bounds[2] <= frame.width and 0 <= bounds[1] < bounds[3] <= frame.height):
                raise AssertionError('The guide button is clipped.')
            pixels = frame.crop(bounds).convert('L').point(lambda p: 255 if p < 140 else 0)
            if pixels.histogram()[255] < 16:
                raise AssertionError('No legible button text in ' + label)
            return hashlib.sha256(pixels.tobytes()).hexdigest()

    def run(self):
        self.select_regular_profile('new')
        self.launch('empty')
        first = self.next_label(self.guide('empty', True), '01-drawing-guide')
        self.press('tutorial.next')
        second = self.next_label(self.guide('empty', True), '02-ai-guide')
        self.stop()
        self.launch('empty')
        self.guide('empty', True)
        self.press('tutorial.next')
        self.observe(lambda s: s['settingsOpen'], 'second step reopened the AI settings')
        self.capture('03-guide-settings')
        self.press('settings.save')
        third = self.next_label(self.guide('empty', True), '04-first-care-guide')
        if len({first, second, third}) != 3:
            raise AssertionError('The three displayed guide actions must have distinct text.')

        self.stop()
        seed_drawing(self.profile)
        self.launch('draft')
        self.guide('draft', True)
        self.press('confirm')
        home = self.guide('born', True)
        if home['laboratory'] or 'desktop.open' not in {c['id'] for c in home['controls']}:
            raise AssertionError('Expected regular home with the care desk and desktop button.')
        self.capture('05-first-care-at-home')
        self.press('tutorial.next')
        self.guide('born', False)
        self.stop()
        self.launch('born')
        self.guide('born', False)
        self.press('settings.open')
        self.press('settings.tutorial')
        self.guide('born', True)
        self.capture('06-replayed-guide')
        self.press('tutorial.skip')
        self.guide('born', False)
        self.stop()
        self.launch('born')
        self.guide('born', False)
        self.stop()

        self.select_regular_profile('existing')
        seed_drawing(self.profile, born=True)
        self.launch('born')
        if self.guide('born', False)['laboratory']:
            raise AssertionError('An existing regular notebook was required.')
        self.capture('07-existing-home')
        self.stop()
        report = dict(result='pass', steps=['drawing', 'AI settings', 'first care and desktop'],
                      resumedAtAiSettings=True, completedAtHome=True, replayed=True,
                      skipPersisted=True, existingCompanionSkipped=True,
                      screenshots=sorted(p.name for p in self.frames.glob('*.png')))
        (self.out / 'onboarding-results.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), 'utf-8')
        print(json.dumps(report, ensure_ascii=False), flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--player', required=True, type=Path)
    parser.add_argument('--out', required=True, type=Path, help='A new or empty isolated QA directory')
    args = parser.parse_args()
    game = OnboardingSmoke(args.player, args.out)
    try:
        game.run()
    finally:
        game.stop()


if __name__ == '__main__':
    main()
