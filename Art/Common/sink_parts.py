"""Makes the models of sinks and bidets, with their taps, and the doors of the cabinet below a sink. Each has a shape of its own, chosen by its model.

It replaces the mesh in the .blend, which "new" has made, and shows the shared materials there. Don't run it for a .blend that was changed by hand.
Nothing here is random.

Usage, from the root of the editor repository, with the theme and the ids of the models:
  blender --background --factory-startup --python-exit-code 1 --python Art/Common/sink_parts.py -- Home props/home/sink props/home/bidet
Then export each: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/home/sink --catalog Home

Ceramic is made with bowl of toilet_parts.py: one image lies on the whole basin and runs on over the rim down to its lower edge, or to the lower part of the
bulge where that edge is seen, and another one goes around what is below and meets itself. On bidets the first one covers everything. Bidets have the foot, the rim and the tiled box of the toilets, so that both match.
Images of taps begin and end at the back or below. Their marks and the covers over drains are on the images of shared materials (fittings.py).
The doors of the cabinet are models of their own, as the game moves them, with their pivot at the hinge, in front. Open by 85 degrees, door and knob stay within
the width of the cabinet, so a wall beside it is not in the way.

Vertex colors: red at edges and green in corners, as in window_parts.py.
"""
import math, os, sys
from functools import partial

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bath_parts import FITTINGS, bend
from door_parts import NONE
from fittings import CAPS, DRAIN_SMALL, DRAIN_SMALL_RADIUS, KNOBS, REPEAT
from toilet_parts import BOX, FINE, HUNG, LONGEST, RIM, STANDING, Toilet, egg
from window_parts import CORNER, EDGE, MARK_REACH, Vector, X, Y, Z, load, store

# Meters.
TOP = .85  # height of the rim of a sink
BOARD = .016  # thickness of the boards of a cabinet
FACE = .185  # Y of the front of a cabinet; its doors lie before it
EVEN = .86  # size of the image on a basin: see bowl in toilet_parts.py
BEVEL = .0015  # of boards


def slab(half, back, front, corners, z, mark=NONE, parts=(6, 7), stops=(), at=()):
    """A ring: a rectangle whose corners at the back and in front have radii of their own. parts = flat parts of each of these corners. stops = further points
    on each side, as shares of the way from the front to the back; at = the same, as their Y. z = the height, or
    gives it for a place."""
    (a, b), points = corners, []
    height = z if callable(z) else lambda y: z

    def arc(x, y, r, first, count):
        for i in range(count + 1):
            t = math.radians(first + 90 * i / count)
            points.append(Vector((x + r * math.cos(t), y + r * math.sin(t), 0)))
    side = [*at, *(front - b + (back + a - front + b) * s for s in stops)]
    arc(half - b, front - b, b, 0, parts[1])
    arc(b - half, front - b, b, 90, parts[1])
    points.extend(Vector((-half, y, 0)) for y in side)
    arc(a - half, back + a, a, 180, parts[0])
    arc(half - a, back + a, a, 270, parts[0])
    points.extend(Vector((half, y, 0)) for y in side[::-1])
    return [p + Z * height(p.y) for p in points], mark


