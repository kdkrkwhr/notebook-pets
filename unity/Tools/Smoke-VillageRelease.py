"""Exercise the packaged village and service in two fresh workspaces, with a hidden player."""
import argparse
from contextlib import closing
import os
from pathlib import Path
import subprocess
import sys
import sqlite3
import json
import tempfile


def packaged_service(player, profile, request):
    executable = player.parent / "NoteBuddy Atelier_Data" / "StreamingAssets" / "BuddyService.exe"
    reply = subprocess.run([str(executable), "--store", str(profile / "adventure-lab"), "--lab"],
                           input=json.dumps(request).encode(), capture_output=True, check=True, timeout=30,
                           creationflags=subprocess.CREATE_NO_WINDOW)
    result = json.loads(reply.stdout)
    assert result["ok"], result.get("error")
    return result


def seed_completed_job(player, profile, language):
    # The real service writes a ready result in a fresh lab. Only the external text provider is replaced.
    sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "service"))
    import buddy_service
    lab = profile / "adventure-lab"
    born = buddy_service.handle(lab, dict(op="lab-open", sourceStore=str(profile)), lab=True)
    buddy_service.handle(lab, dict(op="set-ai", provider="claude"), lab=True)
    with closing(sqlite3.connect(lab / buddy_service.DB_NAME)) as db, db:
        core = json.loads(db.execute("SELECT core FROM companion WHERE slot=1").fetchone()[0])
        core["coins"] = 180
        db.execute("UPDATE companion SET core=? WHERE slot=1", (json.dumps(core),))
    identity = dict(notebookId=born["notebookId"], draftId=born["draftId"], language=language)
    def finish(work_id, mode):
        result = buddy_service.handle(lab, dict(op="work", action="run", requestId=work_id, mode=mode,
            message="Sort apple and pear.", **identity), work=lambda *args: "Apple, pear.", lab=True)
        assert result["work"]["state"] == "ready"
    finish("participation", "thorough")
    rate = dict(op="work", action="rate", requestId="participation-rating", workId="participation",
                rating="negative", **identity)
    paid = packaged_service(player, profile, rate)
    assert (paid["awardedNow"], paid["awardedCoins"], paid["awardedXp"]) == (True, 5, 2)
    replay = packaged_service(player, profile, rate)
    assert not replay["awardedNow"] and replay["work"]["coins"] == 185 and replay["work"]["tipCount"] == 0
    finish("player-check", "quick")
    packaged_service(player, profile, dict(op="set-ai", mode="basic", provider="claude", language=language))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    player = args.player.resolve(strict=True)
    output = args.out.resolve()
    output.mkdir(parents=True, exist_ok=True)
    for language in ("ko", "en"):
        with tempfile.TemporaryDirectory(prefix="atelier-village-") as store:
            seed_completed_job(player, Path(store), language)
            log = output / f"village-player-{language}.log"
            log.unlink(missing_ok=True)
            command = [str(player), "-batchmode", "-force-d3d11", "-notebuddy-lab",
                       "-notebuddy-village-check", f"-notebuddy-check-{language}", "-logFile", str(log)]
            startup = subprocess.STARTUPINFO()
            startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
            startup.wShowWindow = subprocess.SW_HIDE
            result = subprocess.run(command, cwd=player.parent, timeout=190, startupinfo=startup,
                                    creationflags=subprocess.CREATE_NO_WINDOW,
                                    env={**os.environ, "PATH": store, "HOME": store, "USERPROFILE": store, "NOTEBUDDY_UNITY_STORE": store})
            record = log.read_text(encoding="utf-8", errors="replace") if log.is_file() else ""
            if result.returncode or f"Packaged village interactions passed ({language})." not in record:
                raise RuntimeError(f"{language} player check failed, exit {result.returncode}. See {log}")
            # Reopen the exact notebook using the installed service in a fresh process.
            saved = packaged_service(player, Path(store), {"op": "load"})
            assert saved["ok"] and saved["work"]["state"] == "rated" and saved["work"]["tipCount"] == 0
            assert saved["work"]["coins"] == saved["adventure"]["coins"] == saved["housing"]["coins"]
            assert saved["work"]["jobId"] == "letter" and saved["work"]["feedback"] == "insight"
            assert {a["id"]:a["points"] for a in saved["adventure"]["aptitudes"]}["insight"] == 4
            friendships = {r["id"]:r["points"] for r in saved["adventure"]["residents"]}
            assert friendships["oliver"] == 7 and friendships["tori"] == friendships["luna"] == 3 and friendships["bram"] >= 1
            assert not next(i for i in saved["housing"]["items"] if i["id"] == "oliver-writing-table")["locked"]
            assert saved["adventure"]["stage"] >= 2 and saved["adventure"]["element"] == "wind"
            assert "ember-horns" in saved["adventure"]["wardrobe"]["equippedIds"]
            assert any(p["itemId"] == "yard-daisies" and (p["x"], p["z"], p["rotation"]) == (15, 13, 270)
                       for p in saved["housing"]["placements"])
            print(f"{language}: player interactions and persisted wallet, equipment and placement passed ({log})")


if __name__ == "__main__":
    main()
