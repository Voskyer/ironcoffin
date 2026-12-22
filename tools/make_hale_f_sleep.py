"""Female Hale asleep (no PixelLab): Hale's painted sleeper in Hale's own bunk with a sleeping woman's face from tools/src/sleep_reyes.png, hair recoloured.
Run from the repo root before tools/make_bunks.py: python3 tools/make_hale_f_sleep.py"""
from PIL import Image

SRC = "tools/src/"
body, face = (Image.open(f"{SRC}sleep_{n}.png").convert("RGBA") for n in ("hale", "reyes"))
HAIR = [(40, (20, 15, 12)), (70, (46, 33, 24)), (999, (70, 52, 38))]
out = body.copy()
for i in range(body.width // 128):
    for y in range(36, 50):
        for x in range(75, 93):
            r, g, b, a = face.getpixel((i * 128 + x, y))
            old = body.getpixel((i * 128 + x, y))
            blue, red, skin = b > r + 8, r > 110 and g < 75, r > 120 and r > b + 25 and g >= 75
            if y >= 48 and blue:
                continue                                                # her own coat, not the engineer's overalls
            if red:
                r, g, b = (104, 98, 90) if (x + y) % 3 else (70, 52, 38)   # the headband becomes the grey streak
            elif skin:
                r, g, b = int(r * 0.93), int(g * 0.90), int(b * 0.88)
            elif max(r, g, b) < 75 and x >= 79:
                r, g, b = next(c for top, c in HAIR if r + g + b <= top * 2)
            elif blue:
                r, g, b, a = old
            out.putpixel((i * 128 + x, y), (r, g, b, a))
out.save(SRC + "sleep_hale_f.png")
