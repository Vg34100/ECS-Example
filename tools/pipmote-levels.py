# Authoring aid for PIP & MOTE levels: builds the text rows and writes Data/PipLevels.cs.
import sys
OUT = sys.argv[1]

class L:
    def __init__(s, id, name, gimmick, theme, w, h):
        s.id, s.name, s.gimmick, s.theme, s.w, s.h = id, name, gimmick, theme, w, h
        s.g = [['.'] * w for _ in range(h)]
        s.movers, s.winds, s.signs, s.talks, s.intro = [], [], [], [], []
        s.dark = False; s.boss = False; s.music = 'PipMusic.Level'; s.par = 120
    def put(s, x, y, ch):
        if 0 <= x < s.w and 0 <= y < s.h: s.g[y][x] = ch
    def fill(s, x0, x1, y0, y1, ch):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1): s.put(x, y, ch)
    def ground(s, x0, x1, top, ch='#'):
        s.fill(x0, x1, top, s.h - 1, ch)
    def row(s, x0, x1, y, ch):
        s.fill(x0, x1, y, y, ch)
    def text(s, x, y, t):
        for i, ch in enumerate(t): s.put(x + i, y, ch)
    def sign(s, x, y, t):
        s.put(x, y, '!'); s.signs.append((x, y, t))
    def mover(s, x, y, tx, ty, w=3, period=4.0, phase=0.0, oneway=False):
        s.movers.append((x, y, tx, ty, w, period, phase, oneway))
    def wind(s, x, y, w, h, px, py, period=4.0, on=0.5, phase=0.0):
        s.winds.append((x, y, w, h, px, py, period, on, phase))
    def rows(s): return [''.join(r) for r in s.g]

levels = []

def pit(lv, x0, x1):
    lv.fill(x0, x1, 0, lv.h - 1, '.')

# ---------------------------------------------------------------- 1-1 Meadow Path: basics, then the AIR DIVE
m = L('1-1', 'MEADOW PATH', 'Run, jump, throw Mote, and dive', 'Meadow', 190, 28)
F = 24  # floor top; standing row 23
m.ground(0, 44, F)
m.put(3, 23, 'P')
m.sign(6, 23, 'Run with {MOVE}. Jump with {JUMP}.')
m.text(9, 22, 'ooooo')
m.fill(16, 17, 22, 23, '#'); m.put(14, 23, 'j')
m.sign(20, 23, 'Hold {JUMP} longer to jump higher.')
m.fill(24, 26, 21, 23, '#'); m.put(22, 23, 'j')
m.text(24, 19, 'ooo')
m.sign(29, 23, 'Land on enemies to stomp them.')
m.put(33, 23, 'w')
m.sign(36, 23, 'Hit blocks from below.')
m.put(37, 20, '?'); m.put(40, 20, '$'); m.put(36, 23, 'j'); m.put(39, 23, 'j')
# teach the dive over a safe ditch (a plain jump just drops in; walk out on the right)
m.ground(45, 55, 27)
m.sign(42, 23, 'Jump, then press {DIVE} in the air to dive forward.')
m.text(46, 19, 'o.o.o.o.o.o')
m.put(44, 23, 'm')
m.ground(56, 145, F)
m.sign(58, 23, 'Press {JUMP} as a dive lands to hop on.')
m.sign(62, 23, 'Hold {THROW} to aim Mote. Let go to throw.')
m.fill(66, 66, 20, 23, 'X'); m.put(63, 23, 't')
m.text(68, 22, 'ooo')
m.put(72, 23, 'F')
m.sign(74, 23, 'Spiked enemies hurt to stomp. Hit them with Mote first.')
m.put(79, 23, 's'); m.put(76, 23, 't')
# hill: high route on top (dive over the skylight to sunstone 1), low route through the tunnel below
m.fill(84, 85, 21, 23, '#')
m.fill(87, 88, 18, 23, '#')
m.fill(90, 131, 17, 20, '#')
m.fill(110, 118, 17, 20, '.')
m.text(92, 15, 'oooo')
m.text(110, 14, 'o.o.o.o.o')
m.put(126, 16, '1')
m.put(96, 23, 'w'); m.put(104, 23, 'w'); m.put(100, 20, '?')
# sunstone 2: a pocket under the tunnel floor behind cracked rock (Mote, aimed down)
m.fill(112, 115, 25, 26, '.'); m.row(113, 114, 24, 'X'); m.put(115, 26, '2')
m.put(123, 23, 'f')
m.put(138, 23, 'F')
# twist: the same dive, now over a real pit (or ride the platform)
m.sign(141, 23, 'No ditch this time. Dive across, or ride the platform.')
m.mover(147, 24, 152, 24, 3, 4.0)
m.put(144, 23, 'q')
m.ground(156, 189, F)
# sunstone 3: climb the branches on the far side, then dive back out over the pit
m.row(160, 163, 21, '-'); m.row(157, 159, 18, '-'); m.row(160, 163, 15, '-'); m.row(157, 159, 12, '-')
m.row(146, 149, 9, '-'); m.put(147, 8, '3')
m.text(163, 22, 'ooo')
m.put(170, 23, 'w'); m.put(176, 23, 'b')
m.put(179, 23, 'h')
m.sign(181, 23, 'The gate is just ahead.')
m.put(185, 23, 'G')
m.intro = [('PipStory.Wren', 'Follow the signs, Pip. Mote will stay close.')]
m.par = 100
levels.append(m)

