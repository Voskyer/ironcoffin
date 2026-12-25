#!/usr/bin/env python3
"""Fits the PixelLab landscapes and silhouettes in tools/src/scope/ to the periscope.

Each kind of ground becomes one strip that runs right round the horizon (2160 px, 6 px to a degree) from three pictures joined at their edges.
The height of the skyline every 3 degrees goes to data/scope/skylines.json, and the radar draws its ground clutter from that, so the ridge on the
radar is the ridge in the glass. Over the foot of every strip lies a painted piece of flat ground that closes on itself without a seam, so there is
something to stand on at every bearing; the row where it begins goes into the same file ("ground") and ScopeArt plants everything below it. Silhouettes are drained of colour and darkened; only lamps and fire keep theirs.
Run from anywhere: python3 tools/make_scope.py, then godot --import.
"""
import json
import math
import os

from PIL import Image, ImageChops, ImageEnhance

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC, OUT = os.path.join(ROOT, "tools/src/scope"), os.path.join(ROOT, "assets/art/scope")
W, H, WIDE, FADE, STEP = 768, 230, 2160, 48, 18

# ground -> three (picture, mirrored, first row kept)
STRIPS = {
    "ash_plain": [("ash", 0, 40), ("ash2", 0, 20), ("ash3", 0, 20)],
    "graveyard": [("grave", 0, 30), ("grave2", 0, 30), ("grave3", 0, 10)],
    "salt_flats": [("salt", 0, 20), ("salt2", 0, 40), ("salt", 1, 20)],
    "ruined_city": [("city", 0, 10), ("city", 1, 10), ("city2", 0, 10)],
    "canyon": [("canyon", 0, 10), ("canyon2", 0, 20), ("canyon3", 0, 30)],
    "slag_field": [("slag", 0, 20), ("slag", 1, 20), ("slag2", 0, 60)],
    "frozen_sea": [("sea2", 0, 30), ("salt2", 0, 40), ("sea2", 1, 30)],
    "dead_ground": [("dead", 0, 30), ("dead", 1, 30), ("dead2", 0, 40)],
    "pylon_forest": [("pylon", 0, 20), ("pylon2", 0, 20), ("pylon", 1, 20)],
    # v0.29, the descent: two countries a layer, III to VII
    "titan_ranks": [("ranks_a", 0, 60), ("ranks_b", 0, 60), ("ranks_c", 1, 60)],
    "rust_marsh": [("marsh", 0, 40), ("marsh2", 0, 50), ("marsh", 1, 40)],
    "foundry_steps": [("foundry", 0, 90), ("foundry2", 0, 90), ("foundry", 1, 90)],
    "cinder_flow": [("cinder", 0, 50), ("cinder2", 0, 50), ("cinder", 1, 50)],
    "salt_cistern": [("cistern", 0, 90), ("cistern2", 0, 90), ("cistern", 1, 90)],
    "vent_field": [("vents", 0, 70), ("vents2", 0, 90), ("vents", 1, 70)],
    "wire_nave": [("nave", 0, 80), ("nave2", 0, 90), ("nave", 1, 80)],
    "rack_aisles": [("racks", 0, 90), ("racks2", 0, 90), ("racks", 1, 90)],
    "the_sump": [("sump", 0, 90), ("sump2", 0, 90), ("sump", 1, 90)],
    "cable_roots": [("roots", 0, 90), ("roots2", 0, 90), ("roots", 1, 90)],
    # v0.31, the two new circles: III (the larders, the leavings) and VIII (the false yard, the paper drifts)
    "larder_halls": [("larder", 0, 40), ("larder2", 0, 60), ("larder", 1, 40)],
    "the_leavings": [("leavings", 0, 60), ("leavings2", 0, 60), ("leavings", 1, 60)],
    "false_yard": [("falseyard", 0, 60), ("falseyard2", 0, 70), ("falseyard", 1, 60)],
    "paper_drifts": [("paper", 0, 50), ("paper2", 0, 60), ("paper", 1, 50)],
    # v0.30: the tar maw at the edge of the Ash Shelf, where the road goes down
    "tar_maw": [("maw", 0, 60), ("maw", 1, 60), ("maw", 0, 60)],
}

