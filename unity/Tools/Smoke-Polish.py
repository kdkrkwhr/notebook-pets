"""Exercise repeated Decorate and Journal transitions on a private Windows desktop."""
import argparse
import csv
import os
from pathlib import Path
import runpy
import subprocess
import sys
import time
import traceback
import uuid

import win32api
import win32con
import win32event
import win32process
import win32service


def exercise(player, output, rounds):
    adventure = runpy.run_path(str(Path(__file__).with_name("Smoke-Adventure.py")))
    game = adventure["AdventureSmoke"](player, output)

    def home():
        return game.observe(lambda s: not s["working"] and not s["housingEditing"] and not s["adventurePage"]
                            and not s["adventureBusy"] and not s["housingBusy"]
                            and any(c["id"] == "housing.open" for c in s["controls"]), "return to home")

    def sample(index, process):
        time.sleep(1)
        state = home()
        assert all(first[k] == state[k] for k in ("draftId", "zone", "housingRevision"))
        request = game.frames / "resources.request"
        request.touch(exist_ok=False)
        game.wait(lambda: not request.exists(), "resource sample", 15)
        with (game.frames / "resources.csv").open(encoding="utf-8-sig", newline="") as stream:
            resources = list(csv.DictReader(stream))[-1]
        memory = win32process.GetProcessMemoryInfo(process)
        return dict(cycle=index, elapsed_s=round(time.monotonic()-start, 2),
                    commit_bytes=memory["PagefileUsage"], working_set_bytes=memory["WorkingSetSize"],
                    **{key: int(value) for key, value in resources.items()})

    process = None
    try:
        first = game.launch("born")
        assert first["laboratory"]
        start = time.monotonic()
        access = win32con.PROCESS_QUERY_INFORMATION | win32con.PROCESS_VM_READ
        process = win32api.OpenProcess(access, False, game.proc.pid)
        with (output / "samples.csv").open("w", encoding="utf-8", newline="") as stream:
            initial = sample(0, process)
            writer = csv.DictWriter(stream, fieldnames=initial.keys(), lineterminator="\n")
            writer.writeheader()
            writer.writerow(initial)
            for cycle in range(1, rounds+1):
                game.press("housing.open")
                game.observe(lambda s: s["housingEditing"] and not s["housingBusy"], "Decorate")
                game.press("housing.close")
                home()
                game.journal()
                game.press("adventure.home")
                home()
                if cycle % 5 and cycle != rounds:
                    continue
                current = sample(cycle, process)
                writer.writerow(current)
                stream.flush()
                if cycle == 5:
                    warmed = current
                for key in ("particle_systems", "audio_sources", "audio_clips", "motions"):
                    assert current[key] <= warmed[key], (key, warmed, current)
        assert not (game.profile / "buddy-unity-v1.sqlite3").exists()
    except Exception:
        (output / "failure.txt").write_text(traceback.format_exc(), encoding="utf-8")
        raise
    finally:
        if process is not None:
            process.Close()
        game.stop()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True, help="New or empty test directory")
    parser.add_argument("--rounds", type=int, default=60)
    args = parser.parse_args()
    if args.rounds < 10:
        parser.error("At least ten rounds are needed to compare two samples.")
    player, output = args.player.resolve(strict=True), args.out.resolve()
    if output.exists() and (not output.is_dir() or any(output.iterdir())):
        parser.error("Use a new output directory for each isolated notebook.")
    worker = os.environ.get("NOTEBUDDY_POLISH_WORKER")
    if worker:
        desktop = win32service.GetThreadDesktop(win32api.GetCurrentThreadId())
        if not worker.startswith("AtelierPolish_") or win32service.GetUserObjectInformation(
                desktop, win32con.UOI_NAME) != worker:
            raise RuntimeError("The test worker must run on its private desktop.")
        exercise(player, output, args.rounds)
        return
    # A venv's python.exe can be a launcher. Check the desktop in the actual
    # worker, and keep it alive until the worker has shut down its game window.
    name = "AtelierPolish_" + uuid.uuid4().hex
    desktop = win32service.CreateDesktop(name, 0, win32con.GENERIC_ALL, None)
    try:
        startup = win32process.STARTUPINFO()
        startup.lpDesktop = name
        command = [sys.executable, "-X", "utf8", str(Path(__file__).resolve()), "--player", str(player),
                   "--out", str(output), "--rounds", str(args.rounds)]
        process, thread, _, _ = win32process.CreateProcess(
            command[0], subprocess.list2cmdline(command), None, None, False,
            win32con.CREATE_UNICODE_ENVIRONMENT | win32con.CREATE_NO_WINDOW,
            dict(os.environ, NOTEBUDDY_POLISH_WORKER=name), str(Path.cwd()), startup)
        try:
            win32event.WaitForSingleObject(process, win32event.INFINITE)
            result = win32process.GetExitCodeProcess(process)
        finally:
            thread.Close()
            process.Close()
    finally:
        desktop.CloseDesktop()
    if result:
        raise RuntimeError(f"Polish checks exited with code {result}. See {output}")
    print(f"{args.rounds} Decorate and Journal round trips passed. See {output / 'samples.csv'}")


if __name__ == "__main__":
    main()
