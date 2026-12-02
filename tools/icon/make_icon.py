#!/usr/bin/env python3
"""Draws the UzImlo icon (original artwork): a blue rounded square with a white "U" and the red
wavy underline the editor draws under misspelled words. Writes src/UzImlo.App/Assets/uzimlo.ico
(16–256 px) and uzimlo.png (256 px). Font: DejaVu Sans Bold (glyph rendered to pixels only).
Usage: python3 tools/icon/make_icon.py   (needs Pillow)
"""
import math
import pathlib
from PIL import Image, ImageDraw, ImageFont

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "src" / "UzImlo.App" / "Assets"
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"


def draw(size):
    s = size * 4  # supersample
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    r = int(s * 0.2)
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=r, fill=(29, 78, 216, 255))
    font = ImageFont.truetype(FONT, int(s * 0.62))
    box = d.textbbox((0, 0), "U", font=font)
    w, h = box[2] - box[0], box[3] - box[1]
    d.text(((s - w) / 2 - box[0], s * 0.40 - h / 2 - box[1]), "U", font=font, fill=(255, 255, 255, 255))
    # wavy underline
    y0, amp, x0, x1 = s * 0.80, s * 0.045, s * 0.20, s * 0.80
    pts = [(x, y0 + amp * math.sin((x - x0) / (s * 0.075) * math.pi)) for x in [x0 + i * (x1 - x0) / 60 for i in range(61)]]
    d.line(pts, fill=(248, 113, 113, 255), width=max(4, int(s * 0.055)), joint="curve")
    return img.resize((size, size), Image.LANCZOS)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    big = draw(256)
    big.save(OUT / "uzimlo.png")
    sizes = [16, 24, 32, 48, 64, 128, 256]
    big.save(OUT / "uzimlo.ico", sizes=[(n, n) for n in sizes], append_images=[draw(n) for n in sizes[:-1]])
    print("icon written to", OUT)


if __name__ == "__main__":
    main()
