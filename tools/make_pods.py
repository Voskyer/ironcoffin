"""v0.17 hypersleep pods (no PixelLab): the six beds of the starting ship, drawn with the same frame, pillow and blanket code as the Deck 2
bunks (make_bunks.py) and turned to lie along the other grid axis. One picture per 1x2 pod, no two alike: the owner's blanket, a padded head
console with its lamps, thrown back or tucked in. Okafor and Brandt also get a sheet asleep in their pod.
Run from the repo root, python3 tools/make_pods.py"""
from PIL import Image, ImageOps
import make_bunks as mb
from make_bunks import INK, S1, S2, S3, S4, S5, S6, at, dot, rgb, save

GREEN, DIM, AMBER = "8be08a", "1f5a30", "d9952e"
# owner: how far up the blanket reaches when nobody is in it, and which lamps burn on the console
PODS = {"okafor": (0.44, "ggd"), "hale": (0.72, "gdd"), "novak": (0.40, "dad"), "kessler": (0.74, "dgd"), "tanaka": (0.70, "ddg"), "brandt": (0.36, "aad")}
SLEEPERS = ("okafor", "brandt")
RISE = 17


def console(im, lamps):
    """The padded headboard across the head end: two rolls, a cap, and a strip with three lamps. It stands behind the pillow."""
    n = 60
    for i in range(n + 1):
        v = i / n
        x, y = at(1.0, v)
        for k in range(-3, RISE + 1):
            edge = i in (0, n) or k in (-3, RISE)
            seam = k in (4, 10)
            c = INK if edge else S1 if seam else S6 if k == RISE - 1 else S5 if k in (3, 9, RISE - 2) else S3 if k < 0 else S4
            dot(im, x, y - k, c)
            dot(im, x + 1, y - k, c)
    for i, lamp in enumerate(lamps):
        x, y = at(1.0, 0.28 + 0.22 * i, 12)
        for dx in range(4):
            for dy in range(3):
                dot(im, x + dx, y + dx // 2 - dy, INK if dx in (0, 3) else {"g": GREEN, "a": AMBER, "d": DIM}[lamp] if dy == 1 else S2)


def shell(lamps):
    """The bare bed with solid ship-grey skirts instead of the open bunk struts, so it reads as a pod and not a cot."""
    im = mb.BARE.copy()
    for x in range(36, 124):
        near = x >= 64
        if x in (62, 63, 64, 65):
            continue
        low = 83 - (x - 64) // 2 if near else 68 + (x - 32) // 2
        for k in range(4, 12):
            t = x - 64 if near else x - 32
            c = S2 if t % 16 == 0 else S3 if not near else S4
            if k == 11:
                c = INK
            elif k == 10:
                c = S5 if near else S4
            dot(im, x, low - k, c)
    console(im, lamps)
    return im


def pod(who, sleeping=None, i=0):
    top, lamps = PODS[who]
    im = shell(lamps)
    mb.pillow(im, 0.0 if sleeping is None else 2.0)
    if sleeping is None:
        mb.blanket(im, who, top)
    else:
        for x, y in mb.lifting(sleeping):
            dot(im, x + 16, y - 14, sleeping.getpixel((x, y)))
        mb.blanket(im, who, 0.60, body=5.0, breath=0.35 * i)
    return ImageOps.mirror(mb.over(im))


if __name__ == "__main__":
    for who in PODS:
        save(pod(who), f"props/pod_{who}")
    for who in SLEEPERS:
        painted = Image.open(f"{mb.SRC}sleep_{who}.png").convert("RGBA")
        n = painted.width // 128
        sheet = Image.new("RGBA", (128 * n, 84))
        for i in range(n):
            sheet.alpha_composite(pod(who, painted.crop((i * 128, 0, i * 128 + 128, 128)), i), (i * 128, 0))
        save(sheet, f"people/{who}/sleep_pod")
    print("pods written")
