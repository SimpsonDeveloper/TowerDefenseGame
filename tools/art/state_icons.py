"""Draws the small icons shown over an enemy for each state it carries.

    python tools/art/state_icons.py

Writes assets/combat/state_icons.png: a strip of 9x9 frames, in the order of StateIcons.Order, then armour, then led.
"""
import os
from PIL import Image

INK = {'.': (0, 0, 0, 0), '#': (0, 0, 0, 255), 'w': (255, 255, 255, 255),
       'r': (206, 0, 40, 255), 'o': (255, 122, 48, 255), 'y': (255, 233, 92, 255),
       'b': (38, 89, 200, 255), 'c': (134, 214, 255, 255), 'g': (31, 157, 77, 255),
       'l': (120, 240, 130, 255), 'p': (122, 53, 208, 255), 'v': (200, 140, 255, 255),
       's': (127, 138, 168, 255)}

ICONS = {
    'burn':      ["....#....", "...#o#...", "..#oo#.#.", ".#oro##o#", ".#orroor#", "#orryyrro", "#orywyro#", ".#oryyo#.", "..#####.."],
    'chill':     ["....#....", ".##.c.##.", ".#c#c#c#.", "..#ccc#..", "#cccwccc#", "..#ccc#..", ".#c#c#c#.", ".##.c.##.", "....#...."],
    'corrode':   ["....#....", "...#g#...", "...#g#...", "..#ggg#..", ".#gglgg#.", ".#glwgg#.", ".#gllgg#.", "..#ggg#..", "...###..."],
    'corroding': ["..#...#..", ".#l#.#l#.", ".#l###l#.", "#lll#lll#", "#lwlllwl#", "#lllllll#", ".#lglgl#.", "..#l#l#..", "...#.#..."],
    'freeze':    ["#########", "#ccccccc#", "#cwwcccc#", "#cwccccb#", "#cccccbb#", "#ccccbcb#", "#cccbccb#", "#cbbbbbb#", "#########"],
    'brittle':   ["#########", "#ccc#ccc#", "#cc#cccc#", "#ccc##cc#", "#cccc#cc#", "#c###ccc#", "#c#ccccc#", "#cc#cccc#", "#########"],
    'mark':      ["....#....", "..##r##..", ".#rr#rr#.", ".#r...r#.", "#r#.r.#r#", ".#r...r#.", ".#rr#rr#.", "..##r##..", "....#...."],
    'shieldown': ["##.....##", "#y##.##y#", "#yyy#yyy#", "#yy#.#yy#", "#yyy#yyy#", ".#y#.#y#.", ".#yy#yy#.", "..#y#y#..", "...#.#..."],
    'regen':     ["...###...", "...#l#...", "...#l#...", "####l####", "#lllllll#", "####l####", "...#l#...", "...#l#...", "...###..."],
    'hexed':     ["....#....", "...#v#...", "..#vpv#..", ".#vpppv#.", "#vppwppv#", ".#vpppv#.", "..#vpv#..", "...#v#...", "....#...."],
    'frostburn': ["....#....", "...#c#...", "..#cc#.#.", ".#cbc##o#", ".#cbboor#", "#cbbyyrro", "#cbywyro#", ".#cbyyo#.", "..#####.."],
    # Not a state: armour nothing has opened, and following the trail. Always last.
    'armour':    ["#########", "#wsssss##", "#ws#s#s##", "#wsssss##", "#wsssss##", "##wsss###", ".##wss##.", "..##s##..", "...###..."],
    'led':       ["..#####..", ".#vvvvv#.", "#vv###vv#", "#v#...#v#", "#v#.c.#v#", "#v#...#v#", "#vv###vv#", ".#vvvvv#.", "..#####.."],
}

out = Image.new('RGBA', (9 * len(ICONS), 9))
for i, (name, rows) in enumerate(ICONS.items()):
    assert len(rows) == 9 and all(len(r) == 9 for r in rows), name
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            out.putpixel((i * 9 + x, y), INK[ch])
os.makedirs('assets/combat', exist_ok=True)
out.save('assets/combat/state_icons.png')
