"""v0.19 art for the eight rooms behind the sealed doors. Cuts the machines out of the PixelLab sheets kept in tools/src/rooms/
(tray_N = seed 6101, cube_N = seed 6102, hN = the four 128x160 machines, seed 6103), recolours a few so that no two neighbours match,
and paints the open door and the mess carpet from art already owned. Run from the repo root: python3 tools/make_rooms.py, then --import."""
import colorsys
from statistics import median
from PIL import Image, ImageOps

SRC, ART = "tools/src/rooms/", "assets/art/"
INK = (10, 10, 11, 255)
trays = [Image.open(f"{SRC}tray_{i}.png").convert("RGBA") for i in range(16)]
cubes = [Image.open(f"{SRC}cube_{i}.png").convert("RGBA") for i in range(16)]
save = lambda im, n: im.save(f"{ART}{n}.png")
lum = lambda p: 0.3 * p[0] + 0.59 * p[1] + 0.11 * p[2]

# ---------- trays: the tool drew each machine in a tray with two low back walls. The empty tray is what most sheets agree on ----------
empty = {}
for y in range(64):
    for x in range(64):
        px = [t.getpixel((x, y)) for t in trays]
        solid = [p for p in px if p[3] > 128]
        if len(solid) >= 9:
            empty[x, y] = tuple(int(median(p[k] for p in solid)) for k in range(3))


