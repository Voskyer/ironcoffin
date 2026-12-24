"""v0.31 the science section and the newcomers (no PixelLab here, it only finishes what was painted). Run from the repo root:
python3 tools/pack_looks.py sheets ashdown ashdown_u <folder> and rook rook_u <folder>   the uniform sheets, from the clips
python3 tools/make_lab.py                                                                everything else below
python3 tools/make_table.py                                                              eat and talk sheets, as for everybody
Writes: the clothes Ashdown and Rook come aboard in (their uniform in another cloth), their portraits and mood faces in both, the two of them asleep on
the top berths of the double bunks, six newcomers (portrait and standing figure), the bench, the scan rig and the two plates of the science sheet."""
import colorsys, glob, os, shutil
from PIL import Image
import make_bunks as bunks
from uniform_colours import SLATE, rgb

ART, SRC, LAB = "assets/art/", "tools/src/", "tools/src/lab/"
MOODS = ("content", "stressed", "upset", "angry", "fractured")
# the cloth they brought themselves, dark to light, in the same six steps as the uniform's blue
OWN = {"ashdown": ("14100c", "2a1f16", "44331f", "5f4a30", "7b6343", "94795a"), "rook": ("1b1a16", "3b3830", "625d50", "8f8874", "b9b199", "d6cdb4")}


def ramp(shades, lum):
    return rgb(next(c for (top, _), c in zip(SLATE, shades) if lum <= top)) + (255,)


def hsv(p):
    h, s, v = colorsys.rgb_to_hsv(p[0] / 255, p[1] / 255, p[2] / 255)
    return h * 360, s, v


def light(p):
    return 0.3 * p[0] + 0.59 * p[1] + 0.11 * p[2]


def each(im, change):
    im = im.convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            if px[x, y][3] > 127:
                px[x, y] = change(x, y, px[x, y])
            else:
                px[x, y] = (0, 0, 0, 0)
    return im


def civilian(im, who, collar):
    """Uniform blue becomes their own cloth; brass and piping below the collar go with it. `collar` = the first row that is clothes."""
    def change(x, y, p):
        h, s, v = hsv(p)
        if 175 <= h <= 262 and s > 0.14 and v > 0.05 and y % 96 >= collar - 4 or 175 <= h <= 262 and s > 0.3 and y >= collar - 4:
            return ramp(OWN[who], light(p))
        if y >= collar and 14 <= h < 50 and s > 0.6 and v > 0.6:
            return ramp(OWN[who], 60)
        return p
    return each(im, change)


def faces():
    for who in OWN:
        coat = Image.open(f"{SRC}uniforms/portrait_{who}.png").convert("RGBA")
        def worn(im, path_own, path_u):
            im = each(im, lambda x, y, p: p)
            im.save(ART + path_u)
            civilian(im, who, 78).save(ART + path_own)
        worn(coat, f"people/portrait_{who}.png", f"people/portrait_{who}_u.png")
        for m in MOODS:
            im = Image.open(f"{LAB}mood_{who}_{m}.png").convert("RGBA")
            if who == "ashdown":                                   # the painter took her spectacles off: they go back on
                for y in range(44, 62):
                    for x in range(52, 101):
                        if spectacles(coat, x, y):
                            im.putpixel((x, y), coat.getpixel((x, y)))
            elif m == "fractured":                                 # and shaved Rook: the beard comes back round the open mouth
                for y in range(48, 80):
                    for x in range(48, 100):
                        p, q = coat.getpixel((x, y)), im.getpixel((x, y))
                        mouth = 52 <= y <= 60 and 66 <= x <= 82
                        if p[3] and light(p) < 62 and hsv(p)[1] < 0.35 and not mouth:
                            im.putpixel((x, y), p)
            box = coat.getchannel("A").getbbox()                   # a mood keeps the outline of the portrait
            whole, im = im, Image.new("RGBA", im.size)
            im.paste(whole.crop(box), box)
            worn(im, f"people/moods/{who}_{m}.png", f"people/moods/{who}_u_{m}.png")


def spectacles(coat, x, y):
    return coat.getpixel((x, y))[3] and light(coat.getpixel((x, y))) < 34


def sheets():
    for who in OWN:
        os.makedirs(f"{ART}people/{who}", exist_ok=True)
        for f in glob.glob(f"{ART}people/{who}_u/*.png"):
            name = os.path.basename(f)
            if name.split("_")[0] in ("idle", "walk", "operate", "sit"):
                civilian(Image.open(f), who, 36).save(f"{ART}people/{who}/{name}")
        civilian(Image.open(f"{ART}people/{who}_u.png"), who, 19).save(f"{ART}people/{who}.png")


