"""Makes the models of things for bathrooms, each from its size in the catalog. Each has a shape of its own, chosen by its model.

It replaces the mesh in the .blend, which "new" has made, and shows the shared materials there. Don't run it for a .blend that was changed by hand.
Nothing here is random.

Usage, from the root of the editor repository, with the theme and the ids of the models:
  blender --background --factory-startup --python-exit-code 1 --python Art/Common/bath_parts.py -- Home props/home/shower_tray props/home/shower_screen
Then export each: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/home/shower_tray --catalog Home

Shower screens and curtains exist for every combination of walls; the tags t.shower.wall.back, .left (-X) and .right (+X) of an asset say which it
needs. The cabin is closed all around and needs none.

Vertex colors: red at edges and green in corners, as in window_parts.py; green along the edges of glass and at the hem of a curtain. What is
transparent is never red: there it means that a pane goes on in the next window.

What is transparent is drawn in the order of its faces, so they are sorted (in_order): seen from outside, the far side of a shower comes first.
"""
import math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from door_parts import NONE
from lamp_parts import Lamp
from window_parts import CORNER, DIRT, DIRT_REACH, EDGE, GLASS, GLASS_INSET, GLASS_THICKNESS, Vector, X, Y, Z, load, store

# Meters.
CHAMFER = .003  # of profiles
SEAL = .012  # height and depth of the profiles where the shower is open to a wall
POST, WALL_POST = .035, .024  # side of the posts, and how far one that stands on a wall reaches from it
TAP_FEET, RAIL_FEET, LADDER = .06, (1.09, 1.8), .028  # where tap and shower rail are fixed, and how wide the bars are that carry them without a wall
WALL_TAG = 't.shower.wall.'  # tags of an enclosure for the sides where it needs a wall: back, left (-X) and right (+X), like the ends of a row of windows
SIDES = 6  # flat parts of each rounded corner of a tray
RAIL, RAIL_AT, RAIL_TOP, RAIL_TURN = .011, .383, 1.882, .12  # rail of a curtain: its radius, how far from the middle, how high, and the radius of its corners
CLOTH_AT, CLOTH_TOP, HEM = .3735, 1.864, .004  # the middle of the folds, and where the curtain begins and ends
FOLD_LENGTH, FOLD_STEPS, FOLD_DEPTH, CLOTH = .12, 8, .0235, .0005  # how far from fold to fold, in how many flat parts, how deep, and half as thick as the curtain


