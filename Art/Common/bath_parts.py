"""Makes the models of things for bathrooms, each from its size in the catalog. Each has a shape of its own, chosen by its model.

It replaces the mesh in the .blend, which "new" has made, and shows the shared materials there. Don't run it for a .blend that was changed by hand.
Nothing here is random.

Usage, from the root of the editor repository, with the theme and the ids of the models:
  blender --background --factory-startup --python-exit-code 1 --python Art/Common/bath_parts.py -- Home props/home/shower_tray props/home/shower_screen
Then export each: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/home/shower_tray --catalog Home

Shower screens and curtains exist for every combination of walls at the back and the sides; needsWalls of an asset in the catalog says which
it needs. The cabin is closed all around; its versions for walls have opaque panes there instead of clear ones. Their sliding doors are models of their own, as the game moves them: the same door serves every
enclosure where it has the same size. Where it goes and how far it slides is in the catalog (movingParts).

Vertex colors: red at edges and green in corners, as in window_parts.py; green along the edges of glass and at the hem of a curtain. What is
transparent is never red: there it means that a pane goes on in the next window.

Images go around round parts and profiles, but don't fit where they begin and end (seam), which shows most with rust on them. So that side faces the wall,
the glass, the floor or the inside of the shower. Flat round parts and the tray have the image laid on them from the side that is seen instead.

What is transparent is drawn in the order of its faces, so they are sorted (in_order): seen from outside, the far side of a shower comes first.
"""
import math, os, sys

import numpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from door_parts import NONE
from fittings import DRAIN, FACE, HOSE, HOSE_RADIUS, KNOBS, REPEAT
from lamp_parts import Lamp
from window_parts import CORNER, DIRT, DIRT_REACH, EDGE, GLASS, GLASS_INSET, GLASS_THICKNESS, Vector, X, Y, Z, load, store

