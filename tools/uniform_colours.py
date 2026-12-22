"""The PALE ANCHOR uniform in one set of colours, whoever painted it. Used by tools/pack_looks.py.
Blues of any kind become the same slate cloth, piping the same amber, trim the same bone. Skin, hair, leather and steel are left alone."""
import colorsys

SLATE = [(14, "0d1116"), (26, "151d25"), (38, "1f2b36"), (54, "2b3a48"), (74, "384a5b"), (999, "46586a")]


def rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def cloth(p):
    r, g, b, a = p
    if a < 128:
        return (0, 0, 0, 0)
    h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
    h *= 360
    if 178 <= h <= 262 and s > 0.16 and v > 0.05:
        lum = 0.3 * r + 0.59 * g + 0.11 * b
        return rgb(next(c for top, c in SLATE if lum <= top)) + (255,)
    if h < 26 and s > 0.60 and v > 0.78 and g > 70:
        return rgb("b8672c") + (255,)
    if 26 <= h < 62 and s > 0.62 and v > 0.78:
        return rgb("d9a03a" if v > 0.9 else "b8842c") + (255,)
    if 25 <= h <= 65 and s < 0.35 and v > 0.86:
        return rgb("d6c9a8") + (255,)
    return (r, g, b, 255)


def uniform(im):
    im = im.convert("RGBA")
    out = im.copy()
    src, dst = im.load(), out.load()
    for y in range(im.height):
        for x in range(im.width):
            dst[x, y] = cloth(src[x, y])
    return out