# ---------------------------------------------------------------- 1-2 Cloud Steps: one-way clouds; secret sky route (dive catch)
c = L('1-2', 'CLOUD STEPS', 'One-way clouds: jump up through them, drop down through them', 'Sky', 200, 32)
F = 28
c.ground(0, 62, F)
c.put(3, 27, 'P')
c.sign(6, 27, 'Jump up through clouds. Hold {DOWN} and press {JUMP} to drop.')
c.row(12, 16, 25, '-'); c.row(18, 22, 22, '-'); c.row(24, 28, 19, '-')
c.row(30, 52, 19, '-'); c.text(33, 18, 'ooooo')
c.put(42, 18, 'w')
c.put(36, 27, 'f'); c.put(46, 24, '?')
c.put(57, 27, 'F')
# develop: a ferry cloud low, stepping clouds high, a lift to the top
c.mover(64, 26, 90, 26, 3, 7.0, 0.0, True)
c.row(56, 60, 16, '-'); c.row(65, 68, 17, '-'); c.row(73, 76, 17, '-')
c.put(70, 14, 'b')
c.mover(80, 17, 80, 9, 3, 5.0, 0.0, True)
# sunstone 1: a high cloud past the lift (dive)
c.row(91, 94, 6, '-'); c.put(94, 5, '1')
c.sign(91, 5, 'Throw Mote ahead, dive after it and catch it to dive again.')
# secret sky route: islands too far for one dive (dive catch chain)
c.row(108, 111, 6, '-'); c.text(101, 4, 'o.o.o')
c.row(126, 129, 5, '-'); c.put(128, 4, '3')
c.row(149, 152, 5, '-'); c.put(151, 4, 'E')
# twist: stacked cloud layers with thorn walls: drop through to get past
c.ground(96, 99, 26)
c.put(98, 25, 'F')
c.row(100, 148, 24, '-'); c.fill(118, 118, 20, 23, '*')
c.row(102, 104, 21, '-')
c.row(100, 148, 18, '-'); c.fill(134, 134, 14, 17, '*')
c.row(106, 108, 15, '-')
c.row(104, 138, 12, '-')
# sunstone 2: in a cracked rock box on the top layer (Mote)
c.fill(124, 128, 9, 11, '='); c.fill(125, 127, 10, 11, '.'); c.fill(124, 124, 10, 11, 'X'); c.put(126, 11, '2')
c.text(110, 23, 'ooooo'); c.text(138, 17, 'oooo')
c.put(126, 23, 'w'); c.put(112, 17, 'f')
c.ground(149, 199, 25)
c.put(152, 24, 'F')
c.put(160, 24, 'f'); c.put(170, 24, 'w'); c.put(178, 24, 'p')
c.put(186, 24, 'h')
c.put(194, 24, 'G')
c.par = 110
levels.append(c)

