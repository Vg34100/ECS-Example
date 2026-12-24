#!/usr/bin/env python3
"""GARDEN CREW: paints the round-3 creature / loot tiles into Content/GardenCrew/n64_atlas.png (512 px, 32 px tiles).

Tiles 0-55 came from the original Blockbench scene script and are never touched. This script repaints tiles 56+ in the
same style (vertical gradient + noise + small painted details), deterministic (seeded), so running it twice gives the
same PNG. Tile indices must match GardenAtlas.cs. Usage: python3 tools/garden-atlas-tiles.py [--check]
"""
import os, sys
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ATLAS = os.path.join(HERE, '..', 'Content', 'GardenCrew', 'n64_atlas.png')
T, S, FIRST = 32, 512, 56

seed = 977
def rand():
    global seed
    seed = (seed * 16807) % 2147483647
    return (seed - 1) / 2147483646

def hexc(h): return [int(h[1:3], 16), int(h[3:5], 16), int(h[5:7], 16)]
def lerp(a, b, t): return a + (b - a) * t

TILES = []  # (name, top, bottom, noise, extra)
def tile(name, top, bottom, noise, extra=None): TILES.append((name, top, bottom, noise, extra))

def speck(colors, n, size=1):
    def f(set_, r):
        for _ in range(n):
            x, y = int(r() * T), int(r() * T); c = colors[int(r() * len(colors))]
            for a in range(size):
                for b in range(size): set_(x + a, y + b, c, .8)
    return f
def hband(y0, y1, c, a):
    def f(set_, r):
        for y in range(y0, y1):
            for x in range(T): set_(x, y, c, a)
    return f
def vline(x, c, a):
    def f(set_, r):
        for y in range(T): set_(x, y, c, a)
    return f
def all_(*fs):
    def f(set_, r):
        for g in fs: g(set_, r)
    return f
def spots(c, n, w, h, a=.9):
    def f(set_, r):
        for _ in range(n):
            x, y = 2 + int(r() * (T - w - 4)), 2 + int(r() * (T - h - 4))
            for i in range(w):
                for j in range(h):
                    if (i in (0, w - 1)) and (j in (0, h - 1)): continue
                    set_(x + i, y + j, c, a)
    return f
def sheen(y0, c, a):
    def f(set_, r):
        for x in range(T):
            y = y0 + int(abs(x - 16) * .25)
            set_(x, y, c, a); set_(x, y + 1, c, a * .6)
    return f
def rings(c, a, every):
    def f(set_, r):
        for y in range(0, T, every):
            for x in range(T): set_(x, y, c, a); set_(x, y + 1, c, a * .5)
    return f
def eye_spot(cx, cy, rad, outer, inner):
    def f(set_, r):
        for y in range(T):
            for x in range(T):
                d = ((x - cx) ** 2 + (y - cy) ** 2) ** .5
                if d < rad: set_(x, y, inner if d < rad * .5 else outer, .9)
    return f
def ticks(c):
    def f(set_, r):
        import math
        for k in range(12):
            a = k / 12 * math.tau
            for s in range(10, 14):
                set_(16 + int(math.cos(a) * s), 16 + int(math.sin(a) * s), c, .85)
    return f
def hatch(c, a):
    def f(set_, r):
        for y in range(T):
            for x in range(T):
                if (x + y) % 6 == 0 or (x - y) % 6 == 0: set_(x, y, c, a)
    return f
def strands(c, a):
    def f(set_, r):
        for k in range(9):
            x0 = r() * T
            for y in range(T): set_(int(x0 + (y - 16) * .25) % T, y, c, a)
    return f
def rivets(c):
    def f(set_, r):
        for y in (4, 27):
            for x in range(3, T, 7): set_(x, y, c, .9); set_(x + 1, y, c, .6)
        for x in range(T): set_(x, 15, '#1c2030', .5)
    return f

