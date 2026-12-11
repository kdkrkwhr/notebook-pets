"""Verify one live AI design from an upload, juvenile preview, drag rotation, birth and reload in a disposable notebook."""
import argparse
import importlib.util
import json
import subprocess
from pathlib import Path
import time

from PIL import Image, ImageDraw

spec = importlib.util.spec_from_file_location("adventure", Path(__file__).with_name("Smoke-Adventure.py"))
driver = importlib.util.module_from_spec(spec)
spec.loader.exec_module(driver)


def drawing(path):
    image = Image.new("RGB", (480, 400), "#fffaf1")
    brush = ImageDraw.Draw(image)
    ink, coat, coral, cream = "#454052", "#82cabc", "#ef9d95", "#ffe0a1"
    def poly(pts, color):
        brush.polygon(pts, fill=color)
        brush.line([*pts, pts[0]], fill=ink, width=5, joint="curve")
    poly([(192,230),(88,174),(36,84),(104,102),(141,122),(150,92),(177,147),(213,192)], coral)
    poly([(258,227),(316,127),(328,94),(350,122),(431,72),(406,159),(354,205)], coral)
    poly([(276,280),(358,285),(420,250),(398,301),(359,323),(278,323)], coat)
    brush.ellipse((164,179,311,346), fill=coat, outline=ink, width=5)
    brush.ellipse((206,233,277,329), fill=cream)
    poly([(177,139),(164,65),(208,109)], cream)
    poly([(260,110),(295,58),(287,142)], cream)
    brush.ellipse((143,104,316,235), fill=coat, outline=ink, width=5)
    for x in (193,262):
        brush.ellipse((x-9,155,x+9,181), fill=ink)
        brush.ellipse((x-4,158,x+2,165), fill="white")
        brush.ellipse((x-14,188,x+7,197),fill=coral)
    brush.arc((218,170,247,191), 15, 165, fill=ink, width=4)
    for x in (185,269):
        brush.ellipse((x-21,316,x+20,348), fill=coat, outline=ink, width=4)
    image.save(path)


def run(game, provider):
    settings = subprocess.run([str(game.service), "--store", str(game.profile)],
                              input=json.dumps(dict(op="set-ai", provider=provider)).encode(),
                              capture_output=True, timeout=60, check=True)
    assert json.loads(settings.stdout)["settings"]["active"] == provider
    game.env["NOTEBUDDY_UNITY_LAB"] = "0"
    game.desktop.focus = driver.player_smoke.Desktop.focus.__get__(game.desktop)
    original = (game.out/"reference-dragon.png").resolve()
    drawing(original)
    # Bring up the actual Win32 image picker, as a player would from the sketchbook.
    state = game.launch("empty")
    assert state["renderPipeline"] == "UniversalRenderPipelineAsset", state["renderPipeline"]
    if any(a["id"] == "tutorial.skip" for a in state["controls"]):
        game.press("tutorial.skip")
    if state["language"] != "en":
        game.press("settings.open")
        game.press("settings.language")
        game.press("settings.close")
        game.observe(lambda s: s["language"] == "en", "English sketchbook")
    game.press("mode.upload")
    game.observe(lambda s: s["uploadMode"] and not s["working"], "ready upload page")
    game.press("import")
    try:
        game.wait(lambda: game.desktop.file_dialog(game.proc.pid), "opened chooser", 4)
    except TimeoutError:
        game.click("import")
    game.desktop.select_file(game.proc.pid, original, game.wait)
    game.observe(lambda s:s["uploadReady"] and not s["working"], "prepared PNG")
    game.press("analyze")
    draft = game.observe(lambda s:s["phase"] == "draft" and s["preview"] and not s["working"], "AI birth preview", 360)
    assert draft["species"] == "dragon", "Expected the raised wings and paired horns to suggest a dragon"
    game.press("species.next")
    game.observe(lambda s: s["species"] != "dragon" and s["preview"], "edited species")
    game.press("species.prev")
    draft = game.observe(lambda s: s["species"] == "dragon" and s["preview"], "restored dragon preview")
    game.capture("figurine-birth")
    def rotate(state, fraction):
        box = game.hit(state, "preview.orbit")
        x, y = box["x"] + box["w"]*.2, box["y"] + box["h"]*.5
        initial = state["birthAngle"]
        def move(px):
            game.desktop.move(game.hwnd, state, px, y)
            time.sleep(.09)
        move(x)
        game.desktop.mouse(True)
        try:
            time.sleep(.14)
            for step in range(1, 9):
                move(x + box["w"]*fraction*step/8)
        finally:
            game.desktop.mouse(False)
        def delta(s):
            return (s["birthAngle"]-initial+180)%360-180
        final = game.observe(lambda s: abs(delta(s)-360*fraction) < 10, "turntable rotation")
        return final, delta(final)

    turned, total = rotate(draft, .21)
    game.capture("figurine-turned")
    for fraction in (.43, .43):
        turned, angle = rotate(turned, fraction)
        total += angle
    assert total > 360, total
    game.press("confirm")
    born = game.observe(lambda s:s["phase"]=="born" and not s["working"],"confirmed AI figurine",45)
    game.capture("figurine-home")
    game.stop()
    restored = game.launch("born")
    assert restored["draftId"] == draft["draftId"] and restored["species"] == "dragon"
    print(json.dumps(dict(species=restored["species"],pipeline=restored["renderPipeline"],degreesTurned=round(total, 1))),flush=True)


if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--provider", required=True, choices=("claude","codex"),
                        help="Signed-in CLI to receive the synthetic drawing for one live design")
    args=parser.parse_args()
    game=driver.AdventureSmoke(args.player,args.out)
    try:
        run(game, args.provider)
    finally:
        try:
            game.stop()
        finally:
            game.desktop.restore()