class Sink(Toilet):
    """A mesh with slots, which can also have boards."""

    def board(self, slot, low, high, axis, seam, lay=None):
        """A board with closed ends and slightly broken edges. low, high = opposite corners of its box; axis = along which its grain runs. seam = the side, as
        a direction, near which the image begins and ends. Its faces are cut near the edges, so that wear begins only there.
        lay = gives the place on the image for a point and the side of the board it is on, as the normal of that side, so that the image can go on from board
        to board. It may use only coordinates that change along that side, as it is also asked for places on the bevel next to it. Without it, each board has an
        image of its own."""
        self.slot = slot
        low, high = Vector(low), Vector(high)
        one, two = [i for i in range(3) if i != axis]
        along = Vector([float(i == axis) for i in range(3)])
        (a0, a1), (b0, b1), c = (low[one], high[one]), (low[two], high[two]), BEVEL
        sides = [((a0 + c, b0), (a1 - c, b0)), ((a1, b0 + c), (a1, b1 - c)), ((a1 - c, b1), (a0 + c, b1)), ((a0, b1 - c), (a0, b0 + c))]
        outline, flats = [], []
        for number, (p, q) in enumerate(sides):
            first = len(outline)
            outline.append((p, 1))
            length = math.dist(p, q)
            if length > 3 * MARK_REACH:
                outline += [(tuple(a + (b - a) * s / length for a, b in zip(p, q)), 0) for s in (MARK_REACH, length - MARK_REACH)]
            outline.append((q, 1))
            outward = [0., 0., 0.]
            outward[(two, one)[number % 2]] = (-1., 1., 1., -1.)[number]
            flats += [Vector(outward)] * (len(outline) - first)

        def at(place, end):
            p = [0, 0, 0]
            p[one], p[two], p[axis] = *place, end
            return Vector(p)

        middle = (low + high) / 2
        first = max((n for n, (_, mark) in enumerate(outline) if mark), key=lambda n: (at(outline[n][0], middle[axis]) - middle).dot(seam))
        outline, flats = outline[first:] + outline[:first + 1], flats[first:] + flats[:first + 1]
        ends = [low[axis], low[axis] + MARK_REACH, high[axis] - MARK_REACH, high[axis]]
        rows = [[at(p, end) for end in ends] for p, _ in outline]
        marks = [[EDGE, EDGE if mark else NONE, EDGE if mark else NONE, EDGE] for _, mark in outline]
        normals = [(q[0] - p[0]).cross(along).normalized() * (-1 if axis == 1 else 1) for p, q in zip(rows, rows[1:])]
        begin = len(self.uvs)
        self.strip(rows, normals, along, (low[0] * 1.3 + low[1] * 2.1 + low[2] * .7, low[0] * .6 + low[1] * 1.7), marks)
        if lay:
            def place(i, row, end):
                """Each corner belongs to the flat side on which its row lies. Where the image ends at an edge, it goes on over the bevel from the side before."""
                here, before = (Vector((*lay(rows[row][end], flats[n]), 0)) for n in (row, i))
                return tuple((here if (here - before).length < 4 * BEVEL else before)[:2])
            # The strip has made the faces row by row.
            corners = [(i, j) for i in range(len(normals)) for k in range(len(ends) - 1) for j in self.corners_of(rows, i, k, normals[i])]
            assert len(corners) == len(self.uvs) - begin
            self.uvs[begin:] = [place(i, *corner) for i, corner in corners]
        for end, outward in ((low[axis], -along), (high[axis], along)):
            self.add([at(p, end) for p, _ in outline[:-1]], outward, X if axis else Y, (0, 0), marks=[EDGE] * (len(outline) - 1))

    @staticmethod
    def corners_of(rows, i, k, normal):
        """The corners of face k between rows i and i + 1, as (row, place in it), in the order in which add stores them."""
        corners = [(i, k), (i, k + 1), (i + 1, k + 1), (i + 1, k)]
        points = [rows[row][place] for row, place in corners]
        turn = sum((a.cross(b) for a, b in zip(points, points[1:] + points[:1])), Vector())
        return corners[::-1] if turn.dot(normal) < 0 else corners


def drain(shape, x, y, z):
    """The cover over a drain in the lowest place of a basin."""
    r = DRAIN_SMALL_RADIUS
    shape.lathe('drain', [(0, z - .003, NONE), (r, z - .003, CORNER), (r, z + .0012, EDGE), (r - .0015, z + .0027, EDGE), (r - .006, z + .0034, NONE), (0, z + .0034, NONE)], 20, Vector((x, y, 0)), flat=True, seam=-Z,
                start=DRAIN_SMALL)


def overflow(shape, rings, height):
    """A small hole with a chromed ring in the back of a basin. rings = of the basin, from its rim inward; height = of the hole."""
    backs = [max((p for p in points if p.y < 0 or p.z < height), key=lambda p: (-round(p.y, 5), -abs(p.x))) for points, _ in rings]
    above, below = next((a, b) for a, b in zip(backs, backs[1:]) if a.z >= height > b.z)
    place = above.lerp(below, (above.z - height) / (above.z - below.z))
    up = Vector((0, above.y - below.y, above.z - below.z)).normalized()
    shape.lathe('tap', [(0, -.004, NONE), (.0115, -.004, NONE), (.0115, .0008, EDGE), (.0098, .002, EDGE), (.008, .0018, EDGE), (.008, .0003, CORNER), (0, .0003, NONE)], 16,
                Vector((0, place.y, place.z)), Vector((0, up.z, -up.y)), flat=True, seam=-Vector((0, up.z, -up.y)), places={5: ('hole', (0, 0))})


def outlet(shape, path, radius):
    """A spout along a path, and at its end a slightly thicker ring with the dark opening."""
    shape.tube('tap', path, radius, 12, seam=-Y if abs((path[1] - path[0]).normalized().z) > .5 else -Z)
    way, r = (path[-1] - path[-2]).normalized(), radius + .0012
    shape.lathe('tap', [(0, -.009, NONE), (r, -.009, EDGE), (r, .003, EDGE), (r - .0025, .003, EDGE), (r - .0025, .001, CORNER), (0, .001, NONE)], 12, path[-1], way, seam=-Y, places={4: ('hole', (0, 0))})