# Meters.
CHAMFER = .003  # of profiles
SEAL = .012  # height and depth of the profiles where the shower is open to a wall
POST, WALL_POST = .035, .024  # side of the posts, and how far one that stands on a wall reaches from it
FRONT, FOOT, HEAD = .02, .03, .042  # how far the front of an enclosure lies behind that of its box, and the heights of its rails
KNOB = .007  # depth of the knob inside a sliding door: it has to pass the profile of the fixed pane, 1 cm behind the door's middle
TAP_FEET, RAIL_FEET, LADDER = .06, (1.09, 1.8), .028  # where tap and shower rail are fixed, and how wide the bars are that carry them without a wall
WALLS = {'YMinus': 'back', 'XMinus': 'left', 'XPlus': 'right'}  # what the sides in needsWalls are called here, like the ends of a row of windows
SIDES = 6  # flat parts of each rounded corner of a tray
RAIL, RAIL_AT, RAIL_TOP, RAIL_TURN = .011, .383, 1.882, .12  # rail of a curtain: its radius, how far from the middle, how high, and the radius of its corners
LONG_PARTS = .8  # of a hose: how much its length counts for where its corners are, compared to how much it bends
PANEL = 'panel'  # name of the slot of the opaque panes of a cabin
SHELF_LOW, SHELF_HIGH, SHELF_TOP, SHELF_ROUND = (.196, -.4195), (.4195, -.305), 1.15, .024  # of a cabin: the corners of the one at +X, seen from above, its height above the floor, and the radius of its free corner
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

    def add(self, points, normal, along, start, scale=1, marks=None, laid=None):
        super().add([p + self.shift for p in points], normal, along, start, scale, marks, laid)

    def beam(self, slot, low, high, axis, seam):
        """A straight profile with chamfered edges and closed ends. low, high = opposite corners of its box; axis = 0, 1 or 2: along X, Y or Z.
        seam = the side, as a direction, near which the image begins and ends."""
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
        first = max(range(8), key=lambda i: (at(outline[i], 0) - middle).dot(seam))
        outline = outline[first:] + outline[:first]
        rows = [[at(p, low[axis]), at(p, high[axis])] for p in outline + outline[:1]]
        normals = [(q[0] - p[0]).cross(along).normalized() * (-1 if axis == 1 else 1) for p, q in zip(rows, rows[1:])]
        # Where the image begins follows from the place, so that profiles beside each other don't look the same.
        self.strip(rows, normals, along, (outline[0][0] + 1.7 * outline[0][1], 0), [[EDGE] * 2] * 9)
        for end, outward in ((low[axis], -along), (high[axis], along)):
            self.add([at(p, end) for p in outline], outward, X if axis else Y, (0, 0), marks=[EDGE] * 8)

    def glass(self, low, high, axis, place, slot=GLASS):
        """A flat pane without edges, across X (axis 0) or Y (axis 1). low, high = its corners along the wall and up; place = its middle on the axis.
        Dirt gathers along its edges, so it is cut near them. An opaque one has another slot, and needs no order."""
        self.slot = slot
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
                    if slot == GLASS:
                        self.order[len(self.faces)] = at * outward
                    self.panes.append(len(self.faces))
                    self.add([Vector((at, stops[0][n], stops[1][m]) if axis == 0 else (stops[0][n], at, stops[1][m])) for n, m in corners],
                             (Y if axis else X) * outward, Z, (0, 0), marks=[mark(n, m) for n, m in corners])

    @staticmethod
    def from_back(rings):
        """The same rings, beginning at the corner nearest to the middle of the back. An image that goes around them begins and ends there."""
        widest = max((points for points, _ in rings), key=lambda points: max(p.x for p in points))
        start = min(range(len(widest)), key=lambda i: (round(widest[i].y, 4), round(abs(widest[i].x), 4)))
        return [(points[start:] + points[:start], mark) for points, mark in rings]

    @staticmethod
    def eased(rings, edge, numbers, rounds=400):
        """Where the corners of rings are on an image that goes on from a rim down a part which gets narrower. Straight on, it would fan out at the round places
        and be squeezed there only. This looks for the places at which all faces together show it as little stretched and squeezed as possible. Nothing can fold
        over, as a face without any width counts as infinitely bad.
        edge = where the corners of the first ring are on the image, which stay there; numbers = of the rings."""
        count, rows = len(edge), len(numbers)
        points = numpy.array([p[:] for n in numbers for p in rings[n][0]])
        # To begin with, each ring is as far outside the last one as it is on average.
        places, far = [p.copy() for p in edge], 0
        outward = [(lambda along: Vector((along.y, -along.x, 0)).normalized())(edge[(i + 1) % count] - edge[i - 1]) for i in range(count)]
        for a, b in zip(numbers, numbers[1:]):
            far += sum((q - p).length for p, q in zip(rings[a][0], rings[b][0])) / count
            places += [p + way * far for p, way in zip(edge, outward)]
        places = numpy.array([p[:2] for p in places])
        corners = [[row * count + i, row * count + (i + 1) % count, (row + 1) * count + (i + 1) % count, (row + 1) * count + i] for row in range(rows - 1) for i in range(count)]
        # Both ways of cutting each face, so that left and right stay alike.
        triangles = numpy.array([[c[k] for k in cut] for c in corners for cut in ((0, 1, 2), (0, 2, 3), (0, 1, 3), (1, 2, 3))])
        one, two = points[triangles[:, 1]] - points[triangles[:, 0]], points[triangles[:, 2]] - points[triangles[:, 0]]
        wide = numpy.linalg.norm(one, axis=1)
        across = (one * two).sum(1) / wide
        high = numpy.sqrt(numpy.maximum((two * two).sum(1) - across ** 2, 1e-12))
        size = wide * high / 2
        # slopes = how much each corner of a triangle adds to the change of the image along and across its first side.
        slopes = numpy.stack([numpy.stack([-1 / wide, across / (wide * high) - 1 / high], 1), numpy.stack([1 / wide, -across / (wide * high)], 1), numpy.stack([0 * wide, 1 / high], 1)], 1)
        first = places[triangles].transpose(0, 2, 1) @ slopes
        way = numpy.sign(numpy.linalg.det(first).sum())  # a part seen from above and its outside can run in opposite directions

        def badness(now):
            """How stretched and squeezed the image is, and in which direction that grows for each place."""
            change = now[triangles].transpose(0, 2, 1) @ slopes
            area = (change[:, 0, 0] * change[:, 1, 1] - change[:, 0, 1] * change[:, 1, 0]) * way
            if area.min() <= 1e-9:
                return math.inf, None
            squares = (change ** 2).sum((1, 2))
            turned = way * numpy.stack([numpy.stack([change[:, 1, 1], -change[:, 1, 0]], 1), numpy.stack([-change[:, 0, 1], change[:, 0, 0]], 1)], 1)
            grows = size[:, None, None] * 2 * (change * (1 + 1 / area ** 2)[:, None, None] - turned * (squares / area ** 3)[:, None, None])
            result = numpy.zeros_like(now)
            numpy.add.at(result, triangles, (grows @ slopes.transpose(0, 2, 1)).transpose(0, 2, 1))
            result[:count] = 0
            return float((size * squares * (1 + 1 / area ** 2)).sum()), result

        total = numpy.zeros((rows * count, rows * count))
        for i in range(3):
            for j in range(3):
                numpy.add.at(total, (triangles[:, i], triangles[:, j]), size * (slopes[:, i] * slopes[:, j]).sum(1))
        inverse = numpy.linalg.inv(total[count:, count:]) / 4
        value, grows = badness(places)
        assert value < math.inf, 'The image folds over before it is eased'
        steps = []  # the last moves, and how the growth has changed by them, from which the next one is guessed (L-BFGS)
        for _ in range(rounds):
            move, shares = grows.copy(), []
            for s, y in reversed(steps):
                shares.append((s * move).sum() / (s * y).sum())
                move -= shares[-1] * y
            move[count:] = inverse @ move[count:]
            for (s, y), share in zip(steps, reversed(shares)):
                move += s * (share - (y * move).sum() / (s * y).sum())
            slope, step = (move * grows).sum(), 1.
            while step > 1e-8:
                after, grown = badness(places - step * move)
                if after <= value - 1e-4 * step * slope:
                    break
                step /= 2
            else:
                break
            s, y = -step * move, grown - grows
            steps = (steps + [(s, y)])[-12:] if (s * y).sum() > 0 else []
            places, done = places + s, value - after < 1e-9 * value
            value, grows = after, grown
            if done:
                break
        return {n: [Vector((*map(float, places[row * count + i]), 0)) for i in range(count)] for row, n in enumerate(numbers)}

    @staticmethod
    def split(rings, longest):
        """The same rings with more corners, so that no side between two of them is longer than that. Shapes stay as they are."""
        count = len(rings[0][0])
        parts = [max(1, math.ceil(max((points[(i + 1) % count] - points[i]).length for points, _ in rings) / longest - 1e-6)) for i in range(count)]
        return [([points[i].lerp(points[(i + 1) % count], k / parts[i]) for i in range(count) for k in range(parts[i])], mark) for points, mark in rings]

    @staticmethod
    def between(one, other, count):
        """So many more rings between two that lie in one plane. Where a flat top is deep in some places only, they spread the bend of its image over more faces."""
        return [([p.lerp(q, k / (count + 1)) for p, q in zip(one[0], other[0])], NONE) for k in range(1, count + 1)]

    def basin(self, slot, rings, ease=None, longest=.12):
        """A closed part of rings around Z, from the middle of its underside outward, up and into the middle of its inside.
        rings = for each its points, counterclockwise from above and equally many, and its mark.
        One image goes around the outside and meets itself at the back, so it is a little wider or narrower than it should be. Another lies on everything that is seen
        from above. Toward the outside it is moved away from the sides, by as much as slopes are longer than they look from above, so it has no seam at all. Along
        straight sides it keeps its size, or its lines would bend at the diagonal of each long face. That leaves round corners, where it gets narrower.
        ease = number of a flat ring of the rim: from there the image on top runs on down the outside to the lower side, eased, and no image goes around. For a low
        part, whose upper edge is in plain view. What it gets narrower at the corners is spread over the sides, for which those get more corners, up to
        longest meters apart; the inside stays as it is."""
        self.slot, rings = slot, self.from_back(rings)
        first = max((points for points, _ in rings), key=lambda points: max(p.x for p in points))
        run = [0.]
        for p, q in zip(first, first[1:] + first[:1]):
            run.append(run[-1] + math.hypot(q.x - p.x, q.y - p.y))
        run = [r * max(1, round(run[-1])) / run[-1] for r in run]
        # How far each ring is from the middle, straight and over the surface.
        far = [max(p.x for p in points) for points, _ in rings]
        over_it = [far[-1]]
        for n in range(len(rings) - 2, -1, -1):
            over_it.insert(0, over_it[0] + math.hypot(far[n] - far[n + 1], rings[n][0][0].z - rings[n + 1][0][0].z))

        def away(points, i):
            """The direction to the outside at a corner of a ring. Where a straight side ends, that of the side."""
            before, after = points[i] - points[i - 1], points[(i + 1) % len(points)] - points[i]
            along = before if before.length > 2 * after.length else after if after.length > 2 * before.length else before.normalized() + after.normalized()
            return Vector((along.y, -along.x, 0)).normalized()
        laid = [[p + away(points, i) * (over_it[n] - far[n]) for i, p in enumerate(points)] for n, (points, _) in enumerate(rings)]
        flat = lambda n, i: self.above(laid[n][i], Z, X, (0, 0))
        outer = rings[:1]
        if ease is not None:
            *outer, (edge, _) = self.split([*rings[:ease + 1], (laid[ease], NONE)], longest)
            lower, count = self.eased(outer, edge, range(ease, -1, -1)), len(edge)
            for n, ((low, below), (high, over)) in enumerate(zip(outer, outer[1:])):
                for i in range(count):
                    j = (i + 1) % count
                    places = [self.above(lower[m][k], Z, X, (0, 0)) for m, k in ((n, i), (n, j), (n + 1, j), (n + 1, i))]
                    self.face([low[i], low[j], high[j], high[i]], (low[j] - low[i] + high[j] - high[i]).cross(high[i] - low[i] + high[j] - low[j]), [below, below, over, over], lambda p, k: places[k])
            # The next faces are flat. Their outside has all of the added corners, their inside none.
            (_, below), (high, over), rim = rings[ease], rings[ease + 1], outer[ease][0]
            starts = [rim.index(p) for p in rings[ease][0]]
            for i, start in enumerate(starts):
                j = (i + 1) % len(high)
                around = [(start + k) % count for k in range((starts[j] - start) % count + 1)]
                places = [self.above(edge[k], Z, X, (0, 0)) for k in around] + [flat(ease + 1, j), flat(ease + 1, i)]
                self.face([rim[k] for k in around] + [high[j], high[i]], Z, [below] * len(around) + [over, over], lambda p, k: places[k])
        self.face(outer[0][0], -Z, [outer[0][1]] * len(outer[0][0]), lambda p, i: self.above(p, -Z, X, (0, 0)))
        is_above = ease is not None
        for n, ((low, below), (high, over)) in enumerate(zip(rings, rings[1:])):
            if ease is not None and n <= ease:
                continue
            for i in range(len(low)):
                j = (i + 1) % len(low)
                corners = [low[i], low[j], high[j], high[i]]
                # Rings go counterclockwise, so outward is to the right of the way around, whatever way the part goes from ring to ring.
                normal = (low[j] - low[i] + high[j] - high[i]).cross(high[i] - low[i] + high[j] - low[j]).normalized()
                is_above = is_above or normal.z > .4  # from the broken edge of the rim on
                places = [flat(m, k) for m, k in ((n, i), (n, j), (n + 1, j), (n + 1, i))] if is_above else [(run[k], p.z) for k, p in zip((i, i + 1, i + 1, i), corners)]
                self.face(corners, normal, [below, below, over, over], lambda p, k: places[k])
        self.face(rings[-1][0], Z, [rings[-1][1]] * len(first), lambda p, i: flat(-1, i))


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
    """A square tray with a flat rim, on which the enclosure stands, a basin that falls toward the middle, and a round steel cover over the drain, with a
    slot of its own: its slits are on the image of its material."""
    some = (0, .5)
    inner = lambda size, *rest, **more: square(half - .4 + size, *rest, **more)  # so the rim is always as wide
    shape.basin('body', [ring(*place, sides=sides) for ring, *place in (
        (square, half, .04, 0, CORNER), (square, half, .04, .015), (square, half, .04, .03 + top * .15), (square, half, .04, top * .6), (square, half, .04, top - .016), (square, half, .04, top - .006, EDGE),
        (square, half - .002, .038, top - .002, EDGE), (square, half - .006, .034, top, EDGE), (square, half - .016, .034, top),
        (inner, .342, .05, top), (inner, .334, .05, top, EDGE), (inner, .330, .05, top - .002, EDGE), (inner, .327, .05, top - .007, EDGE), (inner, .324, .052, top - .016),
        (inner, .312, .062, top - .056), (inner, .303, .07, top - .071, some), (inner, .288, .08, top - .079, CORNER), (inner, .265, .09, top - .082, some), (inner, .22, .09, top - .084),
        (circle, .075, top - .092), (circle, .06, top - .0935, EDGE), (circle, .056, top - .096, EDGE), (circle, .054, top - .101, CORNER))], ease=8)
    shape.lathe('drain', [(.048, 0, CORNER), (.048, .005, EDGE), (.0465, .0075, EDGE), (.043, .0095, EDGE), (.036, .0105, NONE), (0, .0105, NONE)], 32,
                Z * (top - .101), flat=True, seam=-Z, start=DRAIN)