# ---------------------------------------------------------------- 1-3 Gusty Ridge: wind; the GROUND POUND
r = L('1-3', 'GUSTY RIDGE', 'Wind gusts push you back; pound down through the wind', 'Ridge', 190, 32)
F = 26
r.ground(0, 34, F)
r.put(3, 25, 'P')
r.sign(6, 25, 'Gusts blow from the right. Wait for a lull, or push through.')
r.wind(12, 14, 26, 12, -650, 0, 3.0, 0.45)
r.fill(20, 21, 24, 25, '='); r.fill(30, 30, 23, 25, '=')
r.put(26, 25, 'w')
r.ground(38, 80, F)
r.sign(40, 25, 'In the air, press {DOWN} to pound. Pound soft soil to break it.')
# under the thorn wall through a soil plug
r.fill(46, 56, 27, 28, '.'); r.row(46, 47, 26, '%'); r.row(55, 56, 26, '.')
r.fill(51, 51, 15, 25, '*')
r.text(49, 28, 'ooooo')
r.put(60, 25, 'F')
r.sign(62, 25, 'Pound, then press {JUMP} right as you land to jump extra high.')
r.fill(66, 80, 21, 25, '=')
r.wind(66, 10, 15, 11, -700, 0, 2.6, 0.5, 0.3)
r.put(74, 20, 'f')
# sunstone 1: a ledge only a pound jump reaches
r.row(70, 73, 16, '='); r.put(72, 15, '1')
# updraft gorge; sunstone 3 on a ledge low in the gorge: the wind holds you up unless you pound through it
r.wind(84, 4, 14, 22, 0, -1900, 0, 1)
r.text(86, 8, 'oooooo')
r.row(83, 92, 27, '='); r.put(88, 26, '3')
r.ground(101, 127, 22)
r.put(104, 21, 'F')
# sunstone 2: a pocket under a soil plug
r.fill(110, 116, 23, 24, '.'); r.row(112, 113, 22, '%'); r.put(115, 24, '2')
r.put(120, 21, 'p')
r.fill(125, 125, 18, 21, 'X')
r.wind(128, 6, 4, 20, 0, -2000, 0, 1)
r.ground(132, 189, 11)
r.wind(140, 2, 40, 9, -650, 0, 3.0, 0.4, 0.5)
r.fill(146, 147, 9, 10, '='); r.fill(160, 160, 8, 10, '=')
r.put(152, 10, 'r'); r.put(168, 10, 'w')
r.put(176, 10, 'h')
r.put(184, 10, 'G')
r.par = 120
levels.append(r)
# ---------------------------------------------------------------- 1-4 Switch Grove: switches by head, by Mote, by pound; secret exit past the gate
s = L('1-4', 'SWITCH GROVE', 'Switches swap red and blue blocks. Pound one from above', 'Grove', 190, 30)
F = 25
s.ground(0, 111, F)
s.put(3, 24, 'P')
s.sign(6, 24, 'Hit the switch from below to swap red and blue blocks.')
s.put(12, 21, 'S'); s.put(11, 24, 'j')
s.fill(17, 17, 18, 24, 'R')
s.put(24, 24, 'w')
s.sign(29, 24, 'Mote can hit a switch from far away.')
s.put(33, 17, 'S'); s.put(33, 24, 'u')
s.fill(38, 38, 18, 24, 'B')
s.put(42, 24, 'F')
s.sign(46, 24, 'Pound a switch from above to flip it.')
s.put(50, 25, 'S'); s.put(49, 24, 'z')
s.fill(56, 56, 18, 24, 'R')
s.put(61, 25, 'S')
s.fill(66, 66, 18, 24, 'B')
# sunstone 2: a red cage; flip it open with the floor switch
s.put(70, 25, 'S')
s.row(72, 76, 21, 'R'); s.fill(72, 72, 22, 24, 'R'); s.fill(76, 76, 22, 24, 'R'); s.put(74, 24, '2')
s.put(80, 25, 'S')
s.fill(84, 84, 18, 24, 'B')
s.put(88, 24, 'F')
# sunstone 1: pound jump onto the pillar, dive to the high ledge
s.fill(92, 93, 20, 24, '=')
s.row(100, 103, 17, '='); s.put(101, 16, '1')
s.put(97, 24, 's')
s.put(108, 21, 'S')
# twist: switch stepping stones over thorns; stand on the switch and pound it to bring the next stone
s.row(112, 140, 29, '*')
s.row(113, 114, 23, 'R'); s.put(117, 23, 'S'); s.row(120, 121, 23, 'B'); s.put(124, 23, 'S')
s.row(127, 128, 23, 'R'); s.put(131, 23, 'S'); s.row(134, 135, 23, 'B')
# sunstone 3: above the second switch, a red ledge a pound jump reaches
s.row(125, 126, 18, 'R'); s.put(126, 17, '3')
s.ground(138, 163, F)
s.put(142, 24, 'F')
s.put(150, 24, 'r')
s.put(158, 24, 'G')
# high route from the sunstone 1 ledge over the twist, past the gate, into the secret chamber
s.row(107, 110, 15, '-'); s.row(115, 118, 13, '-'); s.row(123, 126, 11, '-'); s.row(132, 135, 11, '-')
s.row(141, 144, 11, '-'); s.row(150, 153, 11, '-'); s.text(115, 11, 'oooo')
s.fill(164, 164, 12, 24, '=')
s.ground(164, 189, F)
s.put(168, 25, 'S')
s.fill(173, 173, 18, 24, 'R')
s.put(184, 24, 'E')
s.par = 120
levels.append(s)