def foot(shape, at, radius):
    """The flat ring on which a tap stands."""
    shape.lathe('tap', [(0, -.002, NONE), (radius, -.002, CORNER), (radius, .003, EDGE), (radius - .003, .006, EDGE), (0, .006, NONE)], 20, at, flat=True, seam=-Z)


def mixer(shape, at, reach, up=1.):
    """A tap with one spout and a knob at each side: hot on the left of who looks at it. at = where it stands; reach = how far its spout goes to the front;
    up = how high it is, compared to that of a sink."""
    bar = at + Z * .041
    foot(shape, at, .026)
    shape.lathe('tap', [(0, .004, NONE), (.0165, .004, CORNER), (.0165, .068 * up, EDGE), (.0145, .0715 * up, EDGE), (0, .0715 * up, NONE)], 16, at, seam=-Y)
    shape.lathe('tap', [(0, -.075, NONE), (.021, -.075, EDGE), (.0235, -.072, EDGE), (.0235, -.032, EDGE), (.0195, -.029, CORNER), (.0125, -.028, CORNER), (.0125, 0, NONE), (.0125, .028, CORNER), (.0195, .029, CORNER),
                        (.0235, .032, EDGE), (.0235, .072, EDGE), (.021, .075, EDGE), (0, .075, NONE)], 16, bar, X, seam=-Y, places={2: (FITTINGS, KNOBS[1]), 9: (FITTINGS, KNOBS[0])}, repeat=REPEAT, cut=6)  # its image breaks inside the body
    place = lambda y, z: at + Y * y + Z * z * up
    outlet(shape, [place(0, .064), *bend([place(0, .08), place(0, .112), place(reach * .45, .118), place(reach * .8, .104), place(reach * .95, .098), place(reach, .09), place(reach, .068)], 5)], .0095)


def lever_tap(shape, at, reach, up=1.):
    """A tap with a straight spout and one lever on top. at, reach, up as for mixer."""
    foot(shape, at, .027)
    z = lambda height: height * up
    shape.lathe('tap', [(0, .004, NONE), (.022, .004, CORNER), (.022, z(.073), EDGE), (.0205, z(.0745), CORNER), (.0205, z(.0765), CORNER), (.0225, z(.078), EDGE), (.0225, z(.094), EDGE), (.018, z(.1), EDGE), (0, z(.1), NONE)],
                20, at, seam=-Y)
    place = lambda y, height: at + Y * y + Z * z(height)
    outlet(shape, [place(.012, .048), *bend([place(reach * .7, .062), place(reach * .9, .066), place(reach, .064), place(reach + .002, .045)], 4)], .0115)
    shape.sheet('tap', [place(-.012, .0965), place(.012, .1015), place(.045, .111), place(.082, .1165)], .0095, .0065)


def pillar(shape, at, reach, number, has_cross):
    """A tap for one kind of water, with its handle on top: a cross, or a round one. number = 0 for hot, 1 for cold."""
    foot(shape, at, .019)
    shape.lathe('tap', [(0, .004, NONE), (.0135, .004, CORNER), (.0125, .05, CORNER), (.016, .054, EDGE), (.016, .061, EDGE), (.008, .066, CORNER), (.007, .08, NONE), (0, .08, NONE)], 14, at, seam=-Y)
    place = lambda y, z: at + Y * y + Z * z
    outlet(shape, [place(.006, .03), *bend([place(reach * .45, .037), place(reach * .8, .042), place(reach, .04), place(reach, .016)], 4 if has_cross else 5)], .0085)
    if has_cross:
        for way in (X, Y):
            arm(shape, at + Z * .079, way)
        shape.lathe('tap', [(0, .07, NONE), (.0092, .07, EDGE), (.0112, .073, NONE), (.0112, .088, EDGE), (.0098, .0905, EDGE), (0, .0905, NONE)], 16, at, flat=True, seam=-Y - Z, places={4: (FITTINGS, CAPS[number])}, repeat=REPEAT)
    else:
        shape.lathe('tap', [(0, .072, NONE), (.013, .072, CORNER), (.0195, .0755, EDGE), (.021, .08, NONE), (.021, .092, EDGE), (.019, .0965, EDGE), (.0108, .0985, EDGE), (0, .0985, NONE)], 20, at, flat=True, seam=-Y - Z, places={6: (FITTINGS, CAPS[number])}, repeat=REPEAT)


def arm(shape, middle, way):
    """Two arms of a cross handle, in one piece, thicker at their ends."""
    half = [(.0042, .017, NONE), (.0056, .022, NONE), (.0066, .0265, NONE), (.005, .03, EDGE)]
    shape.lathe('tap', [(0, -.03, NONE), *((r, -z, mark) for r, z, mark in half[::-1]), *half, (0, .03, NONE)], 8, middle, way, seam=-Z)