def ladder(shape, slot, y0, y1, top):
    """What carries the shower where there is no wall behind it: two bars that stand on the rim, and two across for the shower's own rail."""
    for side in (-1, 1):
        shape.beam(slot, (side * TAP_FEET - LADDER / 2, y0, 0), (side * TAP_FEET + LADDER / 2, y1, top), 2, -Y)
    for z in RAIL_FEET:
        shape.beam(slot, (-TAP_FEET, y0 + .0025, z - LADDER / 2), (TAP_FEET, y1 - .0005, z + LADDER / 2), 0, -Y)


def bend(points, steps):
    """A smooth way through curves with four control points each, as in a drawing program. Neighbours share an end."""
    way = [points[0]]
    for n in range(0, len(points) - 1, 3):
        a, b, c, d = points[n:n + 4]
        for i in range(1, steps + 1):
            t = i / steps
            way.append(a * (1 - t) ** 3 + b * 3 * t * (1 - t) ** 2 + c * 3 * t * t * (1 - t) + d * t ** 3)
    return way


def evenly(way, steps):
    """The same way in so many straight parts. They are short where it bends much and long where it hardly does, so that no corner stands out."""
    parts = [b - a for a, b in zip(way, way[1:])]
    turns = [0., *(a.angle(b) for a, b in zip(parts, parts[1:]))]
    far, turned = sum(part.length for part in parts), sum(turns)
    run = [0.]
    for part, turn in zip(parts, turns):
        run.append(run[-1] + part.length / far * LONG_PARTS + turn / turned)
    points, n = [way[0]], 0
    for i in range(1, steps):
        at = run[-1] * i / steps
        while run[n + 1] < at:
            n += 1
        points.append(way[n].lerp(way[n + 1], (at - run[n]) / (run[n + 1] - run[n])))
    return [*points, way[-1]]


