"""Analyze one drawing with the installed desktop CLI and save its untouched 3D recipe."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import re
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))

from desktop.claude import Claude
from desktop.codex import Codex
from desktop.storage import check_image

PROMPT = """You are designing a fully volumetric, toy-like 3D companion directly from the one attached drawing. Output only ONE compact JSON object.
Keep the drawing's silhouette, colors, face, limbs, and distinctive markings. Infer modest depth and unseen back. No background, platform or cast shadow geometry. No text or commands.
Coordinate system: +X viewer right, +Y up, +Z towards viewer; floor y=0. Aim for total height 2.0 to 2.6. Measurements are absolute in these units; position is CENTER, size is FULL width/height/depth. Face features MUST be on the outer skin of the torso/head, towards +Z. Make visible eye highlights, markings, mouth. Volumes should meet and overlap. Walking feet reach y=0; hovering creatures have clearance. Reconstruct anatomy even if the picture is at a three-quarter angle, face directly towards +Z. Keep dominant colors recognizable in neutral daylight. Do NOT create extra limbs for a legless character.
Format: {"name":"brief descriptive name","gait":"biped|quadruped|hover","parts":[...]}.
Each solid: {"name":"unique part name","joint":"body","shape":"oval","p":[x,y,z],"s":[width,height,depth],"r":[xdeg,ydeg,zdeg],"color":"#RRGGBB"}.
Solid shapes: oval, box, cone (point at +Y), leaf (pointed both ends, long axis Y), drop (wide below, tapered at +Y).
For a curved line/outline/swirl use {"name":"unique name","joint":"body","shape":"stroke","points":[[x,y,z],...],"radius":0.025,"color":"#RRGGBB"}. Put strokes on the surface. Use at most 12 points per line.
Joint labels: body, crest, tail, armL, armR, legFL, legFR, legBL, legBR. Left labels = negative X. Bipeds use legFL/legFR. Quadrupeds have front and back feet on distinct Z planes. Assign each paw, toes and limb marks to its own leg; all facial features belong to body. Use the tail or crest group for flexible details when applicable. A thin stem and its leaves may share crest. For floaters don't give arms or legs unless visible.
Use as many parts as fidelity requires (roughly 15–40, absolute maximum 60). Output JSON numbers with leading zero for fractions. No fenced block or commentary."""

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("image", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--provider", choices=["claude", "codex"], default="claude")
    args = parser.parse_args()
    if args.output.exists():
        parser.error("Output already exists. Choose a new filename to run another generation.")
    data = args.image.read_bytes()
    check_image(data)
    with tempfile.TemporaryDirectory(prefix="notebuddy-3d-") as scratch:
        client = {"claude": Claude, "codex": Codex}[args.provider](scratch)
        connection = client.info(check=True)
        if not connection.get("loggedIn") or not connection.get("compatible"):
            raise SystemExit(connection.get("error") or "Check the selected CLI and account login.")
        reply = client.run(PROMPT, [data])
    recipe = json.loads(re.sub(r"^\s*```(?:json)?\s*|\s*```\s*$", "", reply))
    entry = {"provider": args.provider, "cli": connection.get("version"),
             "imageSha256": sha256(data).hexdigest(), "recipe": recipe}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("x", encoding="utf-8") as stream:
        json.dump(entry, stream, ensure_ascii=False, indent=2, allow_nan=False)
        stream.write("\n")
    print(args.output.name, recipe.get("gait"), len(recipe.get("parts", [])), flush=True)

if __name__ == "__main__":
    main()