def pedestal(shape, rings):
    """A hollow-looking, closed foot of ceramic below a sink; its top is inside the sink."""
    shape.bowl('body', rings, len(rings) - 1)


def sink(shape, low, high):
    """A sink with a round front, on a pedestal."""
    def hollow(k, z, mark=NONE):
        """A ring of the basin, k times as large as at the rim."""
        y = .04
        return slab(.2 * k, y - .14 * k, y + .145 * k, (.135 * k, .142 * k), z, mark)
    ring = lambda d, z, mark=NONE: slab(.3 - d, -.225 + d * .5, .225 - d, (.02, max(.12 - d * .3, .04)), z, mark)
    outside = [slab(.07, -.13, .06, (.03, .063), .655, CORNER), slab(.125, -.18, .1, (.03, .09), .67), slab(.19, -.208, .145, (.025, .1), .7), ring(.05, .735), ring(.018, .768), ring(.004, .792), ring(0, .812),
               ring(0, TOP - .009), ring(.0015, TOP - .003, EDGE), ring(.006, TOP, EDGE), ring(.014, TOP)]
    inside = [hollow(1.04, TOP), hollow(1, TOP - .0008, EDGE), hollow(.975, TOP - .005, EDGE), hollow(.945, TOP - .018), hollow(.89, TOP - .05), hollow(.77, TOP - .087), hollow(.55, TOP - .113), hollow(.3, TOP - .124), hollow(.15, TOP - .1265)]
    outside += shape.between(outside[-1], inside[0], 1)
    shape.bowl('body', outside + inside, 3, even=EVEN, fits=True, longest=LONGEST)  # the images meet low on the bulge, not at the rim, where it would be in plain view
    foot_ring = lambda half, back, front, z, mark=NONE: slab(half, back, front, (.025, half * .9), z, mark)
    pedestal(shape, [foot_ring(.108, -.19, .055, 0, CORNER), foot_ring(.11, -.192, .057, .004, EDGE), foot_ring(.11, -.192, .057, .03), foot_ring(.098, -.184, .042, .07), foot_ring(.084, -.176, .025, .2),
                     foot_ring(.078, -.172, .018, .38), foot_ring(.082, -.174, .024, .53), foot_ring(.095, -.18, .045, .64), foot_ring(.1, -.18, .06, .7)])
    drain(shape, 0, .04, TOP - .1265)
    overflow(shape, inside, TOP - .035)
    mixer(shape, Vector((0, -.163, TOP)), .15, .995)


def around_cabinet(half, back):
    """How one image runs around the sides and the back of a cabinet, seen from above: from the back along the inside of the side at -X to the front, over its
    front edge, outside along the side, the back and the other side, and inside back to where it began. half = half its width outside; back = Y of its back.
    Gives functions for the place along the image: for the sides, by point and normal; for the back, by point and normal; for what goes on from the inside
    of the back, by X; and for what goes on from the inside of the side at +X, by Y. All this is a little less than 3 m, and is made as long as that: then
    images of 1 m and of 1.5 m, for wear and for corruption, meet themselves."""
    inner, behind = half - BOARD, back + BOARD
    lengths = [FACE - behind, BOARD, FACE - back, 2 * half, FACE - back, BOARD, FACE - behind, 2 * inner]
    at = [sum(lengths[:n]) for n in range(len(lengths) + 1)]
    size = 3 / at[-1]
    assert .9 < size < 1.1, 'the image would be too narrow or too wide'

    def side(p, normal):
        if normal.y:
            return size * (at[3] + p.x + half if normal.y < 0 else at[1] - inner - p.x if p.x < 0 else at[5] + half - p.x)
        if p.x < 0:
            return size * (p.y - behind if normal.x > 0 else at[2] + FACE - p.y)
        return size * (at[4] + p.y - back if normal.x > 0 else at[6] + FACE - p.y)

    def from_back(x):
        return size * (at[7] + inner - x)

    def from_side(y):
        return size * (at[6] + FACE - y)

    def rear(p, normal):
        return from_back(p.x) if normal.y > 0 else size * (at[3] + half + (normal.x * (inner + p.y - back) if normal.x else p.x))
    return side, rear, from_back, from_side