FITTINGS = 'fittings'  # name of the slot of what is more than plain chrome: hose, face of a shower head, marks on the tap


def shower_set(shape, slot, back, widest=.031, holder=1.57, feet=RAIL_FEET):
    """What hangs on something flat at Y = back: a tap, a rail with a hand shower in its holder, and the hose between them. widest = radius of its feet;
    holder, feet = heights on the rail."""
    tap, rail = back + .065, back + .055
    # The tap: a bar with a knob at each end, on two round plates.
    shape.lathe(slot, [(0, -.135, NONE), (.021, -.135, EDGE), (.0235, -.132, EDGE), (.0235, -.092, EDGE), (.0185, -.088, CORNER), (.0185, .088, CORNER), (.0235, .092, EDGE),
                       (.0235, .132, EDGE), (.021, .135, EDGE), (0, .135, NONE)], 16, Vector((0, tap, .95)), X, seam=-Y,
                places={2: (FITTINGS, KNOBS[1]), 6: (FITTINGS, KNOBS[0])}, repeat=REPEAT)  # hot is on the left of who looks at it
    for side in (-1, 1):
        r = widest - .0005
        shape.lathe(slot, [(0, 0, NONE), (r, 0, CORNER), (r, .006, EDGE), (max(.013, r - .005), .011, EDGE), (.0125, .013, CORNER), (.0125, .06, NONE), (0, .06, NONE)], 16,
                    Vector((side * TAP_FEET, back, .95)), Y, flat=True, seam=-Y - Z)
    # The rail, with two feet on the wall.
    shape.lathe(slot, [(0, 1.06, NONE), (.0085, 1.06, EDGE), (.0095, 1.063, EDGE), (.0095, feet[1] + .027, EDGE), (.0085, feet[1] + .03, EDGE), (0, feet[1] + .03, NONE)], 12, Y * rail, seam=-Y)
    r = min(.019, widest - .0005)
    for z in feet:
        shape.lathe(slot, [(0, 0, NONE), (r, 0, CORNER), (r, .005, EDGE), (r - .003, .008, EDGE), (.0105, .01, CORNER), (.0105, .066, EDGE), (.0085, .068, EDGE), (0, .068, NONE)], 12,
                    Vector((0, back, z)), Y, flat=True, seam=-Y - Z)
    # The holder: a sleeve on the rail, a ring around the handle, and a short neck between them, whose ends are inside both.
    lean = Vector((0, .14, 1)).normalized()
    grip = Vector((0, rail + .038, holder))
    shape.lathe(slot, [(0, -.024, NONE), (.015, -.024, EDGE), (.0165, -.022, EDGE), (.0165, .022, EDGE), (.015, .024, EDGE), (0, .024, NONE)], 14, Vector((0, rail, holder)), seam=-Y)
    shape.lathe(slot, [(0, -.017, NONE), (.014, -.017, EDGE), (.0165, -.014, EDGE), (.0175, .016, EDGE), (.016, .018, EDGE), (0, .018, NONE)], 14, grip, lean, seam=-Y)
    shape.lathe(slot, [(0, .01, NONE), (.011, .01, CORNER), (.011, .028, CORNER), (0, .028, NONE)], 12, Vector((0, rail, holder)), Y, seam=-Z)
    # The hand shower: a handle that bends forward, and a round head that looks down and forward.
    foot, neck = grip - lean * .075, grip + lean * .13
    face = Vector((0, -.5, .866)).normalized()
    head = Vector((0, neck.y + .062, neck.z + .035))
    shape.tube(slot, [foot, *bend([neck, neck + lean * .03, head - Y * .045 + Z * .004, head - Y * .012 + Z * .004], 4)], .0105, 10, seam=-Y)
    shape.lathe(slot, [(0, -.014, NONE), (.039, -.014, EDGE), (.041, -.0115, CORNER), (.047, -.0115, EDGE), (.052, -.006, EDGE), (.05, .002, NONE), (.034, .011, NONE), (.016, .016, NONE),
                       (0, .016, NONE)], 20, head, face, flat=True, cut=5,  # behind its widest place, seen from the front
                places={0: (FITTINGS, FACE)}, repeat=REPEAT)
    # The hose hangs in a plane, from below the tap to the foot of the handle.
    shape.lathe(slot, [(0, -.034, NONE), (.0095, -.034, EDGE), (.0095, -.01, NONE), (0, -.01, NONE)], 10, Vector((0, tap, .95)), seam=-Y)
    start = Vector((0, tap, .92))
    lies = lambda x, z: Vector((x, start.y + (foot.y - start.y) * (z - start.z) / (foot.z - start.z), z))
    way = bend([start, lies(0, .66), lies(.165, .6), lies(.17, .86), lies(.175, 1.12), lies(-.012, 1.2), foot + lean * .004], 40)
    shape.tube(FITTINGS, evenly(way, round(25 * shape.fineness)), HOSE_RADIUS, 7, seam=-Y, start=HOSE)


