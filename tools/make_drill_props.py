"""v0.23 siege mortar, periscope and the three drill seats. Run from the repo root: python3 tools/make_drill_props.py
Reads the PixelLab originals in tools/src/props/ and fits them to the grid: the mortar as painted; the periscope with the hoist chains, gauge
and handwheel of a second one behind its mast; each seat cut into the layer behind whoever sits in it and the near side frame in front of
them; the visor as its own small piece on an arm, so it can hang up or sit on a face.
Seats: canvas 64x96, floor cell centre at (32, 72). simvisor_rig.png (the arm) is drawn at (-32, -84) from that centre; simvisor_<x>.png is
the helmet, 20x18, its eye line at (12, 11)."""
from PIL import Image, ImageDraw

SRC, OUT = "tools/src/props/", "assets/art/props/"
PALETTE = [tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) for h in
           "0a0a0b 16181a 24282a 363b3d 4b5152 666c6a 858a84 a9aca0 3a1d14 5e2f1c 8a4726 b0653a 6b4414 a86a1c 2f3423 4b5235 6f7750 5a4a2c 8a7443 2b3a48 46586a 6d8296".split()]


def load(name):
    return Image.open(f"{SRC}{name}.png").convert("RGBA")


def part(im, box):
    """One region of a picture, left where it was."""
    out = Image.new("RGBA", im.size)
    out.paste(im.crop(box), box[:2])
    return out


def cut(im, poly):
    mask = Image.new("L", im.size)
    ImageDraw.Draw(mask).polygon(poly, fill=255)
    out = Image.new("RGBA", im.size)
    out.paste(im, (0, 0), Image.composite(im.getchannel("A"), Image.new("L", im.size), mask))
    return out


# ---- the mortar ----
TALL = 14                                                         # both were painted cut off at the top: this much more is finished by hand


def taller(im):
    out = Image.new("RGBA", (im.width, im.height + TALL))
    out.alpha_composite(im, (0, TALL))
    return out


def disc(im, cx, cy, along, across, tilt, colour):
    """A filled ellipse. tilt = how far it drops for every pixel to the right; colour is one, or a function of -1 (left) .. 1 (right)."""
    n = (1 + tilt * tilt) ** 0.5
    for y in range(im.height):
        for x in range(im.width):
            u, v = ((x - cx) + (y - cy) * tilt) / n, ((y - cy) - (x - cx) * tilt) / n
            if (u / along) ** 2 + (v / across) ** 2 <= 1:
                im.putpixel((x, y), (colour(u / along) if callable(colour) else colour) + (255,))


INK = (10, 10, 11)


def ramp(*tones):
    return lambda u: tones[min(len(tones) - 1, int((u + 1) / 2 * len(tones)))]


mortar = taller(load("mortar"))
BAND = ramp((47, 52, 35), (90, 74, 44), (138, 116, 67), (169, 172, 160), (138, 116, 67), (90, 74, 44), (58, 29, 20))
for k in range(8):                                               # the muzzle ring, built up along the barrel
    disc(mortar, 48.5 + k * 0.55, TALL + 3.5 - k * 0.8, 12.6, 5.6, 0.36, INK)
for k in range(8):
    disc(mortar, 48.5 + k * 0.55, TALL + 3.5 - k * 0.8, 11.4, 4.5, 0.36, INK if k == 3 else BAND)
disc(mortar, 52.4, TALL - 2.1, 11.4, 4.5, 0.36, (111, 119, 80))
disc(mortar, 52.4, TALL - 2.1, 9.4, 3.3, 0.36, INK)
disc(mortar, 51.6, TALL - 1.6, 6.5, 1.7, 0.36, (36, 40, 42))
mortar.save(OUT + "mortar.png")

