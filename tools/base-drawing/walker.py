"""The outfit's base: a four-legged walker from the side, its hold and workshops open to the viewer.

LAYERS lists its parts from back to front with a drawing for each state. What has one drawing only has a state without a name.
"""
import numpy as np

import units
from canvas import Canvas, Slant

W, H = 524, 270
# The part of the coordinates below that ends up in the pictures.
LEFT, WIDTH = 11, 512

DECK, FLOOR, KEEL, GROUND = 100, 160, 186, 268
CELL = 35
# The near legs: the hip's x and the way the knee points.
LEGS = ((88, -1), (190, -1), (304, 1), (406, 1))
FAR_LEGS = ((152, -1), (344, 1))


def canvas():
    return Canvas(W, H)


# --- legs and ground

def bar(c, a, b, w):
    """A bar of level width w from a to b, steeper than it is flat."""
    c.poly(a, (a[0] + w, a[1]), (b[0] + w, b[1]), b)


def leg(c, x, s, far=False):
    """A leg from its hip under the hull; s is the way the knee points."""
    hip, knee, ankle = 190, 216, 246
    kx, ax = x + s * 26, x + s * 12
    if not far:
        # piston from the hull to the shin
        px, qx = x - s * 24, x - s * 6
        mx, my = (px + qx) // 2, 211
        bar(c, (mx - 1, my), (qx - 1, 236), 2)
        bar(c, (px - 3, 184), (mx - 3, my), 6)
        c.across(mx - 4, mx + 4, my + 1)
        c.across(mx - 4, mx + 4, my + 3)
        c.disc(qx, 236, 3)
    # thigh
    c.poly((x - s * 13, hip - 6), (x + s * 8, hip - 10), (kx + s * 8, knee - 8), (kx + s * 5, knee + 9), (kx - s * 8, knee + 9), (x - s * 13, hip + 9))
    if far:
        c.path((x - s * 9, hip + 8), (kx - s * 13, knee + 1))
        c.path((x + s * 2, hip + 2), (kx - s * 4, knee - 11))
        c.path((x - s * 4, hip + 7), (x + s * 4, hip + 14))
    else:
        c.path((x + s * 12, hip + 1), (kx, knee - 10))
        c.path((x - s * 4, hip + 13), (kx - s * 11, knee + 3))
        a, b = x + s * 9, x + s * 17
        c.path((a, hip + 4), (b, hip + 13))
        c.path((a - s * 4, hip + 8), (b - s * 5, hip + 17))
        c.px(x + s * 15, hip + 5)
        c.px(x + s * 4, hip + 17)
    # shin
    c.poly((kx - s * 12, knee - 1), (kx + s * 11, knee - 1), (kx + s * 11, knee + 12), (ax + s * 12, ankle + 2), (ax - s * 12, ankle + 2), (ax - s * 18, knee + 17))
    if far:
        c.path((kx - s * 5, knee + 15), (kx + s * 6, knee + 15), (ax + s * 7, ankle - 4), (ax - s * 6, ankle - 4), (ax - s * 11, knee + 18), (kx - s * 5, knee + 15))
        c.slats(min(ax - s * 4, ax + s * 5), knee + 19, max(ax - s * 4, ax + s * 5), ankle - 7)
    else:
        c.path((kx - s * 6, knee + 14), (kx + s * 7, knee + 14), (ax + s * 8, ankle - 3), (ax - s * 8, ankle - 3), (ax - s * 13, knee + 19), (kx - s * 6, knee + 14))
        c.slats(ax - 6, knee + 18, ax + 6, ankle - 6)
        c.solid(min(ax - s * 11, ax - s * 9), ankle - 6, max(ax - s * 11, ax - s * 9), ankle - 3)
        c.bolts(min(kx - s * 3, kx + s * 4), knee + 16, max(kx - s * 3, kx + s * 4), knee + 16)
        # hose and plate behind the knee
        c.path((kx - s * 14, knee + 4), (ax - s * 14, knee + 14), (ax - s * 9, knee + 13))
        c.path((kx - s * 13, knee + 7), (ax - s * 9, knee + 11))
    # knee and hip
    c.disc(kx, knee, 11)
    c.disc(kx, knee, 7)
    if far:
        c.disc(kx, knee, 3)
    else:
        c.disc(kx, knee, 2)
        c.pts((kx - 9, knee), (kx + 9, knee), (kx, knee - 9), (kx, knee + 9))
        c.disc(x, hip, 16)
        c.disc(x, hip, 12)
        c.disc(x, hip, 5)
        c.px(x, hip)
        for dx, dy in ((0, -9), (0, 9), (-9, 0), (9, 0), (-6, -6), (6, 6), (-6, 6), (6, -6)):
            c.px(x + dx, hip + dy)
    # foot
    c.box(ax - 10, ankle - 1, ax + 10, ankle + 8, 2)
    c.poly((ax - 18, ankle + 7), (ax + 18, ankle + 7), (ax + 30, ankle + 14), (ax + 30, GROUND - 1), (ax - 30, GROUND - 1), (ax - 30, ankle + 14))
    c.across(ax - 29, ax + 29, ankle + 15)
    if far:
        c.across(ax - 12, ax + 12, ankle + 11)
        c.dots(ax - 24, ax + 24, ankle + 18, 6)
        c.across(ax - 5, ax + 5, ankle + 2)
        c.across(ax - 5, ax + 5, ankle + 4)
    else:
        c.disc(ax, ankle + 3, 3)
        c.bolts(ax - 8, ankle + 1, ax + 8, ankle + 5)
        for dx in (-20, -10, 0, 10, 20):
            c.down(ax + dx, ankle + 16, GROUND - 2)
        for dx in (-15, -5, 5, 15):
            c.across(ax + dx - 2, ax + dx + 2, ankle + 18)
        c.path((ax - 13, ankle + 9), (ax - 23, ankle + 13))
        c.path((ax + 13, ankle + 9), (ax + 23, ankle + 13))
        c.slats(ax - 8, ankle + 10, ax + 8, ankle + 12)
        c.solid(ax - 30, ankle + 17, ax - 28, ankle + 19)
        c.solid(ax + 28, ankle + 17, ax + 30, ankle + 19)