def screen(shape, low, high, walls, has_shower=True, opaque=frozenset()):
    """Glass around a tray. In front are rails, a fixed pane at +X, and at -X the place of the sliding door, a model of its own (door).
    walls = the sides where a wall stands: back, left (-X), right (+X).
    Such a side stays open, with a low seal along the wall; every other side is a fixed pane. So it can stand anywhere, also in the middle of a room. has_shower = whether the shower hangs on it.
    opaque = the sides, of those with a pane, where it isn't clear."""
    left, back, right, top = low.x, low.y, high.x, high.z
    front, foot, head = high.y - FRONT, FOOT, HEAD  # only the handle of the door reaches further forward
    up, down, inset, thin = foot - GLASS_INSET, top - head + GLASS_INSET, GLASS_INSET, .0005

    def chrome(a, b, axis):
        """A profile whose seam is toward a wall, or else toward the inside. That of a rail is below or, above the eyes, on top."""
        x, y, z = (Vector(a) + Vector(b)) / 2
        is_left, is_back = x < (left + right) / 2, y < (back + front) / 2
        inward = X * (1 if is_left else -1) * (-1 if ('left' if is_left else 'right') in walls else 1) + Y * (1 if is_back and 'back' not in walls else -1)
        shape.beam('frame', a, b, axis, inward if axis == 2 else Z * (-2 if z < top / 2 else 2) + inward)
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
        shape.glass((behind - inset, up), (y + inset, down), 0, (x0 + x1) / 2, PANEL if side in opaque else GLASS)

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
        shape.glass((x0 - inset, up), (x1 + inset, down), 1, back + POST / 2, PANEL if 'back' in opaque else GLASS)

    # The front: rails and a fixed pane at +X. The door slides in front of it.
    x0, x1 = begin['left'], begin['right']
    for z0, z1 in ((0, foot), (top - head, top - .001)):
        chrome((x0 - .002, y + thin, z0), (x1 + .002, front - thin, z1), 0)
    middle, inner = (left + right) / 2 - .01, front - .0255
    shape.glass((middle - .008, up), (x1 + inset, down), 1, inner)
    chrome((middle - .02, inner - .005, foot - .002), (middle - .004, inner + .005, top - head + .002), 2)  # at the free edge of the pane

    if not has_shower:
        return
    if 'back' in walls:
        shower_set(shape, 'frame', back)
    else:  # on bars that hold on to the upper rail
        ladder(shape, 'frame', back + POST - .002, back + POST + .02, top - .012)
        shower_set(shape, 'frame', back + POST + .0195, LADDER / 2)


