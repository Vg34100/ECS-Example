# Authoring aid for THORNVALE's open overworld: builds the 120x70 tile map and writes Data/TdWorld.OverworldMap.cs.
#   python tools/thornvale-overworld.py Mechanics/TopDown/Data/TdWorld.OverworldMap.cs [--print]
# Edit this file, not the generated .cs. Legend: Mechanics/TopDown/Data/TdTiles.cs ('v' = one-way ledge, hop south).
import sys, random

W, H = 120, 70
g = [['T'] * W for _ in range(H)]
chests, npcs, signs, wares, warps = {}, {}, {}, {}, {}
regions = []
winds = []   # (x, y, w, h, fx, fy): wind zones in tiles, force in px/s (round 3, HEFT: feather rides them)

def put(x, y, ch):
    if 0 <= x < W and 0 <= y < H: g[y][x] = ch
def fill(x0, y0, x1, y1, ch):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1): put(x, y, ch)
def stamp(x, y, rows):
    for j, r in enumerate(rows):
        for i, ch in enumerate(r):
            if ch != ' ': put(x + i, y + j, ch)
def chest(x, y, what): put(x, y, 'C'); chests[(x, y)] = what
def npc(x, y, who): put(x, y, 'N'); npcs[(x, y)] = who
def sign(x, y, text): put(x, y, 's'); signs[(x, y)] = text
def stairs(x, y, area, tx, ty, ch='>'): put(x, y, ch); warps[(x, y)] = (area, tx, ty)
def region(name, x0, y0, x1, y1, tint): regions.append((name, x0, y0, x1, y1, tint))

rng = random.Random(7)
def scatter(x0, y0, x1, y1, ch, chance, on='.'):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            if g[y][x] == on and rng.random() < chance: g[y][x] = ch
def clump(x, y, rows, ch='T'):
    for j, r in enumerate(rows):
        for i, c in enumerate(r):
            if c == 'X': put(x + i, y + j, ch)

# ------------------------------------------------------------------ ground: open areas, then water, cliffs, trees
fill(2, 2, 43, 20, '.')      # marsh (and the lake's west shore)
fill(44, 2, 79, 20, '.')     # lake basin + south shore
fill(82, 2, 117, 17, '.')    # cliff plateau
fill(2, 25, 33, 45, '.')     # west woods
fill(34, 25, 69, 45, '.')    # village
fill(70, 20, 117, 45, '.')   # east road + rootcellar gate
fill(2, 46, 33, 59, '.')     # glade
fill(34, 46, 69, 59, '.')    # village green
fill(70, 46, 117, 59, '.')   # fields
fill(1, 60, 118, 66, '.')    # shore
fill(0, 67, 119, 69, '~')    # the sea
fill(0, 62, 119, 66, ':')    # sand
fill(0, 62, 1, 66, 'T'); fill(118, 62, 119, 66, 'T')

# The lake (rounded) and the river leaving it to the west.
for y in range(2, 17):
    inset = 2 if y in (2, 16) else 1 if y in (3, 15) else 0
    fill(44 + inset, y, 77 - inset, y, '~')
fill(0, 21, 47, 24, '~')
fill(44, 2, 45, 4, 'T'); fill(76, 2, 77, 4, 'T')        # the lake's far corners: no walking around it
fill(44, 15, 47, 20, '~')

# Cliffs: the plateau's west wall and south face (2 rows), a ramp in the east, a ledge drop, the cliff cave.
fill(80, 0, 81, 19, '#')
fill(80, 18, 117, 19, '#')
fill(113, 18, 115, 19, ':')                    # the ramp up
fill(98, 18, 105, 18, 'v'); fill(98, 19, 105, 19, '.')   # one-way ledge: hop down from the plateau to the road
fill(86, 20, 90, 21, '#'); stairs(88, 20, 'cliff', 9, 7); put(88, 21, '%')   # a buttress with a cracked face: the cliff cave (BLAST SEEDS)

