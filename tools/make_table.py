"""v0.14 life at the galley table (no PixelLab): new seated frames made from each person's own sit sheet. Run from the repo root: python3 tools/make_table.py
eat_<f>.png  : 0 rest, 1 ration bar at the chest, 2 at the mouth, 3 and 4 chewing, 5 looking at what is left
talk_<f>.png : 0-3 talking the way they face (still, hand up, hand higher, nod), 4-7 the same with the head turned to a neighbour, 8-9 listening
               (still, nod), 10-11 listening with the head turned, 12 a laugh
A head turns by being flipped about the neck, so it is the same painted face. Frames are 96x96 like every other sheet."""
import os
from PIL import Image, ImageDraw

ART = "assets/art/people/"
PEOPLE = ("hale", "okafor", "brandt", "reyes", "tanaka", "volkova", "pereira", "novak", "kessler", "ashdown", "rook")
PEOPLE += tuple(p + "_u" for p in PEOPLE + ("hale_f",)) + ("hale_f",)          # and in uniform
CHIN = 44           # first row of the shoulders in every sit sheet, give or take a pixel
REST, LOW, CHEST, MOUTH = 8, 3, 4, 6


def solid(im, y0, y1):
    xs = [x for x in range(96) for y in range(y0, y1) if im.getpixel((x, y))[3]]
    return min(xs), max(xs)


def head_of(im, back):
    """The head alone: everything above the chin that hangs together with the crown (a raised hand does not)."""
    top = im.getbbox()[1]
    crown = solid(im, top, top + 3)
    out = Image.new("RGBA", (96, 96))
    x0, x1 = crown[0] - 9, crown[1] + 9
    for y in range(top, CHIN):
        for x in range(max(0, x0), min(96, x1 + 1)):
            out.putpixel((x, y), im.getpixel((x, y)))
    return out


def posed(sheet, body, dx=0, dy=0, turn=False):
    """The body of one frame under the head of the resting one, the head moved a pixel or turned."""
    rest, b = sheet[REST], sheet[body]
    head = head_of(rest, False)
    out = b.copy()
    # take this frame's own head off, but leave anything held up beside it
    own = head_of(b, False)
    lift = b.getbbox()[1] - rest.getbbox()[1] if body != MOUTH else 0
    for y in range(CHIN):
        for x in range(96):
            if own.getpixel((x, y))[3]:
                out.putpixel((x, y), (0, 0, 0, 0))
    if turn:
        l, r = solid(rest, CHIN - 5, CHIN - 1)
        l0, r0, *_ = head.getbbox()[0], head.getbbox()[2]
        flip = head.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        shift = (l0 + r0) - 96                       # flipped about the middle of the head, not of the frame
        moved = Image.new("RGBA", (96, 96))
        moved.alpha_composite(flip, (max(0, shift), 0), (max(0, -shift), 0))
        head = moved
    placed = Image.new("RGBA", (96, 96))
    placed.alpha_composite(head, (dx if dx > 0 else 0, max(0, dy + lift)), (0 if dx >= 0 else -dx, max(0, -(dy + lift))))
    out.alpha_composite(placed)
    for y in range(CHIN - 1, CHIN - 5, -1):          # a head that came up a pixel leaves no daylight under it
        for x in range(96):
            if not out.getpixel((x, y))[3] and own.getpixel((x, y))[3] and out.getpixel((x, y + 1))[3]:
                out.putpixel((x, y), out.getpixel((x, y + 1)))
    return out


def mug_at(im, y0, y1, otherwise):
    """Where the mug is: the middle of the pale grey pixels round the raised hand, never counting the head (grey hair, a visor)."""
    head = head_of(im, False)
    spots = []
    for y in range(y0, y1):
        for x in range(51, 63):
            r, g, b, a = im.getpixel((x, y))
            if a and max(r, g, b) - min(r, g, b) < 26 and r > 88 and not (x < 54 and head.getpixel((x, y))[3]):
                spots.append((x, y))
    if len(spots) < 4:
        return otherwise
    return sorted(p[0] for p in spots)[len(spots) // 2], sorted(p[1] for p in spots)[len(spots) // 2]


def bar(im, at, bites=0):
    """A ration bar in the hand, its wrapper peeled back; it gets shorter."""
    d = ImageDraw.Draw(im)
    x, y = at
    d.rectangle([x - 3, y - 3 + bites, x + 2, y + 3], fill="#0a0a0b")
    d.rectangle([x - 2, y - 2 + bites, x + 1, y], fill="#b98a4c")
    d.line([x - 2, y - 2 + bites, x, y - 2 + bites], fill="#d9b071")
    d.rectangle([x - 2, y + 1, x + 1, y + 2], fill="#858a84")
    return im


def make(who, face):
    src = Image.open(f"{ART}{who}/sit_{face}.png").convert("RGBA")
    left = face in ("sw", "nw")                      # native left-hand sheets are worked on flipped, then flipped back
    flip = Image.Transpose.FLIP_LEFT_RIGHT
    sheet = [src.crop((i * 96, 0, i * 96 + 96, 96)) for i in range(9)]
    if left:
        sheet = [s.transpose(flip) for s in sheet]
    back = face in ("ne", "nw")
    chest, mouth = mug_at(sheet[CHEST], 42, 56, (56, 50) if back else (54, 48)), mug_at(sheet[MOUTH], 35, 47, (55, 42) if back else (53, 41))
    eat = [sheet[REST], bar(sheet[CHEST].copy(), chest), bar(sheet[MOUTH].copy(), mouth), bar(posed(sheet, CHEST, 0, 1), chest, 1), bar(posed(sheet, CHEST, 0, 0), chest, 1),
           bar(posed(sheet, CHEST, 0, 1), chest, 1)]
    talk = []
    for turn in (False, True):
        talk += [posed(sheet, REST, turn=turn), posed(sheet, LOW if not back else CHEST, turn=turn), posed(sheet, CHEST, 0, -1, turn), posed(sheet, REST, 0, 1, turn)]
    talk += [posed(sheet, REST), posed(sheet, REST, 0, 1), posed(sheet, REST, turn=True), posed(sheet, REST, 0, 1, True), posed(sheet, CHEST, -1, -1)]
    for name, frames in (("eat", eat), ("talk", talk)):
        out = Image.new("RGBA", (96 * len(frames), 96))
        for i, f in enumerate(frames):
            out.paste(f.transpose(flip) if left else f, (i * 96, 0))
        out.save(f"{ART}{who}/{name}_{face}.png")


for who in PEOPLE:
    for face in ("se", "ne", "sw", "nw"):
        if os.path.exists(f"{ART}{who}/sit_{face}.png"):
            make(who, face)
print("table sheets written")