# ground -> (picture of open ground, how far its colours are pulled toward the landscape's own)
GROUNDS = {
    "ash_plain": ("ground_ash", 0.35), "graveyard": ("ground_mud", 0.55), "salt_flats": ("ground_salt", 0.3), "ruined_city": ("ground_city", 0.3), "canyon": ("canyon3", 0.2),
    "slag_field": ("ground_slag", 0.25), "frozen_sea": ("ground_ice", 0.3), "dead_ground": ("ground_ash", 0.7), "pylon_forest": ("ground_moor", 0.45),
    "titan_ranks": ("ranks", 0.2), "rust_marsh": ("marsh", 0.2), "foundry_steps": ("cinder", 0.5), "cinder_flow": ("cinder", 0.2), "salt_cistern": ("vents", 0.45),
    "vent_field": ("vents", 0.2), "wire_nave": ("nave", 0.25), "rack_aisles": ("nave", 0.5), "the_sump": ("shore", 0.3), "cable_roots": ("shore", 0.45), "tar_maw": ("maw", 0.15),
    "larder_halls": ("nave", 0.35), "the_leavings": ("marsh", 0.45), "false_yard": ("ground_mud", 0.4), "paper_drifts": ("ground_salt", 0.35),
}
QUARTER, LEVEL = WIDE // 4, 160  # LEVEL: from this row down it is ground on every bearing


def lum(p):
    return p[0] * 0.3 + p[1] * 0.59 + p[2] * 0.11


