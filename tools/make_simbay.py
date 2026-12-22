"""v0.14 simulator bay (no PixelLab): three drill pods and the two low consoles they are wired to. Run from the repo root: python3 tools/make_simbay.py
A pod is a padded high-backed seat bolted to a plinth, facing down-right (+x); the game flips it for one that faces down-left. Canvas 64x96, the
floor cell's centre at (32, 72). Two layers: simpod_<x>.png goes behind whoever sits in it, simpod_<x>_front.png (near arm, stick) over them.
simvisor.png is the set on their face, 20x14, its eye line at (11, 6); simvisor_parked.png the same set hung on its arm while the pod is empty."""
from PIL import Image, ImageDraw

ART = "assets/art/props/"
INK, S0, S1, S2, S3, S4, S5, S6 = ("#0a0a0b", "#16181a", "#24282a", "#363b3d", "#4b5152", "#666c6a", "#858a84", "#a9aca0")
CX, CY = 32, 72


def px(x, y, z):
    return CX + (x - y) * 32, CY + (x + y) * 16 - z


def prism(d, x0, x1, y0, y1, z0, z1, left, right, top):
    """A box on the 2:1 grid: the +y face (left), the +x face (right) and the lid, inked."""
    a, b, c, e = (x0, y1), (x1, y1), (x1, y0), (x0, y0)
    d.polygon([px(*a, z0), px(*b, z0), px(*b, z1), px(*a, z1)], fill=left, outline=INK)
    d.polygon([px(*b, z0), px(*c, z0), px(*c, z1), px(*b, z1)], fill=right, outline=INK)
    d.polygon([px(*a, z1), px(*b, z1), px(*c, z1), px(*e, z1)], fill=top, outline=INK)


def pod(name, dark, mid, lit, trim):
    back, front = Image.new("RGBA", (64, 96)), Image.new("RGBA", (64, 96))
    d, f = ImageDraw.Draw(back), ImageDraw.Draw(front)
    prism(d, -0.44, 0.40, -0.40, 0.40, 0, 3, S1, S2, S3)                      # plinth, with a bolt in each corner
    for x, y in ((-0.34, 0.3), (0.3, 0.3), (0.3, -0.3)):
        d.point(px(x, y, 3), fill="#b0653a")
    prism(d, -0.20, 0.12, -0.16, 0.16, 3, 9, S0, S1, S2)                      # pedestal
    prism(d, -0.46, -0.32, -0.31, 0.31, 6, 60, S1, S3, S4)                    # steel shell of the back
    d.polygon([px(-0.32, 0.27, 12), px(-0.32, -0.27, 12), px(-0.32, -0.27, 57), px(-0.32, 0.27, 57)], fill=mid, outline=INK)
    for z in (22, 32, 42):                                                    # padded rolls
        d.line([px(-0.32, 0.25, z), px(-0.32, -0.25, z)], fill=INK)
        d.line([px(-0.32, 0.25, z + 2), px(-0.32, -0.25, z + 2)], fill=lit)
        d.line([px(-0.32, 0.25, z - 1), px(-0.32, -0.25, z - 1)], fill=dark)
    d.polygon([px(-0.32, 0.17, 45), px(-0.32, -0.17, 45), px(-0.32, -0.17, 56), px(-0.32, 0.17, 56)], fill=lit, outline=INK)   # headrest
    prism(d, -0.30, 0.26, -0.27, 0.27, 9, 13, dark, dark, mid)                # seat cushion
    d.line([px(0.05, 0.25, 13), px(0.05, -0.25, 13)], fill=dark)
    prism(d, -0.32, 0.20, -0.39, -0.29, 9, 22, S1, S2, S4)                    # far arm, with a row of keys
    for i, c in enumerate(("#a52522", "#f2c45a", "#8be08a")):
        d.point(px(-0.1 + i * 0.1, -0.34, 22), fill=c)
    prism(f, -0.32, 0.20, 0.29, 0.39, 9, 21, S2, S3, S5)                      # near arm
    f.line([px(-0.2, 0.39, 15), px(0.08, 0.39, 15)], fill=trim)
    x, y = px(0.12, 0.34, 21)                                                 # stick
    f.rectangle([x - 2, y - 7, x + 1, y], fill=INK)
    f.rectangle([x - 1, y - 6, x, y - 1], fill=S5)
    f.point((x - 1, y - 6), fill="#a52522")
    # the arm the visor hangs from, over the top of the back
    hinge, elbow = px(-0.39, -0.2, 60), px(-0.30, -0.2, 68)
    for w, c in ((4, INK), (2, trim)):
        d.line([hinge, elbow], fill=c, width=w)
    back.save(f"{ART}simpod_{name}.png")
    front.save(f"{ART}simpod_{name}_front.png")


pod("a", "#3a1d14", "#5e2f1c", "#8a4726", "#d9952e")
pod("b", "#2f3423", "#4b5235", "#6f7750", "#8a7443")
pod("c", "#2b3a48", "#46586a", "#5f7486", "#b0653a")


def visor(parked):
    im = Image.new("RGBA", (20, 14))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 2, 5, 9], fill=S2, outline=INK)                           # the can over the near ear
    d.rectangle([2, 4, 3, 7], fill="#a86a1c")
    d.line([4, 1, 8, 0], fill=INK)
    d.rectangle([5, 2, 18, 10], fill=S1, outline=INK)                         # the box over the eyes
    d.line([6, 3, 17, 3], fill=S4)
    d.rectangle([8, 5, 17, 7], fill="#0f2a18" if parked else "#1f5a30", outline=None)
    if not parked:
        d.line([9, 5, 16, 5], fill="#8be08a")
    d.line([6, 9, 17, 9], fill=S0)
    im.save(f"{ART}simvisor{'_parked' if parked else ''}.png")


visor(False), visor(True)


def low(src, name, lid=None):
    """Cut a 64px-high machine down to table height (52), keeping its lid and the foot of its faces, so nobody seated behind it is hidden."""
    im, out = Image.open(f"{ART}{src}.png").convert("RGBA"), Image.new("RGBA", (64, 52))
    top = Image.open(f"{ART}{lid}.png").convert("RGBA") if lid else im
    for x in range(64):
        cap = 16 + (x // 2 if x < 32 else (63 - x) // 2)
        for y in range(52):
            if y <= cap:
                p = top.getpixel((x, y))
            else:
                p = im.getpixel((x, y + 12))
                if y == cap + 1 and p[3]:
                    p = (10, 10, 11, 255)
            out.putpixel((x, y), p)
    out.save(f"{ART}{name}.png")


low("holo", "sim_desk")
low("cab_relay", "sim_rack")
print("simulator bay written")
