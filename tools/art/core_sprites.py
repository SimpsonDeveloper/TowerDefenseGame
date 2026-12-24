"""Draws the core: a hexagon of six crystal triangles held in tower struts.

    python tools/art/core_sprites.py

Writes assets/core/core_base.png and core_heart.png. The heart is a strip of 7 frames, one more
triangle dark in each, so the core shows how much of it is left.
"""
import math
from PIL import Image, ImageDraw

SIZE, MID = 96, 47.5
BLACK = (0, 0, 0, 255)


def rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


BLUE, DEEP, NIGHT, SHADE, PALE = map(rgb, ("006fa8", "0046a8", "1b2465", "1a4c66", "b1b8e6"))

# light, mid, dark, edge for each crystal, clockwise from the top
GEMS = [tuple(map(rgb, t)) for t in (
    ("ff5a4d", "ce0028", "7d0a1e", "ffc9c4"),   # ruby
    ("ffe95c", "e0b400", "8f6a00", "fffbd0"),   # citrine
    ("4fe07a", "1f9d4d", "0f5a30", "cdffd9"),   # emerald
    ("5b93ff", "2659c8", "173577", "cadbff"),   # sapphire
    ("b777ff", "7a35d0", "431a7d", "e6d0ff"),   # amethyst
    ("ffffff", "bcc7de", "7f8aa8", "ffffff"),   # quartz
)]
DEAD = tuple(map(rgb, ("34353c", "26272c", "17181c", "473f45")))


def polar(radius, degrees):
    a = math.radians(degrees)
    return (MID + radius * math.cos(a), MID + radius * math.sin(a))


def strut(d, a, b, width=5):
    """A tower strut: black outline, flat blue, darker on the lower side."""
    d.line([a, b], BLACK, width + 2)
    d.line([a, b], BLUE, width)
    d.line([(a[0], a[1] + 1.6), (b[0], b[1] + 1.6)], SHADE, 1)


def base():
    im = Image.new("RGBA", (SIZE, SIZE))
    d = ImageDraw.Draw(im)
    lo, hi = 7, 88
    corners = [(lo, lo), (hi, lo), (hi, hi), (lo, hi)]
    for i, a in enumerate(corners):
        b = corners[(i + 1) % 4]
        bend = ((a[0] + b[0]) / 2 * .88 + MID * .12, (a[1] + b[1]) / 2 * .88 + MID * .12)
        strut(d, a, bend), strut(d, bend, b)
    for c in corners:
        strut(d, c, (MID, MID), 7)

    d.ellipse([MID - 37, MID - 37, MID + 37, MID + 37], BLACK)
    d.ellipse([MID - 36, MID - 36, MID + 36, MID + 36], DEEP)
    d.ellipse([MID - 34, MID - 34, MID + 34, MID + 34], BLUE)
    d.arc([MID - 35, MID - 35, MID + 35, MID + 35], 190, 260, PALE, 1)
    d.ellipse([MID - 31, MID - 31, MID + 31, MID + 31], BLACK)
    d.ellipse([MID - 30, MID - 30, MID + 30, MID + 30], rgb("12131a"))
    for i in range(6):      # clamps, where the hexagon's corners sit
        a = i * 60
        d.line([polar(27, a), polar(36, a)], BLACK, 7)
        d.line([polar(28, a), polar(35, a)], NIGHT, 5)
        d.line([polar(29, a), polar(34, a)], PALE, 1)

    for x, y in corners:
        d.rectangle([x - 7, y - 7, x + 7, y + 7], BLACK)
        d.rectangle([x - 6, y - 6, x + 6, y + 6], NIGHT)
        d.ellipse([x - 5, y - 5, x + 5, y + 5], DEEP)
        d.line([(x - 5, y - 2), (x - 5, y - 5), (x - 2, y - 5)], PALE, 1)
    return im


def heart(dark):
    """The hexagon with `dark` triangles gone out."""
    im = Image.new("RGBA", (SIZE, SIZE))
    d = ImageDraw.Draw(im)
    d.polygon([polar(30, i * 60) for i in range(6)], BLACK)
    for i in range(6):
        light, mid, shade, edge = DEAD if i < dark else GEMS[i]
        a = -120 + i * 60
        p, q = polar(28, a), polar(28, a + 60)
        mid_edge = polar(24, a + 30)
        inner = polar(15, a + 30)
        d.polygon([(MID, MID), p, q], mid)
        d.polygon([p, inner, (MID, MID)], light)        # facets fold around one point
        d.polygon([p, q, inner], shade)
        d.line([inner, p], edge, 1)
        d.line([inner, q], edge, 1)
        if i < dark:                                    # a crack across the dead one
            d.line([polar(7, a + 22), inner, polar(20, a + 18), mid_edge], BLACK, 1)
    for i in range(6):
        d.line([(MID, MID), polar(29, i * 60)], BLACK, 1)

    if dark < 6:
        d.regular_polygon((MID, MID, 8), 6, 0, BLACK)
        d.regular_polygon((MID, MID, 7), 6, 0, rgb("6fd3ff"))
        d.regular_polygon((MID, MID, 5), 6, 0, rgb("ffffff"))
    else:
        d.regular_polygon((MID, MID, 7), 6, 0, BLACK)
    return im


base().save("assets/core/core_base.png")
strip = Image.new("RGBA", (SIZE * 7, SIZE))
for n in range(7):
    strip.paste(heart(n), (SIZE * n, 0))
strip.save("assets/core/core_heart.png")