# ---------------------------------------------------------------- 1-5 Hollow Climb: wall jumps; twist: walls too far apart (kick, then dive across)
v = L('1-5', 'HOLLOW CLIMB', 'Climb: wall slide, wall jump, and dive between far walls', 'Hollow', 34, 88)
v.fill(0, 33, 0, 87, '=')
v.fill(2, 29, 82, 84, '.'); v.ground(2, 29, 85, '#')
v.put(4, 84, 'P')
v.sign(7, 84, 'Jump at a wall, hold toward it to slide, press {JUMP} to kick off.')
v.text(9, 84, 'oo')
v.fill(30, 30, 82, 84, 'X'); v.fill(31, 32, 82, 84, '.'); v.put(32, 84, '2')
v.put(22, 84, 'b')
# shaft A
v.fill(13, 16, 55, 81, '.')
v.text(14, 72, 'o'); v.text(15, 66, 'o'); v.text(14, 60, 'o')
# landing 1
v.fill(1, 16, 52, 54, '.')
v.put(8, 54, 'F')
# sunstone 3: off-route chimney on the far left (2 wide)
v.fill(1, 2, 38, 51, '.'); v.put(2, 38, '3')
# shaft B
v.fill(5, 8, 30, 51, '.')
v.text(6, 44, 'o'); v.text(7, 38, 'o')
# landing 2
v.fill(5, 28, 27, 29, '.')
v.put(13, 29, 'F')
v.put(23, 29, 'f')
v.sign(16, 29, 'Walls too far apart? Kick off, then dive across.')
# shaft C: 10 wide; small ledges 4 rows apart on alternate walls, 6 tiles across: jump, then dive
v.fill(18, 27, 8, 26, '.')
v.row(26, 27, 26, '='); v.row(18, 19, 22, '='); v.row(26, 27, 18, '='); v.row(18, 19, 14, '='); v.row(26, 27, 10, '=')
# sunstone 1: an alcove in the right wall of shaft C
v.fill(28, 30, 12, 13, '.'); v.put(30, 13, '1')
v.text(22, 21, 'o'); v.text(23, 13, 'o')
# top room
v.fill(3, 30, 3, 7, '.')
v.put(6, 7, 'G')
v.put(12, 7, 'h')
v.par = 140
levels.append(v)