def cabinet_sink(shape, low, high, has_wall=False):
    """A flat top with a rectangular basin on a cabinet. Everything that the open doors show is there: boards, the underside of the basin, and its drain.
    has_wall = a wall is behind it: then the cabinet is open there, and the drain goes into the wall instead of the floor."""
    flat = (3, 3)
    hollow = lambda d, z, mark=NONE: slab(.2 - d, -.11 + d, .17 - d, (max(.06 - d * .5, .02),) * 2, z, mark, flat)
    ring = lambda d, z, mark=NONE: slab(.3 - d, -.225 + d, .225 - d, (max(.012 - d * .5, .004),) * 2, z, mark, flat)
    small = lambda r, z, mark=NONE: slab(r, .03 - r, .03 + r, (r * .7,) * 2, z, mark, flat)  # not round, or corners added to its straight sides would meet
    under = TOP - .03
    outside = [small(.045, .712, CORNER), hollow(.04, .723), hollow(.012, .735), hollow(-.01, .76), hollow(-.014, .8), hollow(-.014, under, CORNER), ring(.004, under, EDGE), ring(0, under + .003, EDGE),
               ring(0, TOP - .004), ring(.0012, TOP - .0012, EDGE), ring(.004, TOP, EDGE), ring(.012, TOP)]
    inside = [hollow(-.008, TOP), hollow(0, TOP - .001, EDGE), hollow(.004, TOP - .005, EDGE), hollow(.007, TOP - .016), hollow(.014, TOP - .075), hollow(.022, TOP - .091), hollow(.036, TOP - .1), hollow(.065, TOP - .105), small(.03, TOP - .11)]
    outside += shape.between(outside[-1], inside[0], 1)
    shape.bowl('body', outside + inside, 6, even=.9, longest=2 * LONGEST, from_below=True)
    drain(shape, 0, .03, TOP - .11)
    overflow(shape, inside, TOP - .035)
    lever_tap(shape, Vector((0, -.165, TOP)), .13)

    # The boards: sides and back down to the floor, a bottom, and a narrow one below the doors that stands back. One image runs around sides and back, outside
    # and inside, and goes on over the bottom: from the back, or without one from the side at +X.
    half, back, top, bottom = .297, low.y + (0 if has_wall else .005), under - .0004, .096
    around, rear, from_back, from_side = around_cabinet(half, back)
    for side in (-1, 1):
        a, b = sorted((side * half, side * (half - BOARD)))
        shape.board('cabinet', (a, back, 0), (b, FACE, top), 2, X * -side - Y * .5, lambda p, normal: (around(p, normal), p.z))
    inner = half - BOARD + .0005

    def across(run, low, high):
        """Lays the image on a board from side to side: upright on its front, and on from there over its lower and upper edges. run = place along it, by X."""
        up = lambda p, normal: p.z if normal.y > 0 else low.z - high.y + p.y if normal.z < 0 else high.z + high.y - p.y if normal.z > 0 else 2 * high.z + high.y - low.y - p.z
        return lambda p, normal: (run(p.x), up(p, normal))

    def bottom_from_back(p, normal):
        """Down the back, over the bottom to the front, and over its edge."""
        behind, edge = back + BOARD, FACE - .0005
        down = p.y - behind if normal.z > 0 else edge - behind + bottom - p.z if normal.y > 0 else edge - behind + BOARD + edge - p.y if normal.z < 0 else p.z - bottom
        return from_back(p.x), bottom - down

    def bottom_from_side(p, normal):
        """Down the side at +X and over the bottom to the other side; also over the front edge."""
        edge = FACE - .0005
        run = from_side(p.y) if normal.z > 0 else from_side(edge) - bottom + p.z if normal.y > 0 else from_side(edge) - BOARD - edge + p.y if normal.z < 0 else from_side(back) + bottom - p.z
        return run, bottom - half + BOARD + p.x
    if has_wall:  # only the narrow board by which it is fixed to the wall
        ends = Vector((-inner, back, top - .08)), Vector((inner, back + BOARD, top - .0005))
        shape.board('cabinet', *ends, 0, Z - Y, across(from_back, *ends))
    else:
        shape.board('cabinet', (-inner, back + .0005, 0), (inner, back + BOARD, top - .0005), 2, X - Y * .1, lambda p, normal: (rear(p, normal), p.z))
    shape.board('cabinet', (-inner, back if has_wall else back + BOARD - .0005, bottom - BOARD), (inner, FACE - .0005, bottom), 0, -Z - Y,
                bottom_from_side if has_wall else bottom_from_back)
    ends = Vector((-inner, FACE - .055, 0)), Vector((inner, FACE - .055 + BOARD, bottom - BOARD + .0005))
    shape.board('cabinet', *ends, 0, -Y - Z, across(lambda x: from_side(ends[1].y) + half - BOARD - x, *ends))

    # The drain: a pipe into a bottle trap, and from that one back into the wall, or back and down through the bottom.
    y, z = .03, .4
    shape.lathe('pipe', [(0, .662, NONE), (.021, .662, EDGE), (.024, .665, EDGE), (.024, .69, EDGE), (.034, .7, EDGE), (.034, .714, NONE), (0, .714, NONE)], 16, Y * y, seam=-Y)
    shape.tube('pipe', [Vector((0, y, .67)), Vector((0, y, z + .11))], .016, 14, seam=-Y)
    shape.lathe('pipe', [(0, z, NONE), (.026, z, EDGE), (.031, z + .005, EDGE), (.031, z + .028, EDGE), (.0285, z + .03, CORNER), (.0285, z + .098, NONE), (.031, z + .1, CORNER), (.031, z + .118, EDGE), (.026, z + .122, EDGE),
                         (0, z + .122, NONE)], 20, Y * y, seam=-Y)
    shape.lathe('pipe', [(0, .02, NONE), (.0215, .02, CORNER), (.0215, .05, EDGE), (.019, .053, EDGE), (0, .053, NONE)], 16, Vector((0, y, z + .078)), -Y, seam=-Z)
    corner = lambda a, b: Vector((0, a, b))
    if has_wall:
        shape.tube('pipe', [corner(y - .02, z + .078), corner(back + .002, z + .078)], .016, 14, seam=-Z)
        shape.lathe('pipe', [(0, 0, NONE), (.036, 0, CORNER), (.036, .003, EDGE), (.031, .0075, EDGE), (.0165, .0095, CORNER), (0, .0095, NONE)], 20, corner(back, z + .078), Y, flat=True, seam=-Y)
        return
    shape.tube('pipe', [corner(y - .02, z + .078), *bend([corner(y - .095, z + .078), corner(y - .12, z + .078), corner(y - .135, z + .063), corner(y - .135, z + .038)], 5), corner(y - .135, bottom - .004)], .016, 14, seam=Z)  # behind the trap, and at the back where it goes down
    shape.lathe('pipe', [(0, bottom - .002, NONE), (.027, bottom - .002, CORNER), (.027, bottom + .003, EDGE), (.022, bottom + .007, EDGE), (0, bottom + .007, NONE)], 18, Y * (y - .135), flat=True, seam=-Z)


