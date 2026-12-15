"""Exercise the Windows journal in an isolated, CLI-free profile on a private desktop."""
import argparse
import base64
from contextlib import closing
from io import BytesIO
import json
import os
from pathlib import Path
import runpy
import shutil
import sqlite3
import tempfile
import uuid

from PIL import Image, ImageStat

hud = runpy.run_path(str(Path(__file__).with_name("Smoke-HudPhoto.py")))
launch = hud["run_on_private_desktop"]
THEMES = hud["THEMES"]


def check_state(profile):
    db = profile / "adventure-lab" / "buddy-unity-v1.sqlite3"
    if not db.is_file() or (profile / db.name).exists():
        raise RuntimeError("Notebook isolation failed")
    with closing(sqlite3.connect(db.as_uri() + "?mode=ro", uri=True)) as live:
        if live.execute("PRAGMA integrity_check").fetchone()[0] != "ok":
            raise RuntimeError("Notebook failed integrity check")
        core, zone, x, z, draft = live.execute("SELECT core, zone, x, z, draft_id FROM companion").fetchone()
    buddy = json.loads(core)
    life = buddy["atelierLife"]
    day = life["days"][0]
    if set(life["seals"]) != set(THEMES) or any(day["progress"].get(key) != 3 for key in THEMES):
        raise RuntimeError("Partial collection")
    required = {"pet", "read", "gaze", "sow", "water", "harvest", "festival"}
    if not required <= set(day["events"]) or life["garden"]["count"] != 1 or day["events"]["festival"] != 1:
        raise RuntimeError("Missing event or repeat payment")
    with Image.open(BytesIO(base64.b64decode(day["photo"], validate=True))) as pic:
        if pic.size != (320, 180) or pic.format != "JPEG" or max(ImageStat.Stat(pic).stddev) < 10:
            raise RuntimeError("Diary thumbnail missing or blank")
    if zone != "yard" or x < 8:
        raise RuntimeError("Temporary room overwrote village position")
    return core, zone, x, z, draft


def check_automatic_snapshot(game_shot):
    if game_shot.size != (320, 180) or max(ImageStat.Stat(game_shot).stddev) < 10:
        raise RuntimeError("Automatic camera snapshot was missing or blank")
    # The sky should reach both sides even if the window is narrower than a diary photo.
    # Sample patches, not individual pixels, so clouds, small stars and JPEG noise are harmless.
    for x in (0, 310):
        patch = game_shot.crop((x, 7, x + 10, 28)).convert("RGB")
        if max(ImageStat.Stat(patch).mean) < 20:
            raise RuntimeError(f"Missing sky at the edge of the automatic snapshot (x={x})")


def run(player, out, language, online, size):
    width, height = size
    with tempfile.TemporaryDirectory(prefix="notebuddy-life-") as directory:
        profile = Path(directory)
        shots = profile / "proof"
        token = uuid.uuid4().hex
        (profile / "hud-check.owner").write_text(token, encoding="ascii")
        env = dict(os.environ, PATH=directory, USERPROFILE=directory, HOME=directory,
                   NOTEBUDDY_UNITY_STORE=directory, NOTEBUDDY_UNITY_LAB="1",
                   NOTEBUDDY_HUD_TOKEN=token, NOTEBUDDY_HUD_OUTPUT=str(shots))
        args = [str(player), "-force-d3d11", "-screen-fullscreen", "0", "-popupwindow",
                "-screen-width", str(width), "-screen-height", str(height), "-notebuddy-lab",
                "-notebuddy-hud-check", "-notebuddy-life-check", f"-notebuddy-check-{language}"]
        try:
            for mode in ("life", "restart"):
                log = out / f"{mode}-{language}.log"
                flags = ["-notebuddy-life-restart"] if mode == "restart" else ["-notebuddy-check-release"] if online else []
                rc = launch(args + flags + ["-logFile", str(log)], player.parent, env, 380)
                console = log.read_text(encoding="utf-8", errors="replace") if log.is_file() else ""
                if rc or f"Packaged daily journal passed ({language})." not in console or any(
                        s in console for s in ("Exception:", "GUI Error:", "Diary thumbnail unavailable", "NullReferenceException")):
                    raise RuntimeError(f"{language} {mode} exited with {rc}. Inspect {log}")
                current = check_state(profile)
                if mode == "life":
                    saved = current
                elif saved != current:
                    raise RuntimeError("Reopening the diary changed the notebook")
                print(f"{language} {mode} passed · home {current[1]} ({current[2]:.2f}, {current[3]:.2f})", flush=True)
        finally:
            for capture in shots.glob("*"):
                if capture.suffix in (".png", ".jpg"):
                    shutil.copy2(capture, out / capture.name)
    with Image.open(out / f"automatic-{language}.jpg") as game_shot:
        check_automatic_snapshot(game_shot)
    titles = ("home", "creek", "updates", "today", "village", "plaza", "attic", "garden", "library",
              "diary", "postcard", "snowman", "reopened")
    for label in (*titles, *("find-" + key for key in THEMES)):
        with Image.open(out / f"{label}-{language}.png") as frame:
            if frame.size != size or max(ImageStat.Stat(frame.convert("RGB")).stddev) < 12:
                raise RuntimeError("Empty or incorrectly sized capture " + label)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--language", choices=["ko", "en", "both"], default="both")
    parser.add_argument("--check-release", action="store_true", help="Also use the opt-in public release check")
    parser.add_argument("--compact", action="store_true", help="Exercise a 1220 × 867 window and 16:9 diary framing")
    args = parser.parse_args()
    player = args.player.resolve(strict=True)
    out = args.out.resolve()
    if out.exists() and any(out.iterdir()):
        parser.error("Use an empty output directory")
    out.mkdir(parents=True, exist_ok=True)
    for language in (["ko", "en"] if args.language == "both" else [args.language]):
        run(player, out, language, args.check_release, (1220, 867) if args.compact else (1920, 1080))
    print("Diary, farm, activities, festival, KST shop times, wallet, saved position and restart verified.")


if __name__ == "__main__":
    main()
