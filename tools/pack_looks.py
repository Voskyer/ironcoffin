"""Turns PixelLab clips into the sheets of a second look for somebody already in the game: a uniform (<id>_u) or the other Hale (hale_f). Run from the repo root:
python3 tools/pack_looks.py sheets <id> <look> <unzipped character folder>   walk, operate and sit from the clips, idle made here from the standing picture
python3 tools/pack_looks.py faces                                            uniform portraits and all five mood faces of everybody (tools/src/uniforms/portrait_<id>.png)
A uniform face is the approved face with only the clothing taken from the uniform portrait, so nobody's features change with their coat."""
import colorsys, glob, os, sys
from PIL import Image, ImageChops, ImageFilter
sys.path.insert(0, os.path.dirname(__file__))
from uniform_colours import uniform

ART, SRC = "assets/art/people/", "tools/src/"
SIDES = {"se": "south-east", "ne": "north-east"}
CREW = ("hale", "hale_f", "okafor", "brandt", "reyes", "tanaka", "volkova", "pereira", "novak", "kessler")
MOODS = ("content", "stressed", "upset", "angry", "fractured")
WAIST = 50   # the row that is swallowed when the chest sinks


def hard(im):
    im = im.convert("RGBA")
    im.putalpha(im.getchannel("A").point(lambda a: 255 if a > 127 else 0))
    return im


def standing(who, look, side):
    if look != who + "_u":                                     # hale_f in her own clothes: 64px pictures, feet at (32, 58)
        im = hard(Image.open(f"{SRC}{look}/{'sprite' if side == 'se' else 'back'}.png"))
        out = Image.new("RGBA", (96, 96))
        out.alpha_composite(im, (16, 19 if side == "se" else 12))
        return out
    return hard(Image.open(f"{SRC}uniforms/{who}_{side}.png"))


def breathing(im):
    """Eight frames: the chest and head sink one pixel and come up again."""
    low = im.copy()
    low.paste((0, 0, 0, 0), (0, 0, 96, WAIST + 1))
    low.paste(im.crop((0, 0, 96, WAIST)), (0, 1))
    return [im, im, im, low, low, low, low, im]


def sheet(frames, path):
    out = Image.new("RGBA", (96 * len(frames), 96))
    for i, f in enumerate(frames):
        out.paste(f, (96 * i, 0))
    out.save(path)


def sheets(who, look, folder):
    paint = uniform if look.endswith("_u") else lambda im: im
    os.makedirs(ART + look, exist_ok=True)
    for side, name in SIDES.items():
        def clip(*names):
            for n in names:
                files = sorted(glob.glob(f"{folder}/*/animations/{n}/{name}/*.png"))
                if files:
                    return [paint(hard(Image.open(f))) for f in files]
            sys.exit(f"{look}: no {names} {side}")
        sheet(breathing(standing(who, look, side)), f"{ART}{look}/idle_{side}.png")
        sheet(clip("walk_" + side, "walk" if side == "se" else "walkp"), f"{ART}{look}/walk_{side}.png")
        sheet(clip("operate"), f"{ART}{look}/operate_{side}.png")
        sit = clip("sit")
        # the seat must be where it always was: line the resting frame up with the one from the first look
        old = Image.open(f"{ART}{who if os.path.exists(ART + who) and who != 'hale_f' else 'hale'}/sit_{side}.png").convert("RGBA").crop((768, 0, 864, 96)).getbbox()
        new = sit[8].getbbox()
        dx, dy = max(-2, min(2, old[2] - new[2])), max(-2, min(2, old[3] - new[3]))
        sheet([ImageChops.offset(f, dx, dy) for f in sit], f"{ART}{look}/sit_{side}.png")
        print(look, side, "seat moved", dx, dy)
    if look.endswith("_u"):
        standing(who, look, "se").crop((16, 19, 80, 83)).save(f"{ART}{look}.png")


def clothing(base, dressed):
    """Where the uniform portrait differs from the approved one, as whole patches: specks and small changes to the face are thrown away."""
    d = ImageChops.difference(base.convert("RGB"), dressed.convert("RGB")).convert("L").point(lambda v: 255 if v > 26 else 0)
    d = ImageChops.lighter(d, ImageChops.difference(base.getchannel("A"), dressed.getchannel("A")).point(lambda v: 255 if v > 127 else 0))
    d = d.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(5))
    px, seen, keep = d.load(), set(), Image.new("L", (128, 128))
    for y in range(128):
        for x in range(128):
            if not px[x, y] or (x, y) in seen:
                continue
            patch, todo = [], [(x, y)]
            seen.add((x, y))
            while todo:
                p = todo.pop()
                patch.append(p)
                for q in ((p[0] + 1, p[1]), (p[0] - 1, p[1]), (p[0], p[1] + 1), (p[0], p[1] - 1)):
                    if 0 <= q[0] < 128 and 0 <= q[1] < 128 and q not in seen and px[q]:
                        seen.add(q)
                        todo.append(q)
            if len(patch) > 200:
                for p in patch:
                    keep.putpixel(p, 255)
    return keep


def one_cloth(im):
    """Every blue in a coat becomes the same slate blue; light and shade stay."""
    im = im.copy()
    px = im.load()
    for y in range(128):
        for x in range(128):
            r, g, b, a = px[x, y]
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a and 160 <= h * 360 <= 262 and s > 0.1:
                px[x, y] = tuple(round(255 * c) for c in colorsys.hsv_to_rgb(213 / 360, min(0.52, max(0.34, s)), v)) + (a,)
    return im


def faces():
    for who in CREW:
        base = hard(Image.open(f"{ART}portrait_{who}.png"))
        coat = one_cloth(hard(Image.open(f"{SRC}uniforms/portrait_{who}.png")))
        mask = clothing(base, coat)
        Image.composite(coat, base, mask).save(f"{ART}portrait_{who}_u.png")
        for m in MOODS:
            Image.composite(coat, hard(Image.open(f"{ART}moods/{who}_{m}.png")), mask).save(f"{ART}moods/{who}_u_{m}.png")


if __name__ == "__main__":
    faces() if sys.argv[1] == "faces" else sheets(*sys.argv[2:5])