def door(shape, low, high):
    """The door of an enclosure: a pane that slides along X in its rails, with a thin upright profile at each side. The pivot is in the middle of its
    lower edge. Behind the pane nothing may be deeper than KNOB, or it would hit the fixed pane when the door opens."""
    top, inset, reach = high.z, GLASS_INSET, high.y  # reach = how far the handle stands out from the middle of the pane
    shape.glass((low.x, 0), (high.x - .008, top), 1, 0)
    for x0, x1, inward in ((low.x + .0005, low.x + .0165, X), (high.x - .016, high.x, -X)):
        shape.beam('frame', (x0, -.005, inset - .002), (x1, .005, top - inset + .002), 2, inward - Y)
    # A bar to pull, and a flat knob inside.
    grip, r, z = low.x + .061, .007, 1.01 - FOOT + inset  # 1.01 m above the foot of the enclosure
    shape.lathe('frame', [(0, -.11, NONE), (r - .0015, -.11, EDGE), (r, -.1085, EDGE), (r, .1085, EDGE), (r - .0015, .11, EDGE), (0, .11, NONE)], 12, Vector((grip, reach - r, z)), seam=-Y)
    for up in (-.08, .08):
        shape.lathe('frame', [(0, 0, NONE), (.008, 0, CORNER), (.008, .002, EDGE), (.005, .0035, CORNER), (.005, reach - r - .002, NONE), (0, reach - r - .002, NONE)], 10,
                    Vector((grip, .002, z + up)), Y, flat=True, seam=-Y - Z)
    shape.lathe('frame', [(0, 0, NONE), (.016, 0, CORNER), (.016, KNOB - .0015, EDGE), (.0145, KNOB, EDGE), (0, KNOB, NONE)], 16, Vector((grip, -.002, z)), -Y, flat=True, seam=Y - Z)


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
        shape.lathe('rail', [(0, CLOTH_TOP - .008, NONE), (.0035, CLOTH_TOP - .008, EDGE), (.0035, RAIL_TOP - RAIL + .003, EDGE), (0, RAIL_TOP - RAIL + .003, NONE)], 6, place, seam=-outward)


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
        shape.tube('rail', path, RAIL, 10, is_loop=not walls, seam=Z)
        for at, inward in ((path[0], path[1] - path[0]), (path[-1], path[-2] - path[-1])) if walls else ():
            r = min(high.z - RAIL_TOP, edge - RAIL_AT) - .0005
            shape.lathe('rail', [(0, 0, NONE), (r, 0, CORNER), (r, .005, EDGE), (r - .002, .007, EDGE), (RAIL - .001, .0075, CORNER), (0, .0075, NONE)], 12, at, inward.normalized(), flat=True, seam=-inward.normalized())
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
            shape.tube('rail', [corner(.371, .004), *bend([corner(.371, 1.84), corner(.371, 1.868), corner(.369, RAIL_TOP), corner(on_rail, RAIL_TOP)], 4)], .0075, 8, seam=corner(-1, 0))
            shape.lathe('rail', [(0, 0, NONE), (.0125, 0, CORNER), (.0125, .004, EDGE), (.0105, .006, EDGE), (0, .006, NONE)], 12, corner(.371, 0), flat=True, seam=-Z)