# Separating tree bands between regions, with gaps (the paths).
fill(32, 25, 35, 45, 'T'); fill(32, 34, 35, 37, '.')       # woods | village
fill(68, 22, 71, 45, 'T'); fill(68, 31, 71, 34, '.')       # village | east road
fill(2, 44, 33, 47, 'T'); fill(14, 44, 17, 47, '.')        # woods | glade
fill(34, 44, 69, 47, 'T'); fill(50, 44, 55, 47, ':')       # village | green (the main road)
fill(70, 44, 117, 47, 'T'); fill(84, 44, 87, 47, '.')      # east road | fields
fill(32, 46, 35, 59, 'T'); fill(32, 51, 35, 54, '.')       # glade | green
fill(68, 46, 71, 59, 'T'); fill(68, 52, 71, 55, '.')       # green | fields
fill(1, 58, 118, 61, 'T')                                  # the dune trees above the shore
fill(24, 58, 27, 61, '.'); fill(52, 58, 55, 61, ':'); fill(92, 58, 95, 61, '.')
fill(94, 22, 97, 41, 'T'); fill(94, 27, 97, 30, '.')       # east road | rootcellar gate
fill(98, 41, 101, 45, 'T')
fill(98, 44, 101, 47, '.'); fill(98, 45, 101, 45, 'B')    # brittle rock: fields -> rootcellar gate shortcut (DASH BOOTS)
fill(97, 44, 97, 47, 'T'); fill(102, 44, 102, 47, 'T')
fill(98, 48, 101, 50, '.')
fill(70, 20, 79, 21, 'T'); fill(72, 20, 75, 21, '.')       # lake shore | east road
fill(48, 21, 67, 24, '.')                                  # river-bank meadow: village -> lake shore
fill(48, 21, 49, 24, 'T'); fill(64, 21, 67, 22, 'T')

# ------------------------------------------------------------------ MIRE MARSH (north-west, across the river)
region('MIRE MARSH', 0, 0, 43, 20, (74, 130, 98))
for (x, y, rows) in [
    (4, 12, ['~~~~~ ', '~~~~~~', ' ~~~~~']), (20, 4, [' ~~~~ ', '~~~~~~', '~~~~~~', ' ~~~~ ']),
    (27, 13, ['~~~~~~~', '~~~~~~~~', ' ~~~~~~']), (35, 3, ['~~~~', '~~~~', '~~~']), (16, 16, ['~~~~', ' ~~~~'])]:
    stamp(x, y, rows)
clump(2, 2, ['XXX', 'XX', 'X']); clump(30, 2, ['XXXX', 'XXX']); clump(38, 9, ['XX', 'XXX', 'XX'])
# The temple gate: a stone front with a cracked door (BLAST SEEDS) and the stairs behind it.
stamp(6, 3, [
    '##########',
    '#**....**#',
    '#...>....#',
    '#........#',
    '#*......*#',
    '####%%####'])
stairs(10, 5, 'd2', 9 + 20, 7 + 20)            # MIRE TEMPLE entry room (1,2) tile (9,7)
sign(13, 10, 'MIRE TEMPLE. THE DOOR IS CRACKED STONE.')
put(40, 19, 'P')                                # hook post: the river shortcut back to the village
scatter(2, 2, 43, 20, ',', 0.07)
for (x, y, ch) in [(9, 13, 'm'), (24, 10, 'm'), (31, 6, 'f'), (14, 18, 'm'), (36, 15, 'f'), (28, 18, 'u'), (40, 6, 'm')]:
    put(x, y, ch)
# Marsh secret: a ring of bushes hiding stairs to a flooded cellar (glints).
stamp(23, 15, ['ooo', 'oOo', 'ooo']); warps[(24, 16)] = ('marshcellar', 9, 7)

