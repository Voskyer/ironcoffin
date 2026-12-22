"""Cuts and paints the supporting fixtures from art we already own (no PixelLab). Run from the repo root: python3 tools/make_fixtures.py
Every station needs ONE hero block plus DIFFERENT neighbours (CLAUDE.md, Station layout rule), so this makes the neighbours:
half-height cabinets from the 64x96 tank wall blocks, one personal bunk per crewmate, clean table tops, the periscope and the reactor tower."""
import colorsys
from PIL import Image

ART = "assets/art/"
INK, S0, S1, S2, S3, S4, S5, S6 = ("0a0a0b", "16181a", "24282a", "363b3d", "4b5152", "666c6a", "858a84", "a9aca0")
rgb = lambda h, a=255: tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (a,)
load = lambda p: Image.open(ART + p + ".png").convert("RGBA")
save = lambda im, n: im.save(f"{ART}props/{n}.png")


def bottom(x, face):
    """Lowest row of a block's side faces at column x, for a side face `face` pixels tall."""
    return 15 + face + (x // 2 if x < 32 else (63 - x) // 2)


def cabinet(wall, name, shift):
    """64x64 cabinet: the wall block's cap, then 32px of its faces starting `shift` pixels further down."""
    src, out = load("tank_wall/" + wall), Image.new("RGBA", (64, 64))
    for x in range(64):
        cap = bottom(x, 0)
        for y in range(64):
            if y <= cap + 1:
                out.putpixel((x, y), src.getpixel((x, y)))
            elif y <= bottom(x, 32):
                out.putpixel((x, y), src.getpixel((x, min(95, y + shift))))
        for y in (bottom(x, 32), bottom(x, 32) - 1):  # ink the bottom edge
            if 0 <= y < 64 and out.getpixel((x, y))[3]:
                out.putpixel((x, y), rgb(INK))
    save(out, name)


for wall, name, shift in [("fuse_panel", "cab_relay", 12), ("gauges", "cab_gauges", 6), ("coolant_valves", "cab_valves", 18), ("lockers", "cab_tools", 20),
                          ("amber_lamp", "cab_lamp", 10), ("vents", "cab_vent", 14), ("shell_rack", "cab_shells", 12), ("tapes_radio", "cab_tape", 10),
                          ("galley", "cab_galley", 14), ("med_cabinet", "cab_med", 14), ("crt", "cab_crt", 6), ("ribs_heavy", "cab_ribs", 20)]:
    cabinet(wall, name, shift)

# ---- one bunk per person: same frame, their own blanket ----
BLANKETS = {"hale": (0.12, 0.45, 1.05), "okafor": (0.40, 0.30, 0.95), "brandt": (0.01, 0.50, 0.95), "reyes": (0.58, 0.40, 1.05),
            "tanaka": (0.10, 0.08, 1.30), "volkova": (0.78, 0.25, 0.95),
            "pereira": (0.12, 0.22, 1.35), "novak": (0.07, 0.62, 1.10), "kessler": (0.57, 0.16, 0.62)}
for who, (hue, sat, val) in BLANKETS.items():
    for part in ("head", "foot"):
        im = load("props/bunk_" + part)
        for x in range(im.width):
            for y in range(im.height):
                r, g, b, a = im.getpixel((x, y))
                h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
                if a and 0.15 < h < 0.36 and s > 0.22 and v > 0.16:  # the olive blanket only
                    c = colorsys.hsv_to_rgb(hue, sat, min(1, v * val))
                    im.putpixel((x, y), tuple(int(k * 255) for k in c) + (a,))
        save(im, f"bunk_{part}_{who}")

# ---- table tops ----
bare = load("props/dining_mugs")
W, H = bare.size
steel = [rgb(S2), rgb(S2), rgb(S2), rgb(S1), rgb(S3)]
for x in range(64):
    for y in range(32):
        inside = abs(x - 31.5) / 26 + abs(y - 15.5) / 13
        if inside < 1:
            bare.putpixel((x, y), steel[(x * 7 + y * 13 + x * y) % 5 if (x + y * 3) % 7 == 0 else 0])


def dots(im, pts, col):
    for x, y in pts:
        im.putpixel((x, y), rgb(col))


def card(im, x, y, col):
    dots(im, [(x + i, y - i // 2 + j) for i in range(5) for j in range(2)], col)
    dots(im, [(x + i, y - i // 2 + 2) for i in range(5)], INK)


cards = bare.copy()
for x, y, c in [(22, 14, "cdbf9c"), (28, 17, "a52522"), (34, 12, "cdbf9c"), (37, 18, "cdbf9c"), (29, 11, "8a7443")]:
    card(cards, x, y, c)
save(cards, "table_cards")
lamp = bare.copy()
for y in range(5, 17):  # small caged lamp
    half = 1 if y < 7 else 3 if y < 14 else 4
    for x in range(32 - half, 32 + half):
        edge = x in (32 - half, 31 + half) or y in (5, 16)
        lamp.putpixel((x, y), rgb(INK if edge else "f2c45a" if 7 <= y < 12 else "a86a1c" if y < 14 else S4))
for x, y in [(24, 17), (25, 17), (26, 18), (38, 17), (39, 16), (37, 18), (40, 15)]:
    lamp.putpixel((x, y), rgb("6b4414"))
save(lamp, "table_lamp")

# mirrored settings, so a long table never shows the same place twice
for name in ("mess_mugs", "mess_manuals", "dining_mugs", "dining_trays", "table_cards", "table_lamp"):
    save(load("props/" + name).transpose(Image.Transpose.FLIP_LEFT_RIGHT), name + "_b")

# ---- reactor tower: one tall housing instead of nine cubes ----
r = load("props/reactor")
tower = Image.new("RGBA", (64, 96))
tower.paste(r, (0, 32), r)
for x in range(64):  # carry the lattice faces up another block, without a cap in the middle
    for y in range(bottom(x, 0) + 1, bottom(x, 32) + 1):
        if r.getpixel((x, min(63, y)))[3]:
            tower.putpixel((x, y), r.getpixel((x, min(63, y))))
    for y in range(0, bottom(x, 0) + 2):
        if r.getpixel((x, y))[3]:
            tower.putpixel((x, y), r.getpixel((x, y)))
save(tower, "reactor_tower")

# ---- periscope: brass eyepiece box and grips on a steel column that runs up through the roof ----
base = load("props/war_map")
for x in range(64):
    for y in range(32):
        if abs(x - 31.5) / 27 + abs(y - 15.5) / 13.5 < 1:
            base.putpixel((x, y), rgb(S1 if (x + 2 * y) % 9 else S2))
peri = Image.new("RGBA", (64, 116))
off = 116 - base.height
peri.paste(base, (0, off), base)


def rect(x0, y0, x1, y1, shades):
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            if x in (x0, x1) or y in (y0, y1):
                c = INK
            else:
                c = shades[min(len(shades) - 1, (x - x0 - 1) * len(shades) // (x1 - x0 - 1))]
            peri.putpixel((x, y), rgb(c))


tube = [S3, S5, S6, S4, S3, S2]
foot = off + 20
rect(25, 0, 38, foot, tube)                                      # column
for y in (10, 11, 44, 45):
    rect(23, y - 1, 40, y + 2, ["6b4414", "a86a1c", "8a7443", "5a4a2c"])  # collars
for y in range(14, 42, 6):
    dots(peri, [(27, y), (36, y)], INK)                          # rivets
rect(20, 50, 43, 68, ["5a4a2c", "8a7443", "8a7443", "5a4a2c", "5a4a2c"])  # head box
rect(24, 54, 31, 62, [S0, "0f2a18"])                            # left eyepiece
rect(33, 54, 40, 62, [S0, "0f2a18"])                            # right eyepiece
dots(peri, [(27, 57), (28, 57), (36, 57), (37, 57)], "8be08a")
rect(10, 60, 21, 64, [S5, S4, S3])                               # grips
rect(42, 60, 53, 64, [S4, S3, S2])
rect(8, 58, 12, 70, ["3a1d14", "5e2f1c"])
rect(51, 58, 55, 70, ["5e2f1c", "3a1d14"])
for x in range(20, 44):                                          # turntable ring
    for y in range(foot - 5, foot + 4):
        d = ((x - 31.5) / 13) ** 2 + ((y - foot + 0.5) / 5) ** 2
        if 0.7 < d < 1.05:
            peri.putpixel((x, y), rgb("a86a1c" if d < 0.95 else INK))
save(peri, "periscope")

# ---- seats: 32x32, ground centre at (16, 22), pad 10px up. A different one at every place (no clones); nine of them are personal ----
def seat(name, shape, pad, pad_dark):
    im = Image.new("RGBA", (32, 32))
    inside = {"stool": lambda dx, dy: (dx / 10) ** 2 + (dy / 5) ** 2, "crate": lambda dx, dy: abs(dx) / 13 + abs(dy) / 6.5,
              "drum": lambda dx, dy: (dx / 9) ** 2 + (dy / 4.5) ** 2}[shape]
    side = [S3, S2] if shape != "crate" else ["5e2f1c", "3a1d14"]
    put = lambda x, y, c: im.putpixel((x, y), rgb(c))
    def slab(cy, height, light, dark, k=1.0):  # a cap centred on row cy with `height` px of side below it
        for x in range(32):
            rows = [y for y in range(32) if inside((x - 15.5) / k, (y - cy) / k) <= 1]
            if not rows:
                continue
            edge = not any(inside((x + d - 15.5) / k, (y - cy) / k) <= 1 for d in (-1, 1) for y in rows if d * (x - 15.5) > 0)
            for y in range(rows[0], rows[-1] + height + 1):
                cap = y <= rows[-1]
                put(x, y, INK if edge or y in (rows[0], rows[-1] + height) else light if cap else dark if x > 15 else side[0])
    if shape == "stool":
        slab(22, 1, S2, S1, 0.75)                     # bolted base plate
        for y in range(14, 23):
            for x in range(13, 19):
                put(x, y, INK if x in (13, 18) else S4 if x < 16 else S2)
        slab(12, 3, pad, pad_dark)
    else:
        slab(12, 9, pad, side[1])
        for x in range(8, 24):                        # hoop or plank line half way down
            for y in (17,) if shape == "drum" else (16,):
                y += round(3 * (1 - abs(x - 15.5) / 9)) if shape == "drum" else round(5 * (1 - abs(x - 15.5) / 13))
                if im.getpixel((x, y))[3] and im.getpixel((x, y)) != rgb(INK):
                    put(x, y, S4 if shape == "drum" else "8a4726")
    for x, y in ((11, 11), (12, 11), (13, 10)):       # worn highlight on the pad
        put(x, y, S6 if pad == S4 else "a9aca0")
    save(im, "seat_" + name)


for name, shape, pad, dark in [("hale", "stool", "8a7443", "5a4a2c"), ("okafor", "crate", "4b5235", "2f3423"), ("brandt", "drum", "8a4726", "5e2f1c"),
                               ("reyes", "stool", "46586a", "2b3a48"), ("tanaka", "stool", "cdbf9c", "8a7443"), ("volkova", "crate", "666c6a", "363b3d"),
                               ("pereira", "crate", "cdbf9c", "8a7443"), ("novak", "drum", "a86a1c", "6b4414"), ("kessler", "stool", "363b3d", "16181a"),
                               ("spare_a", "drum", "6f7750", "4b5235"), ("spare_b", "stool", "6e1718", "3a0d0e"),
                               ("down_a", "drum", "6b4414", "5a4a2c"), ("down_b", "stool", "5e2f1c", "3a1d14"), ("down_c", "crate", "8a7443", "5a4a2c")]:
    seat(name, shape, pad, dark)

# ---- shower: a low tray to stand in, and a curtain on the two camera sides (open or drawn) ----
box = load("props/shower")
tray = Image.new("RGBA", (64, 40))
for x in range(64):
    for y in range(40):
        if y <= bottom(x, 0) + 1:
            tray.putpixel((x, y), box.getpixel((x, y)))
        elif y <= bottom(x, 8):
            tray.putpixel((x, y), rgb(INK) if y >= bottom(x, 8) - 1 else box.getpixel((x, y)))
save(tray, "shower_tray")
FOLD = ["4b5235", "6f7750", "6f7750", "8a8a62", "6f7750", "4b5235", "2f3423"]
for name, drawn in (("shower_open", False), ("shower_drawn", True)):
    im = Image.new("RGBA", (64, 100))                 # ground centre at (32, 84), like a wall block
    for x in range(64):
        g = 84 + 15 - (x if x > 31 else 63 - x) // 2 + 16   # ground line of the two near edges
        rail, hem = g - 66, g - 16
        cloth = drawn or x < 9 or x > 54
        if cloth:
            for y in range(rail + 2, hem + (x % 7 == 3)):
                im.putpixel((x, y), rgb(FOLD[x % 7], 226))
            im.putpixel((x, hem), rgb(INK))
        for y, c in ((rail - 1, INK), (rail, S5), (rail + 1, S3), (rail + 2, INK)):
            im.putpixel((x, y), rgb(c))
        if x in (0, 1, 2, 61, 62, 63):
            for y in range(rail, min(100, g - 7)):
                im.putpixel((x, y), rgb(INK if x in (0, 2, 61, 63) else S4))
    save(im, name)
print("fixtures written")

# ---- Steward bays: the same cabinet with its door shut, then open (needs the PixelLab bay blocks kept in tools/src) ----
def halves(left, right, name):
    """A block from two others: the left face (the bay door) of one, cap and right face (the pipes) of the other."""
    out, src = Image.open(f"tools/src/{right}.png").convert("RGBA"), Image.open(f"tools/src/{left}.png").convert("RGBA")
    for x in range(31):
        for y in range(bottom(x, 0) + 1, 96):
            out.putpixel((x, y), src.getpixel((x, y)))
    save(out, name)


for bay, shut, open_ in (("a", "bay_seal", "bay_lamp"), ("b", "bay_octagon", "bay_clamps")):
    halves(shut, shut, f"steward_bay_{bay}_sealed")
    halves(open_, shut, f"steward_bay_{bay}")

# ---- v0.11: half-height neighbours cut from the new wall blocks ----
for wall, name, shift in [("cable_junction", "cab_cable", 14), ("conduits", "cab_conduit", 12), ("speaking_tubes", "cab_phone", 14), ("fire_hose", "cab_hose", 20),
                          ("ammo_shelves", "cab_ammo", 14), ("cylinders", "cab_gas", 16), ("shells_upright", "cab_rounds", 14)]:
    cabinet(wall, name, shift)

# ---- two more shower stalls, each with its own curtain and tray ----
for tag, tone in (("b", ((0.56, 0.30, 0.95))), ("c", (0.03, 0.45, 0.90))):
    for name in ("shower_open", "shower_drawn", "shower_tray"):
        im = load("props/" + name)
        for x in range(im.width):
            for y in range(im.height):
                r, g, b, a = im.getpixel((x, y))
                h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
                if a and (0.12 < h < 0.30 and s > 0.15 if name != "shower_tray" else v > 0.2):
                    k = tone if name != "shower_tray" else (tone[0], 0.16, 0.92 if tag == "b" else 0.78)
                    c = colorsys.hsv_to_rgb(k[0], k[1], min(1, v * k[2]))
                    im.putpixel((x, y), tuple(int(q * 255) for q in c) + (a,))
        save(im, f"{name}_{tag}")


# ---- console chairs: 32x48, ground centre at (16, 38), pad 10px up like the stools. The backrest is its own layer, drawn over whoever sits in it ----
def chair(name, pad, dark, wide=0):
    base, back = Image.new("RGBA", (32, 48)), Image.new("RGBA", (32, 48))

    def ellipse(im, cy, rx, ry, height, top, side):
        for x in range(32):
            rows = [y for y in range(48) if ((x - 15.5) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1]
            for y in range(rows[0], rows[-1] + height + 1) if rows else ():
                edge = y in (rows[0], rows[-1] + height) or abs(x - 15.5) > rx - 1
                im.putpixel((x, y), rgb(INK if edge else top if y <= rows[-1] else side))

    ellipse(base, 38, 8, 4, 1, S3, S1)                               # bolted base plate
    for y in range(29, 39):
        for x in range(13, 19):
            base.putpixel((x, y), rgb(INK if x in (13, 18) else S5 if x < 16 else S2))
    ellipse(base, 28, 10 + wide, 5, 3, pad, dark)
    for x in range(6 - wide, 26 + wide):                             # the shell of the backrest, bowed round the sitter
        bow = round(3 * (1 - ((x - 15.5) / (10 + wide)) ** 2))
        for y in range(13 + bow // 2, 27 + bow):
            edge = x in (6 - wide, 25 + wide) or y in (13 + bow // 2, 26 + bow)
            seam = (x - 6) % 5 == 0
            back.putpixel((x, y), rgb(INK if edge else dark if seam or y > 22 + bow else pad))
    for x in (9, 22):
        back.putpixel((x, 18), rgb("8a7443"))
    base.save(f"{ART}props/chair_{name}.png")
    back.save(f"{ART}props/chair_{name}_back.png")


for name, pad, dark, wide in [("radar", "4b5235", "2f3423", 0), ("terminal", "8a4726", "5e2f1c", 1), ("radio", "46586a", "2b3a48", 0),
                              ("war_a", "8a7443", "5a4a2c", 1), ("war_b", "666c6a", "363b3d", 0), ("war_c", "6e1718", "3a0d0e", 0)]:
    chair(name, pad, dark, wide)