def legs():
    c = canvas()
    far = canvas()
    for x, s in FAR_LEGS:
        leg(far, x, s, True)
    c.merge(far, 0, -5)
    # hatch and pipes under the belly
    c.box(222, 184, 272, 193, 2)
    c.slats(227, 188, 241, 190)
    c.slot(245, 187, 255, 191)
    c.dots(259, 268, 190, 3)
    for x, s in LEGS:
        leg(c, x, s)
    for a, b in ((12, 34), (232, 240), (268, 278), (456, 470), (504, 520)):
        c.across(a, b, GROUND)
    units.stand(c, units.strider(), 236, GROUND)
    units.stand(c, units.car(), 472, GROUND)
    return c


# --- hull

def hull():
    c = canvas()
    # stern stacks
    for x in (30, 45):
        c.poly((x, 95), (x + 11, 95), (x + 11, 76), (x + 5, 62), (x - 6, 62), (x, 76))
        c.across(x - 4, x + 5, 65)
        c.across(x, x + 11, 78)
        c.across(x, x + 11, 80)
        c.bars(x + 3, 83, x + 9, 92)
        c.path((x + 1, 68), (x + 4, 75))
    c.poly((24, 92), (62, 92), (70, DECK), (362, DECK), (368, 106), (474, 106), (478, 110), (478, 166), (458, KEEL), (64, KEEL), (44, 180), (14, 156), (14, 104))
    c.path((25, 96), (61, 96), (69, 104), (359, 104))
    c.path((18, 105), (18, 154), (46, 176))
    # stern: engine grille, the drive's housing, plates
    c.box(23, 101, 52, 126, 1)
    c.slats(25, 103, 50, 124)
    c.solid(37, 103, 38, 124)
    c.box(23, 130, 52, 152, 2)
    for r in (8, 5, 1):
        c.disc(37.5, 141, r)
    c.bolts(26, 133, 49, 149)
    c.down(26, 137, 145)
    c.down(49, 137, 145)
    c.path((27, 157), (47, 171))
    c.path((31, 155), (52, 169))
    c.path((36, 155), (52, 166))
    c.down(56, 100, 168)
    c.dots_down(54, 102, 152, 5)
    # upper belt: pipes with clamps, ports
    c.dots(62, 352, 107, 4)
    for a, b in ((60, 196), (214, 352)):
        c.across(a, b, 110)
        c.across(a, b, 113)
        for x in range(a + 12, b, 32):
            c.box(x, 108, x + 7, 115, 1)
            c.down(x + 3, 110, 113)
    for x, w in ((93, 9), (155, 5), (174, 9), (245, 5), (276, 13), (331, 5)):
        c.solid(x, 110, x + w, 111)
        c.down(x, 110, 113)
        c.down(x + w, 110, 113)
    for x in (76, 112, 150, 186, 222, 262, 300, 340):
        c.box(x, DECK, x + 9, 105)
        c.solid(x + 3, 102, x + 6, 103)
    # frame between hold and workshops, with the hull's number
    c.box(199, 108, 211, 166, 2)
    c.text(202, 112, "0", 2)
    c.text(202, 125, "7", 2)
    c.slats(202, 140, 208, 150)
    c.bolts(201, 156, 209, 163)
    c.box(354, 108, 364, 166, 1)
    c.ladder(357, 111, 163, 4)
    # lower belt
    c.across(57, 366, 168)
    c.dots(60, 460, 183, 4)
    for x in (120, 232, 334):
        c.box(x, 172, x + 30, 180, 1)
    c.slats(124, 174, 146, 178)
    c.slot(236, 173, 247, 179)
    c.slot(251, 173, 258, 179)
    c.slats(338, 174, 360, 178)
    c.path((60, 173), (64, 173), (64, 180))
    c.down(116, 172, 181)
    c.down(154, 172, 181)
    c.down(158, 173, 177)
    c.down(160, 173, 177)
    c.down(162, 173, 177)
    c.across(216, 228, 173)
    c.across(220, 228, 176)
    c.solid(216, 176, 217, 179)
    c.down(264, 172, 181)
    c.across(268, 276, 174)
    c.across(268, 273, 177)
    c.across(432, 452, 172)
    c.across(432, 446, 175)
    c.across(432, 440, 178)
    c.pts((450, 176), (453, 176))
    # armoured housings over the hips
    for x, _ in LEGS:
        c.poly((x - 24, 172), (x - 18, 166), (x + 18, 166), (x + 24, 172), (x + 24, KEEL + 2), (x - 24, KEEL + 2))
        c.path((x - 20, 184), (x - 20, 174), (x - 16, 170), (x + 16, 170), (x + 20, 174), (x + 20, 184))
        c.dots(x - 12, x + 12, 168, 4)
        c.solid(x - 23, 173, x - 22, 176)
        c.solid(x + 22, 173, x + 23, 176)
        c.down(x - 11, 173, 183)
        c.down(x + 11, 173, 183)
        c.across(x - 7, x + 7, 174)
        c.across(x - 7, x + 7, 176)
        c.box(x - 7, 179, x + 7, 184, 1)
        c.across(x - 4, x + 4, 181)
        c.bolts(x - 14, 175, x + 14, 182)
    # bow block under the tubes
    c.across(368, 474, 140)
    c.across(368, 474, 142)
    c.box(371, 145, 405, 163, 1)
    c.slats(375, 148, 388, 160)
    c.path((390, 146), (404, 160))
    c.path((394, 146), (404, 156))
    c.solid(392, 158, 394, 160)
    c.box(409, 145, 436, 163, 1)
    c.mesh(412, 148, 422, 153)
    c.slot(425, 148, 433, 160)
    c.slats(412, 156, 421, 160)
    c.box(440, 145, 464, 163, 2)
    c.slot(444, 149, 460, 159)
    # the bridge
    c.poly((466, 122), (498, 122), (521, 140), (521, 152), (505, 170), (488, 182), (474, 182), (466, 174))
    c.path((469, 126), (497, 126), (516, 140), (469, 140), (469, 126))
    c.down(478, 127, 139)
    c.path((486, 127), (490, 139))
    c.path((496, 127), (505, 139))
    c.path((479, 129), (484, 134))
    c.path((499, 131), (504, 135))
    c.across(466, 520, 143)
    c.box(470, 147, 487, 158, 1)
    c.slats(473, 150, 484, 155)
    c.box(491, 147, 499, 155, 1)
    c.box(503, 147, 511, 155, 1)
    c.pts((495, 151), (507, 151), (515, 147), (517, 147))
    c.across(470, 507, 162)
    c.dots(472, 500, 166)
    c.across(476, 494, 170)
    c.across(479, 488, 174)
    c.down(512, 164, 182)
    c.down(508, 168, 188)
    c.pts((512, 184), (508, 190))
    # deckhouse, railings, stowage
    c.box(312, 84, 354, DECK, 1)
    c.box(318, 73, 344, 84, 1)
    c.dots(321, 341, 77, 3)
    c.across(320, 342, 80)
    c.slats(316, 88, 328, 96)
    c.box(333, 88, 341, DECK, 1)
    c.px(339, 94)
    c.bars(345, 88, 351, 96)
    c.down(322, 67, 72)
    c.down(326, 69, 72)
    for a, b in ((118, 154), (216, 234), (298, 310)):
        c.rail(a, b, DECK)
    for x in (124, 137):
        c.box(x, 91, x + 12, DECK)
        c.down(x + 6, 93, 98)
    return c


