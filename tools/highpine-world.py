# Authoring aid for HIGHPINE's world: builds the island as text rows, checks it with a coarse reachability
# solver (gear chain, every collectible, gates closed before their gear) and writes Mechanics/Hike/Data/HikeWorldMap.cs.
#   python tools/highpine-world.py [Mechanics/Hike/Data/HikeWorldMap.cs] [--check] [--preview preview.png]
# --check (also run whenever the map is written): per-gear-stage reachability, softlocks, region coverage, and the
# SCREEN CHECK: every reachable screen (20 x 11.25 tiles) must have something to do on it (exit code 1 otherwise).
# Edit this file, not HikeWorldMap.cs. Legend: see HikeLegend in HikeTerrain.cs.
import os
import sys

W, H = 270, 140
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


SOLID = set('#xX')
SLOPES = set('/\\uUvV')
WATER = set('~o')


def solid_or_floor(c):
    return c in SOLID or c in SLOPES or c == '='


def region(name, x0, y0, x1, y1):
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
fill(7, 121, 40, 128, '~')
fill(1, 121, 6, 128, '~')
fill(41, 119, 47, 125, '.')          # air pocket (dry chamber)
fill(41, 126, 47, 128, '#')
for x in (12, 18, 24, 30, 36):
    put(x, 124, 'o')
fill(15, 121, 16, 123, '#'); fill(27, 126, 28, 128, '#')   # rocks to swim around
on('seacave', 44, 119)
put(45, floor_under(45, 119), 'e')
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
fill(117, 50, 120, 105, '^')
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
put(99, 103, 'e')
# Cracked floor at the east end: a shortcut down into the mine (stone boots).
carve(94, 105, 95, 118)
fill(94, 104, 95, 104, 'x')
ladder(94, 95, 105, 124)
# The climb from the forest to the top: walls of 4 with ledges (claws).
on('watch-base', 97, 80)
on('watch', 109, 30)
on('watch-fire', 107, 30, 'B')
on('tansy', 112, 30, 'a')
on(None, 104, 60, 'e')               # seed on a ledge of the climb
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
carve(259, 112, 261, 128)            # ladder up to the east beach
ladder(259, 261, 112, 130)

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
on(None, 171, 42, 'e')
carve(172, 6, 174, 40)               # rung shaft up to the summit's east shoulder (no gear)
ladder(172, 174, 9, 45)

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
on(None, 210, 20, 'e')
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
region('EAST BEACH', 241, 80, 269, 139)
carve(190, 66, 236, 93)
fill(190, 94, 236, 97, '#')
carve(232, 52, 233, 65)              # hole from the orchard shelf
ladder(232, 233, 52, 65)
fill(232, 66, 233, 93, '^')          # vent under it
fill(212, 67, 213, 93, '^')          # vent in the middle
fill(201, 71, 210, 71, '#')          # high shelf (glide off the middle vent)
fill(216, 76, 222, 76, '#')
fill(196, 88, 199, 93, '#')          # a climbing block
carve(237, 92, 251, 93)              # side passage to the east cliffs
carve(205, 94, 207, 127)             # ladder down to the old tunnel
ladder(205, 207, 94, 130)
carve(190, 44, 191, 65)              # the snow col's ice shaft drops into the hollow
on('hive', 220, 80)
on('hive-fire', 226, 80, 'B')
on(None, 204, 70, 'e')
on(None, 224, 80, 'h'); on(None, 202, 80, 'h'); on(None, 208, 70, 'm'); on(None, 228, 70, 'm')
on(None, 198, 70, 'y')
for x in (192, 194, 216, 218, 220):
    on(None, x, 80, 'c')
on(None, 202, 66, 'c'); on(None, 206, 66, 'c'); on(None, 219, 70, 'c')




# =====================================================================================================================
# Slopes: every 1-tile step on an open surface becomes a 45 degree slope (taller steps stay walls: claws).
# =====================================================================================================================

