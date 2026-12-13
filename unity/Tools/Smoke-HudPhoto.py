"""Verify Korean and English HUDs in a packaged Windows player on a private desktop.

Requires Python with pywin32 and Pillow. Captures use the player's rendered backbuffer.
"""
import argparse
from contextlib import closing
import hashlib
import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import time
import uuid

from PIL import Image, ImageStat
import pywintypes
import win32con
import win32event
import win32process
import win32service


# Match the catalog even when this script runs outside the repository root.
THEMES = tuple(row["id"] for row in json.loads(
    (Path(__file__).resolve().parents[1] / "Assets/Resources/NotebookThemes.json").read_text(encoding="utf-8-sig")))


def check_world_views(folder, language):
    """Ignore HUD and margins. A UI-only change fails even if the files have unique hashes."""
    samples = []
    for theme in THEMES:
        with Image.open(folder / f"{theme}-{language}.png") as frame:
            # Wide empty sky to the left of the roof, lawn and cobbles under the cottage.
            sky = tuple(frame.getpixel((x, y))[:3] for x in range(65, 400, 16) for y in range(162, 386, 16))
            ground = tuple(frame.getpixel((x, y))[:3] for x in range(351, 1134, 11) for y in range(670, 757, 9))
            for other, other_sky, other_ground in samples:
                for label, points, prior in (("sky", sky, other_sky), ("ground", ground, other_ground)):
                    changed = sum(max(abs(x-y) for x, y in zip(a, b)) >= 8 for a, b in zip(points, prior))
                    if changed < len(points) * .24:
                        raise RuntimeError(f"{language}: {theme} and {other} barely differ in {label} ({changed}/{len(points)})")
            samples.append((theme, sky, ground))
    print(f"Verified {len(samples)} world themes ({language}) at noon in separate sky and yard samples.")


def run_on_private_desktop(command, cwd, environment, timeout):
    name = "NoteBuddyHud_" + uuid.uuid4().hex
    desktop = win32service.CreateDesktop(name, 0, win32con.GENERIC_ALL, None)
    try:
        info = win32process.STARTUPINFO()
        info.lpDesktop = name
        info.dwFlags = win32con.STARTF_USESHOWWINDOW
        info.wShowWindow = win32con.SW_SHOWNOACTIVATE
        process, thread, _, thread_id = win32process.CreateProcess(
            command[0], subprocess.list2cmdline(command), None, None, False,
            win32con.CREATE_UNICODE_ENVIRONMENT | win32con.CREATE_NO_WINDOW | win32con.CREATE_SUSPENDED,
            environment, str(cwd), info,
        )
        try:
            win32process.ResumeThread(thread)
            # Unity can render its window normally on this desktop. Never switch the input desktop.
            deadline = time.monotonic() + 12
            while True:
                if win32event.WaitForSingleObject(process, 150) != win32event.WAIT_TIMEOUT:
                    raise RuntimeError(f"Player exited during startup with code {win32process.GetExitCodeProcess(process)}")
                try:
                    thread_desktop = win32service.GetThreadDesktop(thread_id)
                    actual = win32service.GetUserObjectInformation(thread_desktop, win32con.UOI_NAME)
                    break
                except pywintypes.error:
                    # Windows associates the GUI thread with its desktop during startup.
                    if time.monotonic() >= deadline:
                        raise
            if actual != name:
                raise RuntimeError(f"Player started on unexpected desktop {actual!r}")
            if win32event.WaitForSingleObject(process, int(timeout * 1000)) == win32event.WAIT_TIMEOUT:
                raise TimeoutError("Timed out waiting for the isolated HUD player")
            return win32process.GetExitCodeProcess(process)
        finally:
            if win32process.GetExitCodeProcess(process) == win32con.STILL_ACTIVE:
                win32process.TerminateProcess(process, 1)
                win32event.WaitForSingleObject(process, 5000)
            thread.Close()
            process.Close()
    finally:
        desktop.CloseDesktop()


