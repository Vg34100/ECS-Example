# Authoring aid for HIGHPINE's world: builds the island as text rows, checks it with a coarse reachability
# solver (gear chain, every collectible, gates closed before their gear) and writes Mechanics/Hike/Data/HikeWorldMap.cs.
#   python tools/highpine-world.py [Mechanics/Hike/Data/HikeWorldMap.cs] [--check] [--preview preview.png]
# --check (also run whenever the map is written): per-gear-stage reachability, softlocks, region coverage, and the
# SCREEN CHECK: every reachable screen (20 x 11.25 tiles) must have something to do on it (exit code 1 otherwise).
# Edit this file, not HikeWorldMap.cs. Legend: see HikeLegend in HikeTerrain.cs.
import os
import sys

W, H = 400, 190   # round 3: the old island keeps its coordinates (saves key tiles); new land east and below
SEA = 118  # top row of the sea

g = [['.'] * W for _ in range(H)]
SCREENS = []    # screen classes for HikeWorldMap.Screens (filled by --check)
spots = {}      # warp name -> (x, y) standing tile (feet on the tile below)
regions = []    # (name, x0, y0, x1, y1) first match wins (listed most specific first)


def put(x, y, c):
    if 0 <= x < W and 0 <= y < H:
        g[y][x] = c


def get(x, y):
    if x < 0 or x >= W or y >= H:
        return '#'
    if y < 0:
        return '.'
    return g[y][x]


def fill(x0, y0, x1, y1, c='#'):
    for y in range(min(y0, y1), max(y0, y1) + 1):
        for x in range(min(x0, x1), max(x0, x1) + 1):
            put(x, y, c)


def carve(x0, y0, x1, y1):
    fill(x0, y0, x1, y1, '.')


def poly(points, c='#'):
    """Fills a polygon (tile coords, tile centers tested, even-odd rule)."""
    ys = [p[1] for p in points]
    for y in range(max(0, int(min(ys))), min(H, int(max(ys)) + 1)):
        cy = y + .5
        xs = []
        n = len(points)
        for i in range(n):
            (x1, y1), (x2, y2) = points[i], points[(i + 1) % n]
            if (y1 <= cy < y2) or (y2 <= cy < y1):
                xs.append(x1 + (cy - y1) * (x2 - x1) / (y2 - y1))
        xs.sort()
        for k in range(0, len(xs) - 1, 2):
            for x in range(max(0, int(xs[k] + .5)), min(W, int(xs[k + 1] + .5))):
                put(x, y, c)


def surface(points, bottom=H - 1):
    """Solid from a polyline top (x, y) down to the bottom of the map."""
    poly(list(points) + [(points[-1][0], bottom + 1), (points[0][0], bottom + 1)])


def row(x0, x1, y, c):
    fill(x0, y, x1, y, c)


def stand(name, x, y, c=None):
    """A standing spot: tile (x, y) is open and the tile below is floor. Optional marker char."""
    if c:
        put(x, y, c)
    spots[name] = (x, y)


def ground_y(x, y_from=0):
    y = y_from
    while y < H and not solid_or_floor(get(x, y)):
        y += 1
    return y - 1


SOLID = set('#xX%')
SLOPES = set('/\\uUvV')
WATER = set('~oJ')


def solid_or_floor(c):
    return c in SOLID or c in SLOPES or c in '=R'


def region(name, x0, y0, x1, y1, first=False):
    """first=True: a pocket inside bigger regions (checked before them)."""
    if first:
        regions.insert(0, (name, x0, y0, x1, y1))
    else:
        regions.append((name, x0, y0, x1, y1))


# =====================================================================================================================
# Big masses (west to east). Profile points are (x, top row).
# =====================================================================================================================

# Sea everywhere below the sea line first (land overwrites it).
fill(0, SEA, W - 1, H - 1, '~')
fill(0, 131, W - 1, H - 1, '#')

# ---- SHORE + VILLAGE lowland (west foot)
surface([(6, 131), (7, 117), (16, 117), (22, 116), (28, 115), (33, 113), (40, 112), (64, 112)])

# ---- OLD WATCH (west peak). West face is a staircase of cliffs (claws); forest shelf on its west shoulder; east
# face is the tall smooth west wall of the updraft canyon.
surface([(64, 112), (64, 107), (67, 107), (67, 103), (70, 103), (70, 99), (73, 99), (73, 95), (76, 95), (76, 91),
         (79, 91), (79, 88), (96, 88),                        # FOREST shelf
         (96, 84), (99, 84), (99, 80), (101, 78), (101, 74), (103, 72), (103, 68), (105, 66), (105, 62),
         (107, 60), (107, 56), (109, 54), (109, 50), (111, 48), (111, 42), (114, 42),  # OLD WATCH top
         (114, 106), (124, 106)])                             # canyon floor

# East cliffs: ten 6-tile walls with 2-tile ledges from the orchard (row 52) down to the east beach (row 112).
EAST_STAIRS = []
for k in range(11):
    EAST_STAIRS += [(238 + 2 * k, 52 + 6 * k), (240 + 2 * k, 52 + 6 * k)]
    if k < 10:
        EAST_STAIRS.append((240 + 2 * k, 58 + 6 * k))

# ---- SUMMIT MASSIF: high terrace, the summit block (smooth walls; the way up is the chimney inside), snow col,
# GALE RIDGE, then the long east slope (meadow, orchard) down to the east beach and the dock.
surface([(124, 106), (124, 58), (152, 58),                                       # HIGH TERRACE
         (152, 22), (155, 20), (157, 18), (159, 15), (161, 12), (163, 9), (165, 7), (167, 5), (170, 5),
         (172, 7), (174, 10), (176, 13), (178, 14), (178, 44),                     # SUMMIT block
         (196, 44),                                                                # SNOW COL
         (198, 41), (200, 38), (202, 35), (204, 32), (206, 29), (208, 27), (211, 27), # GALE RIDGE top
         (211, 30), (213, 30), (213, 34), (216, 36), (220, 38), (222, 41), (226, 41), # MEADOW upper shelf
         (226, 46), (228, 48), (230, 51), (232, 52)] + EAST_STAIRS + [(266, 112), (266, 131), (270, 131)])

# =====================================================================================================================
# Helpers for features
# =====================================================================================================================

def floor_under(x, y_from):
    """First open tile with floor below it, scanning down from y_from in column x."""
    y = max(0, y_from)
    while y < H - 1:
        if not solid_or_floor(get(x, y)) and get(x, y) not in WATER and (solid_or_floor(get(x, y + 1))):
            return y
        y += 1
    raise SystemExit(f'no floor under ({x},{y_from})')


def on(name, x, y_from, c=None):
    """Marker standing on the first floor under (x, y_from). Registers a warp spot."""
    y = floor_under(x, y_from)
    if c:
        put(x, y, c)
    if name:
        spots[name] = (x, y)
    return y


def ladder(x0, x1, y_top, y_bottom, step=1):
    """One-way rungs every row from y_bottom (the lowest open row, where Moss's body is) up to y_top."""
    y = y_bottom
    while y >= y_top:
        row(x0, x1, y, '=')
        y -= step


def coins(x0, x1, y, every=2, c='c'):
    for x in range(x0, x1 + 1, every):
        if get(x, y) == '.':
            put(x, y, c)


# =====================================================================================================================
# SHORE (start) and the west sea; SEA CAVE under the shore (goggles)
# =====================================================================================================================
region('SHORE', 0, 96, 33, 119)
on('spawn', 14, 100, 'S')
on('shore-fire', 10, 100, 'B')
on('odo', 22, 100, '1')
on(None, 30, 100, 'r')
coins(17, 21, floor_under(17, 100) - 1)
on(None, 31, 100, 'c')
row(4, 7, 117, '=')                  # a little jetty over the west sea
on(None, 5, 110, 'c')

# Sea cave: a flooded tunnel from the west sea bed under the shore to an air pocket below the village.
region('SEA CAVE', 0, 120, 47, 131)
fill(7, 121, 39, 128, '~')
fill(40, 124, 40, 128, '~')
fill(1, 121, 6, 128, '~')
fill(41, 119, 47, 125, '.')          # air pocket (dry chamber)
fill(41, 126, 47, 128, '#')
for x in (12, 18, 24, 30, 36):
    put(x, 124, 'o')
fill(15, 121, 16, 123, '#'); fill(27, 126, 28, 128, '#')   # rocks to swim around
on('seacave', 44, 119)
put(45, floor_under(45, 119), 'n')
put(42, floor_under(42, 119), 'B')
coins(41, 43, 124, 1)
# The pocket's east wall is a cracked wall into the mine (a loop back with the gust charm).
fill(48, 121, 48, 124, 'X')

# =====================================================================================================================
# VILLAGE (hub) and the mine below it
# =====================================================================================================================
region('VILLAGE', 34, 96, 63, 113)
on('sign', 38, 100, 'i')
on('marla', 40, 100, '2')
on('village-fire', 46, 100, 'B')
on('nettle', 52, 100, '3')
on('wren', 57, 100, '9')
on(None, 49, 100, 'k')
coins(42, 45, 110, 1)
coins(54, 56, 110, 1)

# Mine shaft (east end of the village) down into the LOWER CAVES.
carve(60, 112, 61, 118)
ladder(60, 61, 113, 124)
region('LOWER CAVES', 48, 114, 123, 130)
carve(49, 119, 112, 124)             # main gallery
carve(58, 116, 70, 118)              # entrance hall
carve(74, 116, 88, 118)              # high chamber
carve(96, 125, 108, 125)             # low step before the cracked floor
carve(84, 125, 94, 125)              # Bram's dig
row(76, 79, 121, '='); row(83, 86, 121, '=')
on('mine', 66, 118)
on('mine-fire', 80, 118, 'B')
on('bram', 92, 118, '6')
on(None, 70, 118, 'k'); on(None, 102, 118, 'k')
on(None, 88, 117, 'm')
coins(62, 72, 123, 2)
coins(85, 89, 124, 2)
on(None, 106, 118, 'c'); on(None, 52, 118, 'c'); on(None, 55, 118, 'c')
# Cracked floor (stone boots) down to the OLD TUNNEL.
fill(100, 126, 102, 126, 'x')
carve(100, 127, 102, 127)
# Up-shaft at the east end of the gallery to the canyon floor (no gear: one-way rungs).
carve(110, 100, 113, 118)
ladder(110, 112, 106, 124)

# =====================================================================================================================
# CANYON (river floor, Kip, the updraft up to the high terrace)
# =====================================================================================================================
region('UPDRAFT CANYON', 114, 46, 123, 106)
fill(114, 106, 123, 106, '#')
fill(113, 106, 113, 118, '#')
on('canyon-fire', 115, 100, 'B')
on('kip', 122, 100, '7')
fill(116, 50, 119, 105, '^')
on(None, 114, 100, 'c')
for y in (92, 84, 76, 68):
    put(118, y, 'c')

# =====================================================================================================================
# OLD WATCH: forest shelf (claws up the village face), root hollow below it, the climb to the west peak
# =====================================================================================================================
region('FOREST', 64, 76, 100, 92)
region('ROOT HOLLOW', 79, 92, 99, 113)
region('OLD WATCH', 96, 30, 113, 76)
on('face', 63, 100)
for x, y in ((65, 106), (68, 102), (71, 98), (74, 94), (77, 90)):
    put(x, y, 'c')
on('forest', 84, 80)
on('forest-fire', 86, 80, 'B')
on('juniper', 92, 80, '5')
on(None, 89, 80, 'h')
on(None, 81, 80, 'c'); on(None, 94, 80, 'c')
put(88, 84, 'm')
# Hole in the shelf down into the root hollow.
carve(81, 88, 82, 93)
carve(80, 94, 96, 103)               # the hollow
carve(84, 92, 95, 93)
fill(80, 104, 98, 104, '#')
ladder(81, 82, 88, 103)           # climb back up through the hole
on('hollow', 88, 94)
on(None, 92, 94, 'G')                # Juniper's spool
coins(86, 90, 102, 2)
put(96, 97, 'm')
# Behind a cracked wall: a sunseed (gust charm).
carve(98, 100, 99, 103)
fill(97, 101, 97, 103, 'X')
put(99, 103, 'n')
# Cracked floor at the east end: a shortcut down into the mine (stone boots).
carve(94, 105, 95, 118)
fill(94, 104, 95, 104, 'x')
ladder(94, 95, 105, 124)
# The climb from the forest to the top: walls of 4 with ledges (claws).
fill(110, 46, 110, 48, '#')          # round 4: a step under the watch spire (two short climbs instead of one too tall)
on('watch-base', 97, 80)
on('watch', 109, 30)
on('watch-fire', 107, 30, 'B')
on('tansy', 112, 30, 'a')
on(None, 104, 60, 'n')               # a cache on a ledge of the climb
on(None, 100, 70, 'c'); on(None, 106, 50, 'c')

# =====================================================================================================================
# HIGH TERRACE (top of the updraft), the lake, the deep spring below it
# =====================================================================================================================
region('HIGH TERRACE', 124, 40, 151, 59)
on('terrace', 128, 40)
on('race-finish', 127, 40, 'F')
on('terrace-fire', 131, 40, 'B')
on(None, 128, 40, 'h')
coins(124, 130, 57, 2)
put(141, 57, 'c')
# The lake: a basin in the terrace with an island; its floor opens into a flooded shaft.
region('LAKE', 132, 59, 151, 72)
carve(133, 58, 149, 66)
fill(133, 60, 149, 66, '~')
fill(140, 59, 142, 66, '#')          # island
fill(133, 67, 149, 67, '#')
put(141, 58, 'c')
fill(146, 67, 147, 104, '~')         # flooded shaft, falling into the spring
put(146, 80, 'o'); put(147, 90, 'o')
region('DEEP SPRING', 125, 96, 170, 118)
carve(128, 96, 166, 112)
fill(128, 105, 149, 112, '~')
fill(150, 104, 166, 112, '#')        # dry shelf (east)
on('spring', 154, 96)
on('spring-fire', 157, 96, 'B')
on(None, 163, 96, 'Q')              # the gust charm
for x in (132, 138, 144):
    put(x, 108, 'o')