class Fixture(Lamp):
    """A mesh with slots, made of round parts, profiles, panes, basins and cloth."""

    def __init__(self):
        super().__init__()
        self.shift = Vector()  # moves what is added
        self.fineness = 1  # share of the usual number of sides of round parts, for models that would have too many triangles

    def lathe(self, slot, profile, sides, *place, **look):
        super().lathe(slot, profile, max(6, round(sides * self.fineness)), *place, **look)

    def tube(self, slot, path, radius, sides, **look):
        super().tube(slot, path, radius, max(6, round(sides * self.fineness)), **look)

    def add(self, points, normal, along, start, scale=1, marks=None):
        super().add([p + self.shift for p in points], normal, along, start, scale, marks)

    def beam(self, slot, low, high, axis, start=(0, 0)):
        """A straight profile with chamfered edges and closed ends. low, high = opposite corners of its box; axis = 0, 1 or 2: along X, Y or Z."""
        self.slot = slot
        low, high = Vector(low), Vector(high)
        one, two = [i for i in range(3) if i != axis]
        c, along = CHAMFER, Vector([float(i == axis) for i in range(3)])
        a0, a1, b0, b1 = low[one], high[one], low[two], high[two]
        outline = [(a0 + c, b0), (a1 - c, b0), (a1, b0 + c), (a1, b1 - c), (a1 - c, b1), (a0 + c, b1), (a0, b1 - c), (a0, b0 + c)]

        def at(place, end):
            p = [0, 0, 0]
            p[one], p[two], p[axis] = *place, end
            return Vector(p)

        middle = (low + high) / 2
        for p, q in zip(outline, outline[1:] + outline[:1]):
            corners = [at(p, low[axis]), at(q, low[axis]), at(q, high[axis]), at(p, high[axis])]
            out = sum(corners, Vector()) / 4 - middle
            self.add(corners, out - along * out.dot(along), along, start, marks=[EDGE] * 4)
        for end, outward in ((low[axis], -along), (high[axis], along)):
            self.add([at(p, end) for p in outline], outward, X if axis else Y, start, marks=[EDGE] * 8)

    def glass(self, low, high, axis, place):
        """A flat pane without edges, across X (axis 0) or Y (axis 1). low, high = its corners along the wall and up; place = its middle on the axis.
        Dirt gathers along its edges, so it is cut near them."""
        self.slot = GLASS
        stops = [[low[i], low[i] + DIRT_REACH, high[i] - DIRT_REACH, high[i]] for i in (0, 1)]
        across, up = [[DIRT[side] for side in pair] for pair in ('lr', 'bt')]

        def mark(i, k):
            a, b = [(ends[0], 0, 0, ends[1])[n] for ends, n in ((across, i), (up, k))]
            return 0, min(1, max(a, b) + .4 * min(a, b))

        for outward in (1, -1):
            at = place + outward * GLASS_THICKNESS / 2
            for i in range(3):
                for k in range(3):
                    corners = [(i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1)]
                    # Sides that look inward come first, from the farthest to the nearest, and then those that look outward, from the nearest to the farthest.
                    self.order[len(self.faces)] = at * outward
                    self.panes.append(len(self.faces))
                    self.add([Vector((at, stops[0][n], stops[1][m]) if axis == 0 else (stops[0][n], at, stops[1][m])) for n, m in corners],
                             (Y if axis else X) * outward, Z, (0, 0), marks=[mark(n, m) for n, m in corners])

    def basin(self, slot, rings):
        """A closed part of rings around Z, from the middle of its underside outward, up and into the middle of its inside.
        rings = for each its points, counterclockwise from above and equally many, and its mark."""
        self.slot = slot
        first = max((points for points, _ in rings), key=lambda points: max(p.x for p in points))
        run = [0.]
        for p, q in zip(first, first[1:] + first[:1]):
            run.append(run[-1] + math.hypot(q.x - p.x, q.y - p.y))
        flat = lambda outward: lambda p, i: self.above(p, outward, X, (0, 0))
        self.face(rings[0][0], -Z, [rings[0][1]] * len(first), flat(-Z))
        for (low, below), (high, over) in zip(rings, rings[1:]):
            for i in range(len(low)):
                j = (i + 1) % len(low)
                corners = [low[i], low[j], high[j], high[i]]
                # Rings go counterclockwise, so outward is to the right of the way around, whatever way the part goes from ring to ring.
                normal = (low[j] - low[i] + high[j] - high[i]).cross(high[i] - low[i] + high[j] - low[j]).normalized()
                turn = 1 if normal.dot(low[i] + low[j]) > 0 else -1  # inside the basin, the image runs the other way around, or it would be mirrored
                places = [(turn * run[k], corners[n].z) for n, k in ((0, i), (1, i + 1), (2, i + 1), (3, i))]
                self.face(corners, normal, [below, below, over, over], flat(Z if normal.z > 0 else -Z) if abs(normal.z) > .5 else lambda p, k: places[k])
        self.face(rings[-1][0], Z, [rings[-1][1]] * len(first), flat(Z))


