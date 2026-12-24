"""Draws what is gathered in the overworld: crystals in every colour, ore, and the lump ore drops. The
shards crystals drop are drawn by hand.

    python tools/art/resource_sprites.py

Writes to assets/world_resources/sprites. Shown at twice their size, like every sprite. Prints the
collision outline of each, for scenes/harvestable_*.tscn.
"""
import math
import os
import random

from PIL import Image, ImageOps

OUT = 'assets/world_resources/sprites'
BLACK = (0, 0, 0, 255)
BAYER = ((0, 8, 2, 10), (12, 4, 14, 6), (3, 11, 1, 9), (15, 7, 13, 5))


def ramp(text):
    """Colours from darkest to brightest."""
    return [tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) + (255,) for c in text.split()]


SLATE = ramp('1f2230 2c3142 3b4257 4d5670 66718c 8893ac b4bed0')
STONE = ramp('2e2a29 423d3a 59524c 736a62 8f857b aba195 c9c1b5')
METAL = ramp('7a2a10 a33f14 d05a18 f07020 ff9838 ffc46a fff0c8')
CRYSTALS = {
    'red':    ramp('4a0a14 740f1c a01522 cc1f28 ee3a38 ff7a68 ffd8cc'),
    'blue':   ramp('0c1a52 132c80 1b42ac 2560dc 3c86ff 7cb6ff d6eaff'),
    'green':  ramp('06381c 0a5528 107a34 1aa83e 34d856 84f492 dcffe0'),
    'yellow': ramp('4e3606 7a560a aa7e10 dcae1c fad43a ffea80 fffbdc'),
    'purple': ramp('2c0a52 47117e 651aac 8628dc a94cff ca8eff f0dcff'),
    'white':  ramp('4c5674 6c7898 8e9cbc b2c0da d2ddee ecf2fb ffffff'),
    'pink':   ramp('4e0a48 7a1270 a81a9c d42cc6 f452e6 ff94f2 ffe0fc'),
}


def shade(colours, light, x, y, dither=.7):
    level = light * (len(colours) - 1) + (BAYER[y % 4][x % 4] / 16 - .47) * dither
    return colours[max(0, min(len(colours) - 1, round(level)))]


def unit(v):
    length = math.sqrt(sum(a * a for a in v))
    return tuple(a / length for a in v)


SUN = unit((-.55, -.75, .6))   # from the top left


def noise(seed):
    """Smooth noise from 0 to 1."""
    known = {}

    def at(x, y):
        if (x, y) not in known: known[x, y] = random.Random(f'{seed},{x},{y}').random()
        return known[x, y]

    def sample(x, y):
        ix, iy = math.floor(x), math.floor(y)
        u, v = x - ix, y - iy
        u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
        return (at(ix, iy) * (1 - u) + at(ix + 1, iy) * u) * (1 - v) + (at(ix, iy + 1) * (1 - u) + at(ix + 1, iy + 1) * u) * v
    return sample


def rock(cx, cy, rx, ry, seed, colours, planes=16, vein=0., vein_size=9.):
    """A stone cut by random planes and lit from the top left, so its facets agree with each other."""
    def draw(img):
        rng = random.Random(seed)
        cuts = []
        for i in range(planes):
            angle = 2 * math.pi * (i + rng.uniform(-.3, .3)) / (planes * .6)
            tilt = rng.uniform(.15, .55) if i > planes * .6 else rng.uniform(.75, 1.25)
            cuts.append((unit((math.cos(angle) * math.sin(tilt), math.sin(angle) * math.sin(tilt), math.cos(tilt))), rng.uniform(.8, 1.)))
        cuts.append((unit((0, .95, .25)), .72))   # a flat foot
        grain, seams = noise(seed * 7 + 1), noise(seed * 7 + 2)

        facet = {}
        for y in range(int(cy - ry * 1.3), int(cy + ry * 1.3) + 1):
            for x in range(int(cx - rx * 1.3), int(cx + rx * 1.3) + 1):
                u, v = (x + .5 - cx) / rx, (y + .5 - cy) / ry
                if u * u + v * v > 1.25: continue
                height, i = min(((d - n[0] * u - n[1] * v) / max(n[2], .05), i) for i, (n, d) in enumerate(cuts))
                if height > 0: facet[x, y] = i

        for (x, y), i in facet.items():
            if not (0 <= x < img.width and 0 <= y < img.height): continue
            n = cuts[i][0]
            light = .40 + .52 * max(-.6, sum(a * b for a, b in zip(n, SUN))) - .10 * (y + .5 - cy) / ry
            if (facet.get((x, y - 1), i) != i and n[1] < .2) or (facet.get((x - 1, y), i) != i and n[0] < 0): light += .13
            elif facet.get((x, y + 1), i) != i and n[1] > .1: light -= .08
            light += (grain(x / 1.6, y / 1.6) - .5) * .20
            if vein:
                off = abs(seams(x / vein_size, y / vein_size * 1.35) * .7 + grain(x / (vein_size * .45) + 40, y / (vein_size * .45)) * .3 - .5)
                if off < vein:
                    img.putpixel((x, y), shade(METAL, light * .75 + .22 - (.28 if off > vein * .62 else 0), x, y, .5))
                    continue
            img.putpixel((x, y), shade(colours, light, x, y))
    return draw