put(130, 103, 'm')
# The shelf's floor is cracked: drop into the old tunnel (stone boots). A shortcut back once it's open.
carve(159, 105, 161, 127)
fill(159, 104, 161, 104, 'x')

# =====================================================================================================================
# OLD TUNNEL: from the mine's cracked floor east under the whole massif to the east beach
# =====================================================================================================================
region('OLD TUNNEL', 96, 125, 259, 131)
carve(99, 128, 261, 130)
fill(99, 131, 261, 131, '#')
for x in range(110, 258, 14):
    put(x, 130, 'c')
on(None, 130, 128, 'k'); on(None, 190, 128, 'k'); on(None, 220, 128, 'm')
on('tunnel', 200, 128)
carve(260, 112, 262, 128)            # ladder up to the east beach
ladder(260, 262, 112, 130)

# =====================================================================================================================
# SUMMIT: ice cave behind the high terrace (cracked wall, gust charm), the chimney (5 stamina segments), the top
# =====================================================================================================================
region('ICE CAVE', 152, 22, 178, 57)
region('SUMMIT', 150, 0, 182, 22)
carve(150, 52, 166, 57)              # cave mouth from the terrace
fill(152, 58, 166, 58, '#')
on('icecave', 154, 52)
on('ice-fire', 156, 52, 'B')
fill(160, 52, 160, 57, 'X')          # cracked wall
carve(161, 52, 174, 57)              # the ice chamber
on(None, 166, 52, 'm')
# The chimney: 12 tiles of smooth wall from the chamber floor (needs 5 stamina segments; 4 is not enough).
carve(175, 46, 176, 57)              # chimney shaft; climb its east wall
on('chimney', 174, 52)
carve(170, 42, 176, 45)              # upper chamber; jump off the chimney wall onto its floor
fill(170, 46, 174, 46, '#')
on(None, 171, 42, 'n')
# ROUND 4 SUMMIT GATE: the old rung shaft is gone. Above the chimney (CLIMB) the way up is a skill test, one stage
# per gear, each ending at a checkpoint stone 'Y' (refills stamina, names the next stage):
#   GLIDE  a bramble pit across the lower hall (east -> west)
#   DASH   a cracked wall in the middle hall (west -> east; the gust charm's dash breaks it)
#   SWIM   a rock curtain dipping into a flooded hall (dive under it: goggles)
#   SLAM   a cracked floor at the west end of the upper hall (pound through it)
#   GUST   ride the updraft out of the pocket below to the summit's west shoulder (cape held open)
# The checks prove the summit needs every gear (missing any one = no summit).
carve(170, 38, 176, 45)              # chimney chamber, now 8 tall: climb its west wall to the glide hall
carve(153, 38, 169, 41)              # GLIDE hall
carve(157, 42, 166, 45)
fill(157, 46, 166, 46, '*')          # bramble pit, 10 wide and 4 deep: glide across (or glide far and claw up its far wall)
put(174, 45, 'Y')
put(154, 41, 'Y')
carve(153, 32, 154, 37)              # climb up the west end
carve(153, 30, 176, 33)              # DASH hall + SWIM hall
fill(161, 30, 161, 33, 'X')          # cracked wall
put(163, 33, 'Y')
fill(166, 31, 176, 33, '~')          # flooded east end
fill(170, 30, 170, 32, '#')          # rock curtain: dive under it at the bottom row
carve(171, 23, 176, 30)              # the room above the far side
fill(171, 30, 173, 30, '#')          # a shelf at the waterline to climb out on
put(171, 29, 'Y')
fill(171, 23, 176, 23, '=')          # one-way boards up to the upper hall (climb the east wall past them)
carve(162, 19, 176, 22)              # SLAM hall (upper), entered from the room below
fill(162, 23, 164, 23, 'x')          # cracked floor at its west end
carve(155, 24, 164, 27)              # the pocket under it
fill(155, 28, 164, 28, '#')
carve(155, 8, 156, 23)               # updraft shaft out of the pocket's west end
fill(155, 9, 156, 27, '^')
put(158, 27, 'Y')
put(160, 27, 'n')                    # a cache in the pocket (the old dash niche's)
carve(157, 20, 158, 21); put(158, 21, 'c')   # coin alcoves off the updraft shaft (ride past, grab them)
carve(154, 22, 154, 23); put(154, 23, 'c')

on('summit', 168, 0, 'T')

# =====================================================================================================================
# SNOW COL, GALE RIDGE, MEADOW, ORCHARD, EAST BEACH
# =====================================================================================================================
region('SNOW COL', 179, 30, 197, 57)
region('GALE RIDGE', 197, 15, 214, 40)
region('MEADOW', 213, 28, 238, 46)
region('ORCHARD', 226, 46, 247, 79)
on('col', 186, 30)
on('col-fire', 184, 30, 'B')
on(None, 192, 30, 'L')               # Tansy's bell
on(None, 189, 30, 'h')
on('ridge', 209, 20)
on(None, 210, 20, 'n')
on('meadow', 222, 30)
on(None, 219, 30, 'k')
on(None, 224, 30, 'y')               # a lost bee
on('orchard', 234, 46)
on('orchard-fire', 231, 46, 'B')
on('hollis', 236, 46, 'b')
on(None, 229, 46, 'h')
on(None, 245, 60, 'y')               # bee on a cliff ledge
region('EAST BEACH', 248, 80, 269, 119)
row(266, 269, 112, '=')              # the dock
on('beach-east', 262, 100)
on('east-fire', 260, 100, 'B')
on('pebble', 264, 100, '8')
on(None, 263, 100, 'r')
on('ferris', 268, 100, '4')
coins(258, 262, 111, 2)
fill(180, 34, 181, 34, '#')
put(180, 33, 'K')               # Pebble's kite, on a nub high on the summit wall
coins(240, 247, 99, 2)

# HIVE HOLLOW: a big cavern inside the east slope with two updraft vents. Ways in: a ladder from the orchard (its
# vent carries you back up), the east cliffs (a side passage), a ladder from the old tunnel, and the snow col's ice
# shaft (a drop; climb it back with enough stamina).
region('HIVE HOLLOW', 182, 58, 240, 124)

# Filler rectangles (checked last) so every walkable tile has a region: the village-forest slope, the canyon floor,
# the lake's drain shaft and the far east shore under the beach.
region('FOREST', 64, 93, 78, 107)
region('UPDRAFT CANYON', 110, 93, 113, 124)
region('LAKE', 136, 73, 151, 95)
region('EAST BEACH', 241, 80, 269, 131)
carve(190, 66, 236, 93)
fill(190, 94, 236, 97, '#')
carve(232, 52, 233, 65)              # hole from the orchard shelf
ladder(232, 233, 52, 65)
fill(232, 66, 233, 93, '^')          # vent under it
fill(212, 68, 213, 93, '^')          # vent in the middle
fill(201, 71, 210, 71, '#')          # high shelf (glide off the middle vent)
fill(216, 76, 222, 76, '#')
fill(196, 88, 199, 93, '#')          # a climbing block
carve(237, 92, 251, 93)              # side passage to the east cliffs
carve(205, 94, 207, 127)             # ladder down to the old tunnel
ladder(205, 207, 94, 130)
carve(190, 44, 191, 65)              # the snow col's ice shaft drops into the hollow
on('hive', 220, 80)
on('hive-fire', 226, 80, 'B')
on(None, 204, 70, 'n')
on(None, 224, 80, 'h'); on(None, 202, 80, 'h'); on(None, 208, 70, 'm'); on(None, 228, 70, 'm')
on(None, 198, 70, 'y')
for x in (192, 194, 216, 218, 220):
    on(None, x, 80, 'c')
on(None, 202, 66, 'c'); on(None, 206, 66, 'c'); on(None, 219, 70, 'c')





# =====================================================================================================================
# ROUND 3 helpers: movement-challenge cairns, lookouts, landmarks (the screen check counts them; see check_courses)
# =====================================================================================================================
COURSES = []    # (name, start (x, y) standing tile, cairn (x, y), min moves)
LOOKOUTS = []   # (name, x, y)


def cairn(name, start, x, y_from, min_moves=4, segments=7):
    """A trail cairn at the end of a movement challenge. The check needs `min_moves` real moves (landings, climbs,
    glides; walking is free) from `start` to reach it with every piece of gear and `segments` stamina segments
    (9 = more than the summit needs; a climbing course sets the stamina it is meant for)."""
    y = on(None, x, y_from, 'j')
    COURSES.append((name, start, (x, y), min_moves, segments))
    spots['cairn-' + name] = start


def lookout(name, x, y_from):
    """A lookout bench: sit to take in the view. The check wants it outdoors with open air in front."""
    y = on('look-' + name, x, y_from, 'w')
    LOOKOUTS.append((name, x, y))


def brambles(x0, x1, y):
    for x in range(x0, x1 + 1):
        if get(x, y) == '.':
            put(x, y, '*')


def knobs(xs_tops, bottom):
    """Rock knobs (1 wide) with their top row, standing on row `bottom` + 1."""
    for x, top in xs_tops:
        fill(x, top, x, bottom, '#')


# =====================================================================================================================
# THE DEEP (round 3): a band of caves under the island, under the old tunnel. Ways in: Bram's dig (a cracked floor:
# stone boots), ladders down from the old tunnel, the sea cave's flooded shaft (goggles), the warm vents. HK shape:
# each region has its own look and camp, the tunnel above is the "highway", the deep is the long way round.
# =====================================================================================================================

# ---- ROOT CATHEDRAL: the forest's roots come down through a tall hall under Bram's dig.
region('ROOT CATHEDRAL', 62, 126, 103, 180)
fill(86, 126, 88, 126, 'x')          # Bram's dig floor is cracked (slam)
carve(86, 127, 88, 131)
carve(70, 132, 101, 178)             # the hall
ladder(86, 88, 127, 139)             # root rungs down from the dig onto the top ledge
fill(76, 140, 122, 140, '#')         # L1: the great root (runs east into the glowworm grotto)
carve(102, 136, 103, 139)            # door to the grotto
fill(70, 152, 86, 152, '#')          # L2
ladder(74, 75, 140, 151)             # L2 -> L1
fill(70, 164, 96, 173, '#')          # L3: a root mass over the floor tunnel
ladder(87, 88, 152, 163)             # L3 -> L2
ladder(98, 99, 164, 178)             # floor -> L3
on('roots', 90, 132)
on(None, 89, 139, 'z')               # landmark: THE TAPROOT (drawn through the hall)
carve(89, 129, 90, 130)              # niche off the rungs
put(90, 130, 'l')                    # deep lantern 1
carve(63, 139, 69, 142)              # west alcove (glide off the great root)
put(64, floor_under(64, 139), 'n')   # coin cache
on('root-fire', 78, 145, 'B')
on(None, 84, 145, 'k')
put(72, floor_under(72, 158), 'l')   # deep lantern 2
on(None, 90, 158, 'm')
# Challenge: THE ROOT CRAWL. A low tunnel under L3, the floor all brambles, rock knobs to hop on.
brambles(73, 96, 178)
knobs([(94, 177), (91, 176), (88, 177), (85, 175), (82, 176), (79, 177), (76, 176)], 178)
fill(70, 178, 72, 178, '.')
cairn('root-crawl', (98, 178), 71, 175)

# ---- GLOWWORM GROTTO: a wide low cave lit by glowworms, Glim's home. Ladder up to the old tunnel.
region('GLOWWORM GROTTO', 104, 132, 156, 157)
carve(104, 136, 155, 149)
fill(104, 140, 122, 140, '#')        # the great root's east end
fill(106, 140, 107, 140, '=')
ladder(112, 113, 140, 149)           # floor -> the great root's east end (a balcony)
carve(106, 131, 107, 139)
fill(106, 131, 107, 131, '.')
ladder(106, 107, 131, 139)           # balcony -> the old tunnel (rungs through the tunnel floor)
put(106, 140, '='); put(107, 140, '=')
on('grotto', 120, 140)
on('grotto-fire', 118, 140, 'B')
on('glim', 125, 140, 'H')
put(109, floor_under(109, 140), 'l')  # deep lantern 3
# Challenge: GLOW HOP. Rungs climbing east over a bramble pool to a high shelf under a low ceiling.
brambles(127, 151, 149)
for i, (x, y) in enumerate(((128, 148), (131, 147), (134, 146), (137, 145), (140, 144), (143, 143))):
    row(x, x + 1, y, '=')
fill(146, 142, 151, 142, '#')        # the shelf
fill(146, 136, 155, 138, '#')        # low ceiling over it
fill(152, 139, 155, 149, '#')        # east wall stops a climb from the floor
cairn('glow-hop', (126, 149), 148, 139)
on(None, 115, 139, 'h')
on(None, 120, 139, 'k')

# ---- STILL WATER: an underground lake under the grotto (a ladder down from the grotto floor onto an island).
region('STILL WATER', 100, 158, 165, 184)
carve(104, 158, 162, 181)
fill(110, 172, 156, 179, '~')        # the lake
fill(104, 180, 162, 181, '#')        # lake bed
fill(104, 179, 109, 179, '#')        # west shore
carve(100, 174, 103, 178)            # passage from the root cathedral floor
fill(122, 168, 125, 181, '#')        # island A
fill(134, 166, 137, 181, '#')        # island B
fill(157, 168, 162, 181, '#')        # east shore
carve(123, 150, 124, 157)
ladder(123, 124, 150, 167)           # grotto floor -> island A
on('stillwater', 106, 170)
on(None, 107, 170, 'r')
put(135, floor_under(135, 160), 'f')  # fossil piece 1 (Rook)
put(147, 179, 'n')                    # a cache on the lake bed (goggles)
put(129, 179, 'n')
put(116, 177, 'o'); put(131, 176, 'o'); put(151, 178, 'o')
put(160, floor_under(160, 160), 'l')  # deep lantern 4
on('still-fire', 158, 160, 'B')

