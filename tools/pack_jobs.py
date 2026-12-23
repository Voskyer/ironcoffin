#!/usr/bin/env python3
"""Packs the work clips in tools/src/jobs/ (PixelLab, 96x96 frames, frame 0 = the pose they were drawn from) into crew sheets: carrying and loading a
shell for Brandt and Volkova, stirring and chopping for Pereira, dressings for Tanaka, each in boarding clothes and in uniform. The feet are put
where the approved standing picture has them, and scraps that came loose in the air are taken out. Also paints the shell anybody else carries.
Run from the repo root: python3 tools/pack_jobs.py, then godot --import."""
import os
from PIL import Image, ImageDraw

ART, SRC = "assets/art/people/", "tools/src/jobs/"
WHO = {"b": "brandt", "v": "volkova", "p": "pereira", "t": "tanaka"}
# clip -> (sheet, facing, the frames used, from which frame on only the body itself is kept)
CLIPS = {
    "carry": ("carry", "se", range(1, 9), 99), "carryb": ("carry", "ne", range(1, 9), 99), "load": ("load", "ne", range(0, 9), 5),
    "cook": ("cook", "ne", range(1, 9), 99), "chop": ("chop", "se", range(0, 8), 6), "treat": ("treat", "se", range(1, 9), 99), "treatb": ("treat", "ne", range(1, 9), 99),
}


def hard(im):
    im = im.convert("RGBA")
    im.putalpha(im.getchannel("A").point(lambda a: 255 if a > 127 else 0))
    return im


def body(im):
    """The largest piece of a frame."""
    px, seen, best = im.load(), set(), []
    for y in range(im.height):
        for x in range(im.width):
            if (x, y) in seen or not px[x, y][3]:
                continue
            piece, todo = [], [(x, y)]
            seen.add((x, y))
            while todo:
                cx, cy = todo.pop()
                piece.append((cx, cy))
                for nx in (cx - 1, cx, cx + 1):
                    for ny in (cy - 1, cy, cy + 1):
                        if 0 <= nx < im.width and 0 <= ny < im.height and (nx, ny) not in seen and px[nx, ny][3]:
                            seen.add((nx, ny))
                            todo.append((nx, ny))
            if len(piece) > len(best):
                best = piece
    out = Image.new("RGBA", im.size)
    for p in best:
        out.putpixel(p, px[p])
    return out


def ground(im):
    """The row under the feet."""
    return im.getbbox()[3]


def shell():
    """A shell on somebody's arms, lying along the 2:1 diagonal, for everybody without a painted clip."""
    im = Image.new("RGBA", (34, 24))
    d = ImageDraw.Draw(im)
    ink, brass, light, dark, tip = "#0a0a0b", "#8a7443", "#cdbf9c", "#5a4a2c", "#363b3d"
    d.line((5, 6, 24, 15), fill=ink, width=11)
    d.polygon([(22, 9), (32, 19), (19, 20)], fill=ink)
    d.line((5, 6, 23, 15), fill=brass, width=8)
    d.line((6, 4, 25, 13), fill=light, width=1)
    d.line((4, 9, 21, 18), fill=dark, width=2)
    d.polygon([(23, 11), (30, 18), (20, 18)], fill=tip)
    d.line((8, 4, 5, 11), fill=dark, width=1)
    im.save("assets/art/items/shell_carried.png")


def main():
    for w, who in WHO.items():
        for look, tag in ((who, w), (who + "_u", w + "u")):
            for clip, (sheet, side, frames, scraps) in CLIPS.items():
                if not os.path.exists(f"{SRC}{tag}_{clip}_0.png"):
                    continue
                stand = hard(Image.open(f"{ART}{look}/idle_{side}.png").crop((0, 0, 96, 96)))
                first = hard(Image.open(f"{SRC}{tag}_{clip}_0.png"))
                dy = ground(stand) - ground(first)
                assert abs(dy) < 4, (look, clip, dy)
                out = Image.new("RGBA", (96 * len(frames), 96))
                for i, n in enumerate(frames):
                    im = hard(Image.open(f"{SRC}{tag}_{clip}_{n}.png"))
                    if n >= scraps:
                        im = body(im)
                    cell = Image.new("RGBA", (96, 96))
                    cell.paste(im, (0, dy))
                    out.paste(cell, (96 * i, 0))
                out.save(f"{ART}{look}/{sheet}_{side}.png")
                print(f"{look:10} {sheet}_{side}: {len(frames)} frames, moved {dy}")
    shell()


if __name__ == "__main__":
    main()
