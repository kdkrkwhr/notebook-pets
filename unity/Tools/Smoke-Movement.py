"""Exercise held Windows keys in the installed game and record sampled notebook positions."""
import argparse
import importlib.util
import json
import math
from pathlib import Path
import time

spec = importlib.util.spec_from_file_location("adventure", Path(__file__).with_name("Smoke-Adventure.py"))
driver = importlib.util.module_from_spec(spec)
spec.loader.exec_module(driver)


def track(game, vk, duration):
    if game.desktop.u.GetForegroundWindow() != game.hwnd:
        raise RuntimeError("The QA player must own keyboard focus")
    start = time.monotonic()
    points = []
    # Unity's standalone key state uses hardware scan codes. Arrow keys use the extended prefix.
    scan = game.desktop.u.MapVirtualKeyW(vk, 0)
    def send(released=False):
        keys = driver.player_smoke
        flags = 8 | (1 if 0x25 <= vk <= 0x28 else 0) | (2 if released else 0)
        game.desktop.send(keys.NativeInput(1, keys.InputData(key=keys.Key(0, scan, flags))))
    send()
    try:
        while time.monotonic() - start < duration:
            state = game.state()
            if state.get("phase") == "born" and "x" in state:
                points.append([round(time.monotonic() - start, 3), state["x"], state["z"]])
            time.sleep(.08)
    finally:
        send(released=True)
    if len(points) < 3:
        raise RuntimeError("Too few player samples")
    return points


def displacement(points):
    return math.dist(points[0][1:], points[-1][1:])


def run(game, baseline):
    game.desktop.focus = driver.player_smoke.Desktop.focus.__get__(game.desktop)
    state = game.launch("born")
    # Hovering an ordinary HUD button must not route keyboard input to it.
    box = game.hit(state, "settings.open")
    game.desktop.move(game.hwnd, state, box["x"] + box["w"] / 2, box["y"] + box["h"] / 2)
    right = track(game, 0x44, 1.25)
    time.sleep(.45)
    game.desktop.move(game.hwnd, state, state["width"]*.57, state["height"]*.50)
    left = track(game, 0x25, 1.6)
    time.sleep(.45)
    report = {"wasdDistance": displacement(right), "arrowDistance": displacement(left),
              "arrowSecondHalf": displacement(left[len(left)//2:]), "wasd": right, "arrow": left}
    if not baseline:
        assert report["wasdDistance"] > .55 and report["arrowSecondHalf"] > .25, report
        state = game.state()
        assert state["imeMode"] == "Off", state.get("imeMode")
        game.click("chat.input")
        game.observe(lambda s:s["textFocused"], "focused chat")
        writing = track(game, 0x44, .65)
        assert displacement(writing) < .018, writing
        # Relinquish text focus without sending the chat.
        game.desktop.key(0x1B)
        game.desktop.key(0x1B, up=True)
        game.observe(lambda s:not s["textFocused"], "released chat focus")
        resumed = track(game, 0x44, .65)
        report.update(chatMovement=displacement(writing), resumedMovement=displacement(resumed))
        assert report["resumedMovement"] > .22, report
    (game.out/"movement.json").write_text(json.dumps(report, indent=2), encoding="utf8")
    print({k:round(v,3) for k,v in report.items() if isinstance(v,float)}, flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--baseline", action="store_true", help="Record a pre-fix build without enforcing the new behavior")
    args = parser.parse_args()
    game = driver.AdventureSmoke(args.player, args.out)
    try:
        run(game, args.baseline)
    finally:
        try:
            game.stop()
        finally:
            game.desktop.restore()