# ---- FOSSIL HALL: a high chamber with a huge fossil in the back wall, Rook's dig. Ladder up to the tunnel.
region('FOSSIL HALL', 163, 131, 236, 172)
carve(163, 162, 180, 167)            # passage from the lake's east shore
fill(163, 168, 180, 171, '#')
carve(181, 138, 232, 168)
fill(181, 169, 232, 171, '#')
carve(212, 131, 214, 137)
ladder(212, 214, 131, 168)           # up to the old tunnel (through its floor)
fill(212, 131, 214, 131, '=')
on('fossil', 200, 160)
on('fossil-fire', 192, 160, 'B')
on('rook', 204, 160, 'E')
on(None, 198, 160, 'z')              # landmark: the great fossil
on(None, 222, 160, 'k')
# Bone ledges up the west wall to a high fossil piece.
row(182, 186, 164, '=')
row(186, 189, 161, '#'); row(182, 185, 158, '#'); row(187, 190, 155, '#'); row(182, 185, 152, '#')
put(183, floor_under(183, 146), 'f')  # fossil piece 2
row(214, 219, 150, '=')
on(None, 217, 146, 'm')
row(215, 218, 142, '#')
put(217, 141, 'n')
# Challenge: THE RIB WALK. Ribs of the fossil over a bramble floor, under the hall's low east end.
fill(222, 138, 232, 155, '#')        # low ceiling at the east end
brambles(205, 232, 168)
knobs([(207, 166), (210, 165), (213, 166), (216, 164), (219, 165), (222, 166), (225, 165), (228, 166)], 168)
fill(230, 166, 232, 168, '#')
cairn('rib-walk', (203, 168), 231, 160)

# ---- WARM VENTS: a tall steamy shaft under the east beach; steam lifts a glider. East to the tide caves.
region('WARM VENTS', 226, 132, 282, 186)
carve(233, 160, 240, 168)            # from the fossil hall's east end (under the rib walk)
fill(233, 169, 240, 169, '#')
carve(241, 136, 276, 175)
carve(252, 131, 253, 135)
ladder(252, 253, 131, 147)           # up to the old tunnel
fill(252, 131, 253, 131, '=')
fill(246, 148, 259, 148, '#')        # top ledge under the tunnel ladder
put(252, 148, '='); put(253, 148, '=')
fill(241, 169, 248, 169, '#')        # west ledge (from the fossil hall)
ladder(249, 250, 169, 175)           # floor -> west ledge
fill(266, 156, 276, 156, '#')        # east ledge, the door to the tide caves
on('vents', 244, 160)
on('vent-fire', 246, 160, 'B')
fill(256, 149, 257, 175, '^')        # the big vent (from the floor to the top ledge)
fill(263, 157, 264, 175, '^')        # a short vent beside the east ledge
on(None, 270, 150, 'h')
on(None, 245, 175, 'h')
put(251, 140, 'm')
put(265, 163, 'm')
on(None, 270, 168, 'r')
put(275, floor_under(275, 150), 'n')  # a cache on the east ledge
on(None, 258, 140, 'm')
# Challenge: STEAM STEPS. A dead-end tunnel west under the west ledge: bramble floor, two short vents (cape).
carve(226, 170, 240, 175)
brambles(229, 240, 175)
for vx in (238, 234, 230):
    fill(vx, 171, vx, 175, '^')
cairn('steam-steps', (242, 175), 227, 172, 3)

# =====================================================================================================================
# LANTERN ISLE (round 3): the second island east across the strait, the tall crag you see in the skyline from the
# shore. Swim the strait (goggles) or come up through the tide caves. Cove -> gull cliffs (claws) -> windy heath ->
# the lighthouse on the crag (Lumen). The way back: swim, or the campfires.
# =====================================================================================================================
region('STRAIT', 266, 100, 297, 140)
fill(270, 131, 296, 134, '~')        # the strait is deeper than the shore
fill(279, 115, 283, 130, '#')        # SANDBAR: a little islet halfway
fill(278, 116, 278, 130, '#'); fill(284, 116, 284, 130, '#')
on('sandbar', 281, 100)
on('sandbar-fire', 280, 100, 'B')
on(None, 283, 100, 'r')
fill(284, 134, 291, 134, '#')        # the wreck's hull on the strait floor
fill(284, 131, 284, 133, '#'); fill(291, 132, 291, 133, '#')
put(287, 133, 'z')                   # landmark: THE WRECK
put(289, 133, 'p')                   # lamp lens 1 (Lumen)
put(274, 130, 'n')                   # a cache under the dock
put(272, 116, 'm')                   # a gull over the strait
put(275, 128, 'o'); put(293, 126, 'o')
spots['strait'] = (274, 120)

# Island profile: the cove beach, the gull cliffs (an uneven stair of short walls: claws), the windy heath, and the
# crag (a sheer west face with ledges; a stair inside it for walkers).
ISLE = [(297, 140), (297, 118), (300, 116), (306, 115), (312, 114), (318, 113), (322, 112)]
CLIFF = [(322, 106), (325, 101), (326, 96), (330, 91), (331, 86), (334, 81), (336, 75), (339, 70), (340, 65),
         (343, 60), (346, 56)]
x_prev = 322
for (x, top) in CLIFF:
    ISLE += [(x, ISLE[-1][1]), (x, top)]
ISLE += [(350, 55), (353, 54), (357, 54), (360, 53), (364, 53), (368, 52), (376, 52),   # WINDY HEATH
         (376, 17), (378, 16), (394, 16), (396, 20), (398, 30), (399, 40), (399, 140)]  # the crag
surface(ISLE)

region('DRIFTWOOD COVE', 297, 96, 321, 120)
on('cove', 307, 100)
on('cove-fire', 309, 100, 'B')
lookout('cove', 300, 100)            # looking back west at Highpine
on(None, 314, 100, 'r')
on(None, 318, 100, 'h')
# A sea cave in the foot of the cliff behind a cracked wall: a coin cache (gust charm).
fill(322, 108, 322, 111, 'X')
carve(323, 108, 328, 111)
put(327, 111, 'n')

region('GULL CLIFFS', 322, 50, 346, 112)
on('cliffs', 324, 100)
put(326, floor_under(326, 90), 'm')
put(329, floor_under(329, 85), 'p')  # lamp lens 2 in a gull nest
on('cliff-fire', 333, 80, 'B')
put(337, floor_under(337, 66), 'm')
on(None, 341, 60, 'h')
put(344, 57, 'm')

region('WINDY HEATH', 346, 34, 375, 60)
on('heath', 356, 40)
on('heath-fire', 352, 40, 'B')
lookout('heath', 348, 40)
on(None, 364, 40, 'z')               # landmark: STANDING STONES
on(None, 370, 40, 'h')

# The crag. Outside: ledges up the west face to a cairn under a rock hood (claws). Inside: the keeper's stair.
fill(397, 21, 399, 140, '#')         # round 4: no 1-tile slot down the map's east edge (a softlock)
region('LIGHTHOUSE', 376, 0, 399, 60)
region('LIGHTHOUSE', 366, 0, 375, 33)
# Ledges stand off the face by one tile (climb the face, jump back onto a ledge to rest).
fill(371, 46, 374, 46, '#')          # face ledge 1
fill(371, 40, 374, 40, '#')          # face ledge 2
fill(371, 34, 374, 34, '#')          # face ledge 3
fill(368, 28, 374, 28, '#')          # the cairn ledge
fill(367, 24, 375, 25, '#')          # its hood (no way past it up the face, and no drop onto the ledge from above)
put(372, 45, 'm')
put(372, floor_under(372, 36), 'n')
cairn('crag-face', (373, 50), 369, 26, 4, segments=5)
carve(376, 49, 379, 51)              # the crag door
fill(372, 51, 375, 51, '#')          # a step at the foot of the face (jump from it to grab the face)
carve(380, 46, 392, 51)              # stair room 1
ladder(390, 391, 41, 51)
carve(380, 36, 392, 40)              # stair room 2
ladder(381, 382, 31, 40)
carve(380, 26, 392, 30)              # stair room 3
carve(390, 16, 391, 25)
ladder(390, 391, 16, 30)             # up through the crag top
on('crag', 384, 46)
on('crag-fire', 386, 46, 'B')
put(386, floor_under(386, 36), 'n')
put(386, 28, 'm')
on('lighthouse', 386, 5)
on('lumen', 383, 5, 'D')
put(378, floor_under(378, 5), 'z')    # landmark: THE LIGHTHOUSE (drawn)

# ---- TIDE CAVES: under the cove; from the strait floor (a cave mouth) and from the warm vents.
region('TIDE CAVES', 277, 118, 345, 165)
carve(297, 121, 300, 126)            # underwater mouth from the strait
fill(297, 121, 300, 126, '~')
carve(301, 120, 314, 127)            # air pocket (dry)
fill(301, 128, 314, 128, '#')
fill(301, 124, 303, 127, '~')
on('tide', 308, 120)
on('tide-fire', 311, 120, 'B')
carve(314, 128, 316, 136)            # flooded shaft down to the tide pool
fill(314, 128, 316, 136, '~')
carve(310, 137, 339, 152)            # THE TIDE POOL chamber
fill(310, 141, 339, 152, '~')
fill(314, 128, 316, 140, '~')
fill(317, 139, 319, 152, '#'); fill(330, 138, 334, 152, '#')
put(318, floor_under(318, 137), 'r'); put(332, floor_under(332, 137), 'r')
put(338, 150, 'p')                   # lamp lens 3 on the pool floor
put(326, 151, 'n')
carve(277, 150, 312, 155)            # long flooded passage west to the warm vents' east ledge
fill(280, 150, 312, 155, '~')
fill(277, 156, 279, 156, '#')        # dry step at the warm vents end
put(290, 154, 'z')                   # landmark: THE DROWNED ARCH
fill(288, 150, 288, 152, '#'); fill(292, 150, 292, 152, '#')
put(305, 154, 'n')
# A cracked floor on the cove beach drops into the tide cave's air pocket (stone boots): a shortcut.
fill(304, 115, 305, 115, 'x')
carve(304, 116, 305, 119)
ladder(304, 305, 116, 127)




# =====================================================================================================================
# ROUND 4 (lead): shopkeepers, the night visitor and moonpetals, the barred gate (shortcut sold as a key)
# =====================================================================================================================
on('quill', 129, 50, '0')            # mapmaker on the high terrace, by its campfire
on('brim', 302, 100, '&')            # hatter in the driftwood cove
on('vesper', 243, 55, 'M')           # stargazer by the east-cliffs lookout (night only)
for (mx, my) in ((95, 80), (226, 30), (358, 40), (316, 100), (75, 70)):
    on(None, mx, my, 'Z')            # moonpetals (night only, Vesper's errand; never needed to finish)
# The barred gate: a short tunnel from the canyon floor into the deep spring (the key is sold in the village).
carve(124, 103, 127, 104)
fill(124, 105, 127, 105, '#')
fill(126, 103, 126, 104, '%')

# =====================================================================================================================
# ROUND 3: new pockets inside the old island (each is a loop or a shortcut, HK style)
# =====================================================================================================================
# ICEFALL: a frozen shaft from the ice chamber down to the deep spring's dry shelf. Falling down is the shortcut;
# climbing back up needs the claws (ice ledges every 6 rows, a camp halfway).
region('ICEFALL', 166, 58, 176, 95, first=True)
fill(168, 58, 169, 58, '.')
carve(167, 59, 170, 103)
for i, yy in enumerate((64, 70, 76, 82, 88, 94)):
    row(167 + (i % 2) * 2, 168 + (i % 2) * 2, yy, '#')
carve(171, 78, 175, 81)              # the halfway camp
on('icefall', 172, 78)
on('icefall-fire', 174, 78, 'B')
put(169, 61, 'm')
put(170, floor_under(170, 66), 'n')
on(None, 168, 89, 'h')
put(170, floor_under(170, 92), 'm')

# SUNKEN GROTTO: under the sea cave (goggles). Dive through a shaft in the sea cave floor; air pockets with a
# camp; an east chamber whose passage comes out on the root cathedral's middle ledge (a loop back to the mine).
region('SUNKEN GROTTO', 0, 132, 61, 158)
carve(33, 129, 34, 136)
fill(33, 129, 34, 136, '~')
carve(2, 137, 58, 156)
fill(2, 137, 46, 156, '~')
fill(10, 140, 14, 140, '#'); carve(8, 137, 16, 139)          # air pocket with a camp
on('sunken', 13, 137)
on('sunken-fire', 11, 137, 'B')
fill(41, 142, 44, 142, '#'); carve(40, 138, 45, 141)         # a second air pocket
on(None, 42, 138, 'r')
fill(47, 152, 58, 156, '#')                                  # east chamber floor
carve(59, 148, 69, 151)                                      # passage to the root cathedral's middle ledge
on('sunken-east', 52, 146)
on(None, 55, 146, 'k')
put(28, 141, 'n')
put(7, 155, 'z')                     # landmark: THE OLD ANCHOR
put(30, 155, 'e')                    # a sunseed on the grotto floor
put(12, 128, 'n')                    # sea cave: a cache on the floor
put(25, 128, 'f')                    # fossil piece 3, in the sea cave

# WIND CAVES: inside Gale Ridge. A cracked floor on the ridge top (stone boots) drops in; the hive hollow's middle
# vent now blows all the way up into the caves (cape), so the hollow and the ridge top are one loop.
region('WIND CAVES', 199, 28, 220, 67, first=True)
fill(208, 27, 209, 27, 'x')
carve(208, 28, 209, 33)
carve(201, 34, 216, 40)              # upper cave
ladder(208, 209, 28, 40)
carve(203, 45, 218, 52)              # lower cave
carve(205, 41, 206, 44)
ladder(205, 206, 41, 52)
carve(212, 53, 213, 67)
fill(212, 46, 213, 67, '^')          # the hive vent continues up through the ridge
on(None, 203, 34, 'z')               # landmark: THE WIND CHIMES
put(215, floor_under(215, 34), 'n')
on(None, 216, 45, 'm')
put(214, 60, 'm')