# ------------------------------------------------------------------ THE LAKE (north)
region('THE LAKE', 44, 0, 79, 20, (96, 160, 82))
# Shrine island: statues, the pedestal, a post on its south tip (VINE HOOK).
fill(55, 5, 65, 10, '.'); fill(59, 11, 61, 12, '.')
stamp(55, 5, [
    '***********',
    '*.........*',
    '*....W....*',
    '*.........*',
    '*.F.....F.*',
    '**.......**'])
put(60, 11, 'P')
fill(48, 17, 66, 20, '.')
put(61, 18, 'P')                                # shore post: hook back from the island
# The islet in the north-east (heart piece), hook posts on it and on the east shore.
fill(71, 4, 74, 6, '.'); put(73, 5, 'P'); put(72, 5, 'h'); put(79, 5, 'P')
fill(78, 2, 79, 20, '.'); put(79, 5, 'P')
npc(56, 19, 'fisher')
sign(52, 19, 'THE LAKE SHRINE. NOBODY CROSSES SINCE THE BRIDGE FELL.')
scatter(48, 17, 79, 20, 'F', 0.05)
put(70, 18, 'm')

# ------------------------------------------------------------------ HIGH CLIFFS (north-east plateau)
region('HIGH CLIFFS', 80, 0, 119, 19, (150, 150, 128))
fill(82, 2, 117, 17, '.')
# The old ruins: statues in rows, guards.
for y in (4, 7, 10, 13):
    for x in (85, 89, 93, 97):
        put(x, y, '*')
for (x, y, ch) in [(87, 6, 'g'), (95, 12, 'g'), (91, 9, 'k'), (103, 5, 'p'), (110, 13, 'm'), (101, 14, 'k')]:
    put(x, y, ch)
# Hermit's nook behind brittle rock (DASH BOOTS).
stamp(106, 2, [
    '############',
    '#....>.....#',
    '#..........#',
    '#..........#',
    '#####BBB####'])
warps[(111, 3)] = ('hermit', 9, 7)
fill(106, 7, 117, 7, '.')
clump(82, 15, ['XXX', 'XX']); clump(114, 10, ['XXX', 'XXX', ' X'])
scatter(82, 2, 117, 17, ',', 0.04)
sign(112, 17, 'HIGH CLIFFS. THE LEDGE WEST OF HERE DROPS TO THE ROAD.')

# ------------------------------------------------------------------ WEST WOODS (west, south of the river)
region('WEST WOODS', 0, 21, 33, 45, (58, 120, 62))
fill(22, 21, 25, 24, '=')                        # the old bridge
fill(22, 25, 25, 25, 'B')                        # brittle rock across its south end (DASH BOOTS)
for (x, y, rows) in [
    (3, 26, ['XXXX', 'XXX', 'XX']), (12, 26, ['XX', 'XXX']), (28, 27, ['XXX', 'XXXX', 'XXX']),
    (4, 36, ['XXX', 'XXXX', 'XXX', 'XX']), (13, 39, ['XXX', 'XXX']), (26, 36, ['XX', 'XXX', 'XXX', 'XX']),
    (18, 27, ['XX', 'XX'])]:
    clump(x, y, rows)
# A rock outcrop with a cracked face: the woods cave (BLAST SEEDS, heart piece).
stamp(5, 30, ['######', '##>###', '##%###'])
warps[(7, 31)] = ('woodcave', 9, 7)
# Bush maze with a chest in the middle (sword).
stamp(16, 32, [
    'ooooooooo',
    'o...o...o',
    'o.o.o.o.o',
    'o.o...o.o',
    'o.ooCoo.o',
    'o.......o',
    'oooo.oooo'])
chests[(20, 36)] = 'glints:30'
sign(27, 32, 'WEST: THE OLD BRIDGE TO THE MARSH. BRITTLE ROCK BLOCKS IT.')
scatter(2, 25, 31, 43, ',', 0.08)
for (x, y, ch) in [(10, 28, 'm'), (24, 30, 'b'), (11, 35, 'm'), (29, 41, 'b'), (8, 42, 'u'), (22, 42, 'm')]:
    put(x, y, ch)