class Way:
    """The way around a shower, counterclockwise from above: along the sides without a wall, with round corners between them. Places on it are numbers in
    meters; those of a side are given by side() from how far along it they are, from its middle."""
    SIDES = ('right', 'front', 'left', 'back')  # from the first corner on

    def __init__(self, at, radius):
        """at = how far the sides are from the middle; radius = of the corners."""
        self.at, self.radius, self.straight = at, radius, 2 * (at - radius)
        self.step = self.straight + math.pi * radius / 2  # from side to side

    def side(self, number, along):
        return number * self.step + self.straight / 2 + along

    def place(self, s, first, last):
        """The place at s, and the direction outward. At a wall, before side first and after side last, it goes straight on."""
        number = min(max(math.floor(s / self.step), first), last)
        on = s - number * self.step
        turn = math.radians(90 * number)
        out, along = Vector((math.cos(turn), math.sin(turn), 0)), Vector((-math.sin(turn), math.cos(turn), 0))
        if on <= self.straight or number == last:
            return out * self.at + along * (on - self.straight / 2), out
        t = (on - self.straight) / self.radius
        outward = out * math.cos(t) + along * math.sin(t)
        return (out + along) * (self.at - self.radius) + outward * self.radius, outward

    @classmethod
    def runs(cls, walls):
        """The first and the last side of each run of sides without a wall. A number over 3 is a side again, in the next round."""
        if not walls:
            return [(1, 5)]
        is_open = lambda n: cls.SIDES[n % 4] not in walls
        runs = []
        for n in range(4):
            if is_open(n) and not is_open(n - 1):
                end = n
                while is_open(end + 1):
                    end += 1
                runs.append((n, end))
        return runs


def square(half, radius, z, mark=NONE, sides=SIDES):
    """A ring for a basin: a square with rounded corners."""
    points, inner = [], half - radius
    for corner, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for i in range(sides + 1):
            t = math.radians(90 * (corner + i / sides))
            points.append(Vector((sx * inner + radius * math.cos(t), sy * inner + radius * math.sin(t), z)))
    return points, mark


def circle(radius, z, mark=NONE, sides=SIDES):
    """A ring for a basin with as many points as a square, each toward the same side."""
    count = 4 * (sides + 1)
    turns = [2 * math.pi * (i + .5) / count for i in range(count)]
    return [Vector((radius * math.cos(t), radius * math.sin(t), z)) for t in turns], mark


def tray(shape, half, top, sides=SIDES):
    """A square tray with a flat rim, on which the enclosure stands, a basin that falls toward the middle, and a round cover over the drain."""
    some = (0, .5)
    inner = lambda size, *rest, **more: square(half - .4 + size, *rest, **more)  # so the rim is always as wide
    shape.basin('body', [ring(*place, sides=sides) for ring, *place in (
        (square, half, .04, 0, CORNER), (square, half, .04, .015), (square, half, .04, top - .016), (square, half, .04, top - .006, EDGE),
        (square, half - .002, .038, top - .002, EDGE), (square, half - .006, .034, top, EDGE), (square, half - .016, .034, top),
        (inner, .342, .05, top), (inner, .334, .05, top, EDGE), (inner, .330, .05, top - .002, EDGE), (inner, .327, .05, top - .007, EDGE), (inner, .324, .052, top - .016),
        (inner, .312, .062, top - .056), (inner, .303, .07, top - .071, some), (inner, .288, .08, top - .079, CORNER), (inner, .265, .09, top - .082, some), (inner, .22, .09, top - .084),
        (circle, .075, top - .092), (circle, .06, top - .0935, EDGE), (circle, .056, top - .096, EDGE), (circle, .054, top - .101, CORNER),
        (circle, .048, top - .101, CORNER), (circle, .0465, top - .0945, EDGE), (circle, .043, top - .0915, EDGE), (circle, .036, top - .0905), (circle, .01, top - .09))])


def ladder(shape, slot, y0, y1, top):
    """What carries the shower where there is no wall behind it: two bars that stand on the rim, and two across for the shower's own rail."""
    for side in (-1, 1):
        shape.beam(slot, (side * TAP_FEET - LADDER / 2, y0, 0), (side * TAP_FEET + LADDER / 2, y1, top), 2)
    for z in RAIL_FEET:
        shape.beam(slot, (-TAP_FEET, y0 + .0025, z - LADDER / 2), (TAP_FEET, y1 - .0005, z + LADDER / 2), 0)


