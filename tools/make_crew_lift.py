"""v0.25 art: the crew lift (one cage per deck, with its doorways cut open, and the car that runs in it), the door of the cargo lock (3-D) and
what stands in that room. Cut from PixelLab sheets already owned: tools/src/crewlift/ (tN = seed 10001, 128x160) and tools/src/vault/.
Run from the repo root: python3 tools/make_crew_lift.py, then --import."""
from PIL import Image

from make_vault import ART, INK, lum, seat, unboxed

SRC = "tools/src/crewlift/"
DOORS = ((40, 105, 23, 48), (92, 105, 80, 105))  # a pixel inside the left and the right doorway, and its first and last column


def doorway(im, sx, sy, lo, hi):
    """Every black pixel joined to the one given, between the two jambs: the empty doorway."""
    seen, todo = set(), [(sx, sy)]
    while todo:
        x, y = todo.pop()
        if (x, y) in seen or not (lo <= x <= hi and 50 <= y < im.height) or lum(im.getpixel((x, y))) > 11:
            continue
        seen.add((x, y))
        todo += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    # only full columns: the dark joints of the frame are part of the frame
    cols = {}
    for x, y in seen:
        cols.setdefault(x, []).append(y)
    tall = max(max(c) - min(c) for c in cols.values())
    return {(x, y) for x, c in cols.items() if max(c) - min(c) > tall * 0.8 for y in range(min(c), max(c) + 1)}


def cages():
    for deck in range(3):
        im = Image.open(f"{SRC}t{deck}.png").convert("RGBA")
        for i, start in enumerate(DOORS):
            hole = doorway(im, *start)
            for c in hole:
                im.putpixel(c, (0, 0, 0, 0))
            xs = sorted({x for x, _ in hole})
            edge = [(x, min(y for a, y in hole if a == x), max(y for a, y in hole if a == x)) for x in (xs[0], xs[-1])]
            print(f"deck {deck + 1} {'left ' if i == 0 else 'right'} doorway: {edge}")
        im.save(f"{ART}props/crew_lift_{deck + 1}.png")


def car():
    """The floor pan and the two far walls. The roof frame and the near posts would stand in front of whoever rides in it."""
    im = Image.open(SRC + "t3.png").convert("RGBA")
    out = Image.new("RGBA", im.size)
    for x in range(im.width):
        top = 66 + abs(x - 64) * 0.5  # upper edge of the far walls
        for y in range(im.height):
            if y >= top and 8 <= x < 120:
                out.putpixel((x, y), im.getpixel((x, y)))
    out.save(ART + "props/crew_lift_car.png")


def door():
    """A yard door with a stowage lock on it: two flat bars across each leaf and a lead-sealed box in the middle."""
    im = Image.open(ART + "tank_wall/bulkhead_door.png").convert("RGBA")
    for side in (0, 1):
        at = (lambda u, v: (u, 16 + u // 2 + v)) if side == 0 else (lambda u, v: (32 + u, 31 - u // 2 + v))
        for v0 in (24, 46):
            for u in range(3, 29):
                for v in range(6):
                    edge = v in (0, 5) or u in (3, 28)
                    stripe = (u + v) // 4 % 2 == 0
                    im.putpixel(at(u, v0 + v), INK if edge else (168, 106, 28, 255) if stripe else (54, 59, 61, 255))
        for u in range(11, 21):
            for v in range(32, 45):
                edge = u in (11, 20) or v in (32, 44)
                im.putpixel(at(u, v), INK if edge else (102, 108, 106, 255) if v == 33 else (75, 81, 82, 255))
        for u, v in ((15, 37), (16, 37), (15, 38), (16, 38), (15, 39), (16, 40)):
            im.putpixel(at(u, v), INK)
        for u, v in ((14, 41), (15, 42), (16, 42), (17, 41)):
            im.putpixel(at(u, v), (217, 149, 46, 255))
    im.save(ART + "tank_wall/door_locked.png")


def scale(im):
    """The hanging scale came without a foot: run its bracket down to the deck, and rub out what is left of the wire box."""
    out = Image.new("RGBA", (64, 96))
    for x in range(64):
        for y in range(im.height):
            if x in (31, 32) and lum(im.getpixel((x, y))) < 40:  # the near edge of the box
                if y < 38:
                    out.putpixel((x, y), im.getpixel((x + 2, y)))
                continue
            out.putpixel((x, y), im.getpixel((x, y)))
    post = [x for x in range(20) if out.getpixel((x, 60))[3] > 60]
    for x in post:
        for y in range(60, 82 + (x - post[0]) // 2):
            out.putpixel((x, y), out.getpixel((x, 40 + (y - 60) % 18)))
    lo = post[0] - 3
    for x in range(max(0, lo), post[-1] + 5):  # the shoe it is bolted down with
        y = 80 + (x - lo) // 2
        for v in range(4):
            out.putpixel((x, y + v), INK if v in (0, 3) else (54, 59, 61, 255))
    return out


def room():
    for name, n, wired in (("bootrack", 3, False), ("hookscale", 14, True), ("heater", 15, False)):
        im = Image.open(f"tools/src/vault/a{n:02d}.png").convert("RGBA")
        im = seat(unboxed(im) if wired else im)
        (scale(im) if name == "hookscale" else im).save(f"{ART}props/room_{name}.png")


if __name__ == "__main__":
    cages()
    car()
    door()
    room()
