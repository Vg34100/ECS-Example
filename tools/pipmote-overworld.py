#!/usr/bin/env python3
"""PIP & MOTE overworld generator (round 4). Writes Mechanics/PipMote/Data/PipOverworld.Rows.cs.

A walkable tile map (16 px cells). Legend:
  .  grass (walk)          #  bramble wood (blocks)     ~  river (blocks)      ^  rocks (block)
  =  road (walk)           H  plank bridge (walk)       B  seed bridge (blocks until bought)
  W  waterfall (walk: the hidden way to MOONLIT FALLS)
  a..s  bramble gates (not c, f, t) (block until their requirement is met; see GATES)
  x y z  secret paths (block and look like wood until their secret exit is found; see GATES)
  f  flowers (walk, decor)  t  lone tree (blocks, decor)  c  cloud stone (walk, decor)
Spots (levels, shop, inn, home) are listed in SPOTS with their cell.
Usage: python3 tools/pipmote-overworld.py Mechanics/PipMote/Data/PipOverworld.Rows.cs [--check]
"""
import sys
from collections import deque

W, H = 100, 56
g = [['#'] * W for _ in range(H)]

def put(x, y, c):
    if 0 <= x < W and 0 <= y < H: g[y][x] = c
def fill(x0, y0, x1, y1, c):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1): put(x, y, c)
def blob(cx, cy, rx, ry, c='.'):
    for y in range(cy - ry, cy + ry + 1):
        for x in range(cx - rx, cx + rx + 1):
            if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0: put(x, y, c)
def road(points, c='='):
    for (x0, y0), (x1, y1) in zip(points, points[1:]):
        x, y = x0, y0
        while (x, y) != (x1, y1):
            if g[y][x] not in 'Hab cdefghijklmnxyzBW': put(x, y, c)
            if x != x1: x += 1 if x1 > x else -1
            elif y != y1: y += 1 if y1 > y else -1
        if g[y1][x1] not in 'HabcdefghijklmnxyzBW': put(x1, y1, c)

# ---- regions (grass clearings): (center x, y, radius x, y)
BLOBS = [
    (14, 46, 10, 6),   # MEADOW: home, 1-1, shop, inn
    (20, 27, 7, 5),    # CLOUD PLATEAU: 1-2
    (8, 14, 4, 3),     #   dive trial nook
    (41, 8, 5, 3),     #   S-1 nook (across the river)
    (45, 36, 7, 5),    # GUSTY RIDGE: 1-3
    (47, 22, 4, 3),    #   float trial nook
    (43, 50, 4, 3),    #   seed cellar nook
    (62, 40, 7, 5),    # SWITCH GROVE: 1-4
    (58, 27, 4, 3),    #   pound trial nook
    (55, 53, 4, 2),    #   S-2 nook
    (74, 18, 6, 5),    # HOLLOW: 1-5
    (88, 8, 4, 3),     #   climb trial nook
    (80, 34, 6, 4),    # LANTERN CAVE mouth: 1-6
    (92, 22, 4, 3),    #   S-3 nook
    (95, 44, 3, 3),    #   MOONLIT FALLS grotto (behind the waterfall)
    (78, 50, 6, 4),    # BRAMBLE DEN: 1-7
    (65, 50, 3, 2),    #   gauntlet nook
    (92, 52, 5, 3),    # THORNBACK'S arena
]
for b in BLOBS: blob(*b)
open_cells = {(x, y) for y in range(H) for x in range(W) if g[y][x] == '.'}

