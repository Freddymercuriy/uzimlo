#!/usr/bin/env python3
"""Draws the UzImlo icon (original artwork): a blue rounded square with a white "U" and the red
wavy underline the editor draws under misspelled words. Everything is geometry (no font), drawn
separately for each size so that small sizes stay legible: thicker strokes and fewer waves at
16–24 px. Writes
  src/UzImlo.App/Assets/uzimlo.ico   16, 20, 24, 32, 40, 48, 64, 128, 256 px (window, taskbar, installer)
  src/UzImlo.App/Assets/uzimlo.png   256 px (About dialog, non-Windows window icon)
  installer/wizard-small-{55,110}.bmp  installer wizard corner image (100 % and 200 %)
Usage: python3 tools/icon/make_icon.py   (needs Pillow)
"""
import math
import pathlib
from PIL import Image, ImageChops, ImageDraw

ROOT = pathlib.Path(__file__).resolve().parents[2]
ASSETS = ROOT / "src" / "UzImlo.App" / "Assets"
INSTALLER = ROOT / "installer"
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
TOP, BOTTOM = (59, 111, 245), (29, 78, 216)   # background gradient
WAVE = (255, 122, 107)
SS = 8  # supersampling


def params(size):
    if size <= 24:
        return dict(stem=0.175, wave=0.095, amp=0.050, periods=1.5, u_top=0.17, u_width=0.50, wave_y=0.815)
    if size <= 48:
        return dict(stem=0.150, wave=0.070, amp=0.042, periods=2.0, u_top=0.17, u_width=0.47, wave_y=0.815)
    return dict(stem=0.135, wave=0.055, amp=0.036, periods=2.5, u_top=0.18, u_width=0.45, wave_y=0.81)


def draw(size):
    p = params(size)
    s = size * SS
    # background: vertical gradient clipped to a rounded square
    gradient = Image.new("RGB", (1, s))
    for y in range(s):
        t = y / (s - 1)
        gradient.putpixel((0, y), tuple(round(a + (b - a) * t) for a, b in zip(TOP, BOTTOM)))
    img = gradient.resize((s, s)).convert("RGBA")
    mask = Image.new("L", (s, s), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, s - 1, s - 1], radius=round(s * 0.225), fill=255)
    img.putalpha(mask)

    # the letter U: two stems joined by a half ring
    u = Image.new("L", (s, s), 0)
    d = ImageDraw.Draw(u)
    stem, width, top = s * p["stem"], s * p["u_width"], s * p["u_top"]
    left, right = (s - width) / 2, (s + width) / 2
    outer = width / 2
    cy = s * 0.665 - outer  # centre of the bowl: its bottom sits at 66.5 % of the height
    d.rectangle([left, top, left + stem, cy], fill=255)
    d.rectangle([right - stem, top, right, cy], fill=255)
    d.pieslice([left, cy - outer, right, cy + outer], 0, 180, fill=255)
    inner = outer - stem
    d.pieslice([left + stem, cy - inner, right - stem, cy + inner], 0, 180, fill=0)
    d.rectangle([left + stem, top, right - stem, cy], fill=0)
    img.paste((255, 255, 255, 255), (0, 0), ImageChops.multiply(u, mask))

    # the wavy underline, round caps
    d = ImageDraw.Draw(img)
    x0, x1, y0, amp = s * 0.23, s * 0.77, s * p["wave_y"], s * p["amp"]
    stroke = s * p["wave"]
    n = 160
    points = [(x0 + (x1 - x0) * i / n, y0 - amp * math.sin(2 * math.pi * p["periods"] * i / n)) for i in range(n + 1)]
    d.line(points, fill=WAVE + (255,), width=round(stroke), joint="curve")
    for x, y in (points[0], points[-1]):
        d.ellipse([x - stroke / 2, y - stroke / 2, x + stroke / 2, y + stroke / 2], fill=WAVE + (255,))
    return img.resize((size, size), Image.LANCZOS)


def main():
    ASSETS.mkdir(parents=True, exist_ok=True)
    images = {n: draw(n) for n in SIZES}
    images[256].save(ASSETS / "uzimlo.png", optimize=True)
    images[256].save(ASSETS / "uzimlo.ico", sizes=[(n, n) for n in SIZES], append_images=[images[n] for n in SIZES[:-1]])
    for n in (55, 110):
        canvas = Image.new("RGB", (n, n), (255, 255, 255))
        icon = draw(round(n * 0.82))
        offset = (n - icon.width) // 2
        canvas.paste(icon, (offset, offset), icon)
        canvas.save(INSTALLER / f"wizard-small-{n}.bmp")
    print("icon written:", ", ".join(str(n) for n in SIZES), "px")


if __name__ == "__main__":
    main()
