"""v0.14 beds (no PixelLab): every 1x2 bunk drawn over one true 2:1 frame, so the pillow is square on at the head end, the blanket lies along
the bed and hangs evenly to the rail, and all nine match their sleepers. Also the double bunks and the sleep sheets.
Run from the repo root, python3 tools/make_bunks.py
Reads only tools/src/ (bed_frame.png = the old painted frame, sleep_<id>.png = the painted sleepers), so it is safe to run again."""
import math
from PIL import Image

ART, SRC = "assets/art/", "tools/src/"
INK, S0, S1, S2, S3, S4, S5, S6 = ("0a0a0b", "16181a", "24282a", "363b3d", "4b5152", "666c6a", "858a84", "a9aca0")
BONE, RUST, LIT = "cdbf9c", "5e2f1c", "bfc1b4"
rgb = lambda h, a=255: tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (a,)
save = lambda im, n: im.save(f"{ART}{n}.png")

# blanket shades dark to light, and what makes each one its owner's: a stripe, a patch, a band
PEOPLE = {
    "hale": (("2e2718", "544526", "6f5e34", "857344"), "band"), "okafor": (("16281e", "2b4a37", "3f6c50", "55866a"), "plain"),
    "brandt": (("2c1113", "4f2022", "6d2f2f", "883f3c"), "patch"), "reyes": (("1a2738", "2e4560", "42638a", "5a7ca4"), "stripes"),
    "tanaka": (("3b3833", "66615a", "8a8378", "a59d90"), "plain2"), "volkova": (("231a2c", "44334f", "644c72", "7d638c"), "quilt"),
    "pereira": (("3e3829", "6b624a", "938769", "afa283"), "stripes2"), "novak": (("331c10", "5b331a", "804b28", "9c6237"), "patch2"),
    "kessler": (("14181b", "262d31", "3b444a", "505b62"), "band2"),
}

# the second bunk room (2-A): yard issue, faded, nobody's. Singles are one letter, doubles are (lower, upper, ladder)
YARD = {
    "a": (("1f262c", "36424c", "4c5c68", "657682"), "band"), "b": (("23261a", "3d4230", "565c44", "6e7558"), "quilt"), "c": (("2b1d16", "4b3428", "694a39", "82604c"), "stripes"),
    "d": (("2c2a26", "4c4943", "6a665d", "858074"), "patch"), "e": (("1c2524", "30403e", "465a57", "5e7470"), "stripes2"), "f": (("2a1616", "472828", "613a38", "7a4e4a"), "plain"),
    "g": (("20222b", "383c4a", "4f5566", "687080"), "patch2"), "h": (("302a1c", "524a33", "716748", "8c815f"), "band2"), "i": (("16191b", "2a2f32", "3f464a", "555d61"), "quilt"),
    "j": (("26202a", "433a49", "5d5264", "766a7c"), "stripes"), "k": (("1b271d", "304432", "465f48", "5f7a60"), "patch"), "l": (("33241a", "573f2e", "775a43", "92735a"), "plain"),
}
YARD_SINGLES, YARD_DOUBLES = "abcdefghij", ("ak", "lg", "ci", "eh", "jd")

# the mattress top on the 128x84 canvas: P(u, v), u from the foot (0) to the head (1), v from the far rail (0) to the near one (1). Both edges run 2:1
FOOT, ALONG, ACROSS = (37.0, 49.0), (56.0, -28.0), (28.0, 14.0)
HANG = 7


def at(u, v, up=0.0):
    return FOOT[0] + u * ALONG[0] + v * ACROSS[0], FOOT[1] + u * ALONG[1] + v * ACROSS[1] - up


def dot(im, x, y, c):
    x, y = int(math.floor(x)), int(math.floor(y))
    if 0 <= x < im.width and 0 <= y < im.height:
        im.putpixel((x, y), c if isinstance(c, tuple) else rgb(c))


