#!/usr/bin/env python3
"""Fits the PixelLab landscapes and silhouettes in tools/src/scope/ to the periscope.

Each kind of ground becomes one strip that runs right round the horizon (2160 px, 6 px to a degree) by fading three pictures into each other.
The height of the skyline every 3 degrees goes to data/scope/skylines.json, and the radar draws its ground clutter from that, so the ridge on the
radar is the ridge in the glass. Silhouettes are drained of colour and darkened; only lamps and fire keep theirs.
Run from anywhere: python3 tools/make_scope.py, then godot --import.
"""
import json
import os

from PIL import Image, ImageEnhance

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC, OUT = os.path.join(ROOT, "tools/src/scope"), os.path.join(ROOT, "assets/art/scope")
W, H, WIDE, FADE, STEP = 768, 230, 2160, 48, 18

# ground -> three (picture, mirrored, first row kept)
STRIPS = {
    "ash_plain": [("ash", 0, 40), ("ash2", 0, 20), ("ash3", 0, 20)],
    "graveyard": [("grave", 0, 30), ("grave2", 0, 30), ("grave3", 0, 10)],
    "salt_flats": [("salt", 0, 20), ("salt2", 0, 40), ("salt", 1, 20)],
    "ruined_city": [("city", 0, 10), ("city2", 0, 10), ("city", 1, 10)],
    "canyon": [("canyon", 0, 10), ("canyon2", 0, 20), ("canyon", 1, 10)],
    "slag_field": [("slag", 0, 20), ("slag2", 0, 60), ("slag", 1, 20)],
    "frozen_sea": [("sea2", 0, 30), ("salt2", 0, 40), ("sea2", 1, 30)],
    "dead_ground": [("dead", 0, 30), ("dead2", 0, 40), ("dead", 1, 30)],
    "pylon_forest": [("pylon", 0, 20), ("pylon2", 0, 20), ("pylon", 1, 20)],
}


def lum(p):
    return p[0] * 0.3 + p[1] * 0.59 + p[2] * 0.11


def fit(name, flip, top):
    im = Image.open(os.path.join(SRC, name + ".png")).convert("RGB").crop((0, top, W, top + H))
    im = im.transpose(Image.FLIP_LEFT_RIGHT) if flip else im
    return ImageEnhance.Brightness(ImageEnhance.Color(im).enhance(0.8)).enhance(0.86)


def strip(parts):
    ramp = Image.new("L", (W, H), 255)
    for x in range(FADE):
        ramp.paste(int(255 * (x + 1) / (FADE + 1)), (x, 0, x + 1, H))
    wide = Image.new("RGB", (WIDE + FADE, H))
    for i, part in enumerate(parts):
        wide.paste(fit(*part), (i * (W - FADE), 0), ramp if i else None)
    # the last picture runs over the end: fade that piece into the start so the horizon closes
    tail = wide.crop((WIDE, 0, WIDE + FADE, H))
    back = Image.new("L", (FADE, H))
    for x in range(FADE):
        back.paste(255 - int(255 * (x + 1) / (FADE + 1)), (x, 0, x + 1, H))
    wide.paste(tail, (0, 0), back)
    return wide.crop((0, 0, WIDE, H))


def skyline(im):
    """0 = open sky to the horizon, 1 = the whole view is blocked."""
    small = im.resize((WIDE // STEP, H), Image.BOX)
    px = small.load()
    out = []
    for x in range(small.width):
        near = sorted(lum(px[(x + d) % small.width, y]) for d in range(-9, 10) for y in range(0, 60, 3))
        sky = near[len(near) * 3 // 4]
        y = 0
        while y < 160 and lum(px[x, y]) > sky * 0.6:
            y += 1
        out.append(round((160 - y) / 160, 2))
    return out


def largest(im):
    """Only the biggest piece: the generator likes to add scraps in the corners."""
    alpha, seen, best = im.getchannel("A").load(), set(), []
    for start in ((x, y) for x in range(im.width) for y in range(im.height)):
        if start in seen or alpha[start] < 128:
            continue
        piece, todo = [], [start]
        seen.add(start)
        while todo:
            x, y = todo.pop()
            piece.append((x, y))
            for q in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= q[0] < im.width and 0 <= q[1] < im.height and q not in seen and alpha[q] >= 128:
                    seen.add(q)
                    todo.append(q)
        best = max(best, piece, key=len)
    out = Image.new("RGBA", im.size)
    for q in best:
        out.putpixel(q, im.getpixel(q))
    return out


def silhouette(name):
    im = Image.open(os.path.join(SRC, name + ".png")).convert("RGBA")
    if name in ("s_city", "s_crosses"):
        im = im.crop((0, 0, im.width, 84))
    if name in ("s_lander", "s_crane"):
        im = largest(im)
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a < 128:
                px[x, y] = (0, 0, 0, 0)
                continue
            l = lum((r, g, b))
            lamp = max(r, g, b) > 215 and max(r, g, b) - min(r, g, b) > 110 and name in ("s_mass", "s_ladders", "s_siege2", "s_tower", "s_titan", "s_stilt", "s_hunter")
            if name == "s_guns" and r > 190 and g < 200 and b < 130:  # the muzzle flashes: these guns are long dead
                px[x, y] = (0, 0, 0, 0)
            elif name == "s_guns" and r > g + 60 and y < 26:
                px[x, y] = (0, 0, 0, 0)
            elif not lamp:
                k = 0.30 if name in ("s_enemy", "s_swarm") else 0.62 if name == "s_face" else 0.42
                px[x, y] = tuple(int((c * 0.45 + l * 0.55) * k + add) for c, add in zip((r, g, b), (6, 9, 5))) + (255,)
    return im.crop(im.getbbox())


def main():
    os.makedirs(OUT, exist_ok=True)
    lines = {}
    for ground, parts in STRIPS.items():
        im = strip(parts)
        lines[ground] = skyline(im)
        im.quantize(96, dither=0).save(os.path.join(OUT, ground + ".png"))
    for f in sorted(os.listdir(SRC)):
        if f.startswith("s_") and f.endswith(".png"):
            silhouette(f[:-4]).save(os.path.join(OUT, f))
    with open(os.path.join(ROOT, "data/scope/skylines.json"), "w") as out:
        out.write('{\n  "_readme": "Written by tools/make_scope.py. How high the ground stands in the glass every 3 degrees, 0 to 1; the radar draws its clutter from it.",\n  "skylines": {\n')
        out.write(",\n".join(f'    "{k}": {json.dumps(v)}' for k, v in lines.items()))
        out.write("\n  }\n}\n")


main()
