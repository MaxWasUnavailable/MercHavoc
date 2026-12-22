"""One-bit line art: one-pixel lines, and the area a shape covers, which hides what lies behind it."""
import math

import numpy as np

# Digits of three by five pixels, row by row.
FONT = {
    '0': "111101101101111", '1': "010110010010111", '2': "111001111100111", '3': "111001111001111", '4': "101101111001001",
    '5': "111100111001111", '6': "111100111101111", '7': "111001001001001", '8': "111101111101111", '9': "111101111001111",
}


class Canvas:
    """Lines and the area they cover, w by h pixels."""

    def __init__(self, w, h):
        self.w, self.h = w, h
        self.line = np.zeros((h, w), bool)
        self.mask = np.zeros((h, w), bool)

    # --- pixels and lines

    def px(self, x, y, on=True):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.line[y, x] = on
            self.mask[y, x] = True

    def pts(self, *pts):
        for x, y in pts:
            self.px(x, y)

    def across(self, x0, x1, y, on=True):
        for x in range(min(x0, x1), max(x0, x1) + 1):
            self.px(x, y, on)

    def down(self, x, y0, y1, on=True):
        for y in range(min(y0, y1), max(y0, y1) + 1):
            self.px(x, y, on)

    def seg(self, x0, y0, x1, y1, on=True):
        """A thin line whose steps are even: the runs of a slope are spread from its middle."""
        dx, dy = x1 - x0, y1 - y0
        n = max(abs(dx), abs(dy))
        if n == 0:
            self.px(x0, y0, on)
            return
        for i in range(n + 1):
            x = x0 + math.floor(dx * i / n + 0.5 - (1e-9 if dx < 0 else 0))
            y = y0 + math.floor(dy * i / n + 0.5 - (1e-9 if dy < 0 else 0))
            self.px(x, y, on)

    def path(self, *pts):
        for a, b in zip(pts, pts[1:]):
            self.seg(*a, *b)

    # --- areas

    def clear(self, x0, y0, x1, y1):
        """Covers a rectangle without a line."""
        self.fill([(x0, y0), (x1, y0), (x1, y1), (x0, y1)])

    def fill(self, pts):
        """Covers a polygon without a line."""
        ys = [p[1] for p in pts]
        for y in range(max(min(ys), 0), min(max(ys), self.h - 1) + 1):
            xs = []
            for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1]):
                if y0 == y1:
                    if y == y0:
                        self._cover(y, min(x0, x1), max(x0, x1))
                elif min(y0, y1) <= y < max(y0, y1):
                    xs.append(x0 + (y - y0) * (x1 - x0) / (y1 - y0))
            xs.sort()
            for a, b in zip(xs[::2], xs[1::2]):
                self._cover(y, math.ceil(a), math.floor(b))

    def _cover(self, y, a, b):
        a, b = max(a, 0), min(b, self.w - 1)
        if b >= a:
            self.line[y, a:b + 1] = False
            self.mask[y, a:b + 1] = True

    def cut(self, *pts):
        """Takes a polygon out, lines and cover."""
        hole = Canvas(self.w, self.h)
        hole.fill(list(pts))
        self.line &= ~hole.mask
        self.mask &= ~hole.mask

    def poly(self, *pts):
        """A covered polygon with an outline."""
        self.fill(list(pts))
        self.path(*pts, pts[0])

    def box(self, x0, y0, x1, y1, c=0):
        """A covered box with an outline, its corners cut by c pixels."""
        if c == 0:
            self.poly((x0, y0), (x1, y0), (x1, y1), (x0, y1))
        else:
            self.poly((x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c))

    def solid(self, x0, y0, x1, y1):
        for y in range(y0, y1 + 1):
            self.across(x0, x1, y)

    def disc(self, cx, cy, r):
        """A covered circle with an outline; r may end in .5 with cx and cy, for an even width."""
        inside = {(x, y) for y in range(math.floor(cy - r), math.ceil(cy + r) + 1) for x in range(math.floor(cx - r), math.ceil(cx + r) + 1)
                  if (x - cx) ** 2 + (y - cy) ** 2 <= (r + 0.25) ** 2}
        for x, y in inside:
            self.px(x, y, any(p not in inside for p in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1))))

    # --- details

    def dots(self, x0, x1, y, step=2):
        for x in range(x0, x1 + 1, step):
            self.px(x, y)

    def dots_down(self, x, y0, y1, step=2):
        for y in range(y0, y1 + 1, step):
            self.px(x, y)

    def bolts(self, x0, y0, x1, y1):
        self.pts((x0, y0), (x1, y0), (x0, y1), (x1, y1))

    def slats(self, x0, y0, x1, y1, step=2):
        """Level bars."""
        for y in range(y0, y1 + 1, step):
            self.across(x0, x1, y)

    def bars(self, x0, y0, x1, y1, step=2):
        """Upright bars."""
        for x in range(x0, x1 + 1, step):
            self.down(x, y0, y1)

    def mesh(self, x0, y0, x1, y1):
        """A checkered plate."""
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.px(x, y, (x + y) % 2 == 0)

    def hazard(self, x0, y0, x1, y1, step=4):
        """Slanted stripes, as much dark as line."""
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.px(x, y, (x + y) % step < step / 2)

    def slot(self, x0, y0, x1, y1):
        """A bracket panel with a line between its ends: [ - ]."""
        self.down(x0, y0, y1)
        self.down(x1, y0, y1)
        self.bolts(x0 + 1, y0, x1 - 1, y1)
        self.across(x0 + 3, x1 - 3, (y0 + y1) // 2)

    def ladder(self, x, y0, y1, w=3):
        self.down(x, y0, y1)
        self.down(x + w, y0, y1)
        for y in range(y0 + 1, y1, 2):
            self.across(x, x + w, y)

    def rail(self, x0, x1, y, h=4, step=6):
        """A railing standing on y."""
        self.across(x0, x1, y - h)
        for x in range(x0, x1 + 1, step):
            self.down(x, y - h, y - 1)

    def truss(self, x0, y0, x1, y1, step):
        """A covered girder: two chords with zigzag bracing between them."""
        self.clear(x0, y0, x1, y1)
        level = x1 - x0 >= y1 - y0
        if level:
            self.across(x0, x1, y0)
            self.across(x0, x1, y1)
        else:
            self.down(x0, y0, y1)
            self.down(x1, y0, y1)
        a, end = (x0, x1) if level else (y0, y1)
        side = False
        while a + step <= end:
            if level:
                self.seg(a, y0 if side else y1, a + step, y1 if side else y0)
            else:
                self.seg(x1 if side else x0, a, x0 if side else x1, a + step)
            side = not side
            a += step

    def text(self, x, y, s, scale=1):
        for i, ch in enumerate(s):
            for k, bit in enumerate(FONT[ch]):
                if bit == '1':
                    left, top = x + (i * 4 + k % 3) * scale, y + k // 3 * scale
                    self.solid(left, top, left + scale - 1, top + scale - 1)

    def stamp(self, x, y, art):
        """Text art: # line, . covered, a space leaves what is there."""
        for j, row in enumerate(art):
            for i, ch in enumerate(row):
                if ch in '#.':
                    self.px(x + i, y + j, ch == '#')

    def merge(self, other, dx=0, dy=0):
        """Puts another canvas over this one."""
        for y, x in zip(*np.nonzero(other.mask)):
            self.px(int(x) + dx, int(y) + dy, bool(other.line[y, x]))


class Slant:
    """A turned frame: (u, v) lies u steps along the slope and v steps across it, on the nearest pixel."""

    def __init__(self, x, y, along, across):
        self.x, self.y, self.along, self.across = x, y, along, across

    def __call__(self, u, v):
        return (math.floor(self.x + u * self.along[0] + v * self.across[0] + 0.5),
                math.floor(self.y + u * self.along[1] + v * self.across[1] + 0.5))

    def quad(self, canvas, u0, v0, u1, v1):
        """A covered box in this frame, with an outline."""
        canvas.poly(self(u0, v0), self(u1, v0), self(u1, v1), self(u0, v1))