def cabinet_door(shape, low, high):
    """A door of a cabinet, from its hinges at X = 0 to the side where its box is, with a round knob."""
    side = 1 if high.x > 0 else -1
    shape.board('body', (low.x, low.y, 0), (high.x, 0, high.z), 2, -X * side - Y * .1)
    at = Vector((side * (max(high.x, -low.x) - .03), 0, high.z - .05))
    shape.lathe('knob', [(0, -.001, NONE), (.0068, -.001, CORNER), (.0068, .002, CORNER), (.0052, .004, CORNER), (.0052, .009, CORNER), (.0105, .0125, EDGE), (.0125, .0165, EDGE), (.0105, high.y - .0012, EDGE), (.006, high.y, NONE),
                         (0, high.y, NONE)], 16, at, Y, flat=True, seam=-Y - Z)


def iron_sink(shape, low, high, has_wall=False):
    """A heavy sink with a raised edge at the back, on a frame of cast iron with turned legs, and its drain pipe.
    has_wall = a wall is behind it: then the drain goes into the wall instead of the floor."""
    raised, begin, reach = high.z - TOP, -.17, .04  # begin, reach = Y where the raised edge begins to fall toward the front, and how far it does
    # Three more points on each side, where it falls: at the same Y on all rings of the rim, or the image on them would fold over itself.

    def edge(share, less=0.):
        """The height of a ring that follows a share of the raised edge."""
        def height(y):
            t = min(1, max(0, (y - begin) / reach))
            return TOP - less + raised * share * (1 - t * t * (3 - 2 * t))
        return height
    parts = (5, 5)
    ring = lambda d, z, mark=NONE: slab(.3 - d, -.225 + d, .225 - d, (max(.03 - d * .5, .012), max(.05 - d * .5, .02)), z, mark, parts, at=(-.138, -.15, -.162))
    hollow = lambda k, z, mark=NONE: slab(.222 * k, .04 - .138 * k, .04 + .138 * k, (.13 * k, .134 * k), z, mark, parts, (.25, .5, .75))
    under = .735
    outside = [hollow(.25, .662, CORNER), hollow(.55, .672), hollow(.78, .698), hollow(.93, under, CORNER), ring(.008, under, CORNER), ring(0, under + .006, EDGE), ring(0, edge(1, .012)),
               ring(.002, edge(1, .0035), EDGE), ring(.007, edge(1), EDGE), ring(.014, edge(1), EDGE), ring(.02, edge(.95, .002), EDGE), ring(.0255, edge(.13), CORNER), ring(.032, edge(.02)), ring(.04, TOP)]
    inside = [hollow(1.02, TOP), hollow(.99, TOP - .003, EDGE), hollow(.95, TOP - .018), hollow(.88, TOP - .055), hollow(.74, TOP - .091), hollow(.52, TOP - .114), hollow(.28, TOP - .1245), hollow(.14, TOP - .1265)]
    outside += shape.between(outside[-1], inside[0], 1)
    outside[6:6] = shape.between(outside[5], outside[6], 3)  # up the outside, which is high at the back
    shape.bowl('body', outside + inside, 4, even=EVEN, longest=.3, from_below=True, spread=.35)
    drain(shape, 0, .04, TOP - .1265)
    overflow(shape, inside, TOP - .035)
    shape.fineness = .7  # round parts have few sides, as there are so many
    for number, x in enumerate((.115, -.115)):  # hot is on the left of who looks at it
        pillar(shape, Vector((x, -.145, TOP)), .088, number, True)

    # The frame: four legs, bars around the bowl below the rim of the sink, and lower ones at the sides and the back.
    wide, back, front, bar = .262, -.187, .18, .011
    for x in (-wide, wide):
        for y in (back, front):
            shape.lathe('iron', [(0, 0, NONE), (.021, 0, CORNER), (.0225, .008, EDGE), (.011, .03, CORNER), (.0145, .46, CORNER), (.02, .475, EDGE), (.0145, .49, CORNER),
                                 (.0145, under - 2 * bar, NONE), (0, under - 2 * bar, NONE)], 12, Vector((x, y, 0)), seam=-Y)
    for y in (back, front):
        shape.beam('iron', (-wide - .016, y - .016, under - 2 * bar - .002), (wide + .016, y + .016, under + .0005), 0, -Z)
    for x in (-wide, wide):
        shape.beam('iron', (x - .011, back + .014, under - 2 * bar), (x + .011, front - .014, under), 1, -Z)
        shape.beam('iron', (x - .006, back, .17), (x + .006, front, .186), 1, -Z)
    shape.beam('iron', (-wide, back - .006, .17), (wide, back + .006, .186), 0, -Z)

    # The drain: a nut below the sink, a pipe bent like an S, and a collar where it goes into the floor. Or after the first bend it goes into the wall.
    y, r, turn = .04, .019, .036
    at = lambda a, b: Vector((0, a, b))
    shape.lathe('iron', [(0, .6, NONE), (.0225, .6, EDGE), (.027, .604, EDGE), (.027, .632, EDGE), (.0225, .637, CORNER), (.0225, .648, CORNER), (.036, .655, EDGE), (.036, .67, NONE), (0, .67, NONE)], 14, Y * y, seam=-Y)
    low_end, high_end, k = .45, .5, turn * 4 / 3
    if has_wall:
        behind, height = y - 2 * turn, .54
        shape.tube('iron', [at(y, .61), *bend([at(y, low_end), at(y, low_end - k), at(behind, low_end - k), at(behind, low_end)], 5),
                            *bend([at(behind, height - turn), at(behind, height - turn * .45), at(behind - turn * .55, height), at(behind - turn, height)], 5), at(low.y + .002, height)], r, 14, seam=-Y)
        shape.lathe('iron', [(0, 0, NONE), (.034, 0, CORNER), (.034, .006, EDGE), (.03, .01, EDGE), (r - .001, .013, CORNER), (0, .013, NONE)], 16, at(low.y, height), Y, flat=True, seam=-Y)
        return
    shape.tube('iron', [at(y, .61), *bend([at(y, low_end), at(y, low_end - k), at(y - 2 * turn, low_end - k), at(y - 2 * turn, low_end)], 5),
                        *bend([at(y - 2 * turn, high_end), at(y - 2 * turn, high_end + k), at(y - 4 * turn, high_end + k), at(y - 4 * turn, high_end)], 5), at(y - 4 * turn, .003)], r, 14, seam=-Y)
    shape.lathe('iron', [(0, 0, NONE), (.034, 0, CORNER), (.034, .006, EDGE), (.03, .01, EDGE), (r - .001, .013, CORNER), (0, .013, NONE)], 16, Y * (y - 4 * turn), flat=True, seam=-Z)