# ---------------------------------------------------------------- 1-6 Lantern Cave: darkness and lanterns; secret: soft soil to a lower cave
d = L('1-6', 'LANTERN CAVE', 'Dark cave: throw Mote into lanterns to light the way', 'Cave', 190, 36)
F = 25
d.fill(0, 189, 0, 2, '=')
d.ground(0, 189, F, '=')
d.put(3, 24, 'P')
d.sign(6, 24, 'It is dark. Throw Mote into a lantern to light it.')
d.put(10, 20, 'L'); d.put(10, 24, 'u')
d.row(16, 18, 24, '^'); d.put(14, 24, 'j')
d.put(22, 24, 'w')
d.put(26, 19, 'L'); d.put(26, 24, 'u')
d.fill(29, 32, 25, 35, '.'); d.put(28, 24, 'j')
d.fill(35, 36, 22, 24, '='); d.put(34, 24, 'j')
d.put(40, 24, 'p')
d.put(44, 20, 'L'); d.put(44, 24, 'u')
d.put(47, 24, 'F')
# spike pit with a moving platform
d.fill(50, 63, 25, 35, '.'); d.row(50, 63, 34, '^')
d.mover(50, 25, 60, 25, 3, 4.5)
d.put(49, 24, 'q')
d.put(56, 18, 'L')
d.text(53, 21, 'ooo')
# sunstone 1: behind cracked rock high on a ledge lit by a lantern (Mote)
d.row(66, 72, 20, '='); d.fill(73, 75, 17, 20, '='); d.fill(74, 75, 18, 19, '.'); d.fill(73, 73, 18, 19, 'X'); d.put(75, 19, '1')
d.put(69, 16, 'L')
d.put(70, 24, 's')
d.put(80, 24, 'b')
d.put(84, 24, 'F')
# low ceiling corridor; sunstone 2 past a long spike floor (dive)
d.fill(88, 108, 3, 18, '=')
d.row(92, 104, 24, '^')
d.fill(90, 91, 23, 24, '=')
d.fill(105, 107, 22, 24, '=')
d.put(106, 21, '2')
d.put(95, 20, 'L')
d.fill(88, 108, 25, 35, '=')
d.mover(92, 21, 101, 21, 2, 4.0)
d.put(111, 24, 'w')
d.put(114, 24, 'F')
# secret: a lantern shows soft soil; pound through to the lower cave
d.put(120, 20, 'L')
d.fill(118, 119, 25, 26, '%')
d.fill(110, 186, 27, 32, '.')
d.put(126, 32, 'w'); d.put(140, 32, 'b'); d.put(150, 30, 'L'); d.put(165, 30, 'L')
d.row(144, 150, 29, '=')
d.fill(156, 158, 30, 32, '='); d.put(157, 29, '3')
d.row(161, 167, 32, '^')
# a way back up from the lower cave: a chimney (wall jumps) under a one-way lid in the main floor
d.fill(171, 171, 25, 30, '='); d.fill(175, 175, 25, 30, '=')
d.fill(172, 174, 26, 30, '.'); d.row(172, 174, 25, '-')
d.put(182, 32, 'E')
d.put(130, 24, 'r')
d.fill(136, 137, 22, 24, '='); d.put(144, 24, 'p')
d.put(150, 20, 'L')
d.row(158, 162, 24, '^')
d.put(170, 20, 'L')
d.put(178, 24, 'h')
d.put(184, 24, 'G')
d.dark = True; d.music = 'PipMusic.Cave'; d.par = 130
levels.append(d)
# ---------------------------------------------------------------- 1-7 Bramble Gate: everything together on the way to the den
g = L('1-7', 'BRAMBLE GATE', 'Thorns everywhere: every move you know', 'Den', 200, 30)
F = 25
g.ground(0, 199, F)
g.put(3, 24, 'P')
g.put(10, 24, '*'); g.fill(16, 17, 23, 24, '*'); g.put(9, 24, 'j'); g.put(14, 24, 'j')
g.put(21, 24, 'w')
# hedge: low route through a soil tunnel, high route over the top (dive)
g.fill(30, 50, 15, 24, '*')
g.fill(26, 56, 26, 27, '.'); g.row(26, 27, 25, '%'); g.row(55, 56, 25, '.')
g.text(34, 27, 'ooooo')
g.row(24, 27, 21, '-'); g.row(25, 28, 17, '-'); g.row(27, 29, 13, '-')
g.text(36, 11, 'o.o.o.o')
g.row(52, 55, 15, '-'); g.put(54, 14, '1')
g.put(60, 24, 'F')
# switch thicket
g.put(64, 21, 'S')
g.fill(70, 70, 16, 24, 'R'); g.fill(76, 76, 16, 24, 'B')
g.put(73, 25, 'S')
g.row(79, 86, 24, '*')
g.row(80, 85, 21, 'B')
g.put(82, 20, 's')
g.ground(87, 199, F)
# sunstone 2: behind cracked rock under soil
g.fill(92, 97, 26, 27, '.'); g.row(92, 93, 25, '%'); g.fill(98, 98, 26, 27, 'X'); g.fill(99, 101, 26, 27, '.'); g.put(101, 27, '2')
g.put(104, 24, 'F')
# gusty thorn field: gusts from the right over a long thorn strip with islands
g.wind(110, 8, 40, 17, -650, 0, 3.0, 0.45)
g.row(110, 148, 24, '*')
g.fill(110, 148, 25, 29, '=')
g.fill(116, 117, 21, 23, '='); g.fill(124, 125, 20, 23, '='); g.fill(132, 133, 21, 23, '='); g.fill(140, 141, 20, 23, '=')
g.put(124, 19, 'b')
# sunstone 3: high above the thorn field, reached with a pound jump off an island and a dive
g.row(128, 130, 15, '-'); g.put(129, 14, '3')
g.put(152, 24, 'F')
g.put(158, 24, 'r'); g.put(164, 24, 'p'); g.put(170, 24, 'w')
g.fill(174, 175, 22, 24, '*'); g.put(180, 24, 'h')
g.sign(184, 24, "Thornback's den is through the gate.")
g.put(190, 24, 'G')
g.par = 140
levels.append(g)

