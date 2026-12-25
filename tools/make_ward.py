"""v0.33: the card plates of Medical Post 7, from tools/src/ward (PixelLab). The dark cellar (every lamp out) and the plate with the surgeon on it are put
together here for nothing. Run: python3 tools/make_ward.py, then godot --headless --path . --import"""
import pathlib
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent
SRC, OUT = ROOT / "src/ward", ROOT.parent / "assets/art/ward"
OUT.mkdir(parents=True, exist_ok=True)


def load(name):
    return Image.open(SRC / f"{name}.png").convert("RGBA")


for name in ("post", "ward", "jars", "porters"):
    load(name).save(OUT / f"{name}.png")


def night(im, r, g, b):
    """Every lamp out: only the cold is left of the light."""
    grey = im.convert("L")
    out = Image.merge("RGB", [grey.point(lambda v, k=k: round(min(v, 120) * k)) for k in (r, g, b)]).convert("RGBA")
    return out


night(load("jars"), 0.42, 0.50, 0.58).save(OUT / "dark.png")
# he stands in his own cellar: the painted portrait in front of the shelves
cellar = load("jars")
cellar = Image.blend(cellar, night(cellar, 0.5, 0.5, 0.5), 0.55)
him = load("lascelles")
him = him.crop(him.getbbox())
cellar.alpha_composite(him, (150, 160 - him.height - 14))  # his face in the middle row: a card shows only the middle of a plate
cellar.convert("RGB").convert("RGBA").save(OUT / "surgeon.png")