def handbasin(shape, low, high):
    """A very small sink with one tap, on a thin pedestal."""
    top = .8
    hollow = lambda k, z, mark=NONE: slab(.135 * k, .035 - .09 * k, .035 + .09 * k, (.084 * k, .088 * k), z, mark)
    ring = lambda d, z, mark=NONE: slab(.18 - d, -.15 + d * .5, .15 - d, (.02, max(.12 - d * .6, .03)), z, mark)
    outside = [slab(.045, -.085, .045, (.02, .043), .64, CORNER), slab(.08, -.115, .07, (.02, .07), .655), ring(.055, .682), ring(.02, .712), ring(.004, .738), ring(0, .76), ring(0, top - .008), ring(.0015, top - .0025, EDGE),
               ring(.005, top, EDGE), ring(.011, top)]
    inside = [hollow(1.05, top), hollow(1, top - .0008, EDGE), hollow(.965, top - .0045, EDGE), hollow(.93, top - .016), hollow(.86, top - .045), hollow(.72, top - .075), hollow(.5, top - .094), hollow(.28, top - .101)]
    outside += shape.between(outside[-1], inside[0], 2)
    shape.bowl('body', outside + inside, 2, even=EVEN, fits=True, longest=LONGEST)
    foot_ring = lambda half, back, front, z, mark=NONE: slab(half, back, front, (.02, half * .9), z, mark)
    pedestal(shape, [foot_ring(.068, -.125, .03, 0, CORNER), foot_ring(.07, -.127, .032, .004, EDGE), foot_ring(.07, -.127, .032, .022), foot_ring(.058, -.117, .018, .055), foot_ring(.048, -.108, .005, .2), foot_ring(.046, -.106, .002, .38),
                     foot_ring(.05, -.108, .01, .53), foot_ring(.058, -.112, .025, .63), foot_ring(.062, -.112, .035, .68)])
    drain(shape, 0, .035, top - .101)
    overflow(shape, inside, top - .032)
    pillar(shape, Vector((0, -.102, top)), .088, 1, False)