def airy(c):
    """Open air, or a marker in open air."""
    return c not in SOLID and c not in SLOPES and c not in WATER and c not in '=^*'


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
NPC_CHARS = '123456789ab'


def passable(c, gear):
    if c in SOLID:
        if c == 'x' and 'boots' in gear:
            return True
        if c == 'X' and 'charm' in gear:
            return True
        return False
    return True


def floor_tile(c, gear):
    return (c in SOLID and not passable(c, gear)) or c == '=' or c in SLOPES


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
    out = []
    for _ in range(240):
        t += dt
        if steer:
            for (ts, nvx) in steer:
                if abs(t - ts) < dt / 2:
                    vx = nvx
        falling = vy > 0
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
    if not passable(c, gear) or is_water(c):
        return c in SLOPES
    return floor_tile(get(x, y + 1), gear) or c in SLOPES


def solve(start, gear, segments, edges=None):
    from collections import deque
    seen = {}
    q = deque()
    cur = [None]

    def push(state):
        if edges is not None and cur[0] is not None:
            edges.setdefault(state, set()).add(cur[0])
        if state not in seen:
            seen[state] = cur[0]
            q.append(state)

    push(('s',) + start)
    climb_max = segments * CLIMB_TILES_PER_SEGMENT
    while q:
        st = q.popleft()
        cur[0] = st
        kind, x, y = st
        if kind == 's':
            px, py = x * T + T / 2, (y + 1) * T
            launches = []
            for d in (-1, 1):
                for vx in (RUN * d, RUN * d * .5):
                    for vy in (-JUMP, -JUMP * .6, 0):
                        launches.append((vx, vy))
            launches.append((0, -JUMP))
            # drop through a one-way ledge
            if get(x, y + 1) == '=':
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
                    push(('s', x + d, y))
            # wall right beside you
            if 'claws' in gear:
                for d in (-1, 1):
                    if not passable(get(x + d, y), gear):
                        push(('cw', x, y * 100 + (d + 1)))
        elif kind == 'cw' or kind == 'c':
            pass
        elif kind == 'w':
            # swimming
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                c = get(x + dx, y + dy)
                if is_water(c):
                    push(('w', x + dx, y + dy))
                elif passable(c, gear) and c != '^':
                    # leave the water: jump out from the surface or walk out sideways
                    px, py = (x + dx) * T + T / 2, (y + dy + 1) * T - 1
                    for vx in (-RUN, 0, RUN):
                        for glide in ((False, True) if 'cape' in gear else (False,)):
                            for r in arcs(x * T + T / 2, (y + 1) * T - 4, vx, -JUMP * SWIM_JUMP, gear, glide, from_water=True):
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
                            if r[0] != 'updraft':
                                handle(r, gear, push)
        # climbing states are expanded inline (see handle_climb)
        if kind == 'cw':
            cx, code = x, y
            cy, qq, d = code // 100, (code // 10) % 10, code % 10 - 1
            handle_climb(cx, cy, d, climb_max, (cy + 1) - qq / 4.0, gear, push)
    return seen


def handle(r, gear, push):
    kind = r[0]
    if kind == 'land':
        x, y = r[1]
        if standing(x, y, gear):
            push(('s', x, y))
    elif kind == 'water':
        if 'goggles' in gear:
            push(('w',) + r[1])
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
            if c in 'SBceokhmrGKQFTiLy' or c in NPC_CHARS:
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
    'secret': 'eGKQLy',
    'challenge': 'j',
    'enemy': 'khmr',
    'landmark': 'TFiw',
}
COIN_CHARS = 'co'


