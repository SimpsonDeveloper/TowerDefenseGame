"""Draws the interface icons.

    python tools/art/ui_icons.py

Writes one PNG per icon to assets/ui/icons. Shown at twice their size, like every sprite.
"""
import os
from PIL import Image

INK = {'.': (0, 0, 0, 0), '#': (0, 0, 0, 255), 'w': (255, 255, 255, 255), 's': (177, 184, 230, 255),
       'd': (92, 98, 140, 255), 'y': (255, 233, 92, 255), 'o': (255, 122, 48, 255), 'r': (230, 57, 74, 255),
       'b': (58, 120, 255, 255), 'c': (134, 214, 255, 255), 'g': (46, 204, 113, 255), 'p': (169, 116, 255, 255)}

ICONS = {
    # what turrets, wards and charges are paid with
    'ore':     ["...........", "...#####...", "..#sssdd#..", ".#ssddddo#.", "#sdddddoyo#", "#sddoyyood#",
                "#ddoyoodd##", "#doyoddddd#", ".#ooddddd#.", "..#######..", "..........."],
    # crystals of any colour
    'crystal': ["....###....", "...#wsw#...", "..#wwssy#..", ".#cwwssyy#.", ".#ccwsyyo#.", ".#bccsyor#.",
                ".#bbcsorr#.", "..#bbprr#..", "...#bpr#...", "....#p#....", ".....#....."],
    # 16 across, so it fills a tool button at exactly four times its size
    'hand':    [".....##.........", "....#ww#........", "....#ww#........", "....#ww#........", "....#ww##.......",
                "....#ww#w##.....", "....#ww#w#w##...", "..##.ww#w#w#w#..", ".#ww#wwwwwwww#..", ".#www#wwwwwww#..",
                "..#wwwwwwwwww#..", "...#wwwwwwwws#..", "....#wwwwwws#...", ".....#sssss#....", "......#####.....",
                "................"],
    'lattice': [".....#.....", "....#r#....", "....#r#....", "...#rrr#...", "...#rrr#...", "..#######..",
                "..#y#p#c#..", ".#yy#p#cc#.", ".#yyy#ccc#.", "#yyyy#cccc#", "###########"],
    'ward':    ["...#####...", "..#ppppp#..", ".#pp###pp#.", "#pp#...#pp#", "#p#..#..#p#", "#p#.#w#.#p#",
                "#p#..#..#p#", "#pp#...#pp#", ".#pp###pp#.", "..#ppppp#..", "...#####..."],
    'core':    ["...#####...", "..#bbwcc#..", ".#bbbwccc#.", "#bbb###ccc#", "#bb#www#cc#", "#ww#www#ww#",
                "#rr#www#yy#", "#rrr###yyy#", ".#rrrwyyy#.", "..#rrwyy#..", "...#####..."],
    # points down; the tutorial turns it
    'arrow':   ["...#####...", "...#yyy#...", "...#yyy#...", "...#yyy#...", "####yyy####", "#yyyyyyyyy#",
                ".#yyyyyyy#.", "..#yyyyy#..", "...#yyy#...", "....#y#....", ".....#....."],
    'lock':    ["...#####...", "..#sssss#..", "..#s###s#..", "..#s#.#s#..", ".#########.", ".#yyyyyyy#.",
                ".#yyy#yyy#.", ".#yyy#yyy#.", ".#yyyyyyy#.", ".#########.", "..........."],
}

os.makedirs('assets/ui/icons', exist_ok=True)
for name, rows in ICONS.items():
    size = len(rows)
    assert all(len(r) == size for r in rows), name
    out = Image.new('RGBA', (size, size))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row): out.putpixel((x, y), INK[ch])
    out.save(f'assets/ui/icons/{name}.png')