# =====================================================================================================================
# ROUND 3: the old island's empty screens (each gets something worth the screen: a secret, a lookout, a critter...)
# =====================================================================================================================
# Lake drain: an air pocket with a cache halfway down, a dry side cave with a crab, a moth over the spring.
carve(148, 70, 151, 72)
put(150, 72, 'n')
carve(140, 82, 145, 87)
on(None, 142, 82, 'r')
put(144, 98, 'm')
# Summit: a lookout on the west shoulder (round 4: the balcony and dash niche of the old rung shaft are now the
# summit gate's halls; its cache sits in the pocket under the slam floor).
lookout('summit-west', 159, 10)
# Orchard and the east cliffs: a lookout over the strait to the far isle, a moth on the ladder, caches on ledges.
lookout('east-cliffs', 241, 55)
put(230, 60, 'm')
put(220, 75, 'n')
put(214, 84, 'm'); put(231, 85, 'm')
put(250, floor_under(250, 82), 'n')
on(None, 244, 92, 'k')
on(None, 256, 100, 'h')
# Hive ladder: a dash niche with a cache, a side cave with a beetle.
fill(208, 104, 208, 106, 'X')
carve(209, 104, 211, 106)
put(211, 106, 'n')
carve(201, 116, 204, 118)
on(None, 202, 116, 'k')
# Root hollow: a root ledge off the rungs with a cache.
row(84, 89, 98, '=')
put(87, 97, 'n')
# Lower caves: a beetle on the high ledge, a niche off the up-shaft, Sorrel the trail builder in the gallery.
on(None, 84, 119, 'k')
carve(113, 114, 115, 115)
put(115, 115, 'n')
on('sorrel', 70, 119, 'A')
# Forest: an overlook at the west end of the shelf, where Aster paints the village.
lookout('forest', 79, 80)
on('aster', 82, 80, 'C')
put(98, 77, 'm')



# ---- BARROW CAVES: old halls under the windy heath. Slam through the cracked turf by the standing stones, or come
# up from the tide pool. Upper hall: camp, the barrow, a bramble course; lower hall: a cold pool (goggles).
region('BARROW CAVES', 340, 53, 396, 117)
fill(362, 53, 363, 53, 'x')
carve(362, 54, 363, 64)
carve(350, 65, 394, 78)
ladder(362, 363, 54, 78)
fill(386, 53, 387, 53, '=')          # up into the crag's base room
carve(386, 54, 387, 64)
ladder(386, 387, 54, 78)
on('barrow', 372, 70)
on('barrow-fire', 368, 70, 'B')
on(None, 379, 70, 'z')               # landmark: THE BARROW
on(None, 391, 70, 'k')
put(392, floor_under(392, 66), 'n')
put(375, 67, 'm')
row(380, 384, 72, '#')               # a ledge over the barrow
# Challenge: THE BARROW STEPS. Stones over brambles to the west end, under a low roof.
fill(350, 65, 361, 70, '#')
brambles(351, 364, 78)
knobs([(352, 76), (355, 75), (358, 76), (361, 75)], 78)
fill(351, 73, 364, 73, '#')          # the low roof: no long glide over the stones
fill(350, 73, 350, 78, '#')
cairn('barrow-steps', (367, 78), 351, 74)
# Shaft niches (each screen of a shaft has something).
carve(364, 58, 366, 60); put(365, 60, 'n')
put(386, 59, 'm')
# Down to the lower hall.
carve(370, 79, 371, 95)
carve(365, 83, 376, 93)              # a chimney room halfway down
row(365, 368, 88, '#'); row(373, 376, 88, '#')
carve(346, 96, 392, 110)
ladder(370, 371, 79, 110)
on(None, 366, 84, 'h')
put(375, floor_under(375, 84), 'n')
put(374, 91, 'm')
row(346, 353, 101, '#'); put(351, 100, 'n')   # a high shelf by the tide shaft
fill(376, 104, 392, 110, '~')
put(390, 110, 'n')                   # a cache at the bottom of the cold pool
put(381, 110, 'n')
on(None, 360, 100, 'h')
on(None, 356, 102, 'r')
on(None, 372, 100, 'k')
row(358, 364, 104, '#'); put(361, floor_under(361, 98), 'm')
# West: a shaft down into the tide pool (a loop with the tide caves).
carve(341, 96, 345, 100)
carve(341, 101, 342, 140)
carve(340, 137, 343, 140)
ladder(341, 342, 96, 140)
carve(343, 113, 345, 116); put(344, 116, 'n')     # a niche in the tide shaft
carve(343, 124, 345, 129); on(None, 344, 125, 'r')  # a crab's ledge room
on(None, 343, 137, 'h')

# Coin-only screens: something real on each.
row(114, 115, 72, '#'); lookout('canyon', 115, 66)              # a perch on the canyon wall, glide out of the updraft
put(117, 84, 'm')                                              # a swift in the updraft
row(114, 115, 96, '#'); put(115, 95, 'n')                      # a lower perch with a cache
on(None, 71, 95, 'h')                                          # village face
on(None, 65, 104, 'k')
carve(148, 91, 150, 93); on(None, 149, 91, 'r')               # a pocket off the lake drain
on(None, 193, 88, 'h')                                         # hive hollow west
on(None, 33, 105, 'h')                                         # the slope up to the village
on(None, 77, 119, 'k')                                         # lower caves
put(152, floor_under(152, 125), 'z')                           # landmark: the old cart in the tunnel
put(170, 128, 'm'); on(None, 202, 125, 'k'); on(None, 246, 125, 'h')


# ==== ROUND 4: FISHING SPOTS (fishing helper) ====
# 'g' = a fishing spot: an open tile on dry ground (or a dock) at the edge of open water, with water in front to cast
# into. The game finds the water itself (HikeFlowSystem.FishingWaterFor); these just stand where it reads well.
FISHING_SPOTS = [
    ('fish-dock', 269, 111),     # Ferris's dock (east beach)
    ('fish-jetty', 4, 116),      # the west jetty by the start
    ('fish-lake', 140, 58),      # the pillar in the high terrace lake
    ('fish-spring', 150, 103),   # the deep spring pool's east lip
    ('fish-still', 157, 167),    # still water, by its campfire
    ('fish-tide', 319, 138),     # the tide pool chamber
    ('fish-cove', 297, 117),     # driftwood cove beach
]


def place_fishing_spots():
    for name, x, y in FISHING_SPOTS:
        assert get(x, y) == '.', f'fishing spot {name} not on open air: {get(x, y)!r}'
        assert solid_or_floor(get(x, y + 1)), f'fishing spot {name} has no floor'
        assert any(get(x + dx, y + dy) in WATER for dx in range(-10, 11) for dy in range(1, 10)), f'fishing spot {name} has no water'
        put(x, y, 'g')
        spots[name] = (x, y)


place_fishing_spots()


# =====================================================================================================================
# ==== ROUND 4: ENEMIES AND OBSTACLES (creatures helper) ====
# A first set of each new kind (the lead adds more and updates the screen check). Markers stand on reachable tiles;
# the game hangs ceiling kinds ('I' icicle, 't' cave bat) from the ceiling above their marker, sticks 's' wall snails and
# 'W' gust vents to the nearest wall beside them, and drifts 'J' jellies inside their water. 'R' crumbling ledges are
# one-way rungs for the solver (like '='). 'P' puff mushrooms and 'N' wisps are plain air for the solver.
# Spot pickers are deterministic: they scan a box, keep spots at least `gap` tiles apart, and take up to `n` of them.
# =====================================================================================================================

def r4_free(x, y):
    return get(x, y) == '.'


def r4_stand(x, y):
    """Open tile with a real floor under it (not water, not brambles)."""
    return r4_free(x, y) and solid_or_floor(get(x, y + 1)) and get(x, y - 1) not in WATER


def r4_ceiling(x, y, lo=3, hi=8):
    """Rows from the standing tile up to the first solid tile above it, if it is lo..hi tiles up (else None)."""
    for k in range(1, hi + 1):
        c = get(x, y - k)
        if c in SOLID or c in SLOPES:
            return k if k >= lo else None
        if c not in '.ckhmr':
            return None
    return None


def r4_pick(cands, n, gap):
    out = []
    for (x, y) in cands:
        if all(abs(x - a) >= gap or abs(y - b) >= gap for (a, b) in out):
            out.append((x, y))
        if len(out) >= n:
            break
    return out


def r4_scan(x0, y0, x1, y1, test):
    return [(x, y) for y in range(y0, y1 + 1) for x in range(x0, x1 + 1) if test(x, y)]


def r4_place(c, x0, y0, x1, y1, test, n, gap=6):
    spots_ = r4_pick(r4_scan(x0, y0, x1, y1, test), n, gap)
    for (x, y) in spots_:
        put(x, y, c)
    return spots_


def r4_under_ceiling(x, y):
    return r4_stand(x, y) and r4_ceiling(x, y) is not None and get(x - 1, y) != '#' and get(x + 1, y) != '#'


def r4_beside_wall(x, y):
    """A standing tile with rock on exactly one side and two open tiles on the other (snails, vents)."""
    left, right = get(x - 1, y) in SOLID, get(x + 1, y) in SOLID
    if left == right or not r4_free(x, y):
        return False
    d = 1 if left else -1
    return r4_stand(x, y) and r4_free(x + d, y) and r4_free(x + 2 * d, y)


def r4_ground_run(x, y, run=3):
    """A walkable flat run of `run` tiles each side (pill bugs, puff mushrooms)."""
    return all(r4_stand(x + d, y) or get(x + d, y) in 'ckhmr' for d in range(-run, run + 1)) and r4_stand(x, y)


def r4_deep_water(x, y):
    return get(x, y) == '~' and get(x, y - 1) in WATER | {'.'} and get(x, y + 1) == '~' and get(x - 1, y) == '~' and get(x + 1, y) == '~'


def r4_perch(x, y):
    """A ledge with a drop beside it: open air for 4+ tiles down on one side (diving swifts)."""
    if not r4_stand(x, y):
        return False
    for d in (-1, 1):
        if all(get(x + d, y + k) == '.' for k in range(0, 5)):
            return True
    return False


# Icicles: the ice cave, the icefall, the summit chimney's side rooms.
r4_place('I', 150, 47, 182, 60, r4_under_ceiling, 3, gap=5)
r4_place('I', 164, 56, 180, 96, r4_under_ceiling, 3, gap=8)
# Diving swifts: the gull cliffs and the old watch.
r4_place('d', 322, 50, 346, 112, r4_perch, 3, gap=10)
r4_place('d', 96, 30, 113, 76, r4_perch, 2, gap=10)
# Pill bugs: the meadow and orchard slopes.
r4_place('q', 213, 28, 238, 46, lambda x, y: r4_ground_run(x, y, 1), 2, gap=8)
r4_place('q', 226, 46, 247, 79, lambda x, y: r4_ground_run(x, y, 1), 2, gap=8)
# Wall snails: the lower caves and the root cathedral.
r4_place('s', 48, 114, 123, 130, r4_beside_wall, 3, gap=12)
r4_place('s', 62, 126, 103, 180, r4_beside_wall, 3, gap=10)
# Cave bats: the lower caves, the glowworm grotto, the barrow caves.
r4_place('t', 48, 114, 123, 130, r4_under_ceiling, 2, gap=14)
r4_place('t', 104, 132, 156, 157, r4_under_ceiling, 2, gap=12)
r4_place('t', 340, 53, 396, 117, r4_under_ceiling, 2, gap=14)
# Jellies: the tide caves, the sea cave, the still water.
r4_place('J', 277, 118, 345, 165, r4_deep_water, 2, gap=10)
r4_place('J', 0, 120, 47, 131, r4_deep_water, 1, gap=10)
r4_place('J', 100, 158, 165, 184, r4_deep_water, 2, gap=12)
# Wisps (night only): the forest and the meadow.
r4_place('N', 64, 76, 100, 92, lambda x, y: r4_ground_run(x, y, 1), 2, gap=12)
r4_place('N', 213, 28, 238, 46, r4_stand, 2, gap=10)
# Crumbling ledges: rungs in two shafts (hive hollow shaft, barrow shaft) become 'R' (one-way for the solver).
for (x0, x1, ys) in ((205, 207, (110, 111, 112)), (370, 371, (90, 91, 92))):
    for y in ys:
        for x in range(x0, x1 + 1):
            if get(x, y) == '=':
                put(x, y, 'R')
# A log roller on Gale Ridge (logs roll west down the ridge toward the snow col).
put(207, 27, 'O')
# Gust vents: the wind caves and the windy heath.
r4_place('W', 199, 28, 220, 67, r4_beside_wall, 2, gap=10)
r4_place('W', 346, 34, 375, 60, r4_beside_wall, 1, gap=10)
# Puff mushrooms: the forest and the hive hollow.
r4_place('P', 64, 76, 100, 92, lambda x, y: r4_ground_run(x, y, 1), 2, gap=10)
r4_place('P', 182, 58, 240, 124, lambda x, y: r4_ground_run(x, y, 1), 2, gap=12)


# =====================================================================================================================
# Slopes: every 1-tile step on an open surface becomes a 45 degree slope (taller steps stay walls: claws).
# =====================================================================================================================

def airy(c):
    """Open air, or a marker in open air."""
    return c not in SOLID and c not in SLOPES and c not in WATER and c not in '=R^*'


def add_slopes():
    for y in range(1, H - 1):
        for x in range(1, W - 1):
            if g[y][x] not in '.c' or g[y + 1][x] not in SOLID or not airy(g[y - 1][x]):
                continue
            coin = g[y][x] == 'c'
            if g[y][x + 1] == '#' and airy(g[y - 1][x + 1]) and g[y][x - 1] not in SOLID and g[y][x - 1] not in SLOPES:
                g[y][x] = '/'
            elif g[y][x - 1] == '#' and airy(g[y - 1][x - 1]) and g[y][x + 1] not in SOLID and g[y][x + 1] not in SLOPES:
                g[y][x] = '\\'
            if coin and g[y][x] != 'c' and g[y - 1][x] == '.':
                g[y - 1][x] = 'c'