def bidet_bowl(shape, back, front, rings, shift=(0., 0.)):
    """A bowl like that of a toilet, with a flat top behind a shallow basin. back, front = where its rim ends; rings = as pan of toilet_parts.py takes them;
    shift = of their backs and fronts."""
    ring = lambda half, y0, y1, corner, z, mark=NONE: egg(FINE, half, y0, y1, corner, min(.24, (y1 - y0) * .55), z, mark)
    outside = [ring(half, y0 + shift[0], y1 + shift[1], *rest) for part in rings for half, y0, y1, *rest in part]
    edge = len(outside) + 1
    outside += [ring(*place) for place in ((.170, back, front - .0085, .04, .362), (.1755, back, front - .001, .04, .385), (.1765, back, front, .04, .393, EDGE), (.1745, back + .002, front - .002, .04, .3985, EDGE),
                                           (.170, back + .006, front - .0065, .04, RIM), (.163, back + .013, front - .0135, .04, RIM))]
    hollow = lambda half, y0, y1, z, mark=NONE: egg(FINE, half, y0 + front, y1 + front, half * .93, (y1 - y0) * .5, z, mark)
    inside = [hollow(*place) for place in ((.133, -.385, -.045, RIM), (.128, -.38, -.05, RIM - .0008, EDGE), (.124, -.376, -.054, RIM - .005, EDGE), (.119, -.37, -.06, RIM - .018), (.109, -.358, -.074, RIM - .055), (.091, -.336, -.105, RIM - .09),
                                           (.063, -.302, -.152, RIM - .112), (.035, -.265, -.195, RIM - .119))]
    outside += shape.between(outside[-1], inside[0], 2)
    shape.bowl('body', outside + inside, 0, even=EVEN, longest=LONGEST, ease=edge)  # one image down to the floor: a line where two meet would be in plain view on the steep sides
    drain(shape, 0, front - .23, RIM - .119)
    overflow(shape, inside, RIM - .035)


def bidet(shape, low, high):
    """A bidet on the floor."""
    bidet_bowl(shape, low.y + .005, high.y - .005, STANDING, (.045, -.05))
    mixer(shape, Vector((0, -.185, RIM)), .135, .815)


def hung_bidet(shape, low, high):
    """A bidet on a low tiled box."""
    bidet_bowl(shape, BOX - .003, .3455, HUNG)
    shape.tiled_box('box', low, Vector((high.x, BOX, high.z)))
    lever_tap(shape, Vector((0, -.118, RIM)), .135, .9)


SHAPES = {'sink': sink, 'sink_cabinet': cabinet_sink, 'sink_cabinet_back': partial(cabinet_sink, has_wall=True),
          'sink_cabinet_door_left': cabinet_door, 'sink_cabinet_door_right': cabinet_door, 'sink_iron': iron_sink, 'sink_iron_back': partial(iron_sink, has_wall=True), 'handbasin': handbasin, 'bidet': bidet, 'bidet_hung': hung_bidet}


def build(theme, model_id):
    """Makes one model."""
    catalog, key, asset = load(theme, model_id)
    shape = Sink()
    SHAPES[model_id.split('/')[-1]](shape, Vector(asset['box']['min']), Vector(asset['box']['max']))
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