# --- the sections

def hold():
    c = canvas()
    for i, unit in enumerate((units.strider(), units.tank(), units.heavy(), units.car())):
        x = 59 + i * CELL
        c.box(x, 117, x + CELL, 166)
        c.across(x, x + CELL, 119)
        c.across(x + 2, x + CELL - 2, 121)
        c.down(x + 5, 122, 124)
        c.down(x + 30, 122, 124)
        c.across(x, x + CELL, FLOOR + 1)
        c.hazard(x + 2, FLOOR + 3, x + CELL - 2, FLOOR + 4)
        units.stand(c, unit, x + 1 + (34 - unit.w) // 2, FLOOR)
        if unit.h < 24:
            # crates on a shelf
            c.across(x + 1, x + 33, 138)
            c.down(x + 5, 139, 142)
            c.down(x + 29, 139, 142)
            c.box(x + 4, 127, x + 14, 137)
            c.box(x + 17, 130, x + 29, 137)
            c.across(x + 7, x + 11, 130)
            c.down(x + 23, 131, 136)
    return c


def shutter(c, x):
    """A closed berth."""
    c.box(x + 3, 120, x + 32, 163, 1)
    c.slats(x + 6, 124, x + 29, 154, 3)
    c.bolts(x + 6, 160, x + 29, 160)
    c.box(x + 13, 157, x + 21, 161)


def hook(c, x, y):
    """A crane's hook block with its cable, down to y."""
    c.box(x - 3, 121, x + 3, 125)
    c.down(x, 126, y)


def platforms(c, x):
    """Work platforms on both sides of a berth."""
    c.down(x + 2, 124, FLOOR)
    c.down(x + 4, 124, FLOOR)
    c.dots_down(x + 3, 125, 159)
    c.across(x + 2, x + 7, 140)
    c.across(x + 28, x + 32, 146)
    c.down(x + 32, 130, FLOOR)
    c.dots_down(x + 31, 131, 159)


def berth_heavy(c, x):
    units.stand(c, units.heavy(), x + 6, FLOOR)
    hook(c, x + 17, 128)
    platforms(c, x)


def berth_strider(c, x):
    units.stand(c, units.strider(), x + 3, FLOOR)
    hook(c, x + 17, 128)
    platforms(c, x)


def berth_tank(c, x):
    """A tank on jacks, its turret lifted off."""
    c.merge(units.tank_hull(), x + 1, 144)
    for jack in (x + 7, x + 26):
        c.down(jack, 157, FLOOR)
        c.across(jack - 2, jack + 2, 159)
    c.merge(units.tank_turret(), x + 1, 130)
    hook(c, x + 13, 127)
    c.path((x + 13, 127), (x + 9, 131))
    c.path((x + 13, 127), (x + 17, 131))
    c.dots_down(x + 13, 139, 143)


def berth_rebuild(c, x):
    """A mech in halves: the torso on the crane, the legs in their stand."""
    units.stand(c, units.heavy_legs(), x + 6, FLOOR)
    c.across(x + 12, x + 15, 150)
    c.across(x + 20, x + 23, 150)
    c.pts((x + 14, 148), (x + 17, 149), (x + 21, 148))
    c.merge(units.heavy_torso(), x + 6, 126)
    c.box(x + 14, 121, x + 20, 124)
    c.down(x + 17, 125, 127)
    platforms(c, x)


BERTHS = (berth_heavy, berth_strider, berth_tank, berth_rebuild)


def engineering(berths):
    c = canvas()
    for i, unit in enumerate(BERTHS):
        x = 213 + i * CELL
        c.box(x, 117, x + CELL, 166)
        if i >= berths:
            shutter(c, x)
            continue
        c.across(x, x + CELL, FLOOR + 1)
        c.dots(x + 2, x + 33, FLOOR + 3)
        c.truss(x + 1, 118, x + 33, 121, 4)
        unit(c, x)
    return c


def sensors(level):
    """A mast on a cabinet, which gains a platform, a boom and the turning antenna."""
    c = canvas()
    c.box(74, 86, 116, DECK, 1)
    if level == 0:
        c.box(78, 89, 96, 97, 1)
        c.bolts(80, 91, 94, 95)
    else:
        c.slats(78, 90, 86, 96)
        c.pts((90, 90), (90, 93), (90, 96))
        c.solid(93, 90, 95, 91)
        c.across(93, 97, 94)
        c.across(93, 97, 96)
    c.box(101, 89, 112, 97, 1)
    if level > 0:
        c.slats(104, 92, 109, 94)
    if level == 0:
        # a capped stump
        c.box(88, 76, 98, 82)
        c.bars(91, 77, 95, 81)
        c.box(86, 82, 100, 86)
        c.box(85, 73, 101, 76)
        c.box(91, 70, 95, 73)
        return c
    top = {1: 54, 2: 32, 3: 22}[level]
    c.truss(88, top, 98, 86, 8)
    c.box(86, 82, 100, 86)
    c.dots_down(101, top + 8, 80, 3)
    c.box(80, 62, 106, 66, 1)
    c.rail(81, 87, 62, 4, 3)
    c.rail(99, 105, 62, 4, 3)
    if level == 1:
        # a short whip on a cap
        c.box(86, 51, 100, 54, 1)
        c.down(93, 40, 50)
        c.across(90, 96, 43)
        c.pts((88, 49), (88, 50), (98, 49), (98, 50))
        return c
    # boom with a camera and a horn
    c.box(82, 40, 104, 44, 1)
    c.box(68, 32, 81, 50, 2)
    c.disc(74.5, 38, 4)
    c.disc(74.5, 38, 1)
    c.slats(71, 45, 78, 47)
    c.poly((105, 36), (112, 33), (112, 49), (105, 46))
    c.down(109, 36, 46)
    c.across(113, 117, 41)
    c.pts((117, 40), (117, 42))
    if level == 2:
        c.box(86, 29, 100, 32, 1)
        c.down(93, 18, 28)
        c.across(90, 96, 21)
        return c
    c.box(66, 13, 120, 21, 2)
    c.bars(69, 15, 117, 19, 3)
    c.across(68, 118, 17, False)
    c.box(90, 21, 96, 24)
    c.down(93, 1, 12)
    c.across(89, 97, 5)
    c.across(91, 95, 2)
    return c


def dish(c, rim, bowl, end, feed=None):
    """A dish from its side, tipped up and forward: a bowl under its rim, and the struts of its feed."""
    shape = canvas()
    shape.fill([rim, *bowl, end])
    m = shape.mask
    inner = m.copy()
    for dy, dx in ((2, 0), (-2, 0), (0, 2), (0, -2)):
        inner &= np.roll(m, (dy, dx), (0, 1))
    c.fill([rim, *bowl, end])
    for y, x in zip(*np.nonzero(inner)):
        if y - rim[1] - (x - rim[0]) * (end[1] - rim[1]) / (end[0] - rim[0]) > 6 and (x + y) % 2 == 0:
            c.px(int(x), int(y))
    c.path(rim, *bowl, end, rim)
    c.seg(rim[0] + 1, rim[1] + 4, end[0] - 4, end[1] - 1)
    if not feed:
        return
    fx, fy = feed
    c.path((rim[0] + 7, rim[1] + 7), feed)
    c.path((end[0] - 7, end[1] - 7), feed)
    c.path(((rim[0] + end[0]) // 2, (rim[1] + end[1]) // 2), (fx - 2, fy + 2))


LARGE_DISH = ((156, 32), ((154, 40), (155, 49), (159, 58), (165, 66), (173, 73), (182, 77), (192, 79)), (202, 78))


def comms(level):
    """A cabinet with a pedestal, which carries a small dish, then a large one beside a pole."""
    c = canvas()
    c.box(152, 88, 212, DECK, 1)
    if level == 0:
        for x in (156, 176):
            c.box(x, 91, x + 16, 97, 1)
            c.bolts(x + 2, 93, x + 14, 95)
    else:
        c.slot(156, 91, 168, 97)
        c.slot(171, 91, 183, 97)
        c.bars(188, 91, 194, 97)
    c.box(198, 91, 208, 97, 1)
    if level > 0:
        c.px(203, 94)
    # pedestal
    c.poly((174, 88), (180, 72), (190, 72), (196, 88))
    c.across(177, 193, 84)
    if level == 0:
        c.box(177, 71, 193, 74)
        c.box(183, 68, 187, 71)
        c.across(179, 191, 79)
        c.box(204, 80, 211, 88)
        c.box(203, 77, 212, 80)
        return c
    c.disc(185, 77, 3)
    if level == 1:
        dish(c, (168, 50), ((167, 55), (168, 61), (171, 67), (175, 72), (180, 75), (185, 78), (191, 79)), (197, 79), (194, 53))
        c.box(192, 51, 196, 55, 1)
        c.box(204, 80, 211, 88)
        c.box(203, 77, 212, 80)
        return c
    dish(c, *LARGE_DISH, (197, 37))
    c.poly((194, 34), (198, 32), (202, 36), (198, 41), (194, 39))
    c.down(206, 50, 88)
    c.down(209, 50, 88)
    for y in (54, 59, 64):
        c.across(201 + (y - 54) // 5, 214 - (y - 54) // 5, y)
    return c


def artillery(module=None):
    """The ring every gun turns on, with a cover plate while nothing is fitted."""
    c = canvas()
    c.poly((236, DECK), (242, 92), (288, 92), (294, DECK))
    c.dots(246, 285, 97, 3)
    c.across(241, 289, 94)
    if module:
        module(c)
        return c
    c.box(246, 87, 284, 90, 1)
    c.box(262, 84, 268, 87)
    c.across(250, 258, 85)
    c.pts((250, 86), (258, 86))
    c.across(272, 280, 85)
    c.pts((272, 86), (280, 86))
    return c


def howitzer(c):
    # barrel, five along and one up, with its recoil sleeve and muzzle brake
    c.poly((296, 69), (366, 55), (367, 60), (297, 74))
    c.poly((298, 65), (328, 59), (330, 69), (300, 75))
    c.path((301, 68), (326, 63))
    c.path((302, 72), (328, 67))
    c.poly((362, 51), (377, 48), (380, 60), (365, 63))
    c.path((367, 52), (369, 61))
    c.path((371, 51), (373, 60))
    c.path((374, 50), (376, 59))
    # turret: bustle, body, mantlet
    c.box(219, 68, 234, 84, 1)
    c.bars(223, 71, 229, 81, 3)
    c.poly((230, 72), (242, 60), (284, 60), (298, 74), (298, 82), (290, 90), (236, 90), (230, 84))
    c.path((244, 63), (283, 63), (292, 72))
    c.path((234, 73), (241, 66))
    c.poly((286, 64), (296, 60), (303, 64), (303, 80), (296, 84), (286, 80))
    c.down(290, 66, 78)
    c.disc(296, 72, 3)
    c.box(238, 70, 254, 84, 1)
    c.slats(241, 73, 251, 81)
    c.disc(264, 77, 6)
    c.disc(264, 77, 3)
    c.slot(274, 71, 282, 81)
    c.dots(238, 286, 87, 3)
    c.dots(248, 280, 66, 4)
    c.across(258, 270, 68)
    c.pts((300, 67), (300, 77), (283, 85), (292, 79))
    # cupola with a machine gun, whip
    c.poly((250, 60), (253, 53), (268, 53), (271, 60))
    c.across(256, 265, 56)
    c.down(246, 38, 59)
    c.across(269, 276, 55)
    c.across(274, 276, 54)


def mortars(c):
    """Three upright barrels in a tub."""
    for x in (274, 255, 236):
        at = Slant(x, 80, (0.25, -1), (1, 0.25))
        at.quad(c, 0, 0, 34, 12)
        c.path(at(4, 4), at(34, 4))
        for u in (10, 22):
            at.quad(c, u, -1, u + 3, 13)
        for u in (18, 30):
            c.path(at(u, 7), at(u, 9))
        at.quad(c, 34, -2, 40, 14)
        c.path(at(37, 1), at(37, 11))
    # elevating strut
    bar(c, (297, 58), (300, 80), 2)
    c.disc(298, 57, 2)
    # shells in their rack
    for x in (215, 220, 225):
        c.poly((x, 88), (x, 76), (x + 1, 73), (x + 2, 73), (x + 3, 76), (x + 3, 88))
        c.across(x, x + 3, 79)
    c.box(213, 83, 232, 90)
    c.dots(215, 227, 87, 2)
    c.poly((229, 90), (229, 78), (234, 73), (298, 73), (305, 80), (305, 86), (301, 90))
    c.path((233, 78), (235, 76), (296, 76), (301, 81))
    c.box(233, 79, 247, 87, 1)
    c.slats(236, 81, 244, 85)
    c.slot(251, 79, 262, 87)
    c.disc(271, 83, 4)
    c.disc(271, 83, 1)
    c.box(280, 79, 294, 87, 1)
    c.path((282, 86), (288, 80))
    c.path((286, 86), (292, 80))
    c.pts((298, 84), (301, 84), (298, 87))


def mlrs(c):
    """A tilted box of rocket tubes on a yoke."""
    at = Slant(228, 52, (1, -0.5), (0.5, 1))
    for v in range(0, 25, 5):
        # a rocket's nose
        c.poly(at(60, v + 1), at(65, v + 1), at(70, v + 2.5), at(65, v + 4), at(60, v + 4))
    at.quad(c, -4, 2, 0, 23)
    for v in range(5, 25, 5):
        c.path(at(-4, v), at(0, v))
    at.quad(c, 0, 0, 62, 25)
    for v in range(5, 25, 5):
        c.path(at(0, v), at(62, v))
    for u in (0, 28, 57):
        at.quad(c, u, -1, u + 5, 26)
        for v in (2.5, 12.5, 22.5):
            c.px(*at(u + 2.5, v))
    # elevating strut, turntable, yoke
    bar(c, (293, 52), (284, 82), 3)
    c.across(284, 293, 71)
    c.across(284, 293, 73)
    c.poly((232, 90), (236, 82), (292, 82), (298, 90))
    c.slats(240, 85, 250, 87)
    c.dots(280, 290, 86, 3)
    c.poly((253, 88), (257, 68), (261, 64), (269, 64), (273, 68), (277, 88))
    c.disc(265, 70, 4)
    c.px(265, 70)
    c.across(260, 270, 78)
    c.across(259, 271, 81)
    c.bolts(257, 85, 273, 85)


def tube(c, x, y, length, pod):
    """A launch tube leaning forward two up for one along; x, y is the lower left corner of its foot, eleven its width."""
    at = Slant(x, y, (1, -2), (2, 1))
    if pod:
        # the nose of a drop pod
        c.poly(at(length, 1), at(length + 4, 1), at(length + 8, 4), at(length + 8, 7), at(length + 4, 10), at(length, 10))
        c.path(at(length + 4, 1), at(length + 4, 10))
        c.path(at(length + 5, 4), at(length + 7, 4))
        c.path(at(length + 5, 7), at(length + 7, 7))
    at.quad(c, 0, 0, length, 11)
    # guide rails inside, straps outside, vents between them
    for v in (3, 8):
        c.path(at(1, v), at(length - 1, v))
    for u, vents in ((9, range(2, 8)), (20, (14, 17)), (31, (24, 25, 28, 29))):
        if u + 2 < length:
            at.quad(c, u, -1, u + 2, 12)
            for k in vents:
                c.path(at(k, 5), at(k, 6))
            c.pts(at(u - 2, 1), at(u - 2, 10), at(u - 7, 1), at(u - 7, 10))
    # collar
    at.quad(c, length - (3 if pod else 0), -1, length + (0 if pod else 2), 12)


def catapults(tubes):
    c = canvas()
    c.poly((370, 110), (464, 110), (470, 116), (470, 138), (370, 138))
    for i in range(3, -1, -1):
        x = 366 + i * 26
        if i < tubes:
            tube(c, x, 119, 37, True)
        else:
            # a capped stump
            tube(c, x, 119, 9, False)
            at = Slant(x, 119, (1, -2), (2, 1))
            c.path(at(11, 4), at(12, 4), at(12, 7), at(11, 7))
    c.fill([(368, 128), (472, 128), (472, 138), (368, 138)])
    c.box(368, 128, 472, 138)
    c.hazard(372, 131, 468, 135, 8)
    return c


# --- the wrecks of the sections, and the patched hull

def patches():
    """Plates bolted over old damage on the hull and the legs."""
    c = canvas()
    for x0, y0, x1, y1 in ((38, 119, 54, 137), (127, 168, 148, 182), (246, 169, 262, 181), (428, 150, 452, 167), (482, 144, 496, 160)):
        c.box(x0, y0, x1, y1, 1)
        c.bolts(x0 + 2, y0 + 2, x1 - 2, y1 - 2)
    c.path((41, 131), (48, 122))
    c.path((44, 133), (51, 124))
    c.slats(133, 173, 142, 177)
    c.mesh(250, 173, 258, 177)
    c.path((434, 163), (439, 154), (442, 159), (446, 153))
    c.across(486, 492, 150)
    c.across(486, 492, 154)
    # a plate over the bridge's window, planks over the stern grille
    c.poly((484, 125), (497, 125), (503, 134), (488, 137))
    c.pts((487, 127), (495, 127), (500, 133), (490, 135))
    c.poly((21, 107), (53, 113), (53, 117), (21, 111))
    c.pts((24, 110), (50, 114))
    # knees and shins
    for x, y in ((66, 229), (316, 230)):
        c.poly((x, y), (x + 14, y - 2), (x + 15, y + 8), (x + 2, y + 10))
        c.pts((x + 3, y + 2), (x + 12, y + 1), (x + 12, y + 6), (x + 4, y + 8))
    # a cable under the belly
    c.path((216, 187), (217, 196), (222, 201), (230, 201), (236, 194))
    return c


def sensors_damaged():
    """The mast snapped over its platform, the antenna on the deck, the camera on its cable."""
    c = canvas()
    # the upper mast, folded down to the right, and what is left of the antenna
    at = Slant(98, 68, (0.8, 0.6), (0.6, -0.8))
    at.quad(c, 0, 0, 36, 10)
    for i, u in enumerate(range(0, 36, 9)):
        c.path(at(u, 10 * (i % 2)), at(u + 9, 10 * ((i + 1) % 2)))
    at.quad(c, 36, -8, 44, 24)
    c.path(at(40, -8), at(40, 16))
    for v in range(-5, 22, 3):
        c.path(at(38, v), at(39, v))
        if v not in (4, 13, 16, 19):
            c.path(at(41, v), at(42, v))
    c.cut(at(35, 25), at(35, 19), at(39, 21), at(41, 17), at(45, 19), at(45, 25))
    c.path(at(36, 19), at(39, 21), at(41, 17), at(44, 19))
    # cabinet, its cover gone
    c.box(74, 86, 116, DECK, 1)
    c.path((78, 97), (78, 90), (83, 92), (86, 89), (91, 91), (91, 97), (87, 95), (83, 98), (78, 97))
    c.path((81, 94), (84, 96), (88, 93))
    c.box(101, 89, 112, 97, 1)
    c.path((103, 95), (106, 92), (108, 94), (110, 91))
    # the standing mast with its bent platform
    c.truss(88, 66, 98, 86, 8)
    c.path((88, 66), (88, 59), (90, 63), (92, 58), (94, 65), (96, 62), (98, 68))
    c.box(86, 82, 100, 86)
    c.poly((76, 74), (87, 70), (88, 73), (77, 77))
    # the camera on its cable
    c.path((90, 60), (84, 55), (76, 54), (72, 58), (71, 63))
    c.poly((64, 65), (75, 62), (79, 77), (68, 80))
    c.disc(71, 69, 3)
    c.px(71, 69)
    c.path((71, 76), (76, 74))
    # a loose cable over the deck's edge
    c.path((80, 97), (79, 103), (82, 106), (81, 112))
    return c


def comms_damaged():
    """The dish torn, its feed hanging, the pole bent."""
    c = canvas()
    torn = canvas()
    dish(torn, *LARGE_DISH)
    edge = ((179, 55), (175, 49), (173, 57), (168, 50), (166, 60), (162, 54), (159, 58))
    torn.cut((150, 20), (190, 20), *edge, (150, 60))
    torn.path(*edge)
    hole = ((176, 64), (180, 62), (182, 66), (187, 67), (184, 71), (179, 69), (175, 70))
    torn.poly(*hole)
    # cabinet, one panel open
    c.box(152, 88, 212, DECK, 1)
    c.path((156, 97), (156, 91), (161, 93), (165, 90), (169, 92), (168, 97), (163, 95), (156, 97))
    c.path((159, 95), (162, 94), (165, 93))
    c.slot(174, 91, 185, 97)
    c.bars(188, 91, 194, 97)
    c.path((198, 91), (208, 91), (208, 97), (203, 97), (201, 94), (198, 96), (198, 91))
    # pedestal, a strut under the dish given way
    c.poly((174, 88), (180, 72), (190, 72), (196, 88))
    c.across(177, 193, 84)
    c.disc(185, 77, 3)
    c.merge(torn)
    # the bent struts and the feed
    c.path((195, 71), (198, 62), (194, 53), (196, 48))
    c.path((190, 66), (187, 57), (191, 51))
    c.path((194, 53), (200, 52), (203, 56), (203, 60))
    c.poly((200, 60), (206, 61), (207, 66), (203, 70), (199, 66))
    # the rim's end, on the deck beside the cabinet
    c.poly((140, 99), (143, 88), (146, 84), (147, 90), (150, 93), (146, 99))
    c.path((143, 97), (145, 90))
    # pole
    c.down(206, 76, 88)
    c.down(209, 76, 88)
    c.path((206, 76), (213, 61))
    c.path((209, 76), (216, 62))
    c.path((209, 60), (221, 66))
    c.path((207, 65), (217, 70))
    # a loose cable over the deck's edge
    c.path((160, 96), (161, 104), (158, 108), (160, 113))
    return c


def artillery_damaged():
    """A gun blown open on its ring, its barrel down on the deck."""
    c = canvas()
    c.poly((236, DECK), (242, 92), (288, 92), (294, DECK))
    c.dots(246, 262, 97, 3)
    c.across(241, 268, 94)
    c.path((270, 92), (272, 96), (276, 94), (279, 98), (283, 95), (285, 97))
    # barrel and sleeve, the muzzle split
    at = Slant(292, 71, (0.94, 0.34), (-0.34, 0.94))
    c.poly(at(10, 4), at(44, 4), at(41, 5), at(45, 7), at(40, 8), at(43, 10), at(10, 10))
    at.quad(c, 0, 1, 20, 12)
    c.path(at(3, 4), at(18, 4))
    c.path(at(3, 9), at(18, 9))
    # turret, its roof blown off
    c.poly((230, 74), (241, 64), (244, 72), (250, 67), (253, 78), (260, 73), (264, 81), (270, 70), (275, 74), (280, 63), (286, 68), (298, 80), (298, 83),
           (290, 90), (236, 90), (230, 84))
    c.path((233, 75), (240, 68))
    c.box(236, 77, 249, 86, 1)
    c.slats(239, 80, 246, 84)
    c.dots(238, 286, 88, 3)
    c.path((255, 85), (257, 81), (261, 84), (265, 84), (269, 78), (273, 85))
    c.poly((280, 68), (290, 63), (298, 68), (298, 83), (290, 88), (280, 83))
    c.down(284, 70, 81)
    c.disc(290, 76, 3)
    # bustle, hanging
    c.poly((215, 76), (228, 73), (231, 87), (218, 90))
    for x in (219, 223):
        c.path((x, 78), (x + 2, 86))
    # roof plate on its edge, whip bent, a cable
    c.poly((256, 72), (264, 54), (268, 56), (261, 74))
    c.pts((264, 58), (260, 69))
    c.path((236, 68), (236, 56), (232, 49), (225, 46))
    c.path((271, 70), (272, 62), (276, 58), (279, 61))
    return c


def engineering_damaged():
    """The open berth's crane down, one shutter hanging, one holed, one torn off below."""
    c = canvas()
    for i in range(4):
        c.box(213 + i * CELL, 117, 213 + (i + 1) * CELL, 166)
    # the open berth: its girder broken, the hook swinging
    x = 213
    c.across(x, x + CELL, FLOOR + 1)
    c.dots(x + 2, x + 20, FLOOR + 3)
    c.pts((x + 25, FLOOR + 3), (x + 28, FLOOR + 2), (x + 32, FLOOR + 3))
    units.stand(c, units.heavy(), x + 6, FLOOR)
    c.truss(x + 1, 118, x + 17, 121, 4)
    c.path((x + 17, 118), (x + 20, 120), (x + 18, 121), (x + 21, 123))
    c.path((x + 11, 122), (x + 11, 125), (x + 9, 128))
    at = Slant(x + 34, 119, (-0.1, 1), (-1, -0.1))
    at.quad(c, 0, 0, 36, 4)
    for u in range(0, 36, 4):
        c.path(at(u, 4 * (u // 4 % 2)), at(u + 4, 4 * ((u // 4 + 1) % 2)))
    c.down(x + 2, 124, 142)
    c.down(x + 4, 124, 140)
    c.dots_down(x + 3, 125, 139)
    c.path((x + 2, 142), (x + 5, 147), (x + 3, 153))
    c.path((x + 2, 160), (x + 5, 155), (x + 9, 160))
    # a shutter hanging by one corner
    x += CELL
    at = Slant(x + 10, 120, (0.96, 0.26), (-0.26, 0.96))
    c.path((x + 3, 163), (x + 3, 120), (x + 10, 120))
    c.down(x + 32, 131, 163)
    at.quad(c, 0, 0, 23, 35)
    for v in range(4, 30, 3):
        c.path(at(3, v), at(20, v))
    c.poly(at(9, 30), at(14, 30), at(14, 33), at(9, 33))
    c.path((x + 5, 163), (x + 8, 159), (x + 11, 161), (x + 14, 163))
    c.path((x + 22, 163), (x + 25, 160), (x + 30, 163))
    c.across(x + 3, x + 32, 163)
    # a shutter with a hole
    x += CELL
    shutter(c, x)
    hole = ((x + 9, 139), (x + 14, 136), (x + 13, 130), (x + 18, 134), (x + 24, 129), (x + 22, 137), (x + 28, 141), (x + 22, 144), (x + 23, 151),
            (x + 17, 146), (x + 11, 149), (x + 13, 143))
    c.poly(*hole)
    c.path((x + 18, 134), (x + 18, 138))
    c.path((x + 22, 144), (x + 19, 142))
    c.path((x + 13, 143), (x + 16, 142))
    # a shutter torn off below
    x += CELL
    c.box(x + 3, 120, x + 32, 163, 1)
    c.slats(x + 6, 124, x + 29, 133, 3)
    c.path((x + 6, 136), (x + 15, 136), (x + 21, 139), (x + 29, 137))
    c.path((x + 6, 139), (x + 12, 139), (x + 17, 143), (x + 24, 144))
    c.path((x + 4, 144), (x + 8, 142), (x + 10, 147), (x + 15, 145), (x + 18, 150), (x + 22, 146), (x + 26, 149), (x + 31, 141))
    c.poly((x + 8, 162), (x + 6, 157), (x + 24, 153), (x + 26, 158))
    c.path((x + 9, 159), (x + 22, 156))
    return c


def catapults_damaged():
    """One tube holed and open at the top, the other buckled over the fittings beside it."""
    c = canvas()
    c.poly((370, 110), (464, 110), (470, 116), (470, 138), (370, 138))
    tube(c, 444, 119, 9, False)
    # a fitting without its cap
    at = Slant(418, 119, (1, -2), (2, 1))
    c.poly(at(0, 0), at(0, 11), at(8, 11), at(5, 8), at(9, 6), at(6, 4), at(10, 2), at(7, 0))
    c.path(at(1, 3), at(5, 3))
    c.path(at(1, 8), at(4, 8))
    # the buckled tube
    at = Slant(392, 119, (1, -2), (2, 1))
    over = Slant(*at(17, 1), (1.9, -0.75), (0.75, 1.9))
    over.quad(c, 0, 0, 22, 10)
    for v in (3, 7):
        c.path(over(3, v), over(19, v))
    over.quad(c, 9, -1, 11, 11)
    c.poly(over(19, -1), over(24, -1), over(22, 2), over(25, 4), over(22, 6), over(24, 8), over(22, 11), over(19, 11))
    at.quad(c, 0, 0, 17, 11)
    for v in (3, 8):
        c.path(at(1, v), at(14, v))
    at.quad(c, 9, -1, 11, 12)
    c.path(at(17, 0), at(14, 3), at(18, 5), at(15, 8), at(17, 11))
    # the holed tube
    at = Slant(366, 119, (1, -2), (2, 1))
    c.poly(at(0, 0), at(0, 11), at(33, 11), at(30, 9), at(34, 7), at(31, 5), at(36, 3), at(32, 2), at(34, 0))
    for v in (3, 8):
        c.path(at(1, v), at(29, v))
    for u in (9, 20):
        at.quad(c, u, -1, u + 2, 12)
    c.path(at(3, 5), at(3, 6))
    c.path(at(6, 5), at(6, 6))
    c.poly(at(12, 4), at(14, 2), at(17, 4), at(20, 3), at(22, 6), at(26, 6), at(22, 8), at(19, 10), at(17, 8), at(13, 9), at(15, 6))
    # the strap at the top, sprung open
    c.path(at(29, -1), at(29, 4))
    c.path(at(29, -1), at(27, -4), at(24, -5))
    c.fill([(368, 128), (472, 128), (472, 138), (368, 138)])
    c.box(368, 128, 472, 138)
    c.hazard(372, 131, 468, 135, 8)
    # a gap in the striped beam, a cable from it
    c.poly((424, 128), (428, 132), (426, 135), (430, 138), (446, 138), (443, 134), (447, 131), (444, 128))
    c.across(425, 443, 128, False)
    c.across(431, 445, 138, False)
    c.path((436, 128), (435, 134), (438, 140), (436, 146))
    return c


LAYERS = (
    ("legs", {"": legs}),
    ("hull", {"": hull}),
    ("patches", {"": patches}),
    ("hold", {"": hold}),
    ("engineering", {"one": lambda: engineering(1), "two": lambda: engineering(2), "three": lambda: engineering(3), "four": lambda: engineering(4),
                     "damaged": engineering_damaged}),
    ("sensors", {"empty": lambda: sensors(0), "one": lambda: sensors(1), "two": lambda: sensors(2), "three": lambda: sensors(3),
                 "damaged": sensors_damaged}),
    ("comms", {"empty": lambda: comms(0), "one": lambda: comms(1), "two": lambda: comms(2), "damaged": comms_damaged}),
    ("artillery", {"empty": artillery, "mlrs": lambda: artillery(mlrs), "mortars": lambda: artillery(mortars), "howitzer": lambda: artillery(howitzer),
                   "damaged": artillery_damaged}),
    ("catapults", {"two": lambda: catapults(2), "three": lambda: catapults(3), "four": lambda: catapults(4),
                   "damaged": catapults_damaged}),
)
