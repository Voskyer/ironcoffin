"""v0.12 art made from pieces we already own (no PixelLab): beds that are ONE piece two cells long, the double bunks, sealed bulkhead doors,
the second main cannon, the siege mortar and the mine chute, and the eye layers of the two Steward portraits.
Run from the repo root after make_fixtures.py: python3 tools/make_titan.py. Safe to run again: it only reads files it does not write."""
import colorsys
from PIL import Image

ART = "assets/art/"
INK, S0, S1, S2, S3, S4, S5, S6 = ("0a0a0b", "16181a", "24282a", "363b3d", "4b5152", "666c6a", "858a84", "a9aca0")
rgb = lambda h, a=255: tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (a,)
load = lambda p: Image.open(ART + p + ".png").convert("RGBA")
save = lambda im, n: im.save(f"{ART}{n}.png")
PEOPLE = ("hale", "okafor", "brandt", "reyes", "tanaka", "volkova", "pereira", "novak", "kessler")


# ---------- beds: 1x2 cells, one sprite. Canvas 128x84, the FOOT cell's centre at (64, 68), like every wide block (Art.Block) ----------
def seamless(im, dx, dy):
    """Take out the join between the two old one-cell halves: the middle leg on the near side and the notch in the far rail."""
    src = im.copy()
    for x in range(76, 84):                                # near side: carry the plain rail across the leg
        for y in range(56 + dy - (x - 76) // 2, 71 + dy):
            sx, sy = x - 8, y + 4
            im.putpixel((x + dx, y), src.getpixel((sx + dx, sy)))
    for x in range(43, 55):                                # far side: one unbroken rail
        top = 30 + dy - (x - 48) // 2
        for y in range(top - 3, top + 4):
            im.putpixel((x + dx, y), src.getpixel((x - 12 + dx, y + 6)))


def inside(poly, x, y):
    hit = False
    for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
        if (y0 > y) != (y1 > y) and x < (x1 - x0) * (y - y0) / (y1 - y0) + x0:
            hit = not hit
    return hit


THROW = [(27, 46), (44, 40), (53, 37), (60, 39), (65, 44), (69, 49), (72, 53), (72, 59), (64, 63), (63, 74), (56, 74), (55, 62), (40, 60), (31, 74), (27, 62)]


def bed(who):
    b = Image.new("RGBA", (128, 96))
    for part, (cx, cy) in (("head", (80, 52)), ("foot", (48, 68))):
        t = load(f"props/bunk_{part}_{who}")
        b.alpha_composite(t, (cx - 32, cy - t.height + 16))
    made, asleep = b.copy(), load(f"people/{who}/sleep").crop((0, 14, 128, 110))
    for x in range(128):
        for y in range(96):
            if inside(THROW, x + 0.5, y + 0.5):            # the long blanket they sleep under, already painted for this bed
                b.putpixel((x, y), asleep.getpixel((x, y)))
            elif 52 <= x < 80 and 72 - x / 2 < y < 57 - max(0, x - 70) * 0.35 and y > 40 + (x - 64) * 0.5:
                p = made.getpixel((min(127, x + 16), y - 8))   # bare sheet between the halves: tuck the blanket in over it
                if p[3]:
                    b.putpixel((x, y), p)
    seamless(b, 0, 0)
    out = Image.new("RGBA", (128, 84))
    out.paste(b.crop((0, 0, 112, 84)), (16, 0))
    return out


beds = {who: bed(who) for who in PEOPLE}
for who, im in beds.items():
    save(im, f"props/bunk_{who}")


def post(im, x, y0, y1):
    for y in range(y0, y1 + 1):
        for k, c in enumerate((INK, S5, S3, INK)):
            im.putpixel((x - 2 + k, y), rgb(INK if y in (y0, y1) else c))


def double(low, high, name, ladder):
    """Two beds one above the other in a bolted frame. Same two cells on the floor."""
    lift = 40
    im = Image.new("RGBA", (128, 84 + lift))
    post(im, 96, 10, 40 + lift)                             # far corner first, behind everything
    im.alpha_composite(beds[low], (0, lift))
    shade = Image.new("RGBA", im.size)
    for x in range(128):
        for y in range(im.height):
            if im.getpixel((x, y))[3]:
                shade.putpixel((x, y), (6, 8, 10, 120))      # the upper bunk keeps the light off the lower one
    im.alpha_composite(shade)
    post(im, 34, 40, 66 + lift)
    post(im, 126, 24, 50 + lift)
    im.alpha_composite(beds[high], (0, 0))
    post(im, 64, 58, 83 + lift)
    foot = 84 if ladder == "near" else 0
    if foot:                                                # a ladder up the long side
        for y in range(48, 72 + lift):
            for x, c in ((94, INK), (95, "8a7443"), (96, INK), (106, INK), (107, "8a7443"), (108, INK)):
                yy = y - (6 if x > 100 else 0)
                im.putpixel((x, yy), rgb(c))
        for y in range(54, 72 + lift, 7):
            for x in range(97, 106):
                im.putpixel((x, y - (x - 94) // 2), rgb("b0653a"))
                im.putpixel((x, y + 1 - (x - 94) // 2), rgb(INK))
    else:                                                   # a curtain drawn half across the lower bunk
        fold = ["2f3423", "4b5235", "6f7750", "4b5235", "2f3423"]
        for x in range(66, 98):
            top = 83 - (x - 64) // 2
            for y in range(top, top + 28 + (x % 5 == 2)):
                im.putpixel((x, y), rgb(INK if x in (66, 97) or y == top else fold[x % 5]))
    save(im, "props/" + name)


double("volkova", "tanaka", "bunkbed_a", "near")
double("okafor", "novak", "bunkbed_b", "curtain")

# the sleep sheets were painted over the old halves: take the same join out of them (only once: the leg is gone afterwards)
for who in PEOPLE:
    sheet = load(f"people/{who}/sleep")
    if sheet.getpixel((80, 80)) == sheet.getpixel((72, 84)):
        continue
    for i in range(sheet.width // 128):
        cell = sheet.crop((i * 128, 0, i * 128 + 128, 128))
        seamless(cell, 0, 14)
        sheet.paste(cell, (i * 128, 0))
    save(sheet, f"people/{who}/sleep")


# ---------- sealed bulkheads: the wall door block, shut four different ways. u runs along a face (0-31), v down it ----------
def face(side, u, v):
    return (u, 16 + u // 2 + v) if side == 0 else (32 + u, 31 - u // 2 + v)


def paint(im, side, u, v, c):
    x, y = face(side, u, v)
    if 0 <= u < 32 and 0 <= y < 96 and im.getpixel((x, y))[3]:
        im.putpixel((x, y), rgb(c))


def lamp(im, side, lit="a52522"):
    for u in range(13, 19):
        for v in range(2, 7):
            edge = u in (13, 18) or v in (2, 6)
            paint(im, side, u, v, INK if edge else "f2c45a" if lit == "a52522" and u == 15 and v == 3 else lit)


def bar(im, side, v0, tilt=0.0, light=S5, dark=S2):
    for u in range(2, 30):
        v = v0 + round((u - 16) * tilt)
        for k, c in enumerate((INK, light, S4, dark, INK)):
            paint(im, side, u, v + k, c)
    for u in (4, 27):
        paint(im, side, u, v0 + round((u - 16) * tilt) + 2, "b0653a")


def ringed(im, colour, other):
    """Repaint the hazard ring round the door."""
    for x in range(64):
        for y in range(17, 96):
            r, g, b, a = im.getpixel((x, y))
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a and 0.06 < h < 0.16 and s > 0.55 and v > 0.5:
                im.putpixel((x, y), rgb(colour if v > 0.7 else other))


door = load("tank_wall/bulkhead_door")
welded = door.copy()
for s in (0, 1):
    bar(welded, s, 22, 0.35), bar(welded, s, 40, -0.35), lamp(welded, s)
save(welded, "tank_wall/door_welded")
red = door.copy()
ringed(red, "a52522", "6e1718")
for s in (0, 1):
    lamp(red, s)
    for u in range(8, 24):                                  # a sheet of paper taped over the wheel
        for v in range(26, 42):
            paint(red, s, u, v, INK if u in (8, 23) or v in (26, 41) else "8a7443" if v % 4 == 1 and 10 < u < 21 else "cdbf9c")
save(red, "tank_wall/door_quarantine")
flooded = door.copy()
ringed(flooded, "46586a", "2b3a48")
for s in (0, 1):
    lamp(flooded, s, "a86a1c")
    for u in range(32):
        line = 44 + (u * 7 % 5 == 0)
        for v in range(line, 64):
            x, y = face(s, u, v)
            if y < 96 and flooded.getpixel((x, y))[3]:
                r, g, b, a = flooded.getpixel((x, y))
                flooded.putpixel((x, y), (int(r * .55 + 12), int(g * .62 + 18), int(b * .6 + 22), a))
        paint(flooded, s, u, line, "858a84")
        for v in range(line + 1, line + 3 + (u * 5 % 7)):   # rust run below the tide line
            if u % 3 == 0:
                paint(flooded, s, u, v, "5e2f1c")
save(flooded, "tank_wall/door_flooded")
chained = door.copy()
ringed(chained, "6f7750", "4b5235")
for s in (0, 1):
    for u in range(3, 29):
        for v in (24 + round(u * 0.55), 40 - round(u * 0.55)):
            for k in range(3):
                paint(chained, s, u, v + k, INK if k == 2 else S6 if (u + k) % 3 else S2)
    for u in range(12, 20):
        for v in range(30, 38):
            paint(chained, s, u, v, INK if u in (12, 19) or v in (30, 37) else "8a7443")
    paint(chained, s, 15, 33, INK), paint(chained, s, 16, 34, INK), lamp(chained, s, S2)
save(chained, "tank_wall/door_chained")


# ---------- guns ----------
def repaint(im, hue, sat, lift):
    """Turn the bare steel of a block into painted steel. Brass, rust and lamps keep their colour."""
    for x in range(im.width):
        for y in range(im.height):
            r, g, b, a = im.getpixel((x, y))
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a and s < 0.3 and v > 0.1:
                im.putpixel((x, y), tuple(int(c * 255) for c in colorsys.hsv_to_rgb(hue, sat, min(1, v * lift))) + (a,))
    return im


FLIP = Image.Transpose.FLIP_LEFT_RIGHT
second = repaint(load("props/cannon").transpose(FLIP), 0.2, 0.30, 1.35)
for x in range(66, 126):                                    # two painted bands across the plain face
    base = 142 - abs(x - 64) // 2
    for y0, c in ((base - 26, "6e1718"), (base - 20, "a52522")):
        for y in range(y0, y0 + 4):
            if second.getpixel((x, y))[3] and sum(second.getpixel((x, y))[:3]) > 60:
                second.putpixel((x, y), rgb(c))
save(second, "props/cannon_b")
save(repaint(load("props/fire_control").transpose(FLIP), 0.2, 0.28, 1.2), "props/fire_control_b")


def tube(im, x0, x1, y0, y1, shades):
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            c = INK if x in (x0, x1) or y in (y0, y1) else shades[min(len(shades) - 1, (x - x0 - 1) * len(shades) // (x1 - x0 - 1))]
            im.putpixel((x, y), rgb(c))


STEEL, BRASS, OLIVE = [S3, S5, S6, S4, S3, S2, S1], ["6b4414", "a86a1c", "8a7443", "5a4a2c"], ["4b5235", "6f7750", "6f7750", "4b5235", "2f3423"]
mortar = Image.new("RGBA", (64, 112))
mortar.alpha_composite(load("props/cab_ribs"), (0, 48))
for x0, foot in ((25, 57), (11, 65), (39, 65)):             # three upright tubes that go out through the roof
    tube(mortar, x0, x0 + 14, 0, foot, OLIVE)
    for y in (8, foot - 34):
        tube(mortar, x0 - 1, x0 + 15, y, y + 4, BRASS)
    tube(mortar, x0 + 3, x0 + 11, foot - 25, foot - 9, STEEL)   # loading door
    tube(mortar, x0 + 6, x0 + 8, foot - 20, foot - 14, ["a52522"])
save(mortar, "props/mortar")

mines = Image.new("RGBA", (64, 72))
mines.alpha_composite(load("props/cab_vent"), (0, 8))
for cx, cy in ((32, 14), (20, 20), (44, 20), (32, 27)):      # contact mines waiting in the tray over the chute
    for dx, dy in ((-9, 0), (9, 0), (0, -9), (-6, -6), (6, -6)):
        for k in range(3):
            x, y = cx + dx + (k > 1), cy + dy - (k == 1)
            if 0 <= x < 64 and 0 <= y < 72:
                mines.putpixel((x, y), rgb("a86a1c" if k else INK))
    for x in range(cx - 8, cx + 9):
        for y in range(cy - 8, cy + 9):
            d = (x - cx) ** 2 + (y - cy) ** 2
            if d <= 64 and y >= 0:
                lit = (x - cx + 3) ** 2 + (y - cy + 3) ** 2
                mines.putpixel((x, y), rgb(INK if d > 49 else S5 if lit < 5 else S3 if lit < 28 else S2 if lit < 70 else S1))
save(mines, "props/mine_tray")

# ---------- Steward portraits: the PixelLab paintings kept in tools/src, and the light of the eye as its own white layer ----------
for who, name, (cx, cy), r in (("cantor", "steward1", (88, 54.5), 8.5), ("warden", "steward2", (88, 53.5), 8.5)):
    art = Image.open(f"tools/src/portrait_{who}.png").convert("RGBA")
    save(art, f"people/portrait_{name}")
    eye = Image.new("RGBA", art.size)
    for x in range(128):
        for y in range(128):
            d = ((x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2) ** 0.5
            p = art.getpixel((x, y))
            if not p[3]:
                continue
            glass = d <= r and max(p[:3]) < 150 and (p[2] >= p[0] - 4)
            a = 255 if d < 3 and glass else 205 if d < 5.5 and glass else 130 if glass else int(max(0, 70 - (d - r) * 5)) if d > r else 40
            if a:
                eye.putpixel((x, y), (255, 255, 255, a))
    save(eye, f"people/portrait_{name}_eye")
print("titan art written")