def screen_of(x, y):
    return int(x // SCREEN_W), int(y // SCREEN_H)


def screen_check(tiles, got, verbose=True):
    """Classifies every screen (SCREEN_W x SCREEN_H tiles) with reachable tiles: the kinds of things to do on it, or
    coins only, or empty. Returns {(col, row): set of kinds} for reachable screens ('coins' / nothing for the rest)."""
    screens = {}
    for (x, y) in tiles:
        screens.setdefault(screen_of(x, y), set())
    for (c, x, y) in got:
        sc = screen_of(x, y)
        if sc not in screens:
            continue
        for kind, chars in THING_KINDS.items():
            if c in chars:
                screens[sc].add(kind)
        if c in COIN_CHARS:
            screens[sc].add('coins')
    if verbose:
        names = {}
        for (x, y) in tiles:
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
                  f'{int(s[1] * SCREEN_H)}-{int((s[1] + 1) * SCREEN_H) - 1}) {max(names[s], key=names[s].get)}', file=sys.stderr)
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
                line += next(letter[n] for n in THING_KINDS if n in k)
        out.append(line)
    return out


def check():
    sx, sy = spots['spawn']
    stages = [
        ('start', set(), 2),
        ('claws', {'claws'}, 2),
        ('claws+cape', {'claws', 'cape'}, 2),
        ('claws+cape+boots', {'claws', 'cape', 'boots'}, 3),
        ('+goggles', {'claws', 'cape', 'boots', 'goggles'}, 3),
        ('+charm 4 seg', {'claws', 'cape', 'boots', 'goggles', 'charm'}, 4),
        ('all 5 seg', {'claws', 'cape', 'boots', 'goggles', 'charm'}, 5),
        ('all 9 seg', {'claws', 'cape', 'boots', 'goggles', 'charm'}, 9),
    ]
    marks = markers()
    result = {}
    for name, gear, seg in stages:
        edges = {}
        seen = solve((sx, sy), gear, seg, edges)
        tiles = reachable_tiles(seen)
        got = [m for m in marks if (near(tiles, m[1], m[2]) if m[0] in 'com' else near_row(tiles, m[1], m[2]))]
        bad = traps(seen, edges) if name in TRAP_STAGES else None
        result[name] = (tiles, got)
        coins_got = sum(1 for m in got if m[0] in 'co')
        print(f'{name:22s} tiles {len(tiles):5d}  markers {len(got)}/{len(marks)}  coins {coins_got}'
              + (f'  traps {len(bad)} {bad[:10]}' if bad is not None else ''), file=sys.stderr)
        if bad:
            PROBLEMS.append(f'{len(bad)} softlock spots with {name}: {bad[:10]}')
    return result, marks


TRAP_STAGES = ('start', 'claws', 'claws+cape', 'claws+cape+boots', 'all 5 seg')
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
    lines.append(f'        /// screen check: \' \' unreachable, \'0\' nothing to do, \'c\' coins only, else the main thing on it')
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
        uncovered = sorted(t for t in res['all 9 seg'][0] if region_of(*t) == '?')
        print('reachable tiles outside every region:', len(uncovered), uncovered, file=sys.stderr)
        missing = [m for m in marks if m not in res['all 9 seg'][1] and m[0] != 'm']
        print('unreachable with everything:', missing, file=sys.stderr)
        if missing:
            PROBLEMS.append(f'unreachable markers: {missing}')
        if uncovered:
            PROBLEMS.append(f'{len(uncovered)} reachable tiles outside every region')
        screens = screen_check(*res['all 9 seg'])
        SCREENS[:] = screen_rows(screens)
        empty = sorted(sc for sc, k in screens.items() if not k)
        if empty:
            PROBLEMS.append(f'{len(empty)} reachable screens with nothing on them: {empty}')
    if '--trace' in args:
        i = args.index('--trace')
        stage, tx, ty = args[i + 1].split(':')
        stages = {'start': (set(), 2), 'ccb': ({'claws', 'cape', 'boots'}, 3), 'claws+cape': ({'claws', 'cape'}, 2), '4': ({'claws', 'cape', 'boots', 'goggles', 'charm'}, 4)}
        gear, seg = stages[stage]
        path = trace(solve(spots['spawn'], gear, seg), int(tx), int(ty))
        print(path, file=sys.stderr)
        del args[i:i + 2]
    if '--preview' in args:
        i = args.index('--preview')
        preview(args[i + 1], res[os.environ.get('STAGE', 'all 9 seg')][0] if res else None)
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