# -- creatures (56..) -----------------------------------------------------------------------------
tile('mite',       '#c25a44', '#7e2e26', 10, all_(sheen(6, '#f0a088', .55), speck(['#5a2018'], 18)))
tile('mite_dark',  '#4a2620', '#2a1612', 8)
tile('bulb_petal', '#b05ac8', '#6a2e8a', 8, all_(vline(15, '#e0a0f0', .6), vline(16, '#d090e8', .4), speck(['#4a1e60'], 14)))
tile('bulb_mouth', '#f4d8e0', '#c87890', 6, all_(hband(0, 4, '#fff8f0', .9), spots('#ffffff', 5, 3, 3, .7)))
tile('beetle',     '#2e8a96', '#1a4c5a', 10, all_(sheen(5, '#a0e8e8', .6), vline(15, '#103038', .7), speck(['#1e6670'], 20)))
tile('beetle_dark','#26343c', '#141c22', 8)
tile('grub',       '#cad85a', '#94a83a', 10, all_(rings('#7a8a2a', .45, 8), speck(['#e8f090'], 12)))
tile('grub_dark',  '#6a7430', '#444c1e', 8)
tile('moth_wing',  '#b4a8cc', '#7c6c98', 10, all_(eye_spot(16, 18, 7, '#4a3a66', '#f0d878'), hband(29, 32, '#5a4c74', .6)))
tile('moth_fur',   '#d0c8dc', '#9a90ae', 18, speck(['#f0eaf6', '#7a7090'], 40))
tile('iron',       '#6e7a9c', '#40486a', 10, all_(rivets('#a8b0c8'), speck(['#6c7898'], 16)))
tile('iron_dark',  '#3c4260', '#262a40', 8)
tile('horn',       '#f4ead4', '#bcaa88', 8, rings('#d0c0a0', .35, 7))
# -- loot -----------------------------------------------------------------------------------------
tile('acorn',      '#c8844a', '#8a5428', 8, sheen(8, '#f0c090', .55))
tile('acorn_cap',  '#8a6a46', '#5e4428', 10, hatch('#4a3420', .55))
tile('seed',       '#e8d49a', '#c0a060', 8, all_(vline(15, '#8a7040', .5), vline(16, '#a08850', .3)))
tile('gold',       '#ffe488', '#d09a2a', 8, sheen(7, '#fff8d8', .7))
tile('dial_face',  '#f8d878', '#d8a838', 6, ticks('#7a5418'))
tile('silver',     '#e4e8ee', '#9aa2b0', 6, all_(spots('#7e8696', 14, 2, 2, .6), sheen(5, '#ffffff', .6)))
tile('glass',      '#9ae4ff', '#3c8ccc', 8, all_(sheen(6, '#ffffff', .75), speck(['#e8faff'], 6, 2)))
tile('brass',      '#e8b45a', '#a8742a', 8, all_(sheen(6, '#fff0c0', .6), speck(['#8a5a20'], 10)))
tile('thread',     '#e8789a', '#b04468', 6, rings('#ffb0c8', .5, 3))
tile('coin',       '#d8bc6a', '#94783a', 12, all_(eye_spot(16, 16, 9, '#b09850', '#c8ac60'), speck(['#6a5426'], 16)))
tile('cocoon',     '#f8efd8', '#d0bc98', 8, strands('#fffaf0', .5))
# -- round 4: the three new helpers, fairy loot, new landmarks (80..) -----------------------------
tile('red_cloth',  '#f45a44', '#cc3a2a', 10, all_(hatch('#c03424', .35), sheen(5, '#ff8a70', .45)))
tile('red_dark',   '#8a2218', '#5a140e', 8)
tile('cotton',     '#fbf6ea', '#ddd2bc', 10, all_(spots('#ffffff', 10, 4, 4, .6), speck(['#c8bca4'], 14)))
tile('hood_dark',  '#2a2224', '#141012', 6)
tile('leaf_cloak', '#7cc04a', '#4e9030', 10, all_(vline(15, '#a8d878', .55), hatch('#4a8a2a', .3)))
tile('staff',      '#8a5e36', '#5e3c1e', 8, all_(rings('#4a2e16', .4, 5), vline(10, '#a87a4a', .4)))
tile('pollen',     '#ffe25a', '#e8a828', 16, all_(spots('#fff6a8', 8, 3, 3, .8), speck(['#c88a18'], 24)))
tile('spore',      '#b8fff0', '#48c8b0', 8, all_(sheen(6, '#ffffff', .7), speck(['#e8fff8'], 10, 2)))
tile('hose',       '#4caa4c', '#2c742c', 8, all_(rings('#3a8a3a', .5, 6), sheen(6, '#a8e8a0', .5)))
tile('petal_pink', '#f6a8c8', '#d86a98', 8, all_(vline(15, '#ffd8e8', .6), speck(['#b84a78'], 10)))
tile('compost',    '#5a4228', '#2e2014', 22, speck(['#8a6a3a', '#6a7a2a', '#a8784a', '#2a1a0e'], 60, 2))
tile('boot',       '#6a4228', '#3e2414', 8, sheen(6, '#9a6a44', .4))

def paint(im):
    px = im.load()
    for k, (name, top, bottom, noise, extra) in enumerate(TILES):
        i = FIRST + k
        tx, ty = (i % 16) * T, (i // 16) * T
        a, b = hexc(top), hexc(bottom)
        buf = []
        for y in range(T):
            t = y / (T - 1)
            for x in range(T):
                n = (rand() - .5) * 2 * noise
                buf.append([lerp(a[0], b[0], t) + n, lerp(a[1], b[1], t) + n, lerp(a[2], b[2], t) + n])
        def set_(x, y, c, al=1.0):
            if x < 0 or y < 0 or x >= T or y >= T: return
            p = buf[y * T + x]; cc = hexc(c)
            for j in range(3): p[j] = lerp(p[j], cc[j], al)
        if extra: extra(set_, rand)
        for y in range(T):
            for x in range(T):
                p = buf[y * T + x]
                px[tx + x, ty + y] = tuple(max(0, min(255, round(v))) for v in p) + (255,)
    return im

def main():
    im = Image.open(ATLAS).convert('RGBA')
    assert im.size == (S, S)
    out = paint(im.copy())
    if '--check' in sys.argv:
        same = list(out.getdata()) == list(im.getdata())
        print('atlas up to date' if same else 'atlas differs: run without --check')
        sys.exit(0 if same else 1)
    out.save(ATLAS)
    for k, t in enumerate(TILES): print(FIRST + k, t[0])

if __name__ == '__main__':
    main()
