#!/usr/bin/env python3
"""v0.34: everything drawn for the expeditions, from tools/src/away/ into assets/art/away/.

  python3 tools/make_away.py

People and raiders: <look>/<clip>_<se|ne>.png, one row of 96x96 frames, feet near (48,80).
Drones and the sentry gun: one frame each way. Props: 64x64 blocks that stand on one cell. Free: mirrored
second beds and jars, the keeper (a raider in another coat), the frozen valve without its snow.
"""
import os
from PIL import Image, ImageOps

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "src", "away")
OUT = os.path.join(HERE, "..", "assets", "art", "away")


def load(*p):
    return Image.open(os.path.join(SRC, *p)).convert("RGBA")


def save(im, *p):
    path = os.path.join(OUT, *p)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)


def pad(im, w, h, foot):
    """Centre a small still in a w x h frame with its lowest pixel on row `foot`."""
    box = im.getbbox()
    cut = im.crop(box)
    out = Image.new("RGBA", (w, h))
    out.alpha_composite(cut, ((w - cut.width) // 2, foot - cut.height))
    return out


def recolour(im, fn):
    out = im.copy()
    px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            r, g, b, a = px[x, y]
            if a and max(r, g, b) > 40:
                px[x, y] = fn(r, g, b) + (a,)
    return out


def keeper(r, g, b):
    """The same cut of coat in cold steel: somebody who was left to mind a place."""
    grey = (r * 3 + g * 4 + b) // 8
    if r > g + 18 and r > b + 18:  # rust and leather go blue-grey
        return (int(grey * 0.62), int(grey * 0.78), int(grey * 0.95))
    return (r, g, b)


def people():
    for look in ("hazmat", "pressure"):
        for d in ("se", "ne"):
            save(load(f"{look}_{d}.png"), look, f"idle_{d}.png")
            for clip in ("walk", "work", "shoot", "strike"):
                save(load("clips", f"{look}_{clip}_{d}.png"), look, f"{clip}_{d}.png")
    save(load("hazmat_ready_se.png"), "hazmat", "ready_se.png")
    save(load("hazmat_ready_ne.png"), "hazmat", "ready_ne.png")
    save(load("pressure_ready_se.png"), "pressure", "ready_se.png")
    for look, clips in (("stripper", ("walk", "shoot")), ("scavenger", ("walk", "strike"))):
        for d in ("se", "ne"):
            save(load(f"{look}_{d}.png"), look, f"idle_{d}.png")
            for clip in clips:
                save(load("clips", f"{look}_{clip}_{d}.png"), look, f"{clip}_{d}.png")
    for d in ("se", "ne"):
        save(recolour(load(f"stripper_{d}.png"), keeper), "keeper", f"idle_{d}.png")
        for clip in ("walk", "shoot"):
            save(recolour(load("clips", f"stripper_{clip}_{d}.png"), keeper), "keeper", f"{clip}_{d}.png")


def machines():
    for look in ("ferret", "mule"):
        for d in ("se", "ne"):
            save(pad(load(f"{look}_{d}.png"), 96, 96, 82), look, f"idle_{d}.png")
    gun = pad(load("sentry_se.png"), 96, 96, 84)
    save(gun, "sentry", "idle_se.png")
    save(ImageOps.mirror(gun), "sentry", "idle_ne.png")


def props():
    for f in sorted(os.listdir(os.path.join(SRC, "tiles"))):
        save(load("tiles", f), f)
    save(ImageOps.mirror(load("tiles", "bed.png")), "bed_b.png")
    save(ImageOps.mirror(load("tiles", "jars.png")), "jars_b.png")
    save(ImageOps.mirror(load("tiles", "crates.png")), "crates_b.png")
    save(ImageOps.mirror(load("tiles", "locker.png")), "locker_b.png")
    save(load("porters.png"), "porters.png")
    save(pad(load("jack.png"), 64, 64, 58), "jack.png")
    for w in ("sidearm", "rifle", "breacher", "torch", "wrench", "axe"):
        save(load(f"icon_{w}.png"), "icons", f"{w}.png")


if __name__ == "__main__":
    people()
    machines()
    props()
    print("away art written to", os.path.normpath(OUT))
