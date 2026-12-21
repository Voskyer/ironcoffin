"""Packs the Stewards' animation frames into the sheets the game reads (no PixelLab spend). Run from the repo root:
python3 tools/pack_stewards.py <cantor download folder> <warden download folder>
Each folder is an unzipped PixelLab character download (ids in CLAUDE.md, "Steward animation").

For every sheet it writes two files: the body with its eye switched OFF, and `<sheet>_eye.png`, the eye and its halo in plain white.
The game tints the eye sheet, so one set of art covers dark, amber, green and red. `dust.png` is the dust a Steward wears until first woken."""
import random
import sys
from pathlib import Path
from PIL import Image

SIZE, HALO = 96, 5
DIRS = {"south-east": "se", "south-west": "sw", "north-east": "ne", "north-west": "nw"}
OUT = Path("assets/art/people")


def is_eye(p):
    r, g, b, a = p
    return a > 0 and g > 60 and g > r * 1.3 and g > b * 1.2


def frames(folder):
    """The frames of one direction, each centred on a 96x96 canvas (some views come back at 92)."""
    out = []
    for f in sorted(folder.glob("frame_*.png")):
        im, full = Image.open(f).convert("RGBA"), Image.new("RGBA", (SIZE, SIZE))
        full.paste(im, ((SIZE - im.width) // 2, (SIZE - im.height) // 2))
        out.append(full)
    return out


def split_eye(im):
    """(body with a dead lens, white eye with a soft halo)"""
    body, eye = im.copy(), Image.new("RGBA", im.size, (255, 255, 255, 0))
    core = [(x, y) for x in range(SIZE) for y in range(52) if is_eye(im.getpixel((x, y)))]
    if len(core) < 2:  # a stray green pixel on a back view is not an eye
        return body, eye
    top = max(im.getpixel(c)[1] for c in core)
    for x in range(SIZE):
        for y in range(SIZE):
            d = min(((x - a) ** 2 + (y - b) ** 2) ** 0.5 for a, b in core)
            if 0 < d <= HALO:
                eye.putpixel((x, y), (255, 255, 255, int(95 * (1 - d / (HALO + 1)))))
    for c in core:
        light = im.getpixel(c)[1] / top
        eye.putpixel(c, (int(255 * light),) * 3 + (255,))
        body.putpixel(c, (int(12 + 18 * light), int(15 + 20 * light), int(16 + 20 * light), 255))
    return body, eye


def strip(ims, path):
    sheet = Image.new("RGBA", (SIZE * len(ims), SIZE))
    for i, im in enumerate(ims):
        sheet.paste(im, (i * SIZE, 0))
    sheet.save(path)


def write(ims, path):
    pairs = [split_eye(im) for im in ims]
    strip([b for b, _ in pairs], f"{path}.png")
    lit = any(e.getchannel("A").getbbox() for _, e in pairs)
    if lit:  # back views have no eye, so no eye sheet
        strip([e for _, e in pairs], f"{path}_eye.png")
    return lit


def dust(im, path):
    """Ten years of it on every upward-facing edge of the slumped machine."""
    rng, out = random.Random(411), Image.new("RGBA", im.size)
    for x in range(SIZE):
        run = 0
        for y in range(62):
            p = im.getpixel((x, y))
            if p[3] == 0:
                run = 0
            elif max(p[:3]) > 45:
                run += 1
                if run <= 3 and rng.random() < (0.95, 0.7, 0.35)[run - 1]:
                    out.putpixel((x, y), (0xA9, 0xAC, 0xA0, (190, 140, 90)[run - 1]))
            elif run:
                run = 9  # below an inner ink line is a side face, not a ledge
    out.save(path)


for who, src in zip(("steward1", "steward2"), sys.argv[1:3]):
    base, out = next(Path(src).glob("*/animations")), OUT / who
    out.mkdir(parents=True, exist_ok=True)
    for clip in ("idle", "walk", "operate", "menace"):
        for d, suffix in DIRS.items():
            ims = frames(base / clip / d)
            if clip == "menace":
                ims[7] = ims[0]  # the last frame eases back to rest; hold the threat instead
            lit = write(ims, out / f"{clip}_{suffix}")
            print(who, clip, suffix, len(ims), "eye" if lit else "-")
    ims = frames(base / "slump" / "south-west")
    print(who, "slump", len(ims), write(ims, out / "slump"))
    dust(ims[-1], out / "dust.png")

# portraits: head and shoulders of the standing sprite at 4x, with the eye split off the same way
for who in ("steward1", "steward2"):
    im = Image.new("RGBA", (SIZE, SIZE))
    im.paste(Image.open(OUT / f"{who}.png").convert("RGBA").crop((16, 0, 48, 32)), (16, 16))
    for part, name in zip(split_eye(im), ("", "_eye")):
        part.crop((16, 16, 48, 48)).resize((128, 128), Image.NEAREST).save(OUT / f"portrait_{who}{name}.png")