# ---- the periscope ----
mast, hoist = load("periscope"), load("periscope_hoist")
scope = Image.new("RGBA", mast.size)
scope.alpha_composite(part(hoist, (9, 0, 24, 64)))
scope.alpha_composite(mast)
gauge = part(hoist, (35, 42, 54, 62)).crop((35, 42, 54, 62))
scope.alpha_composite(gauge, (32, 53))
scope.alpha_composite(part(hoist, (14, 62, 29, 85)), (0, 2))
scope = taller(scope)
for y in range(8, TALL + 5):                                      # the mast and its chains run on up to a collar in the roof
    for x in range(64):
        if y < TALL or scope.getpixel((x, y))[3] == 0:
            scope.putpixel((x, y), scope.getpixel((x, TALL + 5 + y % 6)))
disc(scope, 26, 10, 19, 7, 0, INK)
disc(scope, 26, 10, 18, 6, 0, ramp((54, 59, 61), (75, 81, 82), (102, 108, 106), (133, 138, 132), (75, 81, 82), (54, 59, 61)))
disc(scope, 26, 7, 19, 6.4, 0, INK)
disc(scope, 26, 7, 18, 5.4, 0, ramp((75, 81, 82), (102, 108, 106), (133, 138, 132), (169, 172, 160), (133, 138, 132), (102, 108, 106)))
for x, y in ((11, 7), (16, 4), (26, 2), (36, 3), (41, 7), (36, 11), (16, 10)):
    scope.putpixel((x, y), INK + (255,))
disc(scope, 32, 7, 10, 3.6, 0, INK)
disc(scope, 32, 7, 9, 2.8, 0, (90, 74, 44))
disc(scope, 32, 7, 7, 1.8, 0, INK)
scope.save(OUT + "periscope.png")

# ---- the seats: the near side frame goes in front of the rider ----
CUSHION = {"a": lambda r, g, b: r > 95 and r > 2 * g, "b": lambda r, g, b: g > b + 22 and abs(r - g) < 26 and r > 70, "c": lambda r, g, b: False}
for name, soft in CUSHION.items():
    seat = load("seat_" + name)
    front = cut(seat, [(6, 49), (17, 47), (30, 55), (30, 75), (24, 75), (6, 65)])
    px = front.load()
    for y in range(96):
        for x in range(20, 32):
            if soft(*px[x, y][:3]):
                px[x, y] = (0, 0, 0, 0)
    seat.save(f"{OUT}simpod_{name}.png")
    front.save(f"{OUT}simpod_{name}_front.png")

# ---- the visor: the arm it hangs from, and the helmet at the size of a head ----
rig = load("visor_rig")
arm = Image.new("RGBA", (64, 40))
arm.paste(cut(rig, [(7, 14), (24, 1), (30, 2), (36, 10), (31, 12), (29, 13), (28, 9), (21, 18), (21, 26), (13, 28), (8, 28)]).crop((0, 0, 64, 40)), (0, 0))
arm.save(OUT + "simvisor_rig.png")
helmet = rig.crop((30, 8, 58, 36))


def nearest(c):
    return min(PALETTE, key=lambda p: sum((a - b) ** 2 for a, b in zip(p, c)))


def shell(name, tone):
    """The painted helmet brought down to 18x16, snapped to the palette and inked again."""
    small = helmet.resize((18, 18), Image.Resampling.BOX)
    out = Image.new("RGBA", (20, 20))
    for y in range(18):
        for x in range(18):
            r, g, b, a = small.getpixel((x, y))
            if a > 120:
                if r > b + 14:                                   # the shell takes the colour of its seat, the visor stays steel
                    k = (r + g + b) / 230
                    r, g, b = (int(min(255, t * k)) for t in tone)
                out.putpixel((x + 1, y + 1), nearest((r, g, b)) + (255,))
    ink = out.copy()
    for y in range(20):
        for x in range(20):
            if not out.getpixel((x, y))[3] and any(0 <= x + i < 20 and 0 <= y + j < 20 and out.getpixel((x + i, y + j))[3] for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                ink.putpixel((x, y), (10, 10, 11, 255))
    ink.save(f"{OUT}simvisor_{name}.png")


shell("a", (138, 74, 38))
shell("b", (100, 108, 72))
shell("c", (86, 104, 122))
print("mortar, periscope, seats and visors written")
