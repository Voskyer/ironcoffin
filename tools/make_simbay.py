"""v0.14 simulator bay (no PixelLab): the two low consoles the drill pods are wired to. Run from the repo root: python3 tools/make_simbay.py
The pods and visors themselves are painted art since v0.23: tools/make_drill_props.py"""
from PIL import Image

ART = "assets/art/props/"
INK, S0, S1, S2, S3, S4, S5, S6 = ("#0a0a0b", "#16181a", "#24282a", "#363b3d", "#4b5152", "#666c6a", "#858a84", "#a9aca0")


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