# ---------------------------------------------------------------- S-1 Sky Garden: dive-catch chains between floating gardens
k = L('S-1', 'SKY GARDEN', 'Secret: throw, dive, catch, dive again', 'Sky', 160, 26)
k.ground(0, 10, 18, '=')
k.put(3, 17, 'P')
k.sign(6, 17, 'Throw Mote, dive after it, catch it, dive again.')
k.fill(28, 33, 18, 19, '='); k.text(14, 13, 'o.o.o.o.o')
k.fill(51, 56, 16, 17, '='); k.put(54, 15, '1'); k.put(52, 15, 'F')
k.fill(74, 79, 18, 19, '='); k.put(77, 17, 'w'); k.text(60, 11, 'o.o.o.o.o')
k.fill(97, 102, 15, 16, '='); k.put(101, 14, '2')
k.mover(104, 15, 104, 6, 3, 5.0, 0.0, True)
k.fill(118, 121, 5, 6, '='); k.put(120, 4, '3')
k.fill(120, 125, 19, 20, '='); k.put(122, 18, 'F')
k.ground(143, 159, 17, '='); k.put(149, 16, 'w')
k.put(155, 16, 'G')
k.music = 'PipMusic.Level'; k.par = 90
levels.append(k)

# ---------------------------------------------------------------- S-2 Root Burrow: pound down through soil, pound-jump back up; a shortcut to 1-6
u = L('S-2', 'ROOT BURROW', 'Secret: pound down through the roots', 'Hollow', 60, 56)
u.fill(0, 59, 0, 55, '=')
u.fill(2, 57, 2, 6, '.')
u.put(4, 6, 'P')
u.sign(7, 6, 'Soft soil all the way down. Pound!')
# layer 1: soil floor across a chamber
u.fill(10, 50, 7, 7, '%'); u.fill(10, 50, 8, 12, '.')
u.put(30, 12, 'w')
# sunstone 1: a high shelf in chamber 1, pound jump from the floor
u.row(44, 49, 8, '.'); u.fill(46, 49, 13, 13, '='); u.put(48, 12, '1')
u.fill(10, 50, 13, 13, '='); u.row(20, 22, 13, '%')
u.fill(4, 54, 14, 19, '.')
u.put(12, 19, 'f')
u.fill(4, 54, 20, 20, '='); u.row(40, 42, 20, '%')
# sunstone 2: behind cracked roots on the left of chamber 2
u.fill(1, 3, 17, 19, '.'); u.fill(3, 3, 17, 19, 'X'); u.put(1, 19, '2')
u.fill(6, 54, 21, 27, '.')
u.put(16, 27, 'F')
u.fill(6, 54, 28, 28, '='); u.row(10, 12, 28, '%')
u.fill(4, 56, 29, 36, '.')
u.row(30, 36, 36, '^')
u.row(24, 28, 33, '='); u.row(38, 42, 33, '=')
u.fill(4, 56, 37, 37, '='); u.row(48, 50, 37, '%')
u.fill(4, 56, 38, 46, '.')
# sunstone 3: up a tall shaft from the bottom room (pound jump, then wall jumps)
u.fill(52, 54, 26, 37, '.'); u.row(52, 54, 37, '.'); u.put(53, 26, '3')
u.fill(4, 56, 47, 52, '=')
u.put(30, 46, 'r')
u.put(50, 46, 'G')
u.par = 100
levels.append(u)