def bend(points, steps):
    """A smooth way through curves with four control points each, as in a drawing program. Neighbours share an end."""
    way = [points[0]]
    for n in range(0, len(points) - 1, 3):
        a, b, c, d = points[n:n + 4]
        for i in range(1, steps + 1):
            t = i / steps
            way.append(a * (1 - t) ** 3 + b * 3 * t * (1 - t) ** 2 + c * 3 * t * t * (1 - t) + d * t ** 3)
    return way


def shower_set(shape, slot, back, widest=.031, holder=1.57, feet=RAIL_FEET):
    """What hangs on something flat at Y = back: a tap, a rail with a hand shower in its holder, and the hose between them. widest = radius of its feet;
    holder, feet = heights on the rail."""
    tap, rail = back + .065, back + .055
    # The tap: a bar with a knob at each end, on two round plates.
    shape.lathe(slot, [(0, -.135, NONE), (.021, -.135, EDGE), (.0235, -.132, EDGE), (.0235, -.092, EDGE), (.0185, -.088, CORNER), (.0185, .088, CORNER), (.0235, .092, EDGE),
                       (.0235, .132, EDGE), (.021, .135, EDGE), (0, .135, NONE)], 16, Vector((0, tap, .95)), X)
    for side in (-1, 1):
        r = widest - .0005
        shape.lathe(slot, [(0, 0, NONE), (r, 0, CORNER), (r, .006, EDGE), (max(.013, r - .005), .011, EDGE), (.0125, .013, CORNER), (.0125, .06, NONE), (0, .06, NONE)], 16,
                    Vector((side * TAP_FEET, back, .95)), Y, flat=True)
    # The rail, with two feet on the wall.
    shape.lathe(slot, [(0, 1.06, NONE), (.0085, 1.06, EDGE), (.0095, 1.063, EDGE), (.0095, feet[1] + .027, EDGE), (.0085, feet[1] + .03, EDGE), (0, feet[1] + .03, NONE)], 12, Y * rail)
    r = min(.019, widest - .0005)
    for z in feet:
        shape.lathe(slot, [(0, 0, NONE), (r, 0, CORNER), (r, .005, EDGE), (r - .003, .008, EDGE), (.0105, .01, CORNER), (.0105, .066, EDGE), (.0085, .068, EDGE), (0, .068, NONE)], 12,
                    Vector((0, back, z)), Y, flat=True)
    # The holder: a sleeve on the rail, and a ring around the handle.
    lean = Vector((0, .14, 1)).normalized()
    grip = Vector((0, rail + .038, holder))
    shape.lathe(slot, [(0, -.024, NONE), (.015, -.024, EDGE), (.0165, -.022, EDGE), (.0165, .022, EDGE), (.015, .024, EDGE), (0, .024, NONE)], 14, Vector((0, rail, holder)))
    shape.lathe(slot, [(0, -.017, NONE), (.014, -.017, EDGE), (.0165, -.014, EDGE), (.0175, .016, EDGE), (.016, .018, EDGE), (0, .018, NONE)], 14, grip, lean)
    # The hand shower: a handle that bends forward, and a round head that looks down and forward.
    foot, neck = grip - lean * .075, grip + lean * .13
    face = Vector((0, -.5, .866)).normalized()
    head = Vector((0, neck.y + .062, neck.z + .035))
    shape.tube(slot, [foot, *bend([neck, neck + lean * .03, head - Y * .045 + Z * .004, head - Y * .012 + Z * .004], 4)], .0105, 10)
    shape.lathe(slot, [(0, -.014, NONE), (.039, -.014, EDGE), (.041, -.0115, CORNER), (.047, -.0115, EDGE), (.052, -.006, EDGE), (.05, .002, NONE), (.034, .011, NONE), (.016, .016, NONE),
                       (0, .016, NONE)], 20, head, face, flat=True)
    # The hose hangs in a plane, from below the tap to the foot of the handle.
    shape.lathe(slot, [(0, -.034, NONE), (.0095, -.034, EDGE), (.0095, -.01, NONE), (0, -.01, NONE)], 10, Vector((0, tap, .95)))
    start = Vector((0, tap, .92))
    lies = lambda x, z: Vector((x, start.y + (foot.y - start.y) * (z - start.z) / (foot.z - start.z), z))
    shape.tube(slot, bend([start, lies(0, .66), lies(.165, .6), lies(.17, .86), lies(.175, 1.12), lies(-.012, 1.2), foot + lean * .004], round(11 * shape.fineness)), .0065, 7)


