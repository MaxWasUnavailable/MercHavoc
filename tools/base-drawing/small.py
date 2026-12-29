"""The base from the side at the size it has on the strategic map."""
from canvas import Canvas

W, H = 74, 50


def walker():
    c = Canvas(W, H)
    # stacks at the stern
    c.box(5, 12, 7, 18)
    c.box(9, 12, 11, 18)
    # mast with its long sensor
    c.box(15, 14, 21, 18)
    c.down(18, 3, 13)
    c.box(13, 3, 23, 5)
    c.down(18, 0, 2)
    c.pts((16, 9), (20, 9), (17, 9), (19, 9))
    # dish
    c.path((25, 9), (26, 13), (30, 15))
    c.path((25, 9), (30, 15))
    c.seg(28, 12, 31, 9)
    c.down(28, 15, 17)
    # tubes on the deck
    for x in (35, 38, 41):
        c.poly((x, 14), (x + 2, 14), (x + 3, 9), (x + 1, 9))
    c.box(33, 14, 45, 18)
    # hull
    c.poly((6, 18), (60, 18), (62, 22), (68, 22), (71, 26), (71, 29), (66, 33), (8, 33), (2, 27), (2, 21))
    c.path((62, 22), (62, 30), (60, 33))
    c.across(64, 68, 25)
    for x in (9, 17, 25, 34, 42, 50):
        c.down(x, 20, 30)
    c.across(9, 50, 20)
    c.across(9, 50, 30)
    # hold: a machine, a tank; workshops: shutters
    c.stamp(11, 22, [".##..", ".####", ".##..", "#..#.", "#..#."])
    c.stamp(19, 24, [".###.", ".####", "#####"])
    c.stamp(27, 22, [".###.", "#####", ".#.#.", "#...#", "#...#"])
    c.slats(36, 22, 40, 28)
    c.slats(44, 22, 48, 28)
    c.pts((53, 22), (55, 22), (57, 22), (53, 24), (55, 24), (57, 24))
    c.across(4, 6, 24)
    c.across(4, 6, 26)
    # catapults, leaning over the bow
    for x in (49, 55):
        c.poly((x, 16), (x + 4, 18), (x + 9, 5), (x + 5, 3))
        c.seg(x + 3, 9, x + 7, 11)
        c.seg(x + 5, 3, x + 8, 1)
        c.seg(x + 8, 1, x + 9, 5)
    # near legs
    for x, s in ((13, -1), (28, -1), (43, 1), (58, 1)):
        c.disc(x, 33, 3)
        c.poly((x - 2, 33), (x + 2, 33), (x + s * 4 + 2, 39), (x + s * 4 - 2, 39))
        c.poly((x + s * 4 - 2, 39), (x + s * 4 + 2, 39), (x + s + 2, 46), (x + s - 2, 46))
        c.disc(x + s * 4, 39, 2)
        c.box(x + s - 5, 46, x + s + 5, 48)
    return c