# ---------------------------------------------------------------- S-3 Starfall Ridge: dive, slide and hop at speed
q = L('S-3', 'STARFALL RIDGE', 'Secret: dive, slide, hop, never stop', 'Ridge', 180, 26)
F = 20
q.ground(0, 16, F)
q.put(3, 19, 'P')
q.sign(6, 19, 'Keep the speed: dive, slide, hop.')
q.ground(26, 40, F); q.text(18, 16, 'o.o.o.o')
q.row(41, 52, 19, '^'); q.ground(41, 52, 20, '=')
q.ground(53, 66, F); q.put(57, 19, 'w')
q.fill(60, 61, 17, 19, '='); q.put(64, 19, 'F')
q.ground(78, 84, 17); q.text(68, 13, 'o.o.o.o')
q.fill(85, 97, 20, 25, '='); q.row(85, 97, 19, '^')
q.ground(98, 110, 18); q.put(104, 17, '1')
q.row(111, 124, 25, '^')
q.ground(125, 140, 20)
# sunstone 2: low tunnel under a thorn wall (slide fits, then hop out)
q.fill(146, 146, 10, 18, '*'); q.ground(141, 160, F); q.fill(141, 151, 18, 18, '.'); q.put(150, 18, '2')
q.fill(141, 151, 17, 17, '=')
q.put(132, 19, 'F')
q.row(124, 126, 12, '-'); q.put(125, 11, '3')
q.ground(161, 179, 18); q.put(166, 17, 'w')
q.put(174, 17, 'G')
q.par = 70
levels.append(q)

