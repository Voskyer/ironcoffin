"""v0.21 art for the inside of the Small Mercy. The wall sheet (cNN = seed 8103) came back cut across its blocks: every block is put together again here,
78 pixels high, so her ceilings are lower than ours. Wreckage and furniture are bNN (seed 8102); the four people and the goat are seeds 8201-8205.
Run from the repo root: python3 tools/make_mercy.py, then --import."""
from PIL import Image
from make_vault import INK, seat, unboxed

SRC, OUT = "tools/src/mercy/", "assets/art/mercy/"
MIDDLE = (38, 35, 32, 29)                       # where the front edge of a block stands, by column of the sheet
WALL, FRONT = 78, 31                            # height of a finished block; where the cap's front corner is
src = lambda n: Image.open(f"{SRC}{n}.png").convert("RGBA")


def centred(i):
    """One picture of the sheet, moved so that its front edge is in the middle; what was cut off at the side is carried on along the slope."""
    im, by = src(f"c{i:02d}"), 32 - MIDDLE[i % 4]
    out = Image.new("RGBA", im.size)
    out.paste(im, (by, 0))
    lost = range(by) if by > 0 else range(64 + by, 64)
    step = 8 if by > 0 else -8
    for x in (reversed(lost) if by > 0 else lost):
        for y in range(96):
            fall = 4                             # eight columns further in, a face hangs four pixels lower
            if y + fall < 96:
                out.putpixel((x, y), out.getpixel((x + step, y + fall)))
    return out


def bottom(im, row):
    ys = [y for y in range(96) if im.getpixel((32, y))[3] > 128]
    return max(y for y in ys if y < 80) if row == 0 else max(ys)


def block(i):
    row = i // 4
    im = centred(i)
    out = Image.new("RGBA", (64, WALL))
    if row in (0, 3):
        low = bottom(im, row)
        for x in range(64):
            for y in range(WALL):
                t = y + low - WALL + 1
                if 0 <= t < 96 and t > (low - WALL - 1) and im.getpixel((x, t))[3] > 128:
                    out.putpixel((x, y), im.getpixel((x, t)))
        return clean(out)
    base = block(0)
    if row == 1:                                 # the lower part of the block
        low = max(y for y in range(70) if im.getpixel((32, y))[3] > 128)
        for x in range(64):
            for y in range(WALL):
                t = y + low - WALL + 1
                if t >= 0 and im.getpixel((x, t))[3] > 128 and y > FRONT - abs(x - 32) // 2:
                    base.putpixel((x, y), im.getpixel((x, t)))
    else:                                        # the upper part
        top = min(y for y in range(20, 96) if im.getpixel((32, y))[3] > 128)
        for x in range(64):
            for y in range(WALL - 24):
                t = y + top
                if t < 96 and im.getpixel((x, t))[3] > 128 and y > FRONT - abs(x - 32) // 2:
                    base.putpixel((x, y), im.getpixel((x, t)))
    return clean(base)


def clean(im):
    """Nothing outside the outline of a block, and an ink line where the outline is."""
    for x in range(64):
        off = abs(x - 31.5)
        top, low = off / 2, WALL - 1 - off / 2
        for y in range(WALL):
            if y < top - 0.5 or y > low + 0.5:
                im.putpixel((x, y), (0, 0, 0, 0))
            elif y < top + 0.6 or y > low - 0.6 or x in (0, 63):
                im.putpixel((x, y), INK)
            elif im.getpixel((x, y))[3] < 128:
                im.putpixel((x, y), (75, 82, 53, 255) if y < FRONT - off / 2 else (60, 66, 44, 255))
    return im


def dull(im, by=0.82):
    px = im.load()
    for x in range(im.width):
        for y in range(im.height):
            r, g, b, a = px[x, y]
            grey = 0.3 * r + 0.59 * g + 0.11 * b
            px[x, y] = tuple(int((grey + (c - grey) * 0.85) * by) for c in (r, g, b)) + (a,)
    return im


walls = dict(plates=0, tins=1, hole=2, photos=3, pipes=4, tools=5, bedrolls=6, lift=7, ladder=8, fuses=9, belts=12, lamp=13, curtain=14)
for n, i in walls.items():
    dull(block(i)).save(f"{OUT}wall_{n}.png")

# the lift door with its leaves burned out: black, a last amber gleam on the floor of the cage, and a ragged red edge
gate = Image.open(OUT + "wall_lift.png")
for x in range(9, 55):
    off = abs(x - 31.5) / 2
    if x in (31, 32):
        continue
    for y in range(int(39 - off), int(69 - off)):
        edge = x in (9, 54) or y in (int(39 - off), int(39 - off) + 1)
        gate.putpixel((x, y), (165, 37, 34, 255) if edge and (x * 5 + y * 3) % 4 else (58, 29, 20, 255) if edge else (int(10 + max(0, y - 58 + off) * 5), int(10 + max(0, y - 58 + off) * 3), 11, 255))
gate.save(OUT + "wall_lift_open.png")

# a kerb for the near sides
plate = Image.open(OUT + "wall_plates.png")
kerb = Image.new("RGBA", (64, 44))
for x in range(64):
    off = abs(x - 31.5)
    for y in range(44):
        if off / 2 - 0.5 <= y <= 43 - off / 2 + 0.5:
            line = y < off / 2 + 0.6 or y > 43 - off / 2 - 0.6 or x in (0, 63) or abs(y - (31 - off / 2)) < 0.6
            kerb.putpixel((x, y), INK if line else plate.getpixel((x, y)) if y < 31 - off / 2 else plate.getpixel((x, min(WALL - 4, y + 20))))
kerb.save(OUT + "wall_low.png")

for n, i in dict(chest=1, kitbags=2, table=5, girders=6, pipes=7, engine=8, radio=9, helm=10, pen=11, locker=12, breech=13, fire=14, hammock=15).items():
    im = src(f"b{i:02d}")
    seat(unboxed(im) if n == "hammock" else im).save(f"{OUT}{n}.png")
for n in ("marrow", "hask", "wick", "renn", "goat"):
    src(n).save(f"{OUT}{n}.png")