def screen(shape, low, high, walls, has_shower=True):
    """Glass around a tray, with a door in front, one of whose two panes slides. walls = the sides where a wall stands: back, left (-X), right (+X).
    Such a side stays open, with a low seal along the wall; every other side is a fixed pane. So it can stand anywhere, also in the middle of a room. has_shower = whether the shower hangs on it."""
    left, back, right, top = low.x, low.y, high.x, high.z
    front = high.y - .02  # of the posts; only the handle reaches further
    foot, head = .03, .042  # heights of the rails
    up, down, inset, thin = foot - GLASS_INSET, top - head + GLASS_INSET, GLASS_INSET, .0005
    chrome = lambda a, b, axis: shape.beam('frame', a, b, axis)
    y = front - POST  # behind the front

    # Each side that is glass: its post at the front corner, its rails and pane, and a post at the back, thin where it stands on a wall.
    sides = {'left': (left, left + POST), 'right': (right - POST, right)}
    begin = {}  # where the front begins and ends, for its rails and panes
    for side, (x0, x1) in sides.items():
        is_left = side == 'left'
        if side in walls:
            x0, x1 = (x0, x0 + WALL_POST) if is_left else (x1 - WALL_POST, x1)
        chrome((x0, y, 0), (x1, front, top), 2)
        begin[side] = x1 if is_left else x0
        if side in walls:
            wall = (left, left + SEAL) if is_left else (right - SEAL, right)
            chrome((wall[0], back + (SEAL if 'back' in walls else POST) - .002, 0), (wall[1], y + .002, SEAL), 1)
            continue
        behind = back + (WALL_POST if 'back' in walls else POST)
        chrome((x0, back, 0), (x1, behind, top), 2)
        for z0, z1 in ((0, foot), (top - head, top - .001)):
            chrome((x0 + thin, behind - .002, z0), (x1 - thin, y + .002, z1), 1)
        shape.glass((behind - inset, up), (y + inset, down), 0, (x0 + x1) / 2)

    # The back: the same between the posts of the sides, or thin ones on the walls there.
    x0, x1 = [sides[side][n] if side not in walls else edge for side, n, edge in (('left', 1, left), ('right', 0, right))]
    if 'back' in walls:
        chrome((left + thin if 'left' in walls else x0 - .002, back, 0), (right - thin if 'right' in walls else x1 + .002, back + SEAL, SEAL), 0)
    else:
        for side in walls & {'left', 'right'}:
            edge = (left, left + WALL_POST) if side == 'left' else (right - WALL_POST, right)
            chrome((edge[0], back, 0), (edge[1], back + POST, top), 2)
            x0, x1 = (edge[1], x1) if side == 'left' else (x0, edge[0])
        for z0, z1 in ((0, foot), (top - head, top - .001)):
            chrome((x0 - .002, back + thin, z0), (x1 + .002, back + POST - thin, z1), 0)
        shape.glass((x0 - inset, up), (x1 + inset, down), 1, back + POST / 2)

    # The front: rails, a fixed pane at +X, and in front of it the one that slides.
    x0, x1 = begin['left'], begin['right']
    for z0, z1 in ((0, foot), (top - head, top - .001)):
        chrome((x0 - .002, y + thin, z0), (x1 + .002, front - thin, z1), 0)
    middle, inner, outer = (left + right) / 2 - .01, front - .0255, front - .0085
    shape.glass((middle - .008, up), (x1 + inset, down), 1, inner)
    shape.glass((x0, up), (middle + .022, down), 1, outer)
    # Thin upright profiles at the free edges of the panes.
    ends = (foot - .002, top - head + .002)
    chrome((middle - .02, inner - .005, ends[0]), (middle - .004, inner + .005, ends[1]), 2)
    chrome((x0 + .0005, outer - .005, ends[0]), (x0 + .0165, outer + .005, ends[1]), 2)
    chrome((middle + .014, outer - .005, ends[0]), (middle + .03, outer + .005, ends[1]), 2)
    # A bar to pull, and a knob inside.
    grip, r = x0 + .061, .007
    shape.lathe('frame', [(0, .9, NONE), (r - .0015, .9, EDGE), (r, .9015, EDGE), (r, 1.1185, EDGE), (r - .0015, 1.12, EDGE), (0, 1.12, NONE)], 12, Vector((grip, high.y - r, 0)))
    for z in (.93, 1.09):
        shape.lathe('frame', [(0, 0, NONE), (.008, 0, CORNER), (.008, .002, EDGE), (.005, .0035, CORNER), (.005, high.y - r - outer - .002, NONE), (0, high.y - r - outer - .002, NONE)], 10,
                    Vector((grip, outer + .002, z)), Y, flat=True)
    shape.lathe('frame', [(0, 0, NONE), (.008, 0, CORNER), (.008, .004, CORNER), (.012, .007, EDGE), (.012, .013, EDGE), (.01, .015, EDGE), (0, .015, NONE)], 12,
                Vector((grip, outer - .002, 1.01)), -Y, flat=True)

    if not has_shower:
        return
    if 'back' in walls:
        shower_set(shape, 'frame', back)
    else:  # on bars that hold on to the upper rail
        ladder(shape, 'frame', back + POST - .002, back + POST + .02, top - .012)
        shower_set(shape, 'frame', back + POST + .0195, LADDER / 2)