def beds():
    """Both sleep on top: the tower is drawn with them in it, 168x168 a frame, the same picture as the empty one (TankRenderer leaves that out)."""
    def ashdown(x, y, p):
        h, s, v = hsv(p)
        head = (x % 128) >= 76 and y < 48
        return ramp(("1c0d08", "3a1a10", "62301c", "82432a", "9c5638", "b4694a"), light(p) * 1.5) if head and light(p) < 62 and (s > 0.2 or light(p) > 20) and light(p) > 14 else p

    def rook(x, y, p):
        h, s, v = hsv(p)
        if (h < 14 or h > 340) and s > 0.45 and light(p) < 95:
            return ramp(("1b1a16", "4a4536", "7a7056", "a89a78", "cdbf9c", "cdbf9c"), light(p) * 1.35)          # his shirt
        if 14 <= h < 32 and s > 0.42 and light(p) < 150 and y < 52 and x % 128 > 74:
            return ramp(("0a0a0b", "16181a", "1c1c1e", "24282a", "2c2e30", "363b3d"), light(p) * 0.6)            # his beard
        return p
    each(Image.open(SRC + "sleep_hale_f.png"), ashdown).save(SRC + "sleep_ashdown.png")
    each(Image.open(SRC + "sleep_brandt.png"), rook).save(SRC + "sleep_rook.png")
    for who, low, high, ladder in (("ashdown", "volkova", "tanaka", True), ("rook", "okafor", "novak", False)):
        frames = [bunks.tower(bunks.made(low), im, ladder) for im in bunks.sleepers(who, high)]
        out = Image.new("RGBA", (168 * len(frames), 168))
        for i, im in enumerate(frames):
            out.alpha_composite(im.crop((16, 0, 128, 124)), (i * 168, 14))
        out.save(f"{ART}people/{who}/sleep.png")


BROWN, TEAL, VIOLET = ("14100c", "2a1f16", "44331f", "5a452c", "705839", "866c49"), ("0b1414", "12292a", "1b4040", "285655", "38706d", "4d8a86"), ("16121a", "292130", "3f3348", "56475f", "6d5c76", "86738f")
DARK, BLOOD, OCHRE = ("0a0a0b", "16181a", "24282a", "363b3d", "4b5152", "5c6264"), ("16090a", "2e0f11", "4a171a", "661f22", "7f2b2c", "963a38"), ("201404", "4a2e0c", "7a4c12", "a86a1c", "c9882a", "dfa23e")
MUSTARD, SAND, GINGER, WHITE, SLATY = OCHRE, ("2a1d10", "4f3a20", "755832", "987646", "b5925c", "cbaa74"), ("2a0f06", "5a200c", "8a3414", "b54a1c", "d1602a", "e27a40"), ("3a3c3c", "6c706f", "959a98", "b9beba", "d8dcd8", "ececea"), ("0c0f13", "161c23", "222c36", "303d4a", "3f4e5d", "526373")


def blue(h, s, v): return 170 <= h <= 262 and s > 0.1
def green(h, s, v): return 75 <= h <= 175 and s > 0.08
def orange(h, s, v): return 18 <= h <= 48 and s > 0.62 and v > 0.2
def red(h, s, v): return (h < 16 or h > 345) and s > 0.5
def cream(h, s, v): return 30 <= h <= 70 and s < 0.4 and v > 0.4
def grey(h, s, v): return s < 0.3
def purple(h, s, v): return 262 < h <= 345 and s > 0.08


# newcomer: whose figure, the first row below the head, then (part, which colours, new cloth, how much lighter)
FIGURES = {
    "bram": ("reyes", 14, (("body", blue, BROWN, 1.0), ("head", red, MUSTARD, 1.2), ("hair", grey, MUSTARD, 2.6))),
    "wren": ("tanaka", 15, (("body", cream, DARK, 0.42), ("body", blue, SLATY, 0.8), ("hair", grey, SAND, 1.9), ("hair", blue, SAND, 1.9))),
    "dray": ("novak", 14, (("body", orange, TEAL, 0.8), ("hair", cream, GINGER, 0.6), ("hair", orange, GINGER, 0.6), ("hair", lambda h, s, v: 40 <= h <= 70, GINGER, 0.6))),
    "acker": ("okafor", 13, (("body", green, VIOLET, 0.9), ("hair", grey, WHITE, 2.4))),
    "stroud": ("brandt", 15, (("body", red, BLOOD, 0.8), ("beard", lambda h, s, v: 8 <= h <= 32 and s > 0.6, DARK, 0.55))),
    "lind": ("volkova", 13, (("body", purple, OCHRE, 1.1), ("hair", grey, BLOOD, 1.5), ("plait", cream, BROWN, 0.6))),
}


def newcomers():
    os.makedirs(ART + "recruits", exist_ok=True)
    for who, (base, neck, parts) in FIGURES.items():
        def change(x, y, p):
            if light(p) < 16:
                return p
            c = hsv(p)
            for part, test, cloth, lift in parts:
                here = {"body": y >= neck, "head": y < neck, "hair": y < (13 if who == "acker" else 11), "beard": 11 <= y < 22, "plait": 11 <= y < 34 and x < 34}[part]
                if here and test(*c):
                    return ramp(cloth, light(p) * lift)
            return p
        each(Image.open(f"{ART}people/{base}.png"), change).save(f"{ART}recruits/{who}.png")
        each(Image.open(f"{LAB}portrait_{who}.png"), lambda x, y, p: p).save(f"{ART}recruits/portrait_{who}.png")


def furniture():
    for f in ("bench", "vat", "freezer", "couch", "recorder"):
        each(Image.open(f"{LAB}{f}.png"), lambda x, y, p: p).save(f"{ART}props/lab_{f}.png")
    os.makedirs(ART + "lab", exist_ok=True)
    for f in ("plate_jars", "plate_scan"):
        shutil.copy(f"{LAB}{f}.png", f"{ART}lab/{f}.png")


if __name__ == "__main__":
    faces()
    sheets()
    beds()
    newcomers()
    furniture()
    print("science section written")
