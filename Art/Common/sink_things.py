"""Makes the models of small things at sinks and in showers: a bar of soap, a bottle of soap with a pump, a cup, bottles of detergent, shower gel and shampoo, and a can of shaving foam.

It replaces the mesh in the .blend, which "new" has made, and shows the shared materials there. Don't run it for a .blend that was changed by hand.
Nothing here is random.

Usage, from the root of the editor repository, with the theme and the ids of the models:
  blender --background --factory-startup --python-exit-code 1 --python Art/Common/sink_things.py -- Home props/home/soap props/home/cup
Then export each: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/home/soap --catalog Home

All of them may lie where somebody looks at them from any side, so they are closed below. Images begin and end at the back, and below; inside the cup in
front, because its back is what is seen there. They stand on their lower side, and their pivot is in its middle.
Labels are pictures of a texture set of the catalog ("textureSets"). Each is a slot of its own, flush with the bottle, and its picture begins at 0, 0 of the
image at its lower left corner. The image of the bottle goes on around it from there, so that corruption runs over its edges. A can has no label: its whole side is one picture, which begins and ends at the back.

Vertex colors: red at edges and green in corners, as in window_parts.py.
"""
import json, math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bath_parts import bend
from door_parts import NONE
from toilet_parts import Toilet
from window_parts import CORNER, EDGE, ROOT, Vector, X, Y, Z, load, store

REPEAT = .25  # width of the image of soap/bar, in meters


def circle(radius, z, mark=NONE, sides=24, middle=0., tooth=0.):
    """A ring that begins at the back. tooth = how much smaller every second corner is, for ribs."""
    turns = [2 * math.pi * i / sides for i in range(sides)]
    return [Vector((middle + (radius - tooth * (i % 2)) * math.sin(t), -(radius - tooth * (i % 2)) * math.cos(t), z)) for i, t in enumerate(turns)], mark


def block(x0, x1, half, corner, z, mark=NONE, parts=3):
    """A ring that begins in the middle of the back: a rectangle with rounded corners, each of so many flat parts."""
    points = [Vector(((x0 + x1) / 2, -half, z))]
    for number, (x, y) in enumerate(((x1 - corner, corner - half), (x1 - corner, half - corner), (x0 + corner, half - corner), (x0 + corner, corner - half))):
        points += [Vector((x + corner * math.cos(t), y + corner * math.sin(t), z)) for t in (math.pi / 2 * (number - 1 + i / parts) for i in range(parts + 1))]
    return points, mark


def rounded(half, deep, z, mark=NONE, square=2., sides=28):
    """A ring around the middle. square = 2 for an ellipse; the larger, the closer to a rectangle."""
    place = lambda t, size: size * math.copysign(abs(t) ** (2 / square), t)
    turns = [2 * math.pi * (i + .5) / sides for i in range(sides)]
    return [Vector((place(math.cos(t), half), place(math.sin(t), deep), z)) for t in turns], mark