# =====================================================================================================================
# ROUND 4 SHAPE PASS (deterministic): flat floors get humps and dips, tall straight walls get notches, tunnel ceilings
# get hanging rock, big pools get rocks on the bed. Never inside PROTECT rectangles (gated climbs, courses, the summit
# trail, the village houses) and never right next to a marker. The checks afterwards prove nothing got cut off.
# =====================================================================================================================
PROTECT = [
    (148, 0, 182, 58),      # summit block, ice cave, chimney (the summit gate)
    (34, 96, 63, 113),      # village (houses stand on flat ground)
    (68, 168, 100, 180),    # root crawl course
    (124, 134, 156, 150),   # glow hop course
    (202, 136, 233, 169),   # rib walk course
    (225, 168, 243, 176),   # steam steps course
    (364, 20, 377, 53),     # crag face course
    (348, 70, 369, 80),     # barrow steps course
    (108, 40, 115, 50),     # the watch spire climb (two climbs of 3 on 2 segments)
    (113, 44, 124, 106),    # updraft canyon (Kip's race)
    (58, 78, 70, 113),      # the village face (the first claw climb; tests climb it)
    (95, 124, 125, 132),    # west end of the old tunnel (the creature lineup footage)
]
SHAPE_LOG = {'humps': 0, 'dips': 0, 'notches': 0, 'stalactites': 0, 'rocks': 0}
MARKER_CHARS = 'SBceokhmrGKQFTiLyjwnfplzZgdqstJNIROWPM0&%Y'


def protected(x, y):
    return any(x0 <= x <= x1 and y0 <= y <= y1 for (x0, y0, x1, y1) in PROTECT)


def near_marker(x, y, r=3):
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            c = get(x + dx, y + dy)
            if c in MARKER_CHARS or c in '123456789abACDEH':
                return True
    return False


def hsh(x, y):
    return ((x * 73856093) ^ (y * 19349663)) & 0xffff


def shape_pass():
    # floors: runs of walkable flat rock floor, 7+ tiles
    for y in range(2, H - 3):
        x = 1
        while x < W - 1:
            if g[y][x] == '.' and g[y + 1][x] == '#' and not solid_or_floor(g[y - 1][x]):
                x0 = x
                while x < W - 1 and g[y][x] == '.' and g[y + 1][x] == '#' and not solid_or_floor(g[y - 1][x]):
                    x += 1
                n = x - x0
                if n >= 7:
                    k = 0
                    for hx in range(x0 + 3, x - 3, 6):
                        if protected(hx, y) or near_marker(hx, y, 2):
                            continue
                        dip = (hsh(hx, y) % 3 == 0) and g[y + 2][hx] == '#' and g[y + 2][hx + 1] == '#' and g[y + 1][hx + 2] == '#'
                        if dip and not near_marker(hx + 1, y, 2) and not protected(hx + 1, y):
                            g[y + 1][hx] = '.'
                            g[y + 1][hx + 1] = '.'
                            SHAPE_LOG['dips'] += 1
                        elif g[y - 1][hx] == '.' and g[y - 2][hx] in '.':
                            g[y][hx] = '#'
                            SHAPE_LOG['humps'] += 1
                        k += 1
            else:
                x += 1
    # tunnel ceilings: a 3-high corridor gets hanging rocks between the humps
    for y in range(3, H - 2):
        for x in range(2, W - 2):
            if g[y][x] == '.' and g[y + 1][x] in '#/\\' and g[y - 1][x] == '.' and g[y - 2][x] == '.' and g[y - 3][x] == '#':
                if (x % 6) == 0 and g[y - 2][x - 1] == '.' and g[y - 2][x + 1] == '.' and not protected(x, y) and not near_marker(x, y - 2, 2):
                    if g[y][x - 1] == '.' and g[y][x + 1] == '.':
                        g[y - 2][x] = '#'
                        SHAPE_LOG['stalactites'] += 1
    # walls: straight rock faces 5+ tall along open air get a notch (a little alcove with a floor) every 4 rows
    for d in (-1, 1):
        for x in range(3, W - 3):
            y = 1
            while y < H - 2:
                if g[y][x] == '#' and g[y][x - d] == '.':
                    y0 = y
                    while y < H - 2 and g[y][x] == '#' and g[y][x - d] == '.':
                        y += 1
                    if y - y0 >= 5:
                        for ny in range(y0 + 2, y - 1, 4):
                            open_side = all(get(x - d * k, ny) == '.' for k in range(1, 5))
                            thick = get(x + d, ny) == '#' and get(x + 2 * d, ny) == '#' and get(x + d, ny - 1) == '#' and get(x + d, ny + 1) == '#'
                            below = ny + 1
                            while below < H - 1 and not solid_or_floor(get(x - d, below)) and get(x - d, below) not in WATER:
                                below += 1
                            dry = get(x - d, below) not in WATER
                            if open_side and thick and dry and g[ny + 1][x] == '#' and g[ny - 1][x] == '#' and not protected(x, ny) and not near_marker(x, ny, 2):
                                g[ny][x] = '.'
                                SHAPE_LOG['notches'] += 1
                else:
                    y += 1
    # pools: rocks on the bed of wide deep water (2 tall, every 7 tiles)
    for y in range(4, H - 1):
        x = 1
        while x < W - 1:
            if g[y][x] == '~' and g[y + 1][x] == '#':
                x0 = x
                while x < W - 1 and g[y][x] == '~' and g[y + 1][x] == '#':
                    x += 1
                if x - x0 >= 10:
                    for rx in range(x0 + 4, x - 4, 7):
                        deep = all(g[y - k][rx] == '~' for k in range(0, 5))
                        if deep and not protected(rx, y) and not near_marker(rx, y, 2):
                            g[y][rx] = '#'
                            g[y - 1][rx] = '#'
                            if hsh(rx, y) % 2 == 0:
                                g[y][rx + 1] = '#'
                            SHAPE_LOG['rocks'] += 1
            else:
                x += 1


# ROUND 4 HAND PASS: shafts get alcoves with something in them, flat runs get steps (screens flagged by the rules)
def hand_pass():
    carve(208, 58, 211, 60); put(209, 60, 'd')          # updraft shaft through the wind caves: perches either side
    carve(214, 62, 217, 64); put(216, 64, 'd')
    carve(228, 58, 231, 59); put(229, 59, 's')          # orchard ladder: snail alcoves
    carve(234, 62, 237, 63); put(236, 63, 's')
    carve(382, 58, 385, 59); put(383, 59, 's')          # barrow ladder
    carve(388, 61, 391, 62); put(390, 62, 's')
    put(151, 72, '#')                                   # waterfall rooms by the lake
    put(145, 87, '#'); fill(142, 84, 143, 84, '=')
    put(209, 70, '#'); put(210, 70, '#')                # hive hollow ledge: a step
    fill(216, 73, 219, 73, '#'); fill(224, 71, 227, 71, '#')
    fill(205, 81, 209, 81, '#'); fill(216, 86, 219, 86, '#')
    fill(222, 79, 226, 79, '#'); fill(227, 85, 230, 85, '#')
    carve(111, 81, 113, 82); put(112, 82, 'd')          # Kip's canyon: perches in the wall
    carve(111, 86, 113, 87); put(112, 87, 'q')
    fill(136, 63, 137, 66, '#'); fill(133, 58, 133, 59, '#'); put(125, 57, '#')      # terrace pond rock, a step by the fire
    fill(143, 63, 143, 66, '#'); put(150, 57, '#')      # lake pond rock, a step up to the shore
    put(166, 103, '#')                                  # deep spring shelf step
    put(266, 111, '#'); fill(270, 108, 272, 108, '=')   # east beach: a crate on the pier, a plank above
    fill(25, 110, 27, 110, '#'); fill(31, 109, 32, 109, '='); fill(35, 108, 36, 108, '=')   # shore: a sea stack on the slope, driftwood
    put(45, 111, '#'); put(59, 111, '#')   # village: door step, low wall (no floating planks: houses stand on the first floor they find)
    fill(384, 108, 385, 110, '#'); fill(387, 107, 387, 110, '#'); fill(386, 101, 388, 101, '=')   # barrow cold pool
    fill(323, 147, 323, 152, '#'); fill(328, 149, 328, 152, '#'); fill(337, 147, 337, 152, '#'); put(325, 140, '#')   # tide pools
    fill(4, 151, 4, 156, '#'); fill(16, 153, 17, 156, '#')   # sunken grotto bed
    fill(127, 176, 127, 179, '#'); fill(133, 177, 133, 179, '#')   # still water
    fill(143, 175, 144, 179, '#'); fill(150, 176, 150, 179, '#')
    fill(274, 174, 275, 175, '#'); put(273, 175, '#'); fill(267, 171, 269, 171, '=')   # warm vents room
    put(86, 120, 'q')                                   # root hollow ladder ledge: a pill bug beside the beetle
    fill(245, 162, 248, 162, '#'); put(246, 161, 'd')   # warm vents: perches for swifts over the vent hall
    fill(251, 158, 253, 158, '#'); put(252, 157, 'd')
    put(154, 103, '#'); fill(144, 110, 145, 113, '#')   # deep spring shelf: a step, a rock in the pool
    fill(205, 152, 208, 152, '#'); fill(217, 147, 219, 147, '#'); put(206, 151, 's'); put(218, 146, 's')   # fossil hall ladder: ledges off it


put(117, 130, 'k'); put(121, 130, 'q')   # old tunnel west end: a beetle and a pill bug
region('UPDRAFT CANYON', 110, 80, 113, 88, first=True)
region('VILLAGE', 64, 105, 66, 112, first=True)
region('UPDRAFT CANYON', 109, 100, 109, 104, first=True)
region('DEEP SPRING', 124, 102, 124, 105, first=True)
region('DEEP SPRING', 171, 95, 173, 103, first=True)

R4_BEFORE = bool(os.environ.get('R4_BEFORE'))   # measure the map without the round 4 passes (report numbers)
if not R4_BEFORE:
    hand_pass()
    shape_pass()
print(f'shape pass: {SHAPE_LOG}', file=sys.stderr)
add_slopes()

# Extra warp spots for footage and tests (standing tiles or water).
spots['crack'] = (101, floor_under(101, 120))
spots['sea'] = (3, 121)
spots['kite'] = (181, 33)
spots['updraft'] = (119, floor_under(119, 100))
spots['lake'] = (136, 61)
spots['bell'] = (193, floor_under(193, 30))
spots['bees'] = (223, floor_under(223, 30))
spots['summit-approach'] = (173, 8)
spots['vent'] = (212, floor_under(212, 80))


# =====================================================================================================================
# Reachability solver: coarse pixel arcs with Moss's numbers (HikeTuning) on the tile grid.
# =====================================================================================================================
T = 32
RUN, JUMP, GRAV, FALLX, MAXFALL = 128.0, 338.0, 950.0, 1.3, 340.0
GLIDE_FALL, GLIDE_RUN = 42.0, 120.0
CLIMB_TILES_PER_SEGMENT = 72.0 / T
SWIM_JUMP = .9
# Round 4 stamina (HikeTuning): gliding drains .25/s (4 s per segment, updrafts free), under water .3/s. The solver gives
# each glide a full bar (stamina comes back on the ground) and each dive breath in tiles from the last surface tile.
GLIDE_SECONDS_PER_SEGMENT = 4.0
DIVE_TILES_PER_SEGMENT = 95.0 / T / .3 * .9     # swim speed in tiles/s x seconds per segment, 10% margin
STAGE = {'segments': 9}                          # set per worker process (one stage per process)


def breath_tiles():
    return int(STAGE['segments'] * DIVE_TILES_PER_SEGMENT)


def glide_seconds():
    return STAGE['segments'] * GLIDE_SECONDS_PER_SEGMENT
NPC_CHARS = '123456789abACDEHM0&'   # NPC ids 1.. in this order (HikeLegend.NpcId)
R4_MARKERS = 'dqstJNIROWP'       # round 4 enemies and obstacles (see the ROUND 4 block)


def passable(c, gear):
    if c in SOLID:
        if c == 'x' and 'boots' in gear:
            return True
        if c == 'X' and 'charm' in gear:
            return True
        return False
    return True


def floor_tile(c, gear):
    return (c in SOLID and not passable(c, gear)) or c in '=R' or c in SLOPES


def is_water(c):
    return c in WATER


