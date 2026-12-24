#!/usr/bin/env python3
"""Turns the PixelLab pictures tools/src/scope/fx_*.png into what lies on the glass of the scope and the radar (v0.26).

Every one of them was painted on black. Here the black becomes clear glass: how bright a pixel is decides how much of it is there. Cracks are cut
to the round of the lens (the first one keeps only its lower right, so that the second has somewhere to go), frost keeps its ferns and loses the
ring it was painted in, the ash is closed on itself so that it can drift past for ever, the embers lose two ruled lines.
Run from anywhere: python3 tools/make_scope_wear.py, then godot --import.
"""
import math
import os

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC, OUT = os.path.join(ROOT, "tools/src/scope"), os.path.join(ROOT, "assets/art/scope")
RES, LENS = 230, 104  # PeriscopeView.Res, and the radius of its lens


def keyed(name, floor, span, tint=None, by_max=False):
    """Black to clear. `floor` = the brightness that is still nothing, `span` = how much more is fully there."""
    im = Image.open(os.path.join(SRC, name + ".png")).convert("RGB")
    out = Image.new("RGBA", im.size)
    src, px = im.load(), out.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b = src[x, y]
            v = max(r, g, b) if by_max else r * 0.3 + g * 0.59 + b * 0.11
            a = max(0.0, min(1.0, (v - floor) / span))
            px[x, y] = (tint or (r, g, b)) + (int(a * 255),)
    return out


def masked(im, weight):
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            px[x, y] = (r, g, b, int(a * max(0.0, min(1.0, weight(x, y)))))
    return im


def lens(x, y, size=232):
    return (LENS * size / RES - math.hypot(x - size / 2, y - size / 2)) / 6


def main():
    pale = (214, 226, 208)
    light = masked(keyed("fx_crack_light", 60, 120, pale), lambda x, y: min(lens(x, y), (112 - math.hypot(x - 186, y - 176)) / 40))
    light.resize((RES, RES), Image.NEAREST).save(os.path.join(OUT, "fx_crack1.png"))
    heavy = masked(keyed("fx_crack_heavy", 70, 130, pale), lambda x, y: min(lens(x, y), (150 - math.hypot(x - 112, y - 112)) / 60 + (0.5 if math.hypot(x - 26, y - 28) < 60 else 0)))
    heavy.resize((RES, RES), Image.NEAREST).save(os.path.join(OUT, "fx_crack2.png"))

    keyed("fx_arc", 60, 110, by_max=True).resize((RES, RES), Image.NEAREST).save(os.path.join(OUT, "fx_arc.png"))
    embers = masked(keyed("fx_embers", 110, 90, by_max=True), lambda x, y: 0 if x in range(44, 56) or x in range(188, 200) else 1)
    embers.resize((RES, RES), Image.NEAREST).save(os.path.join(OUT, "fx_embers.png"))

    # frost: the ferns inside the painted ring, pushed out to the rim of our own lens
    frost = masked(keyed("fx_frost", 62, 110), lambda x, y: (84 - math.hypot(x - 116, y - 116)) / 3)
    grown = round(232 * LENS / 86)
    frost = frost.resize((grown, grown), Image.NEAREST)
    edge = (grown - RES) // 2
    frost.crop((edge, edge, edge + RES, edge + RES)).save(os.path.join(OUT, "fx_frost.png"))

    # ash: smoke is half there, flakes and embers wholly; the last 48 columns are folded over the first so that the strip closes
    closed(keyed("fx_ash", 34, 150)).save(os.path.join(OUT, "fx_ash.png"))
    # v0.29, the air of the deep layers: steam over the cistern, sparks off the furnaces, dust and glints in the choir
    closed(keyed("fx_steam", 26, 170)).save(os.path.join(OUT, "fx_steam.png"))
    closed(keyed("fx_sparks", 70, 110, by_max=True)).save(os.path.join(OUT, "fx_sparks.png"))
    closed(keyed("fx_motes", 80, 140, by_max=True)).save(os.path.join(OUT, "fx_motes.png"))


def closed(strip, fold=48):
    """A strip that can drift past for ever: its last columns are folded over its first."""
    wide = strip.width - fold
    out = strip.crop((0, 0, wide, strip.height))
    a, o = strip.load(), out.load()
    for x in range(fold):
        t = x / fold
        for y in range(strip.height):
            p, q = a[x, y], a[wide + x, y]
            o[x, y] = tuple(int(p[i] * t + q[i] * (1 - t)) for i in range(4))
    return out


main()