def cloth(shape, way, first, last, begin, end):
    """A curtain that hangs in folds along a part of a way. Its folds are a little uneven and get shallower toward the rail."""
    shape.slot = 'curtain'
    count = max(2, round((end - begin) / FOLD_LENGTH))
    steps, heights = count * FOLD_STEPS, (HEM, .11, CLOTH_TOP)

    def fold(s):
        """How far it is out of its middle, for a full fold."""
        return math.sin(2 * math.pi * count * (s - begin) / (end - begin) + .45 * math.sin(s * 11.7)) * (.86 + .14 * math.sin(s * 17.3 + 1))

    rows = []
    for z, deep in zip(heights, (1, .97, .5)):
        row = []
        for i in range(steps + 1):
            s = begin + (end - begin) * i / steps
            place, outward = way.place(s, first, last)
            row.append(place + outward * FOLD_DEPTH * deep * fold(s) + Z * z)
        rows.append(row)
    run = [0.]
    for p, q in zip(rows[0], rows[0][1:]):
        run.append(run[-1] + (q - p).length)  # of the cloth, so the stripes are as wide in the folds
    normals = []
    for i in range(steps + 1):
        along = rows[0][min(i + 1, steps)] - rows[0][max(i - 1, 0)]
        normals.append(along.cross(Z).normalized())
    dirt = [(0, 1), NONE, NONE]
    for outward in (-1, 1):  # what looks inward first
        for low in range(2):
            for i in range(steps):
                corners = [(i, low), (i + 1, low), (i + 1, low + 1), (i, low + 1)]
                points = [rows[k][n] + normals[n] * CLOTH * outward for n, k in corners]
                places = [(outward * run[n], heights[k]) for n, k in corners]
                shape.order[len(shape.faces)] = outward
                shape.panes.append(len(shape.faces))
                shape.face(points, (normals[i] + normals[i + 1]) * outward, [dirt[k] for _, k in corners], lambda p, k: places[k])
    for edge, outward in ((0, -1), (steps, 1)):  # the upright edges, which join both sides
        for low in range(2):
            points = [rows[k][edge] + normals[edge] * CLOTH * side for side, k in ((-1, low), (1, low), (1, low + 1), (-1, low + 1))]
            shape.order[len(shape.faces)] = 0
            shape.panes.append(len(shape.faces))
            shape.add(points, normals[edge].cross(Z) * -outward, Z, (outward * run[edge], 0))
    # A glider at each fold that comes close to the rail.
    for n in range(count):
        s = max((begin + (end - begin) * (n + i / 40) / count for i in range(41)), key=fold)
        place, outward = way.place(s, first, last)
        place += outward * FOLD_DEPTH * .5 * fold(s)
        shape.lathe('rail', [(0, CLOTH_TOP - .008, NONE), (.0035, CLOTH_TOP - .008, EDGE), (.0035, RAIL_TOP - RAIL + .003, EDGE), (0, RAIL_TOP - RAIL + .003, NONE)], 6, place)


