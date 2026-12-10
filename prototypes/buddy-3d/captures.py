"""Make the comparison sheet from the unretouched browser screenshots and sources."""
import argparse
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SAMPLES = [
    ("sprout", "모리", "anna/store/demo/reference.png"),
    ("cub", "불꽃 아기곰", "assets/starters-v1/mammal_fire_stage1.png"),
    ("wisp", "물방울 유령", "assets/starters-v1/ghost_water_stage1.png"),
]

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--font", default="C:/Windows/Fonts/malgun.ttf")
    parser.add_argument("--bold", default="C:/Windows/Fonts/malgunbd.ttf")
    args = parser.parse_args()
    board = Image.new("RGB", (1292, 1256), "#f1f3ed")
    painter = ImageDraw.Draw(board)
    title = ImageFont.truetype(args.bold, 39)
    label = ImageFont.truetype(args.font, 22)
    caption = ImageFont.truetype(args.bold, 18)
    painter.text((32, 16), "노트버디 3D · 원본과 생성 결과", font=title, fill="#244539")
    for x, heading in [(32, "원본 그림"), (449, "입체 정면"), (868, "입체 뒷면")]:
        painter.text((x, 83), heading, font=label, fill="#365648")
    for i, (sample, name, reference) in enumerate(SAMPLES):
        y = 124 + i * 373
        with Image.open(ROOT / reference) as picture:
            source = picture.convert("RGBA")
        source.thumbnail((344, 306), Image.Resampling.LANCZOS)
        original = Image.new("RGB", (390, 324), "white")
        original.paste(source, ((390-source.width)//2, (324-source.height)//2), source)
        board.paste(original, (32, y))
        for x, view in [(449, "front"), (868, "back")]:
            with Image.open(HERE / "dist" / f"{sample}-{view}.png") as shot:
                tile = shot.crop((134, 117, 707, 586))
            board.paste(ImageOps.fit(tile, (396, 324), method=Image.Resampling.LANCZOS), (x, y))
        painter.text((34, y+326), name, font=caption, fill="#244539")
    dest = HERE / "evidence" / "comparison.png"
    dest.parent.mkdir(exist_ok=True)
    board.save(dest, optimize=True)
    print(dest)

if __name__ == "__main__":
    main()