class Small(Toilet):
    """A mesh with slots, which can also have closed parts of rings of any outline, with one image around them."""

    def wrap(self, slot, rings, start=None, front=None, inside=None, others={}, cut=None, ends=None):
        """A closed part of rings, each counterclockwise from above and from its back, in the order from below over the outside up and then down inside.
        One image goes around it and along it. Its ends have images of their own. It is as wide as the longest ring.
        start = place of the first corner of the first ring on the image; front = instead, the number of a ring, and where on the image the middle of its front is.
        inside = number of the ring from which on the surface looks inward: there the image begins and ends in front.
        others = slots of faces that have another one, by the number of the ring below them and that of their side. Rings at the edges of such a part go all
        the way around: with corners only there, the light would change beside it.
        cut = (number of the ring, number of the side, slot, size, radius): a flat, rectangular face gets a part with another slot and rounded corners, whose
        lower left corner is at 0, 0 of the image.
        ends = another slot for the two ends, for those that nobody sees."""
        self.slot, count = slot, len(rings[0][0])
        length = lambda points: sum((q - p).length for p, q in zip(points, points[1:] + points[:1]))
        widest, run, up = max((points for points, _ in rings), key=length), [0.], [0.]
        for p, q in zip(widest, widest[1:] + widest[:1]):
            run.append(run[-1] + (q - p).length)
        for (a, _), (b, _) in zip(rings, rings[1:]):
            up.append(up[-1] + sum((q - p).length for p, q in zip(a, b)) / count)
        left, low = (front[1][0] - run[-1] / 2, front[1][1] - up[front[0]]) if front else start or (0., 0.)
        self.slot = ends or slot
        self.face(rings[0][0], -Z, [rings[0][1]] * count, lambda p, i: self.above(p, -Z, X, (left, low)))
        for n, ((a, m0), (b, m1)) in enumerate(zip(rings, rings[1:])):
            first = count // 2 if inside is not None and n >= inside else 0
            for i in range(count):
                j, more = (i + 1) % count, run[-1] if i < first else 0
                normal = (a[j] - a[i] + b[j] - b[i]).cross(b[i] - a[i] + b[j] - a[j])
                places = [(left + more + run[k], low + up[m]) for k, m in ((i, n), (i + 1, n), (i + 1, n + 1), (i, n + 1))]
                self.slot = others.get((n, i), slot)
                if cut and cut[:2] == (n, i):
                    self.cut_in(slot, *cut[2:], [a[i], a[j], b[j], b[i]], normal, [m0, m0, m1, m1], places)
                else:
                    self.face([a[i], a[j], b[j], b[i]], normal, [m0, m0, m1, m1], lambda p, k: places[k])
        self.slot = ends or slot
        self.face(rings[-1][0], Z, [rings[-1][1]] * count, lambda p, i: self.above(p, Z, X, (left, low)))
        self.rounded(rings)

    def cut_in(self, slot, other, size, radius, points, normal, marks, places):
        """A rectangle with a part of another slot in it (see wrap, cut). Its corners, their marks and places on the image are in the order lower left, lower
        right, upper right, upper left."""
        (x0, y0), (x1, y1) = places[0], places[2]
        ring = [(x + radius * math.cos(t), y + radius * math.sin(t)) for number, (x, y) in enumerate((
            (radius, radius), (size[0] - radius, radius), (size[0] - radius, size[1] - radius), (radius, size[1] - radius)))
            for t in (math.pi / 2 * (number + 2 + i / 3) for i in range(4))]  # four points at each corner, in the same order
        assert x0 < 0 < size[0] < x1 and y0 < 0 < size[1] < y1, 'the part is larger than the face'

        def corner(place):
            """Point, mark and place on the image of a corner of the part."""
            s, t = (place[0] - x0) / (x1 - x0), (place[1] - y0) / (y1 - y0)
            weights = (1 - s) * (1 - t), s * (1 - t), s * t, (1 - s) * t
            return sum((p * w for p, w in zip(points, weights)), Vector()), tuple(sum(m[k] * w for m, w in zip(marks, weights)) for k in (0, 1)), place

        inner, outer = [corner(place) for place in ring], list(zip(points, marks, places))

        def put(name, corners):
            self.slot = name
            self.face([c[0] for c in corners], normal, [c[1] for c in corners], lambda p, k: corners[k][2])
        put(other, inner)
        for n in range(4):
            for i in range(4 * n, 4 * n + 3):
                put(slot, [outer[n], inner[i + 1], inner[i]])
            put(slot, [outer[n], outer[(n + 1) % 4], inner[(4 * n + 4) % 16], inner[4 * n + 3]])