def curtain(shape, low, high, walls):
    """A curtain on a bent rail around a tray. walls = as for a screen; the rail ends at them, and every other side has a curtain. The front is half open.
    Without any wall, the rail goes all around and stands on posts."""
    edge, rail, folds = high.x, Way(RAIL_AT, RAIL_TURN), Way(CLOTH_AT, RAIL_TURN - RAIL_AT + CLOTH_AT)
    shape.fineness = .8
    for first, last in Way.runs(walls):
        # The rail, in its straight parts from corner to corner.
        begin, end = (rail.side(1, 0), rail.side(5, 0)) if not walls else (rail.side(first, -edge), rail.side(last, edge))
        stops = {begin, end}
        for n in range(first, last if walls else last):
            stops |= {n * rail.step + rail.straight + math.pi * rail.radius / 2 * i / 6 for i in range(7)}
        path = [rail.place(s, first, last)[0] + Z * RAIL_TOP for s in sorted(stops)]
        shape.tube('rail', path, RAIL, 10, is_loop=not walls)
        for at, inward in ((path[0], path[1] - path[0]), (path[-1], path[-2] - path[-1])) if walls else ():
            r = min(high.z - RAIL_TOP, edge - RAIL_AT) - .0005
            shape.lathe('rail', [(0, 0, NONE), (r, 0, CORNER), (r, .005, EDGE), (r - .002, .007, EDGE), (RAIL - .001, .0075, CORNER), (0, .0075, NONE)], 12, at, inward.normalized(), flat=True)
        # The curtain, with a gap at the front, and one at the back for what carries the shower.
        inside = .0008  # from a wall
        after = lambda n: (n + 1) * folds.step - math.pi * folds.radius / 4 if n < last else None  # in the corner behind side n
        parts, start = [], folds.side(first, -edge + inside) if walls else after(first)
        for n in range(first if walls else first + 1, last + 1):
            if n % 4 == 1:
                parts.append((start, folds.side(n, .01)))
                start = after(n)
            elif n % 4 == 3:
                parts.append((start, folds.side(n, -.088)))
                start = folds.side(n, .088)
        if start is not None:
            parts.append((start, folds.side(last, edge - inside)))
        for part in parts:
            cloth(shape, folds, first, last, *part)

    if 'back' in walls:
        shower_set(shape, 'rail', low.y)
        return
    ladder(shape, 'rail', low.y + .003, low.y + .0305, high.z)
    shower_set(shape, 'rail', low.y + .03, LADDER / 2)
    if not walls:
        for side in (-1, 1):
            corner = lambda reach, z: Vector((side * reach, reach, z))
            on_rail = RAIL_AT - RAIL_TURN * (1 - math.sqrt(.5))
            shape.tube('rail', [corner(.371, .004), *bend([corner(.371, 1.84), corner(.371, 1.868), corner(.369, RAIL_TOP), corner(on_rail, RAIL_TOP)], 4)], .0075, 8)
            shape.lathe('rail', [(0, 0, NONE), (.0125, 0, CORNER), (.0125, .004, EDGE), (.0105, .006, EDGE), (0, .006, NONE)], 12, corner(.371, 0), flat=True)