# ------------------------------------------------------------------ THORNVALE VILLAGE (center)
region('THORNVALE VILLAGE', 34, 21, 69, 45, (104, 168, 80))
stamp(37, 27, [
    'RRRRRR',
    'RRRRRR',
    'HHHHHH',
    'HHHHHH'])
stamp(55, 26, [
    'RRRRRRR',
    'RRRRRRR',
    'HHHHHHH',
    'HHH>HHH'])
warps[(58, 29)] = ('shop', 9, 7)
sign(60, 31, 'THE SHOP. DASH BOOTS, HEART PIECES, TONICS.')
stamp(61, 36, [
    'RRRRR',
    'RRRRR',
    'HHHHH'])
stamp(37, 37, [
    'RRRR',
    'RRRR',
    'HHHH'])
# The well square.
stamp(50, 34, [
    '::::::',
    ':*~~*:',
    ':~~~~:',
    ':*~~*:',
    '::::::'])
npc(47, 33, 'elder')
fill(51, 39, 54, 43, ':'); fill(36, 35, 49, 36, ':'); fill(56, 35, 67, 36, ':'); fill(51, 25, 54, 33, ':')
put(41, 26, 'P')                                 # hook post on the village bank (river shortcut)
scatter(34, 25, 67, 43, 'F', 0.035)
sign(44, 41, 'THORNVALE VILLAGE. THE ELDER LIVES BY THE WELL.')

# ------------------------------------------------------------------ EAST ROAD + HIGH CLIFF FOOT
region('EAST ROAD', 70, 20, 97, 45, (118, 170, 82))
fill(72, 32, 93, 33, ':'); fill(84, 20, 85, 32, ':')
npc(80, 30, 'scout')
sign(76, 30, 'EAST: THE ROOTCELLAR. NORTH: THE HIGH CLIFFS, UP THE RAMP.')
clump(74, 24, ['XXX', 'XX']); clump(88, 38, ['XXX', 'XXXX', 'XXX']); clump(76, 38, ['XX', 'XXX'])
scatter(72, 22, 93, 43, ',', 0.06)
for (x, y, ch) in [(78, 26, 'm'), (90, 27, 'b'), (82, 40, 'm'), (92, 36, 'm')]:
    put(x, y, ch)

# ------------------------------------------------------------------ ROOTCELLAR GATE (east)
region('ROOTCELLAR GATE', 98, 20, 119, 45, (140, 150, 92))
fill(98, 20, 117, 43, '.')
fill(113, 20, 115, 21, ':'); fill(98, 28, 113, 29, ':')
stamp(102, 31, [
    '#########',
    '##..*..##',
    '#*..>..*#',
    '##.....##',
    '###...###'])
stairs(106, 33, 'd1', 9 + 20, 7 + 20)
sign(110, 37, 'THE ROOTCELLAR.')
clump(112, 24, ['XXXX', 'XXX']); clump(99, 38, ['XXX', 'XX'])
scatter(98, 21, 117, 43, ',', 0.05)
for (x, y, ch) in [(104, 24, 'm'), (111, 40, 'm'), (101, 26, 'p')]:
    put(x, y, ch)

# ------------------------------------------------------------------ THE GLADE (south-west)
region('THE GLADE', 0, 46, 33, 59, (110, 184, 86))
stamp(6, 48, [
    '  ~~~~~~~~~~   ',
    ' ~~~~~~~~~~~~~ ',
    '~~~~~~~~~~~~~~~',
    '~~~~~~~...~~~~~',
    '~~~~~~~...~~~~~',
    '~~~~~~~...~~~~~',
    '~~~~~~~~~~~~~~~',
    ' ~~~~~~~~~~~~~ '])