def shelf(shape, side):
    """A shelf for bottles in a back corner of a cabin, held by the post there, with a low edge around it. Only its corner toward the middle of the cabin is round.
    side = 1 at +X, -1 at -X."""
    size = Vector(((SHELF_HIGH[0] - SHELF_LOW[0]) / 2, (SHELF_HIGH[1] - SHELF_LOW[1]) / 2))

    def ring(inset, z, mark=NONE):
        points = []
        for corner, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
            radius, parts = (SHELF_ROUND - inset, 4) if (sx, sy) == (-side, 1) else (.007 - inset, 1)
            for i in range(parts + 1):
                t = math.radians(90 * (corner + i / parts))
                points.append(Vector((sx * (size.x - inset - radius) + radius * math.cos(t), sy * (size.y - inset - radius) + radius * math.sin(t), z)))
        return points, mark
    before = shape.shift
    shape.shift = Vector((side * (SHELF_LOW[0] + SHELF_HIGH[0]) / 2, (SHELF_LOW[1] + SHELF_HIGH[1]) / 2, SHELF_TOP))
    shape.basin('body', [ring(.003, -.014, EDGE), ring(0, -.011, EDGE), ring(0, .0025, EDGE), ring(.002, .004, EDGE), ring(.005, 0, CORNER)])
    shape.shift = before