def tray(i):
    im = trays[i].copy()
    left = next(y for y in range(63, 0, -1) if im.getpixel((1, y))[3] > 128)      # where the plate's own corner ends
    plate = left - 5                                                             # the back edges of the plate rise from here
    wall = set()
    for x in range(64):
        edge = plate - (x if x < 32 else 63 - x) // 2                            # back edge of the diamond in this column
        for y in range(0, max(0, edge)):
            p = im.getpixel((x, y))
            if p[3] < 128:
                continue
            e = empty.get((x, y))
            ink = lum(p) < 13 and e and lum(e) > 19                              # the machine's own outline
            if e and not ink and sum(abs(p[k] - e[k]) for k in range(3)) < 40:
                wall.add((x, y))
    # only what can be reached from the empty air above is wall: the same grey inside a machine belongs to it
    reached, todo = set(), [(x, 0) for x in range(64)] + [(0, y) for y in range(plate)] + [(63, y) for y in range(plate)]
    while todo:
        c = todo.pop()
        if c in reached or not (0 <= c[0] < 64 and 0 <= c[1] < 64) or (im.getpixel(c)[3] > 128 and c not in wall):
            continue
        reached.add(c)
        todo += [(c[0] + 1, c[1]), (c[0] - 1, c[1]), (c[0], c[1] + 1), (c[0], c[1] - 1)]
    wall &= reached
    # and nothing that sits between two parts of the machine a pixel or two apart
    solid = lambda x, y: 0 <= x < 64 and 0 <= y < 64 and im.getpixel((x, y))[3] > 128 and (x, y) not in wall
    for _ in range(3):
        wall -= {(x, y) for x, y in wall if (solid(x - 1, y) or solid(x - 2, y)) and (solid(x + 1, y) or solid(x + 2, y)) or solid(x, y - 1) and (solid(x, y + 1) or solid(x, y + 2))}
    # whiskers: a line of rim or shadow a pixel or two high that sticks out where the wall was
    for _ in range(3):
        thin = set()
        for x in range(64):
            edge = plate - (x if x < 32 else 63 - x) // 2
            for y in range(max(0, edge - 17), max(0, edge)):
                if not solid(x, y):
                    continue
                run = 1 + next(k for k in range(9) if not solid(x, y - k - 1)) + next((k for k in range(9) if not solid(x, y + k + 1)), 9) if solid(x, y - 8) is False else 9
                side = min(next((k for k in range(9) if not solid(x + d * (k + 1), y)), 9) for d in (-1, 1))
                if run < 4 and side < 6 or side == 0 and not solid(x, y - 1) and run < 6:
                    thin.add((x, y))
        wall |= thin
    # what is left of the wall in crumbs goes too: anything not joined to the machine or the plate
    keep = {(x, y) for x in range(64) for y in range(64) if im.getpixel((x, y))[3] > 128} - wall
    seen, best = set(), set()
    for start in keep:
        if start in seen:
            continue
        group, todo = set(), [start]
        while todo:
            c = todo.pop()
            if c in group or c not in keep:
                continue
            group.add(c)
            todo += [(c[0] + dx, c[1] + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]
        seen |= group
        best = max(best, group, key=len)
    out = Image.new("RGBA", (64, 64))
    for c in best:
        out.putpixel(c, im.getpixel(c))
    return seat(out)


# ---------- cubes: the machine stands on a tall block. Keep the top plate, a lip of three pixels, and drop the block ----------
def cube(i, lip=3):
    im = cubes[i]
    corner = max(next(y for y in range(64) if im.getpixel((x, y))[3] > 128) for x in (0, 63))
    out = Image.new("RGBA", (64, 64))
    for x in range(64):
        front = corner + (x if x < 32 else 63 - x) // 2 + lip
        for y in range(min(64, front + 1)):
            p = im.getpixel((x, y))
            if p[3] > 128:
                out.putpixel((x, y), INK if y == front else p)
    return seat(out)


def seat(im):
    """Cut the picture so that its lowest pixel is the front corner of the cell it stands on."""
    x0, y0, x1, y1 = im.getbbox()
    return im.crop((0, y0, 64, y1))


def afloat(i):
    """Something standing in black water: the object alone, without the tank it was drawn in."""
    im, out = cubes[i], Image.new("RGBA", (64, 64))
    for x in range(8, 56):
        for y in range(4, 46):
            p = im.getpixel((x, y))
            inside = abs(x - 31.5) / 26 + abs(y - 24) / 21 < 1
            if inside and p[3] > 128 and lum(p) > 20:
                out.putpixel((x, y), p)
    solid = [(x, y) for x in range(64) for y in range(64) if out.getpixel((x, y))[3]]
    for x, y in solid:                                                           # the ink line again
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if 0 <= x + dx < 64 and 0 <= y + dy < 64 and not out.getpixel((x + dx, y + dy))[3]:
                out.putpixel((x + dx, y + dy), INK)
    full = Image.new("RGBA", (64, 56))
    full.alpha_composite(out.crop((0, 0, 64, 52)), (0, 2))
    return full


def tint(im, hue, sat, low=0.12, value=1.0):
    out = im.copy()
    for x in range(im.width):
        for y in range(im.height):
            r, g, b, a = im.getpixel((x, y))
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a and v > low:
                out.putpixel((x, y), tuple(int(c * 255) for c in colorsys.hsv_to_rgb(hue, sat, min(1, v * value))) + (a,))
    return out


def taller(im, column, rows, by):
    """Stretch a piston rod: repeat the given rows upwards."""
    out = Image.new("RGBA", (64, im.height + by))
    out.alpha_composite(im, (0, by))
    strip = im.crop((0, rows[0], 64, rows[1]))
    mask = strip.crop((column[0], 0, column[1], strip.height))
    for y in range(by - mask.height, -mask.height, -mask.height):
        out.alpha_composite(mask, (column[0], y)) if y >= 0 else out.alpha_composite(mask.crop((0, -y, mask.width, mask.height)), (column[0], 0))
    return out


for n, i in dict(firecontrol=0, plot=1, trainer=2, lung=3, decon=4, gas=5, cage=6, chainwinch=7, shells=8, coat=9, stove=10, piano=11, drinks=12, floodpump=13, diver=14, weldcart=15).items():
    save(tray(i), f"props/room_{n}")
for n, i in dict(relay=0, director=1, pod=2, stretcher=3, crates=4, boots=5, kit=7, laid=8, chair=9, gear=13, winch=14, nameplates=15).items():
    save(cube(i), f"props/room_{n}")
cabinet = Image.open(ART + "props/room_drinks.png")                              # one door was cut into with the wall: plain steel again
for y in range(6, 34):
    row = [x for x in range(8, 40) if cabinet.getpixel((x, y))[3]]
    for x in range(min(row, default=0), max(row, default=0)):
        if not cabinet.getpixel((x, y))[3] and x < 26:
            cabinet.putpixel((x, y), (36, 40, 42, 255) if x % 5 else INK)
save(cabinet, "props/room_drinks")
save(afloat(10), "props/room_engine")
save(afloat(11), "props/room_barrels")

# ---------- who or what was living in the shell lift (v0.20): nest seed 7003, hound 7005, the two people edited from approved sprites, 7011 and 7012 ----------
for n in ("pell", "strand", "nest", "hound"):
    im = Image.open(f"{SRC}{n}.png").convert("RGBA")
    if n == "strand":                                                            # she came back too clean for life in a lift shaft
        im.putdata([(int(r * 0.74), int(g * 0.68), int(b * 0.58), a) if r + g + b > 330 else (r, g, b, a) for r, g, b, a in im.get_flattened_data()])
    save(im, f"props/room_{n}")

save(ImageOps.mirror(Image.open(ART + "props/room_laid.png")), "props/room_laid_b")
save(ImageOps.mirror(Image.open(ART + "props/room_chair.png")), "props/room_chair_b")
save(ImageOps.mirror(Image.open(ART + "props/room_gear.png")), "props/room_gear_b")
save(tint(Image.open(ART + "props/room_chair.png"), 0.22, 0.26), "props/room_chair_c")
save(tint(Image.open(ART + "props/room_laid.png"), 0.09, 0.22, value=0.9), "props/room_laid_c")
rod = cube(12)
save(taller(rod, (24, 41), (0, 6), 40), "props/room_piston")
save(taller(tint(rod, 0.08, 0.35), (24, 41), (0, 6), 26), "props/room_piston_b")

# ---------- the big ones, two cells square ----------
for n, i in dict(hip=0, computer=1, shaft=2, yarddoor=3).items():
    save(Image.open(f"{SRC}h{i}.png").convert("RGBA"), f"props/room_{n}")
save(ImageOps.mirror(tint(Image.open(f"{SRC}h0.png").convert("RGBA"), 0.07, 0.16, value=0.94)), "props/room_hip_b")

# ---------- a sealed door that has been opened: the leaf is gone and it is dark behind ----------
door = Image.open(ART + "tank_wall/bulkhead_door.png").convert("RGBA")
for side in (0, 1):
    for u in range(8, 24):
        for v in range(14, 62):
            if v < 18 and (u < 8 + 18 - v or u > 23 - 18 + v):
                continue
            x, y = (u, 16 + u // 2 + v) if side == 0 else (32 + u, 31 - u // 2 + v)
            if not 0 <= y < 96 or not door.getpixel((x, y))[3]:
                continue
            rim = u in (8, 23) or v in (14, 61)
            glow = v > 50 and not rim
            door.putpixel((x, y), (107, 68, 20, 255) if rim else (24 + (v - 50) * 2, 20 + (v - 50), 14, 255) if glow else INK)
save(door, "tank_wall/door_open")

# ---------- the officers' carpet ----------
plain = Image.open(ART + "tank_floor/plain.png").convert("RGBA")
carpet = plain.copy()
for x in range(64):
    for y in range(64):
        if not plain.getpixel((x, y))[3]:
            continue
        a, b = x + 2 * (y - 32), x - 2 * (y - 32)                                # the two grid directions
        edge = min(a % 64, 63 - a % 64, b % 64, 63 - b % 64)
        c = (58, 13, 14) if (a // 8 + b // 8) % 2 else (74, 18, 20)
        if (a // 4) % 8 == 0 and (b // 4) % 8 == 0:
            c = (90, 74, 44)
        worn = (x * 7 + y * 13) % 37 == 0
        carpet.putpixel((x, y), (36, 24, 22, 255) if worn else c + (255,))
save(carpet, "tank_floor/carpet")
print("rooms: art written")