def ranks(which):
    """The Bone Yard: the Titans already in the game, parked in rows on an empty valley floor and lost in its fog, row behind row.
    a = standing ranks, b = kneeling Bastions with a gap in the row, c = both, thinner."""
    im = Image.open(os.path.join(SRC, "ranks.png")).convert("RGB")
    fog = (118, 118, 108)
    rows = {"a": [("s_titan", 0.16, 176, 30, 0.72), ("s_titan", 0.22, 186, 44, 0.55), ("s_titan", 0.30, 199, 62, 0.34)],
            "b": [("s_target", 0.15, 176, 34, 0.72), ("s_target", 0.21, 187, 50, 0.52), ("s_titan", 0.30, 200, 66, 0.34)],
            "c": [("s_titan", 0.15, 176, 36, 0.74), ("s_target", 0.2, 186, 58, 0.56), ("s_wreck", 0.26, 198, 150, 0.4)]}[which]
    for n, (name, k, foot, gap, haze) in enumerate(rows):
        shape = silhouette(name)
        shape = shape.resize((max(1, round(shape.width * k)), max(1, round(shape.height * k))), Image.BOX)
        veil = Image.new("RGBA", shape.size, fog + (0,))
        veil.putalpha(shape.getchannel("A").point(lambda a: int(a * haze)))
        shape = Image.alpha_composite(shape, veil)
        for i, x in enumerate(range(-shape.width // 2 + n * 11, W, gap)):
            if which == "b" and n == 1 and i == 7:  # one place in the row is empty, and has been for a while
                continue
            im.paste(shape, (x, foot - shape.height), shape)
    return im


def fit(name, flip, top):
    im = (ranks(name[-1]) if name.startswith("ranks_") else Image.open(os.path.join(SRC, name + ".png")).convert("RGB")).crop((0, top, W, top + H))
    if name == "city":  # half a house at the edge would be left hanging in the fade
        im.paste(im.crop((44, 0, 45, H)).resize((44, H)), (0, 0))
    if name == "sump2":  # painted a shade lighter than its neighbours: the join showed as a block
        im = ImageEnhance.Brightness(im).enhance(0.74)
    if name == "leavings2":  # it came with letters on the board of the counter: only planks are left
        for x in range(46, 250):
            for y in range(50, 124):
                r, g, b = im.getpixel((x, y))
                if max(r, g, b) < 46 and abs(y - (91 - (x - 40) * 0.17)) < 17:
                    im.putpixel((x, y), (74, 64, 44) if (x + y // 7) % 9 else (52, 45, 32))
    im = im.transpose(Image.FLIP_LEFT_RIGHT) if flip else im
    return ImageEnhance.Brightness(ImageEnhance.Color(im).enhance(0.8)).enhance(0.86)


def seam(a, b):
    """Two pictures overlapping by FADE: whatever is dark in either of them stays solid, so no trunk or tower is left half there."""
    dark, out = ImageChops.darker(a, b), Image.new("RGB", a.size)
    for x in range(FADE):
        t, box = (x + 1) / (FADE + 1), (x, 0, x + 1, H)
        mix = Image.blend(a.crop(box), dark.crop(box), min(1, t * 5)) if t < 0.5 else Image.blend(dark.crop(box), b.crop(box), max(0, t * 5 - 4))
        out.paste(mix, box)
    return out


def strip(parts):
    wide = Image.new("RGB", (WIDE + FADE, H))
    for i, part in enumerate(parts):
        im, at = fit(*part), i * (W - FADE)
        if i:
            im.paste(seam(wide.crop((at, 0, at + FADE, H)), im.crop((0, 0, FADE, H))), (0, 0))
        wide.paste(im, (at, 0))
    # the last picture runs over the end: join that piece to the start so the horizon closes
    wide.paste(seam(wide.crop((WIDE, 0, WIDE + FADE, H)), wide.crop((0, 0, FADE, H))), (0, 0))
    return wide.crop((0, 0, WIDE, H))


def mean(im):
    return im.convert("RGB").resize((1, 1), Image.BOX).getpixel((0, 0))


def ground(name):
    """One quarter of the horizon of open ground, cut free of its sky. It is laid down four times, every second time mirrored, so both edges always meet."""
    im = Image.open(os.path.join(SRC, name + ".png")).convert("RGB")
    if im.height > 200:  # a whole landscape: only the floor of it, with a ragged edge
        im = im.crop((0, im.height - 82, W, im.height))
        cut = [int(4 + 3 * math.sin(x / 11) + 2 * math.sin(x / 3.7 + 1)) for x in range(W)]
    else:  # the sky is one flat colour: the ground begins under the lowest pixel of it, so no scrap of sky is left under a wisp of smoke
        sky = im.getpixel((W // 3, 2))
        cut = [1 + max(y for y in range(66 if name == "ground_ash" else 90) if y == 0 or max(abs(a - b) for a, b in zip(im.getpixel((x, y)), sky)) < 7) for x in range(W)]
    out = im.convert("RGBA")
    px = out.load()
    for x in range(W):
        for y in range(cut[x]):
            px[x, y] = (0, 0, 0, 0)
        px[x, cut[x]] = (10, 10, 11, 255)
    return out.crop((W - QUARTER, 0, W, out.height)) if name == "ground_slag" else out.crop((0, 0, QUARTER, out.height))


def floor(im, name, pull):
    """Lays the ground over the foot of a landscape. Returns the first row of ground every 3 degrees."""
    piece = ImageEnhance.Brightness(ImageEnhance.Color(ground(name)).enhance(0.8)).enhance(0.86)
    want, have = mean(im.crop((0, 170, WIDE, H))), mean(piece.crop((0, piece.height - 60, QUARTER, piece.height)))
    bands = [b.point([max(0, min(255, int(v + (w - h) * pull))) for v in range(256)]) for b, w, h in zip(piece.split()[:3], want, have)]
    piece = Image.merge("RGBA", bands + [piece.getchannel("A")])
    lay = Image.new("RGBA", (WIDE, H))
    for i in range(4):
        lay.paste(piece.transpose(Image.FLIP_LEFT_RIGHT) if i % 2 else piece, (i * QUARTER, H - piece.height))
    im.paste(lay, (0, 0), lay)
    alpha = lay.getchannel("A").load()
    return [max(next(y for y in range(H) if alpha[x + d, y]) for d in range(STEP)) for x in range(0, WIDE, STEP)]


def skyline(im):
    """0 = open sky to the horizon, 1 = the whole view is blocked."""
    small = im.resize((WIDE // STEP, H), Image.BOX)
    px = small.load()
    out = []
    for x in range(small.width):
        near = sorted(lum(px[(x + d) % small.width, y]) for d in range(-9, 10) for y in range(0, 60, 3))
        sky = near[len(near) * 3 // 4]
        y = 0
        while y < 160 and lum(px[x, y]) > sky * 0.6:
            y += 1
        out.append(round((160 - y) / 160, 2))
    return out


def spokes(im):
    """The lens hung in its ring touching nothing: six riveted spokes hold it."""
    px, cx, cy = im.load(), 38, 34
    for a in range(30, 390, 60):
        dx, dy = math.cos(math.radians(a)), math.sin(math.radians(a))
        for r2 in range(40, 70):
            for side in range(-4, 5):
                x, y = round(cx + dx * r2 / 2 - dy * side / 2), round(cy + dy * r2 / 2 + dx * side / 2)
                if 0 <= x < im.width and 0 <= y < im.height and px[x, y][3] < 128:
                    px[x, y] = (9, 11, 9, 255) if abs(side) >= 3 else (46, 50, 46, 255)


def largest(im):
    """Only the biggest piece: the generator likes to add scraps in the corners."""
    alpha, seen, best = im.getchannel("A").load(), set(), []
    for start in ((x, y) for x in range(im.width) for y in range(im.height)):
        if start in seen or alpha[start] < 128:
            continue
        piece, todo = [], [start]
        seen.add(start)
        while todo:
            x, y = todo.pop()
            piece.append((x, y))
            for q in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= q[0] < im.width and 0 <= q[1] < im.height and q not in seen and alpha[q] >= 128:
                    seen.add(q)
                    todo.append(q)
        best = max(best, piece, key=len)
    out = Image.new("RGBA", im.size)
    for q in best:
        out.putpixel(q, im.getpixel(q))
    return out


def silhouette(name):
    im = Image.open(os.path.join(SRC, name + ".png")).convert("RGBA")
    if name == "s_city":
        im = im.crop((0, 0, im.width, 84))
    if name == "s_crosses":  # only a finger of the mound: the country's own ground closes over the rest
        im = im.crop((0, 0, 172, 78))
    if name == "s_face":  # the head and its rubble, without the slab it was painted on
        im = im.crop((0, 0, im.width, 62))
    if name == "s_stilt":  # the bell hung on a rope that ended in the air
        im.paste((0, 0, 0, 0), (0, 145, 24, im.height))
        im.paste((0, 0, 0, 0), (0, 202, 62, im.height))
    if name == "s_dread_long":  # it came with a bird's head and an eye: what rears up now ends in a stump
        im.paste((0, 0, 0, 0), (198, 0, im.width, 46))
    if name == "s_dread_ridge":  # it came with an eye as big as a ship: what lies in the water now has a lid shut over it
        px0 = im.load()
        for y in range(im.height):
            for x in range(im.width):
                if px0[x, y][3] > 127 and ((x - 115) / 50) ** 2 + ((y - 64) / 27) ** 2 < 1:
                    px0[x, y] = (52, 56, 54, 255) if (y + x // 9) % 6 else (20, 22, 22, 255)
    if name == "s_dread_glut":  # a kneeling man is not what stands there: one belly down to the ground
        foot = im.getbbox()[3]
        for y in range(78, foot):
            for x in range(im.width):
                if ((x - 100) / 47) ** 2 + ((y - 124) / 48) ** 2 < 1:
                    im.putpixel((x, y), (30, 30, 31, 255))
    if name == "s_dread_back":  # it brought a hill of its own: the country's ground closes over it instead
        im = im.crop((0, 0, im.width, 156))
    if name in ("s_lander", "s_crane", "s_hand", "s_target", "s_stilt", "s_face", "s_sister", "s_ladle", "s_cast", "s_horns", "s_pump", "s_rack", "s_units", "s_strider", "s_core", "s_printer", "s_rogue", "s_battery", "s_drowned", "s_copy", "s_cairn", "s_mired", "s_aid", "s_vat", "s_diners", "s_press", "s_heap", "s_coats", "s_shear", "s_board", "s_rig") or name.startswith("s_dread_"):
        im = largest(im)
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a < 128:
                px[x, y] = (0, 0, 0, 0)
                continue
            l = lum((r, g, b))
            lamp = max(r, g, b) > 215 and max(r, g, b) - min(r, g, b) > 110 and name in ("s_mass", "s_ladders", "s_siege2", "s_tower", "s_titan", "s_stilt", "s_hunter", "s_dread_tall", "s_dread_gallows", "s_dread_crab", "s_ladle", "s_cast", "s_core", "s_printer", "s_strider", "s_rogue", "s_mired", "s_aid", "s_vat", "s_diners", "s_press")
            if name == "s_guns" and r > 190 and g < 200 and b < 130:  # the muzzle flashes: these guns are long dead
                px[x, y] = (0, 0, 0, 0)
            elif name == "s_guns" and r > g + 60 and y < 26:
                px[x, y] = (0, 0, 0, 0)
            elif not lamp:
                k = 0.30 if name in ("s_enemy", "s_swarm") or name.startswith("s_dread_") else 0.62 if name == "s_face" else 0.95 if name == "s_rig" else 0.42
                px[x, y] = tuple(int((c * 0.45 + l * 0.55) * k + add) for c, add in zip((r, g, b), (6, 9, 5))) + (255,)
    return im.crop(im.getbbox())


def main():
    os.makedirs(OUT, exist_ok=True)
    lines, feet = {}, {}
    for name, parts in STRIPS.items():
        im = strip(parts)
        feet[name] = floor(im, *GROUNDS[name])
        assert max(feet[name]) <= LEVEL, f"{name}: no ground at row {LEVEL} on every bearing"
        lines[name] = skyline(im)
        im.quantize(96, dither=0).save(os.path.join(OUT, name + ".png"))
    for f in sorted(os.listdir(SRC)):
        if f.startswith("s_") and f.endswith(".png"):
            shape = silhouette(f[:-4])
            if f == "s_eye.png": spokes(shape)
            shape.save(os.path.join(OUT, f))
    with open(os.path.join(ROOT, "data/scope/skylines.json"), "w") as out:
        out.write('{\n  "_readme": "Written by tools/make_scope.py. How high the ground stands in the glass every 3 degrees, 0 to 1; the radar draws its clutter from it. ground: the first row of open ground in the picture there.",\n  "skylines": {\n')
        out.write(",\n".join(f'    "{k}": {json.dumps(v)}' for k, v in lines.items()))
        out.write("\n  },\n  \"ground\": {\n")
        out.write(",\n".join(f'    "{k}": {json.dumps(v)}' for k, v in feet.items()))
        out.write("\n  }\n}\n")


main()