def frame():
    """The old frame with the near side and the foot drawn clean: one top rail, one bottom rail, four struts, nothing hanging over them."""
    b = Image.open(SRC + "bed_frame.png").convert("RGBA")
    for x in range(32, 128):
        near = x >= 64
        low = 83 - (x - 64) // 2 if near else 68 + (x - 32) // 2     # the bottom edge of the frame
        rail = (INK, S4, S3, S2, INK)
        for k in range(20):
            y = low - k
            if k < 4:
                c = (INK, S2, S3, INK)[k]
            elif k < 12:
                c = S0 if (x // 2 + k) % 7 else S1
            elif k < 17:
                c = rail[16 - k]
            else:
                break
            if k in (13, 15) and (x * 7) % 23 == 0:
                c = RUST
            dot(b, x, y, c)
        if x in (80, 81, 96, 97, 112, 113, 48, 49):                  # struts
            for k in range(3, 13):
                dot(b, x, low - k, S3 if x % 2 == 0 else INK)
    for x0, top, foot in ((32, 45, 68), (62, 63, 83), (124, 32, 53)):  # the three posts in front of everything else
        for y in range(top, foot + 1):
            for k, c in enumerate((INK, S5, S3, INK)):
                if x0 + k < 128:
                    dot(b, x0 + k, y, INK if y in (top, foot) else c)
    return b


def surface(im, u0, u1, v0, v1, height, shade, hang=0, foot=0, edge=INK):
    """A soft thing lying on the bed: painted far side to near side so its own height hides what is behind it, then outlined."""
    layer = Image.new("RGBA", im.size)
    nu, nv = int((u1 - u0) * 170) + 1, int((v1 - v0) * 90) + 1
    for j in range(nv + 1):
        for i in range(nu + 1):
            u, v = u0 + (u1 - u0) * i / nu, v0 + (v1 - v0) * j / nv
            h = height(u, v)
            if h is None:
                continue
            x, y = at(u, v, h)
            dot(layer, x, y, shade(u, v))
            if j == nv:                                              # over the near side
                for k in range(1, hang + 1):
                    dot(layer, x, y + k, shade(u, 1 + k * 0.04))
            if i == 0:                                               # over the foot
                for k in range(1, foot + 1):
                    dot(layer, x, y + k, shade(-k * 0.04, v))
    solid = layer.load()
    line = [(x, y) for x in range(1, im.width - 1) for y in range(1, im.height - 1) if not solid[x, y][3]
            and any(solid[x + dx, y + dy][3] for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
    for p in line:
        layer.putpixel(p, rgb(edge))
    im.alpha_composite(layer)


def mattress(im):
    surface(im, 0, 1, 0, 1, lambda u, v: 0.0, lambda u, v: S4 if v > 1 or u < 0 else S5 if v < 0.07 or (int(u * 40) + int(v * 9)) % 17 == 0 else S6, hang=4, foot=4)


def pillow(im, dent):
    def height(u, v):
        a, b = (u - 0.86) / 0.105, (v - 0.5) / 0.37
        if abs(a) ** 4 + abs(b) ** 4 > 1:
            return None
        puff = (1 - abs(a) ** 3) * (1 - abs(b) ** 3)
        return 1.0 + 4.0 * puff - dent * math.exp(-(a * a + b * b) * 3)
    def shade(u, v):
        a, b = (u - 0.86) / 0.105, (v - 0.5) / 0.37
        return S5 if b > 0.72 or a < -0.72 else LIT if a > -0.2 and b < 0.35 else S6
    surface(im, 0.75, 0.97, 0.1, 0.9, height, shade)


def pattern(kind, u, v):
    """-1, 0 or +1 shades for the mark that tells one blanket from the next."""
    if kind.startswith("band"):
        return 1 if 0.16 < u < (0.22 if kind == "band" else 0.19) or kind == "band2" and 0.23 < u < 0.26 else 0
    if kind == "stripes":
        return 1 if int(v * 9 + 90) % 3 == 0 else 0
    if kind == "stripes2":
        return -1 if int(u * 26 + 90) % 4 == 0 else 0
    if kind.startswith("patch"):
        a, b = (u - (0.2 if kind == "patch" else 0.38), v - (0.62 if kind == "patch" else 0.4))
        return (-1 if max(abs(a) / 0.06, abs(b) / 0.13) > 0.75 else 1) if abs(a) < 0.06 and abs(b) < 0.13 else 0
    if kind == "quilt":
        return -1 if int(u * 60 + 90) % 9 == 0 or int(v * 30 + 90) % 10 == 0 else 0
    return 0


def roll(name, who):
    """Bedding on a bare floor, one cell: a blanket folded in two and a pillow made of something else."""
    im = Image.new("RGBA", (128, 84))
    blanket(im, who, 0.62)
    im = im.crop((32, 30, 96, 82))
    save(im.crop((0, 0, 64, 52)), "props/" + name)


def blanket(im, who, top, body=0.0, breath=0.0):
    """From the foot up to `top`, its last strip turned back to show the sheet. `body` raises it over somebody lying under it."""
    tones, kind = (PEOPLE | YARD)[who]
    seed = sum(map(ord, who)) % 17

    def height(u, v):
        tuck = min(1.0, u / 0.08) if u < 0.08 else 1.0
        lump = body * math.exp(-((v - 0.5) / 0.27) ** 2) * (0.55 + 0.45 * math.sin(min(1.0, (u + 0.12) / 0.45) * math.pi / 2)) if body else 0.0
        ripple = 0.5 * math.sin(u * 23 + seed + v * 5)
        return max(0.0, 1.6 * tuck + (lump + breath * (u / top)) * tuck + ripple)

    def shade(u, v):
        cuff = top - 0.075
        if u > cuff:
            return S5 if v > 1 or u < cuff + 0.012 else S6 if v > 0.12 else S5
        tone = 1 if v > 1 or u < 0 else 2
        crease = math.sin(u * 19 + seed * 1.7 + 2.2 * math.sin(v * 4.2 + seed))
        if tone == 2:
            tone += 1 if crease > 0.9 else -1 if crease < -0.93 else 0
            if body:
                tone += 1 if 0.3 < v < 0.46 and crease > -0.2 else -1 if v > 0.74 else 0
        elif crease < -0.6:
            tone = 0
        return tones[max(0, min(3, tone + (pattern(kind, u, v) if u > -0.02 else 0)))]

    surface(im, 0, top, -0.0, 1.0, height, shade, hang=HANG, foot=HANG)


BARE = frame()
mattress(BARE)


def over(im):
    """The near posts stand in front of the bedding."""
    for x0, top, foot in ((62, 66, 83),):
        for y in range(top, foot + 1):
            for k, c in enumerate((INK, S5, S3, INK)):
                dot(im, x0 + k, y, INK if y in (top, foot) else c)
    return im


def made(who):
    im = BARE.copy()
    pillow(im, 0.0)
    blanket(im, who, 0.72)
    return over(im)


# where the painted sleeper is in the 128x128 frames: a loose outline; the linen inside it is taken off by lifting()
SLEEPER = [(76, 41), (79, 35), (88, 33), (94, 37), (95, 46), (92, 50), (91, 58), (87, 63), (79, 63), (71, 57), (62, 54), (56, 51), (57, 45), (66, 43), (75, 44)]


def inside(poly, x, y):
    hit = False
    for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
        if (y0 > y) != (y1 > y) and x < (x1 - x0) * (y - y0) / (y1 - y0) + x0:
            hit = not hit
    return hit


def lifting(cell):
    """Only the person: everything the outline holds, less what can be reached from its edge without crossing an ink line."""
    keep = {(x, y) for x in range(128) for y in range(128) if inside(SLEEPER, x + 0.5, y + 0.5)}
    dark = lambda p: sum(cell.getpixel(p)[:3]) < 105
    rim = [p for p in keep if not dark(p) and any((p[0] + dx, p[1] + dy) not in keep for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
    # only linen drains away: a sleeve or a hand cut by the outline stays
    def linen(p):
        r, g, b, _ = cell.getpixel(p)
        return max(r, g, b) - min(r, g, b) < 26 and r > 95 and g >= r - 3 or p[0] > 82 and p[1] > 50 and (r, g, b) in old
    # the blanket they used to lie on, seen past the shoulder
    old = {cell.getpixel((x, y))[:3] for x in range(97, 105) for y in range(52, 60)}
    seen, todo = set(), [p for p in keep if p[0] > 82 and linen(p) and p[1] > 50 and cell.getpixel(p)[:3] in old] + [p for p in rim if linen(p)]
    while todo:
        p = todo.pop()
        if p in seen or p not in keep or dark(p) or not linen(p):
            continue
        seen.add(p)
        todo += [(p[0] + 1, p[1]), (p[0] - 1, p[1]), (p[0], p[1] + 1), (p[0], p[1] - 1)]
    return keep - seen


def sleepers(who, bed=None):
    """The bed with its owner in it, one 128x84 picture a breath. `bed` = whose blanket, when two looks share one bunk (hale_f sleeps in Hale's)."""
    sheet = Image.open(f"{SRC}sleep_{who}.png").convert("RGBA")
    for i in range(sheet.width // 128):
        cell = sheet.crop((i * 128, 0, i * 128 + 128, 128))
        im = BARE.copy()
        pillow(im, 2.0)
        for x, y in lifting(cell):
            dot(im, x + 16, y - 14, cell.getpixel((x, y)))
        blanket(im, bed or who, 0.60, body=5.0, breath=0.35 * i)
        yield over(im)


def asleep(who, bed=None):
    frames = list(sleepers(who, bed))
    out = Image.new("RGBA", (128 * len(frames), 128))
    for i, im in enumerate(frames):
        out.alpha_composite(im.crop((16, 0, 128, 84)), (i * 128, 14))
    return out


def post(im, x, y0, y1):
    for y in range(y0, y1 + 1):
        for k, c in enumerate((INK, S5, S3, INK)):
            dot(im, x - 2 + k, y, INK if y in (y0, y1) else c)


def double(low, high, name, ladder):
    save(tower(beds[low], beds[high], ladder), "props/" + name)


def tower(low, high, ladder):
    """Two beds one above the other in a bolted frame. Same two cells on the floor."""
    lift = 40
    im = Image.new("RGBA", (128, 84 + lift))
    post(im, 96, 10, 40 + lift)                              # far corner first, behind everything
    im.alpha_composite(low, (0, lift))
    shade = Image.new("RGBA", im.size)
    for x in range(128):
        for y in range(im.height):
            if im.getpixel((x, y))[3]:
                shade.putpixel((x, y), (6, 8, 10, 120))      # the upper bunk keeps the light off the lower one
    im.alpha_composite(shade)
    post(im, 34, 40, 66 + lift)
    post(im, 126, 24, 50 + lift)
    im.alpha_composite(high, (0, 0))
    post(im, 64, 58, 83 + lift)
    if ladder:                                               # a ladder up the long side
        for y in range(48, 72 + lift):
            for x, c in ((94, INK), (95, "8a7443"), (96, INK), (106, INK), (107, "8a7443"), (108, INK)):
                dot(im, x, y - (6 if x > 100 else 0), c)
        for y in range(54, 72 + lift, 7):
            for x in range(97, 106):
                dot(im, x, y - (x - 94) // 2, "b0653a")
                dot(im, x, y + 1 - (x - 94) // 2, INK)
    else:                                                    # a curtain drawn half across the lower bunk
        fold = ["2f3423", "4b5235", "6f7750", "4b5235", "2f3423"]
        for x in range(66, 98):
            top = 83 - (x - 64) // 2
            for y in range(top, top + 28 + (x % 5 == 2)):
                dot(im, x, y, INK if x in (66, 97) or y == top else fold[x % 5])
    return im


if __name__ == "__main__":
    beds = {who: made(who) for who in PEOPLE}
    for who, im in beds.items():
        save(im, f"props/bunk_{who}")
        save(asleep(who), f"people/{who}/sleep")
    save(asleep("hale_f", "hale"), "people/hale_f/sleep")
    double("volkova", "tanaka", "bunkbed_a", True)
    double("okafor", "novak", "bunkbed_b", False)
    beds = {who: made(who) for who in YARD}
    for who in YARD_SINGLES:
        save(beds[who], f"props/room_bed_{who}")
    for i, (low, high) in enumerate(YARD_DOUBLES):
        double(low, high, f"room_double_{'abcde'[i]}", i % 2 == 0)
    roll("room_bedroll", "c")
    roll("room_bedroll_b", "e")
    print("bunks written")
