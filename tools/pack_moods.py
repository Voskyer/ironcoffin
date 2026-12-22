#!/usr/bin/env python3
"""Cut a 384x256 mood sheet (3x2 copies of one 128px portrait, edited by PixelLab edit_image) into assets/art/people/moods/.

    python3 tools/pack_moods.py <person id> <sheet.png>

Cells: content, stressed, upset / angry, fractured, unchanged. STEADY is always the approved portrait itself, so the last cell is only
used to check that nothing drifted: a sheet whose silhouette moved is refused."""
import sys
from pathlib import Path
from PIL import Image, ImageChops

ROOT = Path(__file__).resolve().parent.parent / "assets/art/people"
CELLS = {"content": (0, 0), "stressed": (1, 0), "upset": (2, 0), "angry": (0, 1), "fractured": (1, 1)}


def main(who, sheet):
    base = Image.open(ROOT / f"portrait_{who}.png").convert("RGBA")
    grid = Image.open(sheet).convert("RGBA")
    if grid.size != (384, 256):
        sys.exit(f"{sheet} is {grid.size}, expected 384x256")
    (ROOT / "moods").mkdir(exist_ok=True)
    for mood, (x, y) in CELLS.items():
        cell = grid.crop((x * 128, y * 128, x * 128 + 128, y * 128 + 128))
        cell.putalpha(cell.getchannel("A").point(lambda a: 255 if a > 127 else 0))
        moved = sum(ImageChops.difference(base.getchannel("A"), cell.getchannel("A")).histogram()[128:]) / (128 * 128)
        if moved > 0.03:
            sys.exit(f"{mood}: {moved:.1%} of the outline moved, not the same bust")
        cell.save(ROOT / "moods" / f"{who}_{mood}.png")
        print(f"{who}_{mood}: outline drift {moved:.2%}")


if __name__ == "__main__":
    main(*sys.argv[1:3])
