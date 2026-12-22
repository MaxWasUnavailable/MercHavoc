"""The mechs and vehicles in the base and beside it, which give its scale."""
from canvas import Canvas

STRIDER = """
      ###########
     #...........##
    #..#.#.#.......##
    #..#.#.#...#####.#
   ##..#.#.#..#....#..#
   #..........#....#..#
   #..#########....#..#
   #.#.........#######
   #.#..##.....#......########
   #.#..##.....#......########
   ##.........#######
    ###########.....#
      #.......#######
      #########
       #.....#
      ##.###.##
     #..#...#..#
     #..#.#.#..#
     #..#...#..##
    #...####....#
    #..#   #....#
   #..#     #..##
   #.##     #..#
   #..##    #...#
    #...#    #..#
     #...#   #..#
      #..#   #..#
      #..#   #..#
      #..#   #..#
     ######  ######
    #......##......#
    ########.#######
"""

HEAVY = """
      ####   ####
     #....###....#
     #.##.#.#.##.#
     #.##.#.#.##.#
    ##....###....####
   #..############..#
   #..#..........#..#
  #...#.########.#..#
  #...#.#......#.#..#
  #...#.########.#...#
  #...#..........#...#
  #...#.#.#.##.#.#...#
  #...#.#.#.##.#.#...#
  #...############...#
  #.#.#.#......#.#.#.#
  #.#.#.########.#.#.#
  #.#.#..#....#..#.#.#
  #...#.##.##.##.#...#
  ######.#....#.######
   #.#.#.#....#.#.#.#
   #.#.#.######.#.#.#
   ###.#.#....#.#.###
      ##.#....#.##
      #..##..##..#
      #...#..#...#
      #.#.#..#.#.#
      #.#.#..#.#.#
      #.#.#..#.#.#
      #...#..#...#
     ##...####...##
    #......##......#
    ################
"""

# The rows of HEAVY that are its torso and arms; the hips and legs follow.
HEAVY_TORSO_ROWS = 22


def _art(text, first=0, last=None):
    rows = text.strip("\n").split("\n")[first:last]
    canvas = Canvas(max(map(len, rows)), len(rows))
    canvas.stamp(0, 0, rows)
    return canvas


def strider():
    return _art(STRIDER)


def heavy():
    return _art(HEAVY)


def heavy_torso():
    return _art(HEAVY, 0, HEAVY_TORSO_ROWS)


def heavy_legs():
    return _art(HEAVY, HEAVY_TORSO_ROWS)


def tank_turret():
    c = Canvas(34, 8)
    c.poly((8, 1), (17, 1), (20, 4), (20, 7), (5, 7), (5, 4))
    c.box(9, 3, 12, 5)
    c.across(21, 33, 3)
    c.across(21, 33, 5)
    c.px(33, 4)
    c.down(29, 3, 5)
    return c


def tank_hull():
    c = Canvas(33, 13)
    c.poly((2, 0), (26, 0), (31, 3), (31, 5), (1, 5), (1, 1))
    c.slats(4, 2, 9, 4)
    c.across(13, 24, 3)
    c.poly((3, 5), (29, 5), (32, 8), (29, 12), (4, 12), (0, 8))
    for x in (5, 11, 17, 23, 28):
        c.disc(x, 9, 2)
        c.px(x, 9)
    return c


def tank():
    c = Canvas(34, 21)
    c.merge(tank_turret())
    c.merge(tank_hull(), 0, 8)
    return c


def car():
    c = Canvas(31, 17)
    c.poly((3, 5), (18, 5), (23, 8), (28, 9), (30, 12), (0, 12), (0, 8))
    c.path((17, 6), (17, 9), (22, 9))
    c.slats(3, 8, 10, 10)
    c.box(6, 1, 12, 5, 1)
    c.across(13, 20, 2)
    c.across(13, 20, 3)
    for x in (6, 23):
        c.disc(x, 12, 4)
        c.disc(x, 12, 1)
    return c


def stand(canvas, unit, x, floor):
    """Puts a unit on a canvas, its lowest row on the floor."""
    canvas.merge(unit, x, floor - unit.h + 1)