def tile_at(px, py):
    return get(int(px // T), int(py // T))


def arcs(px, py, vx0, vy0, gear, glide_hold, steer=None, from_water=False):
    """Simulates one arc from (px, py) (feet). Yields ('land', tile) / ('wall', tile, dir) / ('water', tile) /
    ('updraft', tile). steer: list of (time, vx) changes."""
    dt = 1 / 30.0
    vx, vy = vx0, vy0
    t = 0.0
    glide_t = 0.0
    budget = glide_seconds()
    out = []
    for _ in range(240):
        t += dt
        if steer:
            for (ts, nvx) in steer:
                if abs(t - ts) < dt / 2:
                    vx = nvx
        falling = vy > 0
        if glide_hold and falling and 'cape' in gear:
            glide_t += dt
            if glide_t > budget:
                glide_hold = False   # the bar is empty: the cape folds
        if glide_hold and falling and 'cape' in gear:
            vy = min(vy + GRAV * dt, GLIDE_FALL)
            vx = max(-GLIDE_RUN, min(GLIDE_RUN, vx))
        else:
            vy = min(vy + GRAV * (FALLX if falling else 1) * dt, MAXFALL)
        nx = px + vx * dt
        # horizontal
        body = [tile_at(nx + (6 if vx > 0 else -6), py - 2), tile_at(nx + (6 if vx > 0 else -6), py - 18)]
        if vx != 0 and any(not passable(c, gear) and c not in SLOPES for c in body):
            out.append(('wall', (int((px) // T), int((py - 2) // T)), 1 if vx > 0 else -1, py))
            vx = 0
            nx = px
        px = nx
        ny = py + vy * dt
        if vy < 0:
            c = tile_at(px, ny - 20)
            if not passable(c, gear) and c not in SLOPES:
                vy = 0
                ny = py
        else:
            c = tile_at(px, ny)
            tx, ty = int(px // T), int(ny // T)
            if c in SLOPES:
                out.append(('land', (tx, ty)))
                return out
            if floor_tile(c, gear) and (py <= ty * T + 1):
                out.append(('land', (tx, ty - 1)))
                return out
        py = ny
        c = tile_at(px, py - 8)
        tx, ty = int(px // T), int((py - 8) // T)
        if is_water(c):
            if not from_water:
                out.append(('water', (tx, ty)))
                return out
        else:
            from_water = False
        if c == '*':
            return out
        if c == '^' and 'cape' in gear and glide_hold:
            out.append(('updraft', (tx, ty)))
            return out
        if py > H * T:
            return out
    return out


def standing(x, y, gear):
    c = get(x, y)
    if c == '*':
        return False
    if not passable(c, gear) or is_water(c):
        return c in SLOPES
    return floor_tile(get(x, y + 1), gear) or c in SLOPES


def solve(start, gear, segments, edges=None, cost=None):
    """Breadth-first over standing/swimming/climbing/updraft states. With `cost` (a dict), it is a 0-1 search
    instead: walking and swimming one tile are free, every other move (a jump or fall landing, a climb, a glide)
    costs 1; `cost` ends up with the fewest moves to each state."""
    from collections import deque
    seen = {}
    q = deque()
    cur = [None]

    def push(state, w=1):
        if edges is not None and cur[0] is not None:
            edges.setdefault(state, set()).add(cur[0])
        if cost is not None:
            nd = (cost[cur[0]] if cur[0] is not None else 0) + w
            if nd < cost.get(state, 1 << 30):
                cost[state] = nd
                seen[state] = cur[0]
                if w == 0:
                    q.appendleft(state)
                else:
                    q.append(state)
            return
        if state not in seen:
            seen[state] = cur[0]
            q.append(state)

    if cost is not None:
        cost[('s',) + start] = 0
        seen[('s',) + start] = None
        q.append(('s',) + start)
    else:
        push(('s',) + start)
    climb_max = segments * CLIMB_TILES_PER_SEGMENT
    best_breath = {}
    exit_cache = {}
    full = breath_tiles()

    def push_water(x, y, b):
        if b < 0:
            return
        have = best_breath.get((x, y), -1)
        if have >= b:
            # dominated by a state with more breath here: keep the edge (for the softlock check), not the state
            if edges is not None and cur[0] is not None:
                edges.setdefault(('w', x, y, have), set()).add(cur[0])
            return
        best_breath[(x, y)] = b
        push(('w', x, y, b), 0)

    WATER_PUSH[0] = push_water
    WATER_FULL[0] = full
    while q:
        st = q.popleft()
        cur[0] = st
        kind, x, y = st[0], st[1], st[2]
        if kind == 's':
            px, py = x * T + T / 2, (y + 1) * T
            launches = []
            for d in (-1, 1):
                for vx in (RUN * d, RUN * d * .5):
                    for vy in (-JUMP, -JUMP * .6, 0):
                        launches.append((vx, vy))
            launches.append((0, -JUMP))
            # drop through a one-way ledge
            if get(x, y + 1) in '=R':
                for vx in (0, RUN, -RUN):
                    launches.append(('drop', vx))
            results = []
            for (vx, vy) in launches:
                if vx == 'drop':
                    for glide in (False, True):
                        results += arcs(px, py + T + 2, vy, 0, gear, glide)
                    continue
                for glide in (False, True):
                    if glide and 'cape' not in gear:
                        continue
                    results += arcs(px, py, vx, vy, gear, glide)
                    # straight up then drift sideways (steer)
                    if vy == -JUMP:
                        results += arcs(px, py, 0, vy, gear, glide, steer=[(.35, vx)])
            for r in results:
                handle(r, gear, push)
            # walk off a ledge / walk to neighbours directly
            for d in (-1, 1):
                if standing(x + d, y, gear):
                    push(('s', x + d, y), 0)
            # wall right beside you
            if 'claws' in gear:
                for d in (-1, 1):
                    if not passable(get(x + d, y), gear):
                        push(('cw', x, y * 100 + (d + 1)))
        elif kind == 'cw' or kind == 'c':
            pass
        elif kind == 'w':
            # swimming: breath (tiles) refills on a surface tile, every other water tile costs one
            b = st[3]
            if best_breath.get((x, y), -1) > b:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                c = get(x + dx, y + dy)
                if is_water(c):
                    surface = not is_water(get(x + dx, y + dy - 1)) and passable(get(x + dx, y + dy - 1), gear)
                    push_water(x + dx, y + dy, full if surface else b - 1)
                elif passable(c, gear) and c != '^':
                    # leave the water: jump out from the surface or walk out sideways (same results for any breath)
                    key = (x, y, dx, dy)
                    if key not in exit_cache:
                        res = []
                        for vx in (-RUN, 0, RUN):
                            for glide in ((False, True) if 'cape' in gear else (False,)):
                                res += arcs(x * T + T / 2, (y + 1) * T - 4, vx, -JUMP * SWIM_JUMP, gear, glide, from_water=True)
                        exit_cache[key] = res
                    for r in exit_cache[key]:
                        handle(r, gear, push)
                    if standing(x + dx, y + dy, gear):
                        push(('s', x + dx, y + dy))
        elif kind == 'u':
            # updraft column: rise to its top, then glide off either side
            top = y
            while get(x, top - 1) == '^':
                top -= 1
            for yy in range(top - 2, y + 1):
                for vx in (-GLIDE_RUN, GLIDE_RUN):
                    for glide in (True, False):
                        for r in arcs(x * T + T / 2, (yy + 1) * T, vx, -60, gear, glide):
                            # gliding off into another column is fine (vent chains); the same column is not a move
                            if r[0] != 'updraft' or abs(r[1][0] - x) > 2:
                                handle(r, gear, push)
        # climbing states are expanded inline (see handle_climb)
        if kind == 'cw':
            cx, code = x, y
            cy, qq, d = code // 100, (code // 10) % 10, code % 10 - 1
            handle_climb(cx, cy, d, climb_max, (cy + 1) - qq / 4.0, gear, push)
    return seen


WATER_PUSH = [None]
WATER_FULL = [0]


def handle(r, gear, push):
    kind = r[0]
    if kind == 'land':
        x, y = r[1]
        if standing(x, y, gear):
            push(('s', x, y))
    elif kind == 'water':
        if 'goggles' in gear:
            x, y = r[1]
            WATER_PUSH[0](x, y, WATER_FULL[0])
    elif kind == 'updraft':
        push(('u',) + r[1])
    elif kind == 'wall' and 'claws' in gear:
        x, y = r[1]
        q = int(((y + 1) * T - r[3]) / T * 4)
        push(('cw', x, y * 100 + q * 10 + (r[2] + 1)))


def handle_climb(x, y, d, budget, feet, gear, push):
    """On the wall at tile (x, y) facing d with feet at row `feet` (float): climb `budget` tiles of stamina; vault
    onto any ledge on the way; jump off."""
    k = 0
    while True:
        yy = y - k
        if yy + 1 < feet - budget - .25:
            break
        if not passable(get(x, yy), gear) or is_water(get(x, yy)):
            break
        side = get(x + d, yy)
        if passable(side, gear) and not is_water(side):
            if standing(x + d, yy, gear):
                push(('s', x + d, yy))
            elif standing(x + d, yy - 1, gear) and passable(get(x, yy - 1), gear):
                push(('s', x + d, yy - 1))
            # the wall ended: vault over its top
            if standing(x + d, yy, gear) or floor_tile(get(x + d, yy + 1), gear):
                pass
        if standing(x, yy, gear):
            push(('s', x, yy))
        # jump off the wall
        for r in arcs(x * T + T / 2, (yy + 1) * T, -120 * d, -200, gear, 'cape' in gear):
            if r[0] != 'wall':
                handle(r, gear, push)
        k += 1


def trace(seen, tx, ty):
    for st in seen:
        if st[0] in ('s', 'w') and abs(st[1] - tx) <= 1 and abs(st[2] - ty) <= 1:
            path = []
            while st is not None:
                path.append(st)
                st = seen[st]
            return list(reversed(path))
    return None


def markers():
    out = []
    for y in range(H):
        for x in range(W):
            c = g[y][x]
            if c in 'SBceokhmrGKQFTiLyjwnfplzZgdqstJNIROWPY' or c in NPC_CHARS:
                out.append((c, x, y))
    return out


def reachable_tiles(seen):
    tiles = set()
    for st in seen:
        if st[0] in ('s', 'w', 'u'):
            tiles.add((st[1], st[2]))
    return tiles


def near_row(tiles, x, y):
    return any((x + dx, y + dy) in tiles for dx in (-1, 0, 1) for dy in (0, -1))


def near(tiles, x, y, r=2):
    for dx in range(-r, r + 1):
        for dy in range(-r, r + 1):
            if (x + dx, y + dy) in tiles:
                return True
    return False


def traps(seen, edges):
    """Reachable standing spots that can't get back to any campfire (softlocks; there is no fail state)."""
    from collections import deque
    fires = [(x, y) for (c, x, y) in markers() if c in 'BS']
    good = deque(st for st in seen if st[0] == 's' and (st[1], st[2]) in fires)
    ok = set(good)
    while good:
        st = good.popleft()
        for parent in edges.get(st, ()):
            if parent not in ok:
                ok.add(parent)
                good.append(parent)
    bad = sorted((st[1], st[2]) for st in seen if st[0] == 's' and st not in ok)
    return bad


def region_of(x, y):
    for (n, x0, y0, x1, y1) in regions:
        if x0 <= x <= x1 and y0 <= y <= y1:
            return n
    return '?'


SCREEN_W, SCREEN_H = 20, 11.25   # tiles one screen shows at zoom 2 (1280 x 720 / 2 / 32)
# What counts as "something to do" on a screen, by marker char (plain coins don't count).
THING_KINDS = {
    'fire': 'BS',
    'npc': NPC_CHARS,
    'secret': 'eGKQLynfplZ',  # sunseeds, errand items, coin caches, fossils, lenses, deep lanterns, moonpetals
    'challenge': 'j',         # a cairn at the end of a checked course (check_courses); the course start counts too
    'enemy': 'khmr',
    'landmark': 'TFwz',       # summit, race flag, lookouts, landmarks (signs don't count)
}
COIN_CHARS = 'co'


def screen_of(x, y):
    return int(x // SCREEN_W), int(y // SCREEN_H)


STANDING = {}

# ---------------------------------------------------------------------------------------------------------------------
# ROUND 4 SCREEN QUALITY RULES (enforced by --check). Per reachable screen (SCREEN_W x SCREEN_H tiles):
#   R1 NO FLAT CORRIDOR: the walkable floor must change height or have a gap somewhere (a screen of 10+ walkable
#      columns on one or two rows with no step and no gap fails).
#   R2 NO BARE SHAFT: a shaft screen (reachable rows mostly <= SHAFT_WIDTH wide, SHAFT_ROWS+ rows tall) needs a broken
#      wall (WALL_BREAKS_MIN separate wall-face segments: ledges, notches, alcoves) instead of two straight walls.
#   R3 TERRAIN FEATURES: at least FEATURES_MIN of: floor steps, gaps/pits, ledges and platforms, slope runs, overhang
#      lips, broken wall faces (two face segments = one feature).
#   R4 CONTENT: a secret, a challenge, an NPC, a landmark, an enemy group (2+) or an obstacle. Critters alone and
#      campfires alone no longer count.
# ---------------------------------------------------------------------------------------------------------------------
FEATURES_MIN = 4
# A screen is judged once you can really be in it: at least this many reachable tiles (standing, swimming, riding an
# updraft). Screen-grid slivers (a corner of sky you glide through) are listed, not judged.
SLIVER_TILES = 8
QUALITY_INFO = {}
SHAFT_WIDTH, SHAFT_ROWS, WALL_BREAKS_MIN = 5, 8, 4
ENEMY_CHARS = 'khmrdqstJ'          # round 4 adds swift d, pill bug q, snail s, bat t, jelly J
OBSTACLE_CHARS = 'IROWP%'          # icicle, crumbling ledge, log roller, gust vent, puff mushroom, barred gate
CONTENT_KINDS = ('secret', 'challenge', 'npc', 'landmark', 'enemies', 'obstacle')


def screen_rect(sc):
    c, r = sc
    return (int(c * SCREEN_W), int(r * SCREEN_H), int((c + 1) * SCREEN_W) - 1, int((r + 1) * SCREEN_H) - 1)


def screen_quality(sc, tiles, stand, kinds, got):
    """Measures one screen. Returns (features dict, failed rule list)."""
    x0, y0, x1, y1 = screen_rect(sc)
    inside = lambda x, y: x0 <= x <= x1 and y0 <= y <= y1
    S = sorted((x, y) for (x, y) in stand if inside(x, y))
    R = [(x, y) for (x, y) in tiles if inside(x, y)]
    Rset = set(R)
    f = {'steps': 0, 'gaps': 0, 'ledges': 0, 'slopes': 0, 'lips': 0, 'walls': 0}
    by_x = {}
    for (x, y) in S:
        by_x.setdefault(x, set()).add(y)
    xs = sorted(by_x)
    for a, b in zip(xs, xs[1:]):
        if b == a + 1 and by_x[a] != by_x[b]:
            f['steps'] += 1
    by_y = {}
    for (x, y) in S:
        by_y.setdefault(y, []).append(x)
    for y, row in by_y.items():
        row.sort()
        for a, b in zip(row, row[1:]):
            if 1 < b - a <= 7:
                f['gaps'] += 1
    # ledges / platforms: runs of floor under standing tiles that have open air below them (or are one-way)
    seen_runs = set()
    for (x, y) in S:
        fl = get(x, y + 1)
        if fl == '=' or (fl in SOLID and not solid_or_floor(get(x, y + 2))):
            k = x
            while (k - 1, y) in stand and (get(k - 1, y + 1) == '=' or (get(k - 1, y + 1) in SOLID and not solid_or_floor(get(k - 1, y + 2)))):
                k -= 1
            seen_runs.add((k, y))
    f['ledges'] = len(seen_runs)
    slope_runs = set()
    for (x, y) in S:
        if get(x, y) in SLOPES and get(x - 1, y) not in SLOPES:
            slope_runs.add((x, y))
    f['slopes'] = len(slope_runs)
    # the open air around the path: non-solid tiles of the screen within 3 tiles of a reachable tile
    A = set()
    for (x, y) in R:
        for dx in range(-3, 4):
            for dy in range(-3, 4):
                ax, ay = x + dx, y + dy
                if inside(ax, ay) and not solid_or_floor(get(ax, ay)) or (inside(ax, ay) and get(ax, ay) in '=^~'):
                    A.add((ax, ay))
    # overhang lips: rock with open air below and open air beside it on that row
    for (x, y) in A:
        c = get(x, y - 1)
        if c in SOLID and (not solid_or_floor(get(x - 1, y - 1)) or not solid_or_floor(get(x + 1, y - 1))):
            f['lips'] += 1
    # broken wall faces: separate vertical runs of exposed rock side faces along the open air
    segs = 0
    for d in (-1, 1):
        for (x, y) in A:
            wx = x + d
            if get(wx, y) in SOLID and not ((x, y - 1) in A and get(wx, y - 1) in SOLID):
                segs += 1
    f['walls'] = segs
    # water: the bed and the rocks under the surface shape a swim the same way floors shape a walk
    bed = {}
    for (x, y) in A:
        if get(x, y) in WATER:
            yy = y
            while yy < H - 1 and get(x, yy) in WATER:
                yy += 1
            bed[x] = min(bed.get(x, H), yy) if get(x, yy) in SOLID else bed.get(x, H)
    bx = sorted(bed)
    f['bed'] = sum(1 for a, b in zip(bx, bx[1:]) if b == a + 1 and bed[a] != bed[b] and bed[a] < H and bed[b] < H)
    f['islands'] = sum(1 for (x, y) in A if get(x, y) in WATER and get(x, y - 1) in SOLID and get(x, y + 1) in WATER)
    score = f['bed'] // 2 + min(f['islands'], 2) + f['steps'] + f['gaps'] + f['ledges'] + f['slopes'] + min(f['lips'], 3) + segs // 2
    f['score'] = score
    fails = []
    rows_used = len(by_y)
    if len(xs) >= 10 and rows_used <= 2 and f['steps'] == 0 and f['gaps'] == 0:
        fails.append('R1 flat corridor')
    widths = {}
    for (x, y) in A:
        widths[y] = widths.get(y, 0) + 1
    narrow = [y for y, n in widths.items() if n <= SHAFT_WIDTH]
    if len(widths) >= SHAFT_ROWS and len(narrow) >= .7 * len(widths) and segs < WALL_BREAKS_MIN:
        fails.append('R2 bare shaft')
    if score < FEATURES_MIN:
        fails.append(f'R3 features {score}<{FEATURES_MIN}')
    if not (kinds & set(CONTENT_KINDS)):
        fails.append('R4 no content')
    return f, fails


def quality_report(screens, tiles, got, stand, verbose=True):
    """Runs the round 4 rules on every reachable screen; returns {screen: fails}."""
    out = {}
    counts_by_screen = {}
    for (x, y) in tiles:
        counts_by_screen[screen_of(x, y)] = counts_by_screen.get(screen_of(x, y), 0) + 1
    slivers = 0
    for sc, kinds in screens.items():
        if counts_by_screen.get(sc, 0) < SLIVER_TILES:
            slivers += 1
            continue
        f, fails = screen_quality(sc, tiles, stand, kinds, got)
        out[sc] = (f, fails)
    QUALITY_INFO['slivers'] = slivers
    bad = {sc: v for sc, v in out.items() if v[1]}
    if verbose:
        counts = {}
        for sc, (f, fails) in bad.items():
            for r in fails:
                counts[r.split(' ')[0]] = counts.get(r.split(' ')[0], 0) + 1
        print(f'screen quality: {len(out)} screens, {len(out) - len(bad)} pass, {len(bad)} fail  {dict(sorted(counts.items()))}', file=sys.stderr)
        if os.environ.get('QUALITY_LIST'):
            for sc in sorted(bad, key=lambda s: (s[1], s[0])):
                f, fails = bad[sc]
                x0, y0, x1, y1 = screen_rect(sc)
                print(f'  {sc} tiles {x0}-{x1},{y0}-{y1} {region_of((x0 + x1) // 2, (y0 + y1) // 2)}: {fails} {f}', file=sys.stderr)
    return out


# Round 4 content pass: a judged screen with nothing to do gets an enemy pair or an obstacle that fits its region.
# Markers only, on open tiles (nothing the solver walks on changes), placed away from other markers.
CAVE_FOES = 'kqk'
COURSES_BOXES = [(95, 124, 125, 132), (68, 168, 100, 180), (124, 134, 156, 150), (202, 136, 233, 169), (225, 168, 243, 176), (364, 20, 377, 53), (348, 70, 369, 80)]


def in_course(x, y):
    return any(x0 <= x <= x1 and y0 <= y <= y1 for (x0, y0, x1, y1) in COURSES_BOXES)
def region_theme(name):
    if name in ('ICE CAVE', 'ICEFALL', 'SUMMIT', 'SNOW COL'):
        return 'ice'
    if name in ('WIND CAVES', 'WINDY HEATH', 'GALE RIDGE'):
        return 'wind'
    if name in ('TIDE CAVES', 'SEA CAVE', 'SUNKEN GROTTO', 'STILL WATER', 'DEEP SPRING', 'LAKE', 'STRAIT'):
        return 'water'
    if name in ('LOWER CAVES', 'OLD TUNNEL', 'ROOT CATHEDRAL', 'ROOT HOLLOW', 'FOSSIL HALL', 'BARROW CAVES', 'GLOWWORM GROTTO', 'WARM VENTS', 'HIVE HOLLOW'):
        return 'cave'
    return 'outdoor'


CONTENT_LOG = {}


def content_pass(quality, tiles, stand):
    added = 0
    tset = set(tiles)
    for sc in sorted(quality, key=lambda s: (s[1], s[0])):
        f, fails = quality[sc]
        if not any(r.startswith('R4') for r in fails):
            continue
        x0, y0, x1, y1 = screen_rect(sc)
        cx, cy = (x0 + x1) // 2, (y0 + y1) // 2
        names = {}
        for (x, y) in tiles:
            if x0 <= x <= x1 and y0 <= y <= y1:
                names[region_of(x, y)] = names.get(region_of(x, y), 0) + 1
        theme = region_theme(max(names, key=names.get) if names else '?')
        floors = sorted((x, y) for (x, y) in stand if x0 <= x <= x1 and y0 <= y <= y1 and get(x, y) == '.'
                        and get(x, y + 1) in SOLID and get(x, y - 1) == '.'
                        and not near_marker(x, y, 2) and not in_course(x, y))
        ceilings = sorted((x, y) for (x, y) in tset if x0 <= x <= x1 and y0 <= y <= y1 and get(x, y) == '.' and get(x, y - 1) in SOLID
                          and not near_marker(x, y, 2) and not in_course(x, y))
        ceilings += sorted((x, y - k) for (x, y) in stand if x0 <= x <= x1 and y0 <= y <= y1 for k in (2, 3)
                           if get(x, y - k) == '.' and get(x, y - k - 1) in SOLID and all(get(x, y - j) == '.' for j in range(0, k))
                           and not near_marker(x, y - k, 2) and not in_course(x, y))
        waters = sorted((x, y) for (x, y) in tset if x0 <= x <= x1 and y0 <= y <= y1 and get(x, y) == '~' and get(x, y - 1) == '~'
                        and not near_marker(x, y, 2))
        walls = [(x, y) for (x, y) in floors if get(x - 1, y) in SOLID or get(x + 1, y) in SOLID]
        h = hsh(*sc)
        placed = []

        def pair(chars, spots, gap=4):
            if len(spots) < 2:
                return False
            a = spots[h % len(spots)]
            b = next((p for p in spots[::-1] if abs(p[0] - a[0]) >= gap or abs(p[1] - a[1]) >= 3), None)
            if b is None:
                return False
            put(a[0], a[1], chars[0])
            put(b[0], b[1], chars[1 % len(chars)])
            placed.extend([a, b])
            return True

        def one(c, spots):
            if not spots:
                return False
            p = spots[(h // 7) % len(spots)]
            put(p[0], p[1], c)
            placed.append(p)
            return True

        ok = False
        if theme == 'water':
            ok = pair('JJ', waters, 5) or pair('kq', floors)
        elif theme == 'ice':
            ok = one('I', ceilings) or pair('qq', floors)
        elif theme == 'wind':
            ok = one('W', walls) or pair('dq', floors)
        elif theme == 'cave':
            ok = pair(CAVE_FOES[h % 3] + CAVE_FOES[(h + 1) % 3], floors) or one('P', floors)
        else:
            ok = pair('dq' if h % 2 else 'hq', floors) or one('P', floors)
        if not ok:
            ok = pair('kq', floors, 3) or one('P', floors) or pair('JJ', waters, 3)
        if not ok:
            # crowded screens: stand next to what is already there (coins, critters) rather than leave it empty
            loose = sorted((x, y) for (x, y) in stand if x0 <= x <= x1 and y0 <= y <= y1 and get(x, y) == '.'
                           and get(x, y + 1) in SOLID and not in_course(x, y) and get(x, y - 1) == '.')
            have = sum(1 for (x, y) in tset if x0 <= x <= x1 and y0 <= y <= y1 and get(x, y) in ENEMY_CHARS)
            if have == 1:
                ok = one('q', loose)
            if not ok:
                ok = pair('kq', loose, 3) or one('P', loose) or pair('tt', ceilings, 3)
        if ok:
            added += len(placed)
            CONTENT_LOG[sc] = ''.join(get(x, y) for (x, y) in placed)
    return added


def screen_check(tiles, got, verbose=True):
    """Classifies every screen (SCREEN_W x SCREEN_H tiles) with reachable tiles: the kinds of things to do on it, or
    coins only, or empty. Returns {(col, row): set of kinds} for reachable screens ('coins' / nothing for the rest)."""
    screens = {}
    for (x, y) in tiles:
        screens.setdefault(screen_of(x, y), set())
    enemy_count = {}
    for (c, x, y) in got:
        sc = screen_of(x, y)
        if sc not in screens:
            continue
        for kind, chars in THING_KINDS.items():
            if c in chars:
                screens[sc].add(kind)
        if c in COIN_CHARS:
            screens[sc].add('coins')
        if c in ENEMY_CHARS:
            enemy_count[sc] = enemy_count.get(sc, 0) + 1
        if c in OBSTACLE_CHARS:
            screens[sc].add('obstacle')
    for sc, n in enemy_count.items():
        if n >= 2:
            screens[sc].add('enemies')
    # brambles next to the walkable floor are an obstacle (3+ tiles on a screen)
    bram = {}
    tset = set(tiles)
    for y in range(H):
        for x in range(W):
            if g[y][x] == '*' and any((x + dx, y + dy) in tset for dx in (-1, 0, 1) for dy in (-1, 0, 1)):
                bram[screen_of(x, y)] = bram.get(screen_of(x, y), 0) + 1
    for sc, n in bram.items():
        if n >= 3 and sc in screens:
            screens[sc].add('obstacle')
    for (name, start, cairn_at, need, seg) in COURSES:   # the course start's screen has the challenge too
        if start in tiles and screen_of(*start) in screens and not any(name in p for p in PROBLEMS):
            screens[screen_of(*start)].add('challenge')
    if verbose:
        names = {}
        cells = {}
        for (x, y) in tiles:
            cells.setdefault(screen_of(x, y), []).append((x, y))
            names.setdefault(screen_of(x, y), {}).setdefault(region_of(x, y), 0)
            names[screen_of(x, y)][region_of(x, y)] += 1
        busy = [s for s, k in screens.items() if k - {'coins'}]
        coins_only = [s for s, k in screens.items() if k == {'coins'}]
        empty = [s for s, k in screens.items() if not k]
        print(f'screens: {len(screens)} reachable, {len(busy)} with something to do, {len(coins_only)} coins only, '
              f'{len(empty)} empty', file=sys.stderr)
        for kind in THING_KINDS:
            print(f'  {kind:10s} {sum(1 for k in screens.values() if kind in k)}', file=sys.stderr)
        for s in sorted(coins_only + empty, key=lambda s: (s[1], s[0])):
            x, y = int(s[0] * SCREEN_W + SCREEN_W / 2), int(s[1] * SCREEN_H + SCREEN_H / 2)
            print(f'  {"coins" if screens[s] else "EMPTY"} screen {s} (tiles {int(s[0] * SCREEN_W)}-{int((s[0] + 1) * SCREEN_W) - 1}, '
                  f'{int(s[1] * SCREEN_H)}-{int((s[1] + 1) * SCREEN_H) - 1}) {max(names[s], key=names[s].get)} '
                  f'{len(cells[s])} tiles e.g. {sorted(cells[s])[:: max(1, len(cells[s]) // 6)][:6]}', file=sys.stderr)
    return screens


def screen_rows(screens):
    """One char per screen for HikeWorldMap.Screens: ' ' unreachable, '0' empty, 'c' coins only, else the first
    kind letter in THING_KINDS order (f fire, n npc, s secret, j challenge, e enemy, l landmark)."""
    cols, rows = int(-(-W // SCREEN_W)), int(-(-H // SCREEN_H))
    letter = {'fire': 'f', 'npc': 'n', 'secret': 's', 'challenge': 'j', 'enemy': 'e', 'landmark': 'l'}
    out = []
    for r in range(rows):
        line = ''
        for c in range(cols):
            k = screens.get((c, r))
            if k is None:
                line += ' '
            elif not k:
                line += '0'
            elif k == {'coins'}:
                line += 'c'
            else:
                line += next((letter[n] for n in THING_KINDS if n in k), 'e' if 'enemies' in k else 'j' if 'obstacle' in k else 'c')
        out.append(line)
    return out


def check():
    sx, sy = spots['spawn']
    stages = STAGES + GATE_STAGES
    marks = markers()
    result = {}
    import multiprocessing as mp
    with mp.get_context('fork').Pool(min(len(stages), os.cpu_count() or 1)) as pool:
        outs = pool.map(_stage, [(name, gear, seg, (sx, sy)) for name, gear, seg in stages])
    for (name, gear, seg), (tiles, bad, stand_tiles) in zip(stages, outs):
        got = [m for m in marks if (near(tiles, m[1], m[2]) if m[0] in 'com' else near_row(tiles, m[1], m[2]))]
        result[name] = (tiles, got)
        STANDING[name] = stand_tiles
        coins_got = sum(1 for m in got if m[0] in 'co')
        print(f'{name:22s} tiles {len(tiles):5d}  markers {len(got)}/{len(marks)}  coins {coins_got}'
              + (f'  traps {len(bad)} {bad[:10]}' if bad is not None else ''), file=sys.stderr)
        if bad:
            PROBLEMS.append(f'{len(bad)} softlock spots with {name}: {bad[:10]}')
    for (name, gear, seg) in GATE_STAGES:
        tiles, got = result.pop(name)
        top = any(m[0] == 'T' for m in got)
        print(f'  summit gate: {name:22s} summit {"REACHED (bad)" if top else "out of reach (ok)"}', file=sys.stderr)
        if top:
            PROBLEMS.append(f'summit reachable {name}')
    return result, marks


def _stage(job):
    name, gear, seg, start = job
    STAGE['segments'] = seg
    edges = {}
    seen = solve(start, gear, seg, edges)
    STANDING[name] = None
    stand_tiles = {(st[1], st[2]) for st in seen if st[0] == 's'}
    return reachable_tiles(seen), (traps(seen, edges) if name in TRAP_STAGES else None), stand_tiles


def check_courses():
    """Every cairn needs real moves from its course start (full gear, 7 segments): see `cairn`."""
    full = {'claws', 'cape', 'boots', 'goggles', 'charm'}
    import multiprocessing as mp
    with mp.get_context('fork').Pool(min(max(1, len(COURSES)), os.cpu_count() or 1)) as pool:
        outs = pool.map(_course, [(c, full) for c in COURSES])
    for (name, start, (cx, cy), need, seg), got in zip(COURSES, outs):
        ok = got is not None and got >= need
        print(f'  course {name:14s} moves {got} (needs {need}, {seg} segments) {"ok" if ok else "TOO EASY" if got is not None else "UNREACHABLE"}', file=sys.stderr)
        if not ok:
            PROBLEMS.append(f'course {name}: {got} moves from {start} to the cairn at {(cx, cy)}, needs {need}')
    for (name, x, y) in LOOKOUTS:
        sky = all(get(x, yy) not in SOLID and get(x, yy) not in SLOPES for yy in range(0, y))
        open_tiles = max(sum(1 for dx in range(1, 13) for dy in range(-4, 6) if get(x + d * dx, y + dy) in '.~^')
                         for d in (-1, 1))
        ok = sky and open_tiles >= 70
        print(f'  lookout {name:12s} sky {sky} open {open_tiles}/120 {"ok" if ok else "NO VIEW"}', file=sys.stderr)
        if not ok:
            PROBLEMS.append(f'lookout {name} at {(x, y)} has no view (sky {sky}, open {open_tiles})')


def _course(job):
    (name, start, (cx, cy), need, seg), gear = job
    STAGE['segments'] = seg
    cost = {}
    solve(start, gear, seg, cost=cost)
    best = None
    for st, c in cost.items():
        if st[0] in ('s', 'w') and abs(st[1] - cx) <= 1 and st[2] in (cy, cy - 1):
            best = c if best is None else min(best, c)
    return best


# Round 4 gear order: claws (Bram, start area), then boots (Tansy, old watch) and cape (Juniper, forest) in either
# order, goggles (Ferris, east beach: reachable with boots through the old tunnel), the charm (deep spring). Sunseeds:
# Kip's race (cape), Pebble, Hollis, Lumen, the sunken grotto. Every stage is checked for softlocks (swim aware).
STAGES = [
    ('start', set(), 2),
    ('claws', {'claws'}, 2),
    ('claws+boots', {'claws', 'boots'}, 2),
    ('claws+cape', {'claws', 'cape'}, 2),
    ('claws+boots+goggles', {'claws', 'boots', 'goggles'}, 2),
    ('claws+cape+boots', {'claws', 'cape', 'boots'}, 3),
    ('+goggles', {'claws', 'cape', 'boots', 'goggles'}, 4),
    ('+charm 5 seg', {'claws', 'cape', 'boots', 'goggles', 'charm'}, 5),
    ('all 7 seg', {'claws', 'cape', 'boots', 'goggles', 'charm'}, 7),
]
FULL = 'all 7 seg'
TRAP_STAGES = tuple(n for n, _, _ in STAGES)
# Round 4 summit gate: with any one gear missing the summit must be out of reach (7 segments, so stamina is no excuse).
ALL_GEAR = ('claws', 'cape', 'boots', 'goggles', 'charm')
GATE_STAGES = [(f'gate without {g}', set(ALL_GEAR) - {g}, 7) for g in ALL_GEAR]
PROBLEMS = []

# =====================================================================================================================
# Output helpers
# =====================================================================================================================

def preview(path, reach=None):
    from PIL import Image
    colors = {'#': (110, 96, 84), 'x': (170, 140, 110), 'X': (190, 120, 90), '~': (60, 120, 200), 'o': (255, 220, 90),
              '^': (200, 230, 250), '*': (180, 50, 60), '=': (200, 160, 100), '.': (180, 214, 238)}
    img = Image.new('RGB', (W, H))
    for y in range(H):
        for x in range(W):
            c = g[y][x]
            col = colors.get(c)
            if col is None:
                col = (80, 160, 90) if c in SLOPES else (255, 40, 200)
            if reach is not None and (x, y) in reach:
                col = (255, 140, 0)
            img.putpixel((x, y), col)
    crop = os.environ.get('CROP')
    if crop:
        x0, y0, x1, y1 = map(int, crop.split(','))
        img = img.crop((x0, y0, x1, y1))
        img = img.resize(((x1 - x0) * 8, (y1 - y0) * 8), Image.NEAREST)
        img.save(path)
        return
    img = img.resize((W * 4, H * 4), Image.NEAREST)
    img.save(path)


def write_cs(path):
    lines = []
    lines.append('// Generated by tools/highpine-world.py: edit the generator, not this file.')
    lines.append('using Microsoft.Xna.Framework;')
    lines.append('')
    lines.append('namespace ECS_Base.Mechanics.Hike.Data')
    lines.append('{')
    lines.append('    /// <summary>')
    lines.append(f'    /// The island of Highpine as text: one character = one 32 px tile, {W} x {H} tiles. Legend in <see cref="HikeLegend"/>.')
    lines.append('    /// Built and checked (gear order, no softlocks) by tools/highpine-world.py; tests check markers and spots.')
    lines.append('    /// </summary>')
    lines.append('    public static class HikeWorldMap')
    lines.append('    {')
    lines.append('        /// <summary>Named regions as tile rectangles; the first one containing a tile wins.</summary>')
    lines.append('        public static readonly (string Name, Rectangle Tiles)[] Regions =')
    lines.append('        {')
    for (n, x0, y0, x1, y1) in regions:
        lines.append(f'            ("{n}", new Rectangle({x0}, {y0}, {x1 - x0 + 1}, {y1 - y0 + 1})),')
    lines.append('        };')
    lines.append('')
    lines.append('        /// <summary>Named standing tiles (warps for footage and tests, NPC homes, race start).</summary>')
    lines.append('        public static readonly (string Name, Point Tile)[] Spots =')
    lines.append('        {')
    for k, (x, y) in spots.items():
        lines.append(f'            ("{k}", new Point({x}, {y})),')
    lines.append('        };')
    lines.append('')
    lines.append(f'        /// <summary>')
    lines.append(f'        /// One char per screen ({SCREEN_W} x {SCREEN_H} tiles, what the camera shows at zoom 2), from the generator\'s')
    lines.append(f'        /// screen check: \' \' unreachable, \'-\' a corner you only pass through, \'0\' nothing to do, \'c\' coins only, else the main thing on it')
    lines.append(f'        /// (f campfire, n NPC, s secret or collectible, j movement challenge, e critter, l landmark or lookout).')
    lines.append(f'        /// </summary>')
    lines.append(f'        public const float ScreenTilesWide = {SCREEN_W}f, ScreenTilesHigh = {SCREEN_H}f;')
    lines.append('')
    lines.append('        public static readonly string[] Screens =')
    lines.append('        {')
    for r in SCREENS:
        lines.append('            "' + r + '",')
    lines.append('        };')
    lines.append('')
    lines.append('        public static readonly string[] Rows =')
    lines.append('        {')
    for y in range(H):
        lines.append('            @"' + ''.join(g[y]).replace('"', '""') + '",')
    lines.append('        };')
    lines.append('    }')
    lines.append('}')
    with open(path, 'w', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')


def space_coins():
    """Round 3 rough spot: coins right next to a campfire read as clutter (and hide under the fire). Drop any coin
    within 2 tiles sideways / 1 up or down of a campfire."""
    fires = [(x, y) for y in range(H) for x in range(W) if g[y][x] == 'B']
    for (fx, fy) in fires:
        for y in range(fy - 1, fy + 2):
            for x in range(fx - 2, fx + 3):
                if get(x, y) in COIN_CHARS:
                    put(x, y, '.' if get(x, y) == 'c' else '~')


space_coins()


if __name__ == '__main__':
    args = sys.argv[1:]
    res = None
    writing = any(not a.startswith('--') and ':' not in a and ',' not in a and not a.endswith('.png') for a in args)
    if '--check' in args or writing:
        # Writing the map always runs the whole check (a map that fails it is still written, but the exit code is 1).
        res, marks = check()
        if '--check' in args:
            args.remove('--check')
        def show(stage, chars):
            tiles, got = res[stage]
            names = [k for k, v in spots.items() if near(tiles, v[0], v[1])]
            print(stage, 'markers', ''.join(sorted(set(m[0] for m in got if m[0] in chars))), file=sys.stderr)
        for st in res:
            show(st, 'GKQFTL' + NPC_CHARS + 'Bey')
        for m in marks:
            if m[0] in 'eyLKGQTF' + NPC_CHARS + 'B':
                first = next((st for st in res if m in res[st][1]), None)
                print('  first', m, first, region_of(m[1], m[2]), file=sys.stderr)
        uncovered = sorted(t for t in res[FULL][0] if region_of(*t) == '?')
        print('reachable tiles outside every region:', len(uncovered), uncovered, file=sys.stderr)
        missing = [m for m in marks if m not in res[FULL][1] and m[0] != 'm']
        print('unreachable with everything:', missing, file=sys.stderr)
        if missing:
            PROBLEMS.append(f'unreachable markers: {missing}')
        if uncovered:
            PROBLEMS.append(f'{len(uncovered)} reachable tiles outside every region')
        check_courses()
        screens = screen_check(*res[FULL])
        SCREENS[:] = screen_rows(screens)
        quality = quality_report(screens, res[FULL][0], res[FULL][1], STANDING[FULL], verbose=False)
        before = sum(1 for v in quality.values() if v[1])
        added = 0 if R4_BEFORE else content_pass(quality, res[FULL][0], STANDING[FULL])
        if added:
            marks = markers()
            tiles_full = res[FULL][0]
            got_full = [m for m in marks if (near(tiles_full, m[1], m[2]) if m[0] in 'com' else near_row(tiles_full, m[1], m[2]))]
            res[FULL] = (tiles_full, got_full)
            screens = screen_check(tiles_full, got_full, verbose=False)
            SCREENS[:] = screen_rows(screens)
        if os.environ.get('QUALITY_LIST'):
            for sc, v in sorted(CONTENT_LOG.items()):
                print(f'    placed {sc}: {v}', file=sys.stderr)
        print(f'content pass: {added} placed on screens with no content ({before} screens failed before it)', file=sys.stderr)
        quality = quality_report(screens, res[FULL][0], res[FULL][1], STANDING[FULL])
        # sliver screens (a corner you pass through) are written as '-' when they hold nothing
        for (cx, cy) in screens:
            if (cx, cy) not in quality and cy < len(SCREENS) and cx < len(SCREENS[cy]) and SCREENS[cy][cx] in '0c':
                SCREENS[cy] = SCREENS[cy][:cx] + '-' + SCREENS[cy][cx + 1:]
        print(f'  {QUALITY_INFO.get("slivers", 0)} sliver screens (< {SLIVER_TILES} reachable tiles) not judged', file=sys.stderr)
        failing = sorted(sc for sc, (f, fails) in quality.items() if fails)
        if failing and not os.environ.get('QUALITY_WARN'):
            PROBLEMS.append(f'{len(failing)} screens fail the round 4 quality rules (QUALITY_LIST=1 lists them): {failing[:12]}')
        tile_count = {}
        for (x, y) in res[FULL][0]:
            tile_count[screen_of(x, y)] = tile_count.get(screen_of(x, y), 0) + 1
        empty = sorted(sc for sc, k in screens.items() if not k and tile_count.get(sc, 0) >= SLIVER_TILES)
        if empty:
            PROBLEMS.append(f'{len(empty)} reachable screens with nothing on them: {empty}')
    if '--trace' in args:
        i = args.index('--trace')
        stage, tx, ty = args[i + 1].split(':')
        stages = {n: (gr, sg) for n, gr, sg in STAGES}
        gear, seg = stages[stage]
        STAGE['segments'] = seg
        path = trace(solve(spots['spawn'], gear, seg), int(tx), int(ty))
        print(path, file=sys.stderr)
        del args[i:i + 2]
    if '--preview' in args:
        i = args.index('--preview')
        preview(args[i + 1], res[os.environ.get('STAGE', FULL)][0] if res else None)
        del args[i:i + 2]
    if '--dump' in args:
        i = args.index('--dump')
        x0, y0, x1, y1 = map(int, args[i + 1].split(','))
        for y in range(y0, y1 + 1):
            print(f'{y:3d} ' + ''.join(g[y][x0:x1 + 1]), file=sys.stderr)
        del args[i:i + 2]
    if args:
        write_cs(args[0])
        print('wrote', args[0], file=sys.stderr)
    if PROBLEMS:
        print('CHECK FAILED:', file=sys.stderr)
        for p in PROBLEMS:
            print('  ' + p, file=sys.stderr)
        sys.exit(1)
