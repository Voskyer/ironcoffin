"""v0.32: the sector map's terrain blocks, circle landmarks and the science rig's plates, from tools/src/map and tools/src/rig (PixelLab).
Everything is pulled towards the Iron Coffin palette (no bright greens, no toy colours) and cut down to the size it is drawn at.
Run: python3 tools/make_map.py, then godot --headless --path . --import"""
import colorsys
import pathlib
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent
OUT = ROOT.parent / "assets/art"


def soot(im, sat=0.62, val=0.86):
    """Greens go to olive soot, everything else loses some colour."""
    im = im.convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a < 90:
                px[x, y] = (0, 0, 0, 0)
                continue
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            s *= 0.35 if 0.2 < h < 0.45 else sat
            r, g, b = colorsys.hsv_to_rgb(h, s, v * val)
            px[x, y] = (round(r * 255), round(g * 255), round(b * 255), 255)
    return im


def cut(src, width, out):
    im = soot(Image.open(src))
    im = im.crop(im.getbbox())
    im = im.resize((width, max(1, round(im.height * width / im.width))), Image.Resampling.LANCZOS)
    im.putalpha(im.getchannel("A").point(lambda a: 255 if a > 110 else 0))
    out.parent.mkdir(parents=True, exist_ok=True)
    im.save(out)


for f in sorted((ROOT / "src/map").glob("*.png")):
    cut(f, 116 if f.stem.startswith("mark_") else 78 if f.stem == "rig" else 60, OUT / "map" / f.name)
# running slag: the slag field turned round and heated up
im = soot(Image.open(ROOT / "src/map/slag_field.png"), 1.15, 0.95).transpose(Image.Transpose.FLIP_LEFT_RIGHT)
im = im.crop(im.getbbox()).resize((60, 43), Image.Resampling.LANCZOS)
im.putalpha(im.getchannel("A").point(lambda a: 255 if a > 110 else 0))
im.save(OUT / "map/cinder_flow.png")
for name in ("hall", "core", "loaf"):
    im = Image.open(ROOT / f"src/rig/{name}.png").convert("RGBA")
    (OUT / "rig").mkdir(parents=True, exist_ok=True)
    im.save(OUT / "rig" / f"{name}.png")