def label_size(theme, key):
    """Size of the pictures of a texture set of the catalog, in meters."""
    with open(os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game', theme, 'Catalog/_assets-helpers.json'), encoding='utf-8') as file:
        return json.load(file)['textureSets'][key]['size']


def soap(shape, low, high):
    """A bar with rounded edges, and an oval hollow in its top. One image lies on it from above and runs on over its edges."""
    ring = lambda less, z, square, mark=NONE: rounded(high.x - less, high.y - less, z, mark, square)
    shape.drape('body', [ring(.008, 0, 2.7, CORNER), ring(.0028, .0028, 2.9), ring(0, .0085, 3), ring(0, .0145, 3), ring(.0016, .0195, 2.9, EDGE), ring(.0045, .023, 2.7, EDGE),
                         ring(.0082, high.z, 2.5), ring(.0112, high.z - .0004, 2.3), ring(.0135, high.z - .0014, 2.1), ring(.018, high.z - .0021, 2)], 6)


def soap_bottle(shape, low, high):
    """A round bottle with a label on 6 of its 24 sides, and a pump whose spout points to the front."""
    wide, tall = label_size(shape.theme, 'label.soap')
    below = .0205  # height of the lower edge of the label
    outline = ((.0262, 0, CORNER), (.029, .003, EDGE), (.029, below), (.029, below + tall), (.029, .099), (.0277, .109), (.0235, .118), (.0175, .1235), (.0125, .1255, CORNER))
    shape.wrap('body', [circle(r, z, *mark) for r, z, *mark in outline], front=(2, (wide / 2, 0)), others={(2, i): 'label' for i in range(9, 15)})
    collar = [circle(.0138, .1252, CORNER, 28, 0, .0011), circle(.0138, .1372, EDGE, 28, 0, .0011), circle(.0118, .139, EDGE, 28)]
    shape.wrap('pump', collar, (.3, .1))
    shape.lathe('pump', [(0, .138, NONE), (.0042, .138, CORNER), (.0042, .1605, CORNER), (0, .1605, NONE)], 10)
    top = high.z - .0005
    shape.drape('pump', [rounded(x, y, z, mark, 2.3, 16) for x, y, z, mark in (
        (.0078, .0100, .1595, CORNER), (.0088, .0110, .161, EDGE), (.0088, .0110, top - .0025, EDGE), (.0068, .0090, top, NONE))], 3)
    shape.tube('pump', [Vector((0, .004, .165)), Vector((0, .0225, .165)), Vector((0, .0262, .1625))], .0031, 8, seam=-Z)


def cup(shape, low, high):
    """An empty cup with a thin wall. Its lower side stands on a narrow ring."""
    wide, top = high.x, high.z
    outline = ((.0222, .002, CORNER), (.0236, 0, EDGE), (.0256, 0, EDGE), (.0276, .0022, EDGE), (wide - .0005, top - .0016), (wide - .0008, top - .0004, EDGE), (wide - .0016, top, EDGE),
               (wide - .0024, top - .0006, EDGE), (wide - .0027, top - .002), (.0258, .0085), (.0222, .0045, CORNER))
    shape.wrap('body', [circle(r, z, *mark, sides=28) if mark else circle(r, z, sides=28) for r, z, *mark in outline], (.2, .3), inside=7)


def detergent(shape, low, high):
    """A flat bottle with a label on its front. It gets narrower toward its neck, which is at the left, seen from the front, and a handle from there down to its right side."""
    rings = ((-.0505, .0505, .0305, .0165, 0, CORNER), (high.x - .11, high.x, .035, .02, .0045, EDGE), (high.x - .11, high.x, .035, .02, .024), (-.055, .055, .035, .02, .13),
             (-.0515, .0545, .0342, .02, .1425), (-.0385, .053, .0325, .02, .154),
             (-.0175, .0505, .0295, .02, .168), (-.0065, .047, .0255, .02, .190), (.0025, .0435, .0205, .0203, .2105), (.0085, .0385, .0150, .0149, .2195), (.0095, .0375, .0140, .0139, .2265))
    wide, tall = label_size(shape.theme, 'label.detergent')
    below = .033  # height of the lower edge of the label
    shape.wrap('body', [block(*ring) for ring in rings], front=(2, (wide / 2, rings[2][4] - below)), cut=(2, 8, 'label', (wide, tall), .006))
    way = bend([Vector(p) for p in ((.0215, 0, .198), (-.016, 0, .2095), (-.0445, 0, .205), (-.0442, 0, .135))], 8)
    shape.tube('body', way, .0105, 8, seam=-Z, start=(.172, 0))
    middle, r, tooth = .0235, .0195, .0012
    shape.wrap('cap', [circle(r, .2245, CORNER, 32, middle, tooth), circle(r, .2555, EDGE, 32, middle, tooth), circle(r - .0015, .259, EDGE, 32, middle), circle(r - .0032, high.z, NONE, 32, middle)], (.1, .1))


def showergel(shape, low, high):
    """A flat, upright bottle with a label on its front, and a low, wide cap with a lid and a lip for the thumb."""
    even = lambda half, *rest: block(-half, half, *rest)
    rings = ((.0345, .0175, .0095, 0, CORNER), (high.x, high.y, .012, .0045, EDGE), (high.x, high.y, .012, .024), (high.x, high.y, .012, .130), (.0371, .0205, .012, .143),
             (.0340, .0193, .0122, .155), (.0290, .0175, .0125, .165), (.0250, .0158, .0125, .1705, CORNER))
    wide, tall = label_size(shape.theme, 'label.showergel')
    below = .047  # height of the lower edge of the label
    shape.wrap('body', [even(*ring) for ring in rings], front=(2, (wide / 2, rings[2][3] - below)), cut=(2, 8, 'label', (wide, tall), .006))
    lid = .184  # height of the gap below the lid
    shape.wrap('cap', [even(*ring) for ring in ((.027, .0170, .0135, .1698, CORNER), (.027, .0170, .0135, lid - .0025), (.027, .0170, .0135, lid - .0004, EDGE), (.0262, .0162, .0127, lid, CORNER), (.0262, .0162, .0127, lid + .0006, CORNER),
                                                (.027, .0170, .0135, lid + .001, EDGE), (.027, .0170, .0135, lid + .0032), (.027, .0170, .0135, high.z - .0060), (.027, .0170, .0135, high.z - .0036), (.0262, .0162, .0130, high.z - .0011, EDGE), (.0236, .0136, .0115, high.z))], (.1, .1))
    lip = [([p + Vector((0, .0165, 0)) for p in points], mark) for points, mark in (even(.0070, .0024, .0020, lid + .0012, CORNER), even(.0074, .0032, .0026, lid + .0022, EDGE), even(.0062, .0022, .0018, lid + .0036, EDGE))]
    shape.wrap('cap', lip, (.3, .3))


def shampoo(shape, low, high):
    """A tall, flat bottle with a label on its front, whose shoulders slope to a round neck, and a round cap of the same color with a disc in its top."""
    rings = ((.0290, .0190, .0100, 0, CORNER), (high.x, high.y, .0115, .0045, EDGE), (high.x, high.y, .0115, .022), (high.x, high.y, .0115, .126), (.0325, .0222, .0118, .139),
             (.0304, .0212, .0122, .154), (.0264, .0194, .0128, .170), (.0213, .0173, .0132, .185), (.0168, .0152, .0134, .196), (.0146, .0142, .0137, .2025, CORNER))
    wide, tall = label_size(shape.theme, 'label.shampoo')
    below = .050  # height of the lower edge of the label
    shape.wrap('body', [block(-half, half, *ring) for half, *ring in rings], front=(2, (wide / 2, rings[2][3] - below)), cut=(2, 8, 'label', (wide, tall), .005))
    top, r = high.z, .0160
    outline = ((r, .2018, CORNER), (r, .2045), (r, top - .0045), (r - .0004, top - .0016, EDGE), (r - .0022, top, EDGE), (.0116, top, EDGE), (.0113, top - .0008, CORNER), (.0107, top - .0008, CORNER),
               (.0103, top, EDGE))
    shape.wrap('body', [circle(r, z, *mark) for r, z, *mark in outline], (.1, .1))


def shavingfoam(shape, low, high):
    """A round can, printed all around, with a metal rim at its foot and below its cap."""
    wide, tall = label_size(shape.theme, 'print.shavingfoam')
    r, rim = .0249, high.x  # radius of the can, and of its rim
    shape.wrap('rim', [circle(*ring) for ring in ((rim - .0015, 0, EDGE), (rim, .0012, EDGE), (rim, .0046, EDGE))])
    side = [circle(*ring) for ring in ((r, .0042, CORNER), (r, .1345), (r - .0007, .1372, EDGE))]
    around = 24 * 2 * r * math.sin(math.pi / 24)
    along = .1345 - .0042 + math.hypot(.1372 - .1345, .0007 * math.cos(math.pi / 24))
    assert abs(around - wide) < 2e-4 and abs(along - tall) < 2e-4, f'the print is {wide} x {tall} m, but the side of the can {around:.4f} x {along:.4f}'
    shape.wrap('body', side, start=(0, 0), ends='rim')
    shape.wrap('rim', [circle(*ring) for ring in ((r - .0011, .1362, CORNER), (rim - .0001, .1369, EDGE), (rim - .0001, .1390, EDGE))], (.1, .1))
    shape.wrap('cap', [circle(*ring) for ring in ((.0232, .1386, CORNER), (.0232, .1600), (.0225, .1642), (.0201, .1675, EDGE), (.0155, .1699), (.0070, high.z))], (.1, .1))


SHAPES = {'soap': soap, 'soap_bottle': soap_bottle, 'cup': cup, 'detergent': detergent, 'showergel': showergel, 'shampoo': shampoo, 'shavingfoam': shavingfoam}


def build(theme, model_id):
    """Makes one model."""
    catalog, key, asset = load(theme, model_id)
    shape, low, high = Small(), Vector(asset['box']['min']), Vector(asset['box']['max'])
    shape.theme = theme
    SHAPES[model_id.split('/')[-1]](shape, low, high)
    shape.in_order()
    names = [slot['slot'] for slot in asset['materialSlots']]
    assert set(shape.slots) == set(names), f'{key} has the slots {names}, but its faces {set(shape.slots)}'
    for i in range(3):
        small, large = min(p[i] for p in shape.points), max(p[i] for p in shape.points)
        assert small >= low[i] - 1e-6 and large <= high[i] + 1e-6, f'{key} leaves its box: {"XYZ"[i]} from {small:.4f} to {large:.4f}'
    store(theme, model_id, catalog, asset, shape, lambda face: shape.slots[face])


if __name__ == '__main__':
    theme, *ids = sys.argv[sys.argv.index('--') + 1:]
    for model_id in ids:
        build(theme, model_id)