def cabin(shape, low, high):
    """A tray, glass all around with a door in front, a column at the back that carries the shower, and a roof with a second shower head."""
    edge, rim, roof, corners = high.x, .15, .08, 4
    tray(shape, edge, rim, corners)
    shape.basin('body', [square(*place, sides=corners) for place in ((edge - .035, .04, high.z - roof), (edge - .004, .046, high.z - roof, EDGE), (edge, .05, high.z - roof + .004, EDGE),
                                                                      (edge, .05, high.z - .012, EDGE), (edge - .0035, .0465, high.z - .0035, EDGE), (edge - .012, .038, high.z, EDGE), (edge - .03, .03, high.z))])
    shape.shift = Z * rim
    back, top = low.y + .01, high.z - roof - rim
    screen(shape, Vector((low.x + .01, back, 0)), Vector((high.x - .01, high.y, top)), set(), False)
    front = back + POST + .03
    shape.fineness = .7
    shape.beam('body', (-.095, back + POST - .002, -.001), (.095, front, top + .001), 2)
    shower_set(shape, 'frame', front, holder=1.36, feet=(1.09, 1.56))
    shape.lathe('frame', [(0, top - .062, NONE), (.082, top - .062, EDGE), (.09, top - .056, EDGE), (.09, top - .052, EDGE), (.083, top - .047, NONE), (.02, top - .041, CORNER), (.012, top - .036, NONE),
                          (.012, top + .001, NONE), (0, top + .001, NONE)], 24, Vector((0, -.27, 0)), flat=True)
    shape.shift = Vector()


def shape_of(model_id, shape, low, high, tags):
    """Makes the shape of a model. The tags of an enclosure say where it needs a wall."""
    name, walls = model_id.split('/')[-1], {tag[len(WALL_TAG):] for tag in tags if tag.startswith(WALL_TAG)}
    if name == 'shower_tray':
        tray(shape, high.x, high.z)
    elif name.startswith('shower_screen'):
        screen(shape, low, high, walls)
    elif name.startswith('shower_curtain'):
        curtain(shape, low, high, walls)
    elif name == 'shower_cabin':
        cabin(shape, low, high)
    else:
        raise ValueError(f'there is no shape for {model_id}')


def build(theme, model_id):
    """Makes one model."""
    catalog, key, asset = load(theme, model_id)
    shape = Fixture()
    shape_of(model_id, shape, Vector(asset['box']['min']), Vector(asset['box']['max']), asset['tags'])
    shape.in_order()
    names = [slot['slot'] for slot in asset['materialSlots']]
    assert set(shape.slots) == set(names), f'{key} has the slots {names}, but its faces {set(shape.slots)}'
    for i in range(3):
        low, high = min(p[i] for p in shape.points), max(p[i] for p in shape.points)
        assert low >= asset['box']['min'][i] - 1e-6 and high <= asset['box']['max'][i] + 1e-6, f'{key} leaves its box: {"XYZ"[i]} from {low:.4f} to {high:.4f}'
    store(theme, model_id, catalog, asset, shape, lambda face: shape.slots[face])


if __name__ == '__main__':
    theme, *ids = sys.argv[sys.argv.index('--') + 1:]
    for model_id in ids:
        build(theme, model_id)