def shard(foot_x, foot_y, tip_x, tip_y, width, colours, seed):
    """A six sided crystal from its foot to its tip: three faces show, each with its own light."""
    def draw(img):
        rng = random.Random(seed)
        length = math.hypot(tip_x - foot_x, tip_y - foot_y)
        ax, ay = (tip_x - foot_x) / length, (tip_y - foot_y) / length
        px, py = (-ay, ax) if -ay >= 0 else (ay, -ax)
        cap_left, cap_right = .70 + rng.uniform(-.04, .06), .78 + rng.uniform(-.05, .05)
        edge_left, edge_right = -.34 + rng.uniform(-.08, .08), .42 + rng.uniform(-.08, .08)
        ridge = rng.uniform(-.15, .2)
        streaks = noise(seed + 99)

        face = {}
        for y in range(img.height):
            for x in range(img.width):
                dx, dy = x + .5 - foot_x, y + .5 - foot_y
                t, s = (dx * ax + dy * ay) / length, (dx * px + dy * py) / (width / 2)
                if t < 0 or t > 1: continue
                taper = .78 + .22 * min(1, t / .55)
                cap = cap_left if s < 0 else cap_right
                if abs(s) > (taper if t < cap else taper * (1 - t) / (1 - cap)): continue
                if t > cap - .16 * (1 - min(1, abs(s - ridge) * 1.3)): k = 3 if s < ridge else 4
                else: k = 0 if s < edge_left * taper else 1 if s < edge_right * taper else 2
                face[x, y] = k, t, s

        for (x, y), (k, t, s) in face.items():
            light = (.62, .47, .24, .86, .40)[k] + (t - .5) * .26 + (streaks(s * 5 + k * 9, t * length / 11) - .5) * .30
            if face.get((x - 1, y), (k,))[0] != k: light = max(light + .30, .62 if k == 2 else .80)
            elif face.get((x, y - 1), (k,))[0] != k: light += .18
            img.putpixel((x, y), shade(colours, light, x, y, .55))
    return draw


def outlined(img):
    out = img.copy()
    for y in range(img.height):
        for x in range(img.width):
            if img.getpixel((x, y))[3]: continue
            if any(0 <= a < img.width and 0 <= b < img.height and img.getpixel((a, b))[3]
                   for a, b in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1))): out.putpixel((x, y), BLACK)
    return out


def stacked(size, parts):
    """Parts from back to front, each with a thin line round it."""
    img = Image.new('RGBA', size)
    for draw in parts:
        layer = Image.new('RGBA', size)
        draw(layer)
        img.alpha_composite(outlined(layer))
    return img


def pebbles(cx, cy, spread, count, seed, size, floor):
    """A heap of stones with an uneven top and a level foot. One part, so the line goes round the heap."""
    rng = random.Random(seed)
    stones = []
    for i in range(count):
        u = 2 * i / (count - 1) - 1
        stones.append(rock(cx + spread * u + rng.uniform(-1, 1), cy + rng.uniform(-1.2, 1.2) + abs(u),
                           rng.uniform(3.6, 5.4) * size, rng.uniform(2.8, 3.8) * size, seed + i, STONE, planes=10))

    def draw(img):
        for stone in stones: stone(img)
        left, _, right, _ = img.getbbox()
        for x in range(left, right):
            foot = max(y for y in range(img.height) if img.getpixel((x, y))[3])
            ground = floor - (x in (left, right - 1))   # the corners are rounded
            for y in range(foot + 1, ground + 1): img.putpixel((x, y), shade(STONE, .26, x, y))
            for y in range(ground + 1, img.height): img.putpixel((x, y), (0, 0, 0, 0))
    return draw


def crystal(colours):
    return stacked((38, 46), [shard(23, 40, 32, 8, 9, colours, 4), shard(16, 41, 14, 2, 12, colours, 1),
                              shard(12, 41, 3, 24, 7, colours, 7), pebbles(18, 41, 11, 5, 40, .85, floor=42)])


def hull(img):
    """The outline round everything drawn, in world pixels from the middle of the sprite."""
    points = sorted((x, y) for y in range(img.height + 1) for x in range(img.width + 1)
                    if any(0 <= a < img.width and 0 <= b < img.height and img.getpixel((a, b))[3]
                           for a in (x - 1, x) for b in (y - 1, y)))

    def half(ordered):
        chain = []
        for p in ordered:
            while len(chain) > 1 and (chain[-1][0] - chain[-2][0]) * (p[1] - chain[-2][1]) <= (chain[-1][1] - chain[-2][1]) * (p[0] - chain[-2][0]): chain.pop()
            chain.append(p)
        return chain[:-1]
    ring = half(points) + half(points[::-1])
    while len(ring) > 10:   # drop whichever corner changes the shape least
        def loss(i):
            (ax, ay), (bx, by), (cx, cy) = ring[i - 1], ring[i], ring[(i + 1) % len(ring)]
            return abs((bx - ax) * (cy - ay) - (cx - ax) * (by - ay))
        ring.pop(min(range(len(ring)), key=loss))
    return ', '.join(f'{2 * x - img.width}, {2 * y - img.height}' for x, y in ring)


if __name__ == '__main__':
    os.makedirs(f'{OUT}/ore', exist_ok=True)
    # A margin first: the stone reaches the left edge, and its outline needs room.
    stone = Image.new('RGBA', (38, 33))
    rock(18.5, 17, 16.5, 14.5, 5, SLATE, vein=.075, vein_size=7.)(stone)
    ore = outlined(ImageOps.expand(stone, 1))
    ore.save(f'{OUT}/ore/ore.png')
    stacked((16, 15), [rock(7.5, 7.5, 6.6, 5.9, 5, SLATE, planes=10, vein=.10, vein_size=5.)]).save(f'{OUT}/ore/ore_lump.png')
    for name, colours in CRYSTALS.items():
        crystal(colours).save(f'{OUT}/crystal/crystal_{name}.png')
    print('ore    ', hull(ore))
    print('crystal', hull(crystal(CRYSTALS['red'])))