put(13, 52, 'h'); put(14, 52, 'P')               # islet: heart piece + post
put(13, 57, 'P')                                 # shore post (hook back)
# Sinkhole: a platform ringed by short pits (DASH BOOTS jumps them).
stamp(23, 48, [
    '^^^^^^^',
    '^^^^^^^',
    '^^...^^',
    '^^.C.^^',
    '^^...^^',
    '^^^^^^^',
    '^^^^^^^'])
chests[(26, 51)] = 'piece'
scatter(2, 46, 31, 57, ',', 0.07)
for (x, y, ch) in [(4, 57, 'm'), (20, 56, 'm'), (19, 57, 'u')]:
    put(x, y, ch)

# ------------------------------------------------------------------ VILLAGE GREEN (start)
region('VILLAGE GREEN', 34, 46, 69, 59, (98, 160, 76))
sign(49, 49, 'THORNVALE. THE VILLAGE IS NORTH. CUT TALL GRASS AND BUSHES WITH YOUR SWORD TO FIND GLINTS.')
fill(51, 48, 54, 57, ':')
for (x, y) in [(40, 49), (41, 49), (60, 52), (61, 52), (44, 55), (64, 56), (38, 53)]:
    put(x, y, 'o')
scatter(36, 48, 67, 57, ',', 0.09)
put(45, 51, 'm'); put(62, 48, 'm')
put(52, 50, '@')

# ------------------------------------------------------------------ THE FIELDS (south-east)
region('THE FIELDS', 70, 46, 119, 59, (130, 176, 84))
# The south ruins: statues and a bush that hides stairs (buried room).
stamp(78, 50, [
    '*.......*',
    '...oOo...',
    '*..ooo..*'])
warps[(82, 51)] = ('ruins', 9, 7)
fill(72, 53, 116, 53, ':')
clump(104, 48, ['XXX', 'XXXX']); clump(110, 55, ['XX', 'XXX'])
scatter(72, 48, 117, 57, ',', 0.08)
for (x, y, ch) in [(76, 56, 'p'), (90, 49, 'm'), (98, 55, 'k'), (108, 51, 'p'), (115, 57, 'm'), (86, 56, 'g')]:
    put(x, y, ch)

# ------------------------------------------------------------------ THE SHORE (south)
region('THE SHORE', 0, 60, 119, 69, (196, 182, 128))
for x in (10, 40, 66, 88):
    stamp(x, 63, ['##', '###'])
# The east cove behind brittle rock (heart piece).
fill(111, 62, 111, 66, 'B'); fill(112, 62, 118, 66, ':')
chest(115, 63, 'piece')
for (x, y, ch) in [(30, 64, 'w'), (78, 65, 'w'), (58, 63, 'm'), (100, 64, 'm')]:
    put(x, y, ch)


# ------------------------------------------------------------------ ROUND 3: THE MILLRACE + the spots the HEFT CHARM opens
# The old mill on an island in the river (west of the old bridge): the river widens into a bay, hook posts on the woods
# bank and the island's south tip (VINE HOOK), stairs down to the MILLRACE (dungeon 3, HEFT CHARM).
fill(3, 19, 14, 20, '~'); fill(3, 25, 14, 26, '~')
stamp(5, 21, [
    '########',
    '#..>...#',
    '#...P..#',
    '........'])
stairs(8, 22, 'd3', 9 + 20, 7 + 20)            # MILLRACE entry room (1,2) tile (9,7)
fill(8, 27, 12, 28, '.'); put(10, 28, 'P')       # bank post: hook back from the island
sign(12, 28, 'THE OLD MILL. A HOOK WOULD REACH THE POST ON ITS ISLAND.')
# SUNKEN CHEST: on the lake bed west of the shrine island. Only STONE walks down there.
stamp(49, 9, ['*~*', '~C~', '*~*'])
chests[(50, 10)] = 'piece'
# HEAVY GATE (the fields): a walled nook behind a gate; push the boulder onto the heavy plate (only STONE moves it).
stamp(106, 49, [
    '########',
    '#..C...#',
    '#......#',
    '###II###'])
