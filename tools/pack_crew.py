"""Packs a downloaded PixelLab character into the crew sheets. Run from the repo root:
python3 -I tools/pack_crew.py <crew id> <unzipped character folder> <folder with sleep frames named <prefix>_0.png ..> <prefix> <portrait.png> <sprite.png>
Every frame becomes a 96x96 cell, centred (feet land at 48,77); sleep frames are 128x128 and stay as they are."""
import glob, os, sys
from PIL import Image

who, src, nap, prefix, portrait, sprite = sys.argv[1:7]
out = f"assets/art/people/{who}/"
os.makedirs(out, exist_ok=True)
SIDES = {"south-east": "se", "north-east": "ne", "south-west": "sw", "north-west": "nw"}


def sheet(files, cell, name):
    im = Image.new("RGBA", (cell * len(files), cell))
    for i, f in enumerate(files):
        fr = Image.open(f).convert("RGBA")
        im.paste(fr, (cell * i + (cell - fr.width) // 2, (cell - fr.height) // 2))
    im.save(out + name + ".png")
    print(name, len(files), Image.open(files[0]).size)


for clip in ("idle", "walk", "operate", "sit"):
    for folder, side in SIDES.items():
        files = sorted(glob.glob(f"{src}/*/animations/{clip}/{folder}/frame_*.png"))
        if files:
            sheet(files, 96, f"{clip}_{side}")
sheet(sorted(glob.glob(f"{nap}/{prefix}_[0-9].png")), 128, "sleep")
Image.open(portrait).convert("RGBA").save(f"assets/art/people/portrait_{who}.png")
Image.open(sprite).convert("RGBA").save(f"assets/art/people/{who}.png")