def run(player, output, language, work_reel=False):
    token = uuid.uuid4().hex
    with tempfile.TemporaryDirectory(prefix="notebuddy-hud-") as temp:
        profile = Path(temp)
        (profile / "hud-check.owner").write_text(token, encoding="utf-8")
        shots = profile / "captures"
        log = output / f"hud-player-{language}.log"
        env = dict(os.environ, NOTEBUDDY_UNITY_STORE=temp, NOTEBUDDY_HUD_TOKEN=token,
                   NOTEBUDDY_HUD_OUTPUT=str(shots), NOTEBUDDY_UNITY_LAB="1")
        command = [str(player), "-force-d3d11", "-screen-fullscreen", "0", "-popupwindow",
                   "-screen-width", "1920", "-screen-height", "1080", "-notebuddy-lab",
                   "-notebuddy-hud-check", f"-notebuddy-check-{language}", "-logFile", str(log)]
        record = ["-notebuddy-work-reel"] if work_reel else []
        code = run_on_private_desktop(command + record, player.parent, env, 240)
        text = log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""
        if code or f"Packaged HUD and photo checks passed ({language})." not in text:
            raise RuntimeError(f"{language} player failed (exit {code}). See {log}")
        if work_reel:
            for station, phase in (("desk", "generating_spec"), ("bench", "executing_spec")):
                folder = shots / f"{station}-{language}"
                times = (folder / "times.csv").read_text(encoding="utf-8-sig").splitlines()
                if not any(f",{phase}," in entry for entry in times) or len(times) != len(list(folder.glob("*.jpg"))):
                    raise RuntimeError(f"Incomplete workshop recording in {folder}")
                shutil.copytree(folder, output / folder.name)
        restart_log = output / f"theme-restart-{language}.log"
        restart = [*command[:-1], str(restart_log), "-notebuddy-theme-resume"]
        code = run_on_private_desktop(restart, player.parent, env, 90)
        if code or "Notebook theme restart check passed." not in restart_log.read_text(encoding="utf-8"):
            raise RuntimeError(f"{language} theme was not restored on restart. See {restart_log}")
        invalid_log = output / f"theme-fallback-{language}.log"
        invalid = [*command[:-1], str(invalid_log), "-notebuddy-theme-invalid"]
        code = run_on_private_desktop(invalid, player.parent, env, 90)
        if code or "Unknown notebook theme fallback passed." not in invalid_log.read_text(encoding="utf-8"):
            raise RuntimeError(f"{language} did not handle a missing theme. See {invalid_log}")
        files = [f"{screen}-{language}.png" for screen in
                 ("home", "settings", "themes", "settings-lower", "photo", "desk", "present", "bench", "birth")]
        if work_reel:
            files.extend([f"hat-desk-{language}.png", f"hat-bench-{language}.png"])
        if language == "en":
            files.extend(["journal-en.png", "album-en.png"])
        files.extend(f"{theme}-{language}.png" for theme in THEMES)
        hashes = set()
        for filename in files:
            image = shots / filename
            with Image.open(image) as frame:
                if frame.size != (1920, 1080) or ImageStat.Stat(frame.convert("L")).stddev[0] < 8:
                    raise RuntimeError(f"Empty or incorrectly sized capture {filename} ({frame.size})")
            # The lower view can coincide with the top view when the full settings sheet fits.
            if not filename.startswith("settings-lower"):
                digest = hashlib.sha256(image.read_bytes()).digest()
                if digest in hashes:
                    raise RuntimeError(f"Repeated screen in {filename}")
                hashes.add(digest)
            (output / filename).write_bytes(image.read_bytes())
        check_world_views(output, language)
        lab = profile / "adventure-lab"
        archives = list((lab / "backups").glob("notebuddy-reset-*.sqlite3"))
        if len(archives) != 1:
            raise RuntimeError("Expected exactly one confirmed-reset archive")
        for db_path, companions in ((lab / "buddy-unity-v1.sqlite3", 0), (archives[0], 1)):
            with closing(sqlite3.connect(db_path.as_uri() + "?mode=ro", uri=True)) as db:
                if db.execute("PRAGMA quick_check").fetchone() != ("ok",) or db.execute(
                        "SELECT count(*) FROM companion").fetchone() != (companions,):
                    raise RuntimeError("Reset archive failed integrity or companion check")
        print(f"{language}: {len(files)} player captures, HUD, controls and reset backup verified")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--work-reel", action="store_true", help="Keep the timed desk and workbench frames")
    args = parser.parse_args()
    player = args.player.resolve(strict=True)
    output = args.out.resolve()
    output.mkdir(parents=True, exist_ok=True)
    for language in ("en", "ko"):
        run(player, output, language, args.work_reel)


if __name__ == "__main__":
    main()