def cabin(shape, low, high, walls):
    """A tray, panes all around with the place of a door in front, a column at the back that carries the shower and a second shower head, and a shelf in each corner
    beside it. Open at the top. walls = the sides where a wall stands; the panes there are opaque, as clear ones would show the wall right behind them."""
    rim = .15
    tray(shape, high.x, rim, 3)
    shape.shift = Z * rim
    back, top = low.y + .01, high.z - rim
    screen(shape, Vector((low.x + .01, back, 0)), Vector((high.x - .01, high.y, top)), set(), False, walls)
    front = back + POST + .03
    shape.fineness = .7
    shape.beam('body', (-.095, back + POST - .002, -.001), (.095, front, top - .001), 2, -Y)
    shower_set(shape, 'frame', front, holder=1.36, feet=(1.09, 1.56))
    # The second shower head, flat and round, on a pipe that comes out of the column and bends down.
    pipe, face, y = top - .07, top - .15, -.27
    shape.lathe('frame', [(0, 0, NONE), (.025, 0, CORNER), (.025, .005, EDGE), (.022, .008, EDGE), (.009, .01, CORNER), (0, .01, NONE)], 16, Vector((0, front, pipe)), Y, flat=True, seam=-Y)
    shape.tube('frame', [Vector((0, front + .002, pipe)), *bend([Vector((0, y - .045, pipe)), Vector((0, y - .02, pipe)), Vector((0, y, pipe - .02)), Vector((0, y, pipe - .045))], 5)], .009, 14, seam=-Z)
    shape.lathe('frame', [(0, face, NONE), (.082, face, EDGE), (.09, face + .006, EDGE), (.09, face + .01, EDGE), (.083, face + .015, NONE), (.02, face + .021, CORNER), (.013, face + .026, EDGE),
                          (.013, face + .04, EDGE), (0, face + .04, NONE)], 24, Vector((0, y, 0)), flat=True, cut=3,  # above its edge
                places={0: (FITTINGS, FACE)}, repeat=REPEAT)
    for side in (-1, 1):
        shelf(shape, side)
    shape.shift = Vector()


def shape_of(model_id, shape, low, high, needed):
    """Makes the shape of a model. needed = its needsWalls, such as 'YMinus, XMinus'; empty for a version without walls."""
    name, walls = model_id.split('/')[-1], {WALLS[side.strip()] for side in needed.split(',') if side.strip()}
    if name == 'shower_tray':
        tray(shape, high.x, high.z)
    elif name.startswith('shower_door'):
        door(shape, low, high)
    elif name.startswith('shower_screen'):
        screen(shape, low, high, walls)
    elif name.startswith('shower_curtain'):
        curtain(shape, low, high, walls)
    elif name.startswith('shower_cabin'):
        cabin(shape, low, high, walls)
    else:
        raise ValueError(f'there is no shape for {model_id}')


def build(theme, model_id):
    """Makes one model."""
    catalog, key, asset = load(theme, model_id)
    shape = Fixture()
    shape_of(model_id, shape, Vector(asset['box']['min']), Vector(asset['box']['max']), asset.get('needsWalls', ''))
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
