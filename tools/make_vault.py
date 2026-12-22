"""v0.21 art for the ammunition vault (1-C), full-size furniture for the second bunk room (2-A) and the door barred from inside (3-C).
Cut from the PixelLab sheets kept in tools/src/vault/ (aNN = seed 8101, 64x96; bNN = seed 8102, 64x64).
Run from the repo root: python3 tools/make_vault.py, then --import."""
from PIL import Image

SRC, ART = "tools/src/vault/", "assets/art/"
INK = (10, 10, 11, 255)


def lum(p):
    return 0.3 * p[0] + 0.59 * p[1] + 0.11 * p[2]


def unboxed(im, passes=3):
    """The tool drew some things inside a wire box one pixel thick. Rub out dark lines that have nothing beside them."""
    out = im.copy()
    w, h = im.size
    for _ in range(passes):
        solid = lambda x, y: 0 <= x < w and 0 <= y < h and out.getpixel((x, y))[3] > 60
        gone = []
        for x in range(w):
            for y in range(h):
                p = out.getpixel((x, y))
                if p[3] <= 60 or lum(p) > 40:
                    continue
                # part of any solid 2x2 block of pixels = part of the thing itself
                if not any(all(solid(x + a + i, y + b + j) for i in (0, 1) for j in (0, 1)) for a in (-1, 0) for b in (-1, 0)):
                    gone.append((x, y))
        for c in gone:
            out.putpixel(c, (0, 0, 0, 0))
    return largest(out)


def largest(im):
    """Keep the biggest joined piece only: crumbs of the wire box go."""
    keep = {(x, y) for x in range(im.width) for y in range(im.height) if im.getpixel((x, y))[3] > 60}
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
    out = Image.new("RGBA", im.size)
    for c in best:
        out.putpixel(c, im.getpixel(c))
    return out


def seat(im, dull=0.88):
    """Cut so that the lowest pixel is the front corner of the cell, and take the shine off the brass."""
    im = im.convert("RGBA")
    px = im.load()
    for x in range(im.width):
        for y in range(im.height):
            r, g, b, a = px[x, y]
            grey = lum((r, g, b))
            px[x, y] = tuple(int((grey + (c - grey) * 0.82) * dull) for c in (r, g, b)) + (a,)
    x0, y0, x1, y1 = im.getbbox()
    return im.crop((0, y0, 64, y1))


def main():
    tall = dict(shellrack=6, greatshell=7, charges=8, fuzes=9, junction=11, shellcrates=12, shellcage=13, lockers=0, wardrobe=1, kitshelf=2, washstand=4)
    wired = {6, 7, 8}
    for n, i in tall.items():
        im = Image.open(f"{SRC}a{i:02d}.png").convert("RGBA")
        seat(unboxed(im) if i in wired else im).save(f"{ART}props/room_{n}.png")
    for n, i in dict(bench=0, footlocker=1, shellbox=4).items():
        seat(Image.open(f"{SRC}b{i:02d}.png")).save(f"{ART}props/room_{n}.png")

    # ---------- a door welded and barred on its far side: no lock here, a bead round the leaf, a painted-over plate, marks where it was tried ----------
    door = Image.open(ART + "tank_wall/bulkhead_door.png").convert("RGBA")
    at = lambda side, u, v: (u, 16 + u // 2 + v) if side == 0 else (32 + u, 31 - u // 2 + v)
    for side in (0, 1):
        for u in range(6, 26):
            for v in range(12, 64):
                rim = (u in (6, 25) or v in (12, 63))
                x, y = at(side, u, v)
                if rim and 0 <= y < 96 and door.getpixel((x, y))[3]:
                    door.putpixel((x, y), [(133, 138, 132, 255), (75, 81, 82, 255), (94, 47, 28, 255)][(u * 3 + v * 2) % 3])
                    if y + 1 < 96 and door.getpixel((x, y + 1))[3]:
                        door.putpixel((x, y + 1), INK)
        for u in range(9, 23):
            for v in range(20, 26):
                x, y = at(side, u, v)
                door.putpixel((x, y), INK if u in (9, 22) or v in (20, 25) else (75, 82, 53, 255) if u < 19 or v < 23 else (138, 116, 67, 255))
        for k, (u, v) in enumerate(((11, 44), (13, 45), (15, 43), (17, 46))):
            for d in range(9 - k % 2 * 3):
                x, y = at(side, u + d // 4, v + d)
                door.putpixel((x, y), (169, 172, 160, 255) if d % 4 else (102, 108, 106, 255))
    door.save(ART + "tank_wall/door_barred.png")


if __name__ == "__main__":
    main()
