#!/usr/bin/env python3
"""The cargo lift on Deck 3 (v0.24), cut from the sheet in tools/src/lift/ (PixelLab tiles_pro, seed 9901): as it stands broken, as it stands
running, the same frame with the plate gone and the shaft open under it, and the plate alone. The shaft's inner walls are taken from the block's own
outer faces and fade to black. scripts/Phase2/TankOuting.cs holds the outline of the hole. Run from the repo root, then --import."""
from PIL import Image, ImageDraw

SRC, OUT = "tools/src/lift/", "assets/art/props/"
W, H = 128, 100                                        # the kerb is 25 px high; everything below it is cut away
HOLE = [(15, 42), (62, 17), (100, 37), (100, 48), (64, 68)]
INK = (10, 10, 11, 255)


def kerb(n):
    """The top of a block and the first ledge under it, with an ink line where it was cut off and where the sheet cut the winch off."""
    im = Image.open(f"{SRC}lift{n}.png").convert("RGBA")
    im.putalpha(im.getchannel("A").point(lambda a: 255 if a > 127 else 0))
    out = Image.new("RGBA", (W, H))
    for x in range(W):
        end = min(H, 68 + round((x if x < 64 else 127 - x) / 2))
        for y in range(end):
            out.putpixel((x, y), im.getpixel((x, y)))
        for y in (end - 2, end - 1):
            if out.getpixel((x, y))[3]:
                out.putpixel((x, y), INK)
        top = next((y for y in range(H) if out.getpixel((x, y))[3]), None)
        if top is not None:
            out.putpixel((x, top), INK)
    return out


def shade(p, k):
    f = max(0.05, 0.8 - k / 42)
    return tuple(int(c * f) for c in p[:3]) + (255,)


def main():
    whole, src = kerb(0), Image.open(f"{SRC}lift0.png").convert("RGBA")
    whole.save(OUT + "cargo_lift.png")
    kerb(1).save(OUT + "cargo_lift_broken.png")
    mask = Image.new("1", (W, H))
    ImageDraw.Draw(mask).polygon(HOLE, fill=1)
    hole, plate = whole.copy(), Image.new("RGBA", (W, H))
    for x in range(W):
        for y in range(H):
            if not mask.getpixel((x, y)):
                continue
            plate.putpixel((x, y), whole.getpixel((x, y)))
            if x >= 62:                                 # the wall under the upper right edge
                u, k = x - 58, y - (17 + (x - 62) * 20 / 38)
                p = src.getpixel((u, min(159, int(72 + u / 2 + max(0, k)))))
            else:
                u, k = x - 13, y - (42 - (x - 15) * 25 / 47)
                p = src.getpixel((64 + u, min(159, int(104 - u / 2 + max(0, k)))))
            hole.putpixel((x, y), INK if k < 1.5 else shade(p, k))
    hole.save(OUT + "cargo_lift_hole.png")
    plate.save(OUT + "cargo_lift_plate.png")


main()