# ---------------------------------------------------------------- 1-B Thornback's Den (boss arena)
b = L('1-B', "THORNBACK'S DEN", 'Boss: daze him, then stomp or pound', 'Den', 42, 18)
b.fill(0, 41, 0, 1, '=')
b.ground(0, 41, 15, '=')
b.fill(0, 1, 2, 14, '='); b.fill(40, 41, 2, 14, '=')
b.put(4, 14, 'P')
b.put(3, 14, 'F')
b.row(5, 9, 10, '-'); b.row(32, 36, 10, '-')
b.row(17, 24, 7, '-')
b.put(12, 2, 'V'); b.put(20, 2, 'V'); b.put(29, 2, 'V')
b.put(30, 14, 'K')
b.boss = True; b.music = 'PipMusic.Boss'; b.par = 120
levels.append(b)
def cs(st): return '"' + st.replace('\\', '\\\\').replace('"', '\\"') + '"'

out = []
out.append('using System.Collections.Generic;')
out.append('')
out.append('namespace ECS_Base.Mechanics.PipMote.Data')
out.append('{')
out.append('    /// <summary>')
out.append('    /// Chapter 1 levels as text (legend in <see cref="PipLegend"/>). One char = one 16 px tile. Movers and wind zones')
out.append('    /// are in tiles; sign texts are in reading order ({JUMP}, {THROW}, {MOVE}, {DOWN} become the current key labels).')
out.append('    /// </summary>')
out.append('    public static partial class PipLevels')
out.append('    {')
out.append('        private static List<PipLevelDef> Create() => new List<PipLevelDef>')
out.append('        {')
for lv in levels:
    # sort signs reading order (y then x) like the parser
    signs = sorted(lv.signs, key=lambda t: (t[1], t[0]))
    out.append('            new PipLevelDef')
    out.append('            {')
    out.append(f'                Id = {cs(lv.id)}, Name = {cs(lv.name)}, Gimmick = {cs(lv.gimmick)}, Theme = PipTheme.{lv.theme},')
    out.append(f'                Dark = {"true" if lv.dark else "false"}, Boss = {"true" if lv.boss else "false"}, Music = {lv.music}, Par = {lv.par}f,')
    out.append('                Signs = new List<string> { ' + ', '.join(cs(t[2]) for t in signs) + ' },')
    if lv.movers:
        out.append('                Movers = new List<PipMoverDef>')
        out.append('                {')
        for (x, y, tx, ty, w, p, ph, ow) in lv.movers:
            out.append(f'                    new PipMoverDef({x}, {y}, {tx}, {ty}, {w}, {p}f, {ph}f, {"true" if ow else "false"}),')
        out.append('                },')
    if lv.winds:
        out.append('                Winds = new List<PipWindDef>')
        out.append('                {')
        for (x, y, w, h, px, py, p, on, ph) in lv.winds:
            out.append(f'                    new PipWindDef({x}, {y}, {w}, {h}, {px}f, {py}f, {p}f, {on}f, {ph}f),')
        out.append('                },')
    if lv.intro:
        out.append('                Intro = new[] { ' + ', '.join(f'new PipLine({sp}, {cs(t)})' for sp, t in lv.intro) + ' },')
    out.append('                Rows = new[]')
    out.append('                {')
    for rr in lv.rows():
        out.append('                    ' + cs(rr) + ',')
    out.append('                },')
    out.append('            },')
out.append('        };')
out.append('    }')
out.append('}')
open(OUT, 'w').write('\n'.join(out) + '\n')
for lv in levels:
    print(lv.id, lv.w, lv.h, 'signs', len(lv.signs))
