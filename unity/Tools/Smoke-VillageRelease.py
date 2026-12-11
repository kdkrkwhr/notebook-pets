"""Exercise the packaged village and service in two fresh workspaces, with a hidden player."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile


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
            log = output / f"village-player-{language}.log"
            log.unlink(missing_ok=True)
            command = [str(player), "-batchmode", "-force-d3d11", "-notebuddy-lab",
                       "-notebuddy-village-check", f"-notebuddy-check-{language}", "-logFile", str(log)]
            startup = subprocess.STARTUPINFO()
            startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
            startup.wShowWindow = subprocess.SW_HIDE
            result = subprocess.run(command, cwd=player.parent, timeout=190, startupinfo=startup,
                                    creationflags=subprocess.CREATE_NO_WINDOW,
                                    env={**os.environ, "NOTEBUDDY_UNITY_STORE": store})
            record = log.read_text(encoding="utf-8", errors="replace") if log.is_file() else ""
            if result.returncode or f"Packaged village interactions passed ({language})." not in record:
                raise RuntimeError(f"{language} player check failed, exit {result.returncode}. See {log}")
            print(f"{language}: passed ({log})")


if __name__ == "__main__":
    main()
