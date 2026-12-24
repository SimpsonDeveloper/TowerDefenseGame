"""Draws ore: the boulder it is mined from and the lump that drops.

    python tools/art/ore_sprites.py

Writes to assets/world_resources/sprites/ore. Shown at twice their size, like every sprite.
"""
import os
from PIL import Image, ImageDraw

BLACK, DARK, MID, LIGHT, PALE = (0, 0, 0, 255), (44, 49, 66, 255), (66, 74, 96, 255), (94, 105, 131, 255), (138, 150, 176, 255)
RUST, COPPER, GLOW, SPARK = (163, 63, 20, 255), (240, 112, 32, 255), (255, 170, 70, 255), (255, 232, 178, 255)
OUT = 'assets/world_resources/sprites/ore'


def outlined(size, facets, veins):
    """Facets are (colour, points); veins are the outlines of the metal showing through."""
    body = Image.new('RGBA', size)
    draw = ImageDraw.Draw(body)
    for colour, points in facets: draw.polygon(points, fill=colour)
    for points in veins:
        metal = Image.new('L', size)
        ImageDraw.Draw(metal).polygon(points, fill=255)
        shows = lambda x, y: 0 <= x < size[0] and 0 <= y < size[1] and metal.getpixel((x, y))
        for y in range(size[1]):
            for x in range(size[0]):
                if not shows(x, y): continue
                lit, shaded = not shows(x, y - 1), not shows(x, y + 1)
                body.putpixel((x, y), (SPARK if (x + y) % 5 == 0 else GLOW) if lit else RUST if shaded else COPPER)
    out = body.copy()
    for y in range(size[1]):
        for x in range(size[0]):
            if body.getpixel((x, y))[3]: continue
            around = [(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))]
            if any(0 <= a < size[0] and 0 <= b < size[1] and body.getpixel((a, b))[3] for a, b in around): out.putpixel((x, y), BLACK)
    return out


boulder = outlined((54, 46), [
    (DARK, [(3, 40), (2, 27), (9, 14), (20, 4), (34, 3), (45, 12), (51, 26), (50, 40), (40, 43), (13, 43)]),
    (MID, [(3, 38), (2, 27), (9, 14), (20, 4), (27, 17), (22, 32), (12, 41)]),
    (MID, [(27, 17), (45, 12), (50, 26), (41, 33), (22, 32)]),
    (LIGHT, [(9, 14), (20, 4), (34, 3), (45, 12), (27, 17)]),
    (LIGHT, [(3, 28), (9, 15), (14, 17), (8, 30)]),
    (PALE, [(12, 12), (20, 5), (31, 4), (24, 8)]),
], [
    [(4, 31), (10, 26), (15, 27), (21, 21), (27, 20), (24, 25), (18, 28), (14, 33), (8, 33)],
    [(25, 12), (33, 7), (37, 8), (32, 12), (28, 16)],
    [(30, 27), (37, 21), (44, 19), (48, 22), (41, 25), (36, 31), (31, 32)],
    [(20, 40), (25, 35), (32, 37), (30, 41)],
])

lump = outlined((16, 15), [
    (DARK, [(1, 12), (1, 6), (5, 2), (11, 1), (14, 6), (14, 11), (10, 13), (4, 13)]),
    (MID, [(1, 11), (1, 6), (5, 2), (11, 1), (8, 6), (5, 11)]),
    (PALE, [(4, 4), (6, 2), (9, 2)]),
], [[(3, 10), (7, 6), (13, 5), (12, 8), (8, 9), (6, 12)]])

os.makedirs(OUT, exist_ok=True)
boulder.save(f'{OUT}/ore.png')
lump.save(f'{OUT}/ore_lump.png')