# ---- the river between the plateau and the ridge, and the falls on the east edge
for y in range(0, H):
    x = 31 + (y // 8) % 2
    put(x, y, '~'); put(x + 1, y, '~')
for y in range(0, H):
    if not (41 <= y <= 47): put(91, y, '~')
fill(92, 26, 99, 38, '~')
blob(92, 22, 4, 3)
for y in range(41, 48): put(91, y, 'W')

SPOTS = [
    ('home', 7, 46), ('1-1', 18, 45), ('shop', 11, 50), ('inn', 20, 50),
    ('1-2', 20, 27), ('C-1', 8, 14), ('S-1', 41, 8),
    ('1-3', 45, 36), ('C-2', 47, 22), ('X-1', 43, 50),
    ('1-4', 62, 40), ('C-4', 58, 27), ('S-2', 55, 53),
    ('1-5', 74, 18), ('C-3', 88, 8),
    ('1-6', 80, 34), ('S-3', 92, 22), ('S-4', 95, 44),
    ('1-7', 78, 50), ('X-2', 65, 50), ('1-B', 92, 52),
    ('bridge', 33, 48),
]
spot = {k: (x, y) for (k, x, y) in SPOTS}
GATES = {}
gate_letters = iter('abdeghijklmnopqrs')

def path_cells(points, vertical_first=False):
    cells = []
    for (x0, y0), (x1, y1) in zip(points, points[1:]):
        x, y = x0, y0
        cells.append((x, y))
        while (x, y) != (x1, y1):
            if vertical_first:
                if y != y1: y += 1 if y1 > y else -1
                else: x += 1 if x1 > x else -1
            else:
                if x != x1: x += 1 if x1 > x else -1
                else: y += 1 if y1 > y else -1
            cells.append((x, y))
    return cells

def link(points, key=None, secret=None, vertical_first=False):
    pts = [spot[p] if isinstance(p, str) else p for p in points]
    cells = path_cells(pts, vertical_first)
    for (x, y) in cells:
        c = g[y][x]
        if secret:
            if (x, y) not in open_cells: put(x, y, secret)
        elif c == '~': put(x, y, 'H')
        elif c in '#.t': put(x, y, '=')
    if secret:
        GATES[secret] = key
        return
    if key:
        corridor = [p for p in cells if p not in open_cells and g[p[1]][p[0]] == '=']
        if not corridor: raise SystemExit(f'no corridor for gate {key} on {points}')
        letter = next(gate_letters)
        x, y = corridor[len(corridor) // 2]
        put(x, y, letter)
        GATES[letter] = key

link(['home', '1-1']); link(['1-1', 'shop']); link(['1-1', 'inn'])
link(['1-1', (18, 36), '1-2'], '1-1', vertical_first=True)
link(['1-2', (8, 20), 'C-1'], '1-2')
link(['1-2', (28, 30), (38, 30), '1-3'], '1-2', vertical_first=True)
link([(24, 23), (24, 12), 'S-1'], secret='x', key='1-2*', vertical_first=True)
link(['S-1', (52, 8), (52, 30), (60, 30), (60, 36)], secret='u', key='S-1')
link(['1-3', '1-4'], '1-3')
link(['1-3', 'C-2'], '1-3', vertical_first=True)
link(['1-3', 'X-1'], '1-3', vertical_first=True)
link(['1-4', (66, 32), (66, 18), '1-5'], '1-4', vertical_first=True)
link(['1-4', (58, 33), 'C-4'], '1-4', vertical_first=True)
link([(60, 44), (60, 50), (55, 50), 'S-2'], secret='y', key='1-4*', vertical_first=True)
link(['S-2', (70, 53), (70, 44), (76, 44), (76, 37)], secret='v', key='S-2')
link(['1-5', (80, 18), (80, 30)], '1-5')
link(['1-5', (82, 14), (88, 14), 'C-3'], '1-5')
link(['1-6', (80, 42), '1-7'], '1-6', vertical_first=True)
link([(84, 31), (88, 31), (88, 22), 'S-3'], secret='z', key='1-6*')
link([(85, 36), (88, 36), (88, 44), (90, 44)])                     # to the falls: the waterfall is the hidden way in
link(['1-7', 'X-2'], '1-7')
link(['1-7', (86, 51), '1-B'], '1-7')
# seed bridge shortcut: meadow <-> the seed cellar nook across the river (bought for seeds)
link([(24, 48), (39, 48)])
for x in range(W):
    if g[48][x] == 'H': put(x, 48, 'B')

# ---- decor (only on open grass, never on a road)
def deco(cells, c):
    for (x, y) in cells:
        if g[y][x] == '.': put(x, y, c)
deco([(9, 49), (11, 42), (23, 43), (14, 52), (5, 44), (16, 41)], 't')
deco([(7, 48), (8, 48), (15, 48), (21, 47), (24, 45), (12, 41), (13, 50), (6, 49)], 'f')
deco([(16, 25), (24, 25), (23, 30), (15, 29), (17, 31)], 'c')
for (_, x, y) in SPOTS:
    if g[y][x] in '#~^tfc': put(x, y, '.')

rows = [''.join(r) for r in g]

def walkable(c, met):
    if c in '.=HfcW': return True
    if c in GATES: return met(GATES[c])
    return False

def check():
    def reach(met):
        start = spot['home']; seen = {start}; q = deque([start])
        while q:
            x, y = q.popleft()
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                n = (x + dx, y + dy)
                if 0 <= n[0] < W and 0 <= n[1] < H and n not in seen and walkable(rows[n[1]][n[0]], met):
                    seen.add(n); q.append(n)
        return seen
    ok = True
    everything = reach(lambda k: True)
    for k, p in spot.items():
        if k == 'bridge': continue
        if p not in everything: print('UNREACHABLE', k); ok = False
    nothing = reach(lambda k: False)
    for k, p in spot.items():
        if p in nothing and k not in ('home', '1-1', 'shop', 'inn', 'bridge'): print('NOT GATED', k); ok = False
    # each main level opens only after the one before (or its secret alternative)
    order = ['1-1', '1-2', '1-3', '1-4', '1-5', '1-6', '1-7', '1-B']
    for i in range(1, len(order)):
        done = set(order[:i - 1])
        def met(key, done=done):
            return any(part in done for part in key.split('|'))
        if spot[order[i]] in reach(met): print('OPEN TOO EARLY', order[i]); ok = False
    print('overworld ok' if ok else 'overworld FAILED')
    return ok

def emit(path):
    out = ['// <auto-generated> by tools/pipmote-overworld.py: edit the generator, not this file.', '',
           'namespace ECS_Base.Mechanics.PipMote.Data', '{', '    public static partial class PipOverworld', '    {',
           f'        public const int Width = {W}, Height = {H};', '',
           '        public static readonly string[] Rows =', '        {']
    out += [f'            "{r}",' for r in rows]
    out += ['        };', '', '        /// <summary>Bramble gate / secret path char -> requirement key (see PipMapData.Meets).</summary>',
            '        public static readonly (char Cell, string Key)[] Gates =', '        {']
    out += [f"            ('{c}', \"{k}\")," for c, k in GATES.items()]
    out += ['        };', '', '        public static readonly (string Id, int X, int Y)[] Spots =', '        {']
    out += [f'            ("{k}", {x}, {y}),' for (k, x, y) in SPOTS]
    out += ['        };', '    }', '}', '']
    open(path, 'w', newline='\n').write('\n'.join(out))

if __name__ == '__main__':
    ok = check()
    if '--check' in sys.argv: sys.exit(0 if ok else 1)
    if len(sys.argv) > 1 and not sys.argv[1].startswith('--'): emit(sys.argv[1])
    if '--print' in sys.argv: print('\n'.join(rows))