chests[(109, 50)] = 'piece'
fill(102, 54, 109, 56, '.'); put(104, 55, 'Q'); put(108, 55, 'Y')
sign(102, 57, 'A HEAVY PLATE. NOBODY HERE CAN MOVE THAT BOULDER.')
# UPDRAFT (high cliffs): wind over a chasm to a walled ledge (FEATHER rides it, STONE drops).
stamp(98, 9, [
    '##########',
    '..^^^^^.C#',
    '..^^^^^..#',
    '..^^^^^..#',
    '##########'])
chests[(106, 10)] = 'glints:60'
winds.append((99, 10, 6, 3, 75, 0))

# ------------------------------------------------------------------ checks + output
rows = [''.join(r) for r in g]
assert len(rows) == H and all(len(r) == W for r in rows)
for (x, y), w in warps.items():
    assert rows[y][x] in '>O', (x, y, rows[y][x])
for (x, y) in chests: assert rows[y][x] == 'C', (x, y)
for (x, y) in npcs: assert rows[y][x] == 'N', (x, y)
for (x, y) in signs: assert rows[y][x] == 's', (x, y)

if '--print' in sys.argv:
    print('\n'.join(rows))

if len(sys.argv) > 1 and not sys.argv[1].startswith('--'):
    def cs(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    out = []
    out.append('// <auto-generated> by tools/thornvale-overworld.py: edit the generator, not this file. </auto-generated>')
    out.append('using Microsoft.Xna.Framework;')
    out.append('')
    out.append('namespace ECS_Base.Mechanics.TopDown.Data')
    out.append('{')
    out.append('    public static partial class TdWorld')
    out.append('    {')
    out.append('        /// <summary>THE VALE as one open map (120x70 tiles), sliced into 20x10 chunks when it loads.</summary>')
    out.append('        private static readonly string[] OverworldRows =')
    out.append('        {')
    for r in rows: out.append('            ' + cs(r) + ',')
    out.append('        };')
    out.append('')
    out.append('        private static void OverworldData(TdOpenMap m)')
    out.append('        {')
    for (x, y), w in sorted(chests.items(), key=lambda kv: (kv[0][1], kv[0][0])): out.append(f'            m.Chests[new Point({x}, {y})] = {cs(w)};')
    for (x, y), w in sorted(npcs.items(), key=lambda kv: (kv[0][1], kv[0][0])): out.append(f'            m.Npcs[new Point({x}, {y})] = {cs(w)};')
    for (x, y), w in sorted(signs.items(), key=lambda kv: (kv[0][1], kv[0][0])): out.append(f'            m.Signs[new Point({x}, {y})] = {cs(w)};')
    for (x, y), (a, tx, ty) in sorted(warps.items(), key=lambda kv: (kv[0][1], kv[0][0])):
        out.append(f'            m.Warps[new Point({x}, {y})] = new TdWarp({cs(a)}, new Point({tx}, {ty}));')
    for (x, y, w, h, fx, fy) in winds:
        out.append(f'            m.Winds.Add((new Rectangle({x}, {y}, {w}, {h}), new Vector2({fx}f, {fy}f)));')
    for (name, x0, y0, x1, y1, (r, gg, b)) in regions:
        out.append(f'            m.Regions.Add(new TdRegion({cs(name)}, new Rectangle({x0}, {y0}, {x1 - x0 + 1}, {y1 - y0 + 1}), new Color({r}, {gg}, {b})));')
    out.append('        }')
    out.append('    }')
    out.append('}')
    open(sys.argv[1], 'w', newline='\r\n').write('\n'.join(out) + '\n')
    print('wrote', sys.argv[1])
