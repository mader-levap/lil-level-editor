"""Makes the models of lamps. Each has a shape of its own, chosen by its model; what they share is that they are made of closed round parts.

It replaces the mesh in the .blend, which "new" has made, and shows the shared materials there. Don't run it for a .blend that was changed by hand.
Nothing here is random.

Usage, from the root of the editor repository, with the theme and the ids of the models:
  blender --background --factory-startup --python-exit-code 1 --python Art/Common/lamp_parts.py -- Home props/home/lamp_flush props/home/lamp_wall
Then export each: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/home/lamp_flush --catalog Home

Images begin and end where nobody looks (seam): at the ceiling, at the wall or above. Flat parts and globes have the image laid on them from the side
that is seen.

What is transparent, such as the cloth of a lampshade, is drawn in the order of its faces, so they are sorted (in_order): the inside comes first.

Vertex colors: red at edges and green in corners, as in window_parts.py. Blue says how much weaker a place glows: black for full glow. It counts only
on materials with "glow" in the catalog.
"""
import math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from door_parts import NONE, Part
from window_parts import CORNER, EDGE, Vector, X, Y, Z, load, store

FULL_TURN = 1.  # meters of the image that go around a lampshade: as much as it is wide, so the pattern meets itself without a seam


def dim(amount, mark=NONE):
    """A mark for a place that glows weaker by this share."""
    return (*mark, amount)


def place_on_image(p):
    """Where the image begins on a part at this place."""
    return (p.x * 2.7 + p.y * 1.9 + p.z * .37) % 1, (p.x * .83 + p.y * 1.3 + p.z * 2.1) % 1


def upright(outward):
    """What is to the right on a face that looks in this direction, so that its image stands upright: dirt runs down along it."""
    return (Z.cross(outward) if abs(outward.z) < .7 else X).normalized()


def globe(middle, radius, front):
    """The image for a globe: it lies on it from the front, without a seam. It is true to scale from there toward the back, but gets wider and wider around
    it: 1.6 times at the sides, and 3 times where another one takes over, which lies on the back."""
    def image(points):
        look = front if (sum(points, Vector()) / len(points) - middle).normalized().dot(front) > math.cos(math.radians(138)) else -front
        places = []
        for p in points:
            out = (p - middle).normalized()
            aside = out - look * out.dot(look)
            places.append(Lamp.above(aside.normalized() * radius * out.angle(look), look, upright(look), (0, 0)))
        return places
    return image


class Lamp(Part):
    """A mesh of round parts with slots."""

    def __init__(self):
        super().__init__(None, False)
        self.order = {}  # for transparent faces: what is higher is drawn later

    def in_order(self):
        """Puts the transparent faces last, in their order."""
        turn = sorted(range(len(self.faces)), key=lambda face: self.order.get(face, -math.inf))
        begin = [0]
        for face in self.faces:
            begin.append(begin[-1] + len(face))
        corners = [i for face in turn for i in range(begin[face], begin[face + 1])]
        self.uvs, self.marks = [self.uvs[i] for i in corners], [self.marks[i] for i in corners]
        self.faces, self.slots = [self.faces[i] for i in turn], [self.slots[i] for i in turn]
        now = {face: i for i, face in enumerate(turn)}
        self.panes, self.smooth, self.order = [now[i] for i in self.panes], {now[i] for i in self.smooth}, {}

    def lathe(self, slot, profile, sides, origin=Vector(), axis=Z, seam=-Y, turn=None, flat=False, cut=None, start=None, is_loop=False, image=None, places={}, repeat=None):
        """A closed round part. profile = its outline as (radius, height, mark), going up on the outside; it begins and ends on the axis, unless it is
        a loop around it. seam = the side, as a direction, where the image begins and ends; it doesn't fit there, so it should be where nobody looks.
        turn = meters of the image that go around it; as many as its widest place is around without it. start = place on the image; without it, it follows
        from the place of the part, so that equal parts beside each other don't look the same.
        flat = the part is rather flat. Then the image lies on its visible end and goes on from there over its edges, without any seam, to the end that
        lies on something: seam has to point along the axis to that end, and to the side where the seam of a long, thin neck should be. When both ends can
        be seen, cut = the number of the point in the outline where the images of both ends meet.
        image = gives the places on the image for the corners of a face instead of all this.
        places = for steps of the outline, by their number, another slot, and where its image begins there: for an end its middle, else the lower edge.
        repeat = after how many meters the image of these places repeats. Then the rest of the part goes on from there, so that wear and corruption run over
        from one slot to the other. Where the image can't fit between two places, cut = the number of the point in the outline where it breaks."""
        usual = slot
        side = seam - axis * seam.dot(axis)
        side = side.normalized() if side.length > .1 else X if abs(axis.x) < .5 else Y
        first, second = side, axis.cross(side)
        turn = turn or 2 * math.pi * max(r for r, _, _ in profile)
        start = start or place_on_image(origin)
        rows = None
        if repeat and flat:
            (_, begin), = places.values()
            start = tuple(b + repeat * round((s - b) / repeat) for s, b in zip(start, begin))
            places = {n: (other, start) for n, (other, _) in places.items()}
        elif repeat:
            start, rows = self.joined(profile, places, start, turn, repeat, cut)
        spread = self.spread(profile, seam.dot(axis), cut, is_loop) if flat else {}
        at = lambda r, z, i: origin + axis * z + (first * math.cos(2 * math.pi * i / sides) + second * math.sin(2 * math.pi * i / sides)) * r
        ring = profile if is_loop else [(0, profile[0][1], NONE), *profile, (0, profile[-1][1], NONE)]
        assert sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(ring, ring[1:] + ring[:1])) > 0, 'the outline goes the wrong way around'
        steps, run = list(zip(profile, profile[1:] + profile[:1] if is_loop else profile[1:])), start[1]
        for n, ((r0, z0, m0), (r1, z1, m1)) in enumerate(steps):
            length = math.hypot(r1 - r0, z1 - z0)
            self.slot, begin = places.get(n, (usual, None))
            if r0 == 0 or r1 == 0:
                assert z0 == z1, 'a round part has to end flat'
                r, mark, outward = (r1, m1, -axis) if r0 == 0 else (r0, m0, axis)
                corners = [at(r, z0, i) for i in range(sides)]
                if rows:  # it meets the image around the part at the side opposite to the seam
                    on_image = [(start[0] + turn / 2 - (p - origin).dot(second), rows[n] + ((p - origin).dot(first) + r) * (1 if r1 == 0 else -1)) for p in corners]
                else:
                    on_image = image(corners) if image else [self.above(p - origin, outward, upright(outward) if flat else first, begin or start) for p in corners]
                self.face(corners, outward, [mark] * sides, lambda p, i: on_image[i])
            else:
                reach = spread.get(n)
                for i in range(sides):
                    corners = [(r0, z0, i), (r0, z0, i + 1), (r1, z1, i + 1), (r1, z1, i)]
                    lean = (r0 - r1) * axis + (z1 - z0) * (at(1, 0, i + .5) - at(0, 0, 0))
                    points = [at(*corner) for corner in corners]
                    if image:
                        on_image = image(points)
                    elif reach and not begin:
                        outward = axis * reach[0]
                        on_image = [self.above(at(r, 0, k) - origin, outward, upright(outward), start) for r, k in ((reach[1], i), (reach[1], i + 1), (reach[2], i + 1), (reach[2], i))]
                    else:
                        wide = 2 * math.pi * max(r0, r1) if flat else turn
                        left, low = (start[0], rows[n][0]) if rows else begin or (start[0], run)
                        high = rows[n][1] if rows else low + length
                        on_image = [(left + wide * k / sides, high if end else low) for k, end in ((i, 0), (i + 1, 0), (i + 1, 1), (i, 1))]
                    self.side_face(points, lean, [m0, m0, m1, m1], on_image)
            run += length

    @staticmethod
    def joined(profile, places, start, turn, repeat, cut):
        """How the image of a round part goes on from those of its places (see lathe). Gives where it begins around the part, and for each step of the outline
        where it is along the part: at its lower and upper point, or for an end at its edge."""
        near = lambda place, wish: place + repeat * round((wish - place) / repeat)
        run = [0.]
        for (r0, z0, _), (r1, z1, _) in zip(profile, profile[1:]):
            run.append(run[-1] + math.hypot(r1 - r0, z1 - z0))
        around, fixed = [], []  # fixed = (number of a point, where it is along the image)
        for n in sorted(places):
            (left, low), (r0, _, _), (r1, _, _) = places[n][1], profile[n], profile[n + 1]
            is_end = r0 == 0 or r1 == 0
            around.append(near(left - turn / 2 if is_end else left, start[0]))
            points = [(n + 1, low + r1)] if r0 == 0 else [(n, low - r0)] if r1 == 0 else [(n, low), (n + 1, low + run[n + 1] - run[n])]
            wish = fixed[-1][1] + run[points[0][0]] - run[fixed[-1][0]] if fixed else start[1] + run[points[0][0]]
            shift = near(points[0][1], wish) - points[0][1]
            fixed += [(k, v + shift) for k, v in points]
        assert max(around) - min(around) < 1e-6, 'the places begin at different sides of the part'

        def value(k, side):
            """side = -1 for a step that ends at this point, 1 for one that begins there."""
            is_low = cut is not None and (k < cut or k == cut and side < 0)
            usable = [f for f in fixed if cut is None or (f[0] < cut) == is_low]
            before, after = [f for f in usable if f[0] <= k], [f for f in usable if f[0] >= k]
            if before and after and before[-1][0] != after[0][0]:
                (a, u), (b, v) = before[-1], after[0]
                size = (v - u) / (run[b] - run[a])
                assert .8 < size < 1.25, f'the image does not fit between its places ({size:.2f}); use cut'
                return u + (run[k] - run[a]) * size
            a, u = before[-1] if before else after[0]
            return u + run[k] - run[a]
        rows = []
        for n, ((r0, _, _), (r1, _, _)) in enumerate(zip(profile, profile[1:])):
            rows.append(value(n + 1, 1) if r0 == 0 else value(n, -1) if r1 == 0 else (value(n, 1), value(n + 1, -1)))
        return (around[0], start[1]), rows

    @staticmethod
    def spread(profile, hidden, cut, is_loop):
        """For the steps of the outline of a flat part: which way the end looks from which the image goes on over them (1 or -1, along the axis), and how
        far from the middle of the image they begin and end. Steps along a neck are left out: the image goes around those."""
        count, found = len(profile), {}

        def walk(points, up, reach, way=1):
            """From point to point of the outline, reach = where on the image it begins. way = -1 where the image gets closer to its middle."""
            is_neck = False
            for a, b in zip(points, points[1:]):
                (r0, z0, _), (r1, z1, _) = profile[a], profile[b]
                is_neck = not is_loop and abs(z1 - z0) > 3 * abs(r1 - r0) and (is_neck or abs(z1 - z0) > max(r0, r1))
                if is_neck:
                    reach = r1
                    continue
                then = reach + way * math.hypot(r1 - r0, z1 - z0)
                found[a if b == (a + 1) % count else b] = (up, reach, then) if b == (a + 1) % count else (up, then, reach)
                reach = then

        if is_loop:
            # From the point that is farthest from the hidden end: outward to the last hidden point, and inward up to there.
            way = 1 if hidden > 0 else -1
            height = [z * way for _, z, _ in profile]
            begin = max((i for i in range(count) if height[i] < min(height) + 1e-6), key=lambda i: profile[i][0])
            around = [(begin + i) % count for i in range(count)]
            last = max(n for n, i in enumerate(around) if height[i] > max(height) - 1e-6)
            walk(around[:last + 1], -way, profile[begin][0])
            walk([begin, *around[:last - 1:-1]], -way, profile[begin][0], -1)
            return found
        assert cut is not None or abs(hidden) > .5, 'a flat part needs a hidden end, or a place where the images of its ends meet'
        cut = cut if cut is not None else count - 1 if hidden > 0 else 0
        walk(range(cut + 1), -1, 0.)
        walk(range(count - 1, cut - 1, -1), 1, 0.)
        return found

    @staticmethod
    def above(place, outward, right, start):
        """Place on the image that is laid on a part from the side to which outward points, never mirrored."""
        return start[0] + place.dot(right), start[1] + place.dot(outward.cross(right))

    def side_face(self, points, normal, marks, places):
        """One of the faces around a part, from its lower edge to its upper one. It is smooth toward its neighbours, also with so few sides that they turn
        by more than SHARP: a thin hose with 7 sides would look like a bar with flat faces otherwise. places = on the image, for each point."""
        before = len(self.faces)
        self.face(points, normal, marks, lambda p, k: places[k])
        if len(self.faces) > before:
            a, b, c, d = self.faces[-1]  # maybe the other way around, but these are its edges along the part all the same
            self.soft |= {frozenset((b, c)), frozenset((d, a))}

    def face(self, points, normal, marks, image):
        """One smooth face. image = gives the place on the image for a point and its number."""
        numbers = list(range(len(points)))
        if sum((a.cross(b) for a, b in zip(points, points[1:] + points[:1])), Vector()).dot(normal) < 0:
            points, marks, numbers = points[::-1], marks[::-1], numbers[::-1]
        before = len(self.uvs)
        self.round = True
        self.add(points, normal, X if abs(normal.normalized().x) < .7 else Z, (0, 0), marks=marks)
        self.round = False
        assert len(self.uvs) == before + len(points)
        self.uvs[before:] = [image(p, i) for i, p in zip(numbers, points)]

    def tube(self, slot, path, radius, sides, seam, start=None, is_loop=False):
        """A pipe or wire with closed ends along a bent path that lies in one plane, or straight. A loop ends where it begins, in a straight part.
        seam = the side, as a direction where the path begins, near which the image begins and ends. It turns with the path: what is below a pipe that goes to
        the back is in front of it once it has bent down. It must not point along the path."""
        self.slot = slot
        start = start or place_on_image(path[0])
        ways = [(b - a).normalized() for a, b in zip(path, path[1:])]
        off = ways[0].cross(ways[-1])
        if off.length <= .01:  # it ends in the direction in which it began, or in the opposite one
            off = max((ways[0].cross(way) for way in ways), key=lambda turn: turn.length)
        off = off.normalized() if off.length > .01 else (Z if abs(ways[0].z) < .7 else X).cross(ways[0]).normalized()
        sides_of = [off, ways[0].cross(off), -off, off.cross(ways[0])]
        assert max(side.dot(seam) for side in sides_of) > .01, 'the seam points along the path, so it says no side'
        begin = math.pi / 2 * max(range(4), key=lambda i: sides_of[i].dot(seam))
        rings, run = [], [0.]
        for n, p in enumerate(path):
            along = (ways[max(n - 1, 0)] + ways[min(n, len(ways) - 1)]).normalized()
            up = along.cross(off)
            stretch = 1 / along.dot(ways[min(n, len(ways) - 1)])  # so that the pipe is as thick in a bend
            turns = [begin + 2 * math.pi * i / sides for i in range(sides)]
            rings.append([p + (off * math.cos(t) + up * math.sin(t) * stretch) * radius for t in turns])
        for a, b in zip(path, path[1:]):
            run.append(run[-1] + (b - a).length)
        wide = 2 * math.pi * radius
        for n, (low, high) in enumerate(zip(rings, rings[1:])):
            for i in range(sides):
                j = (i + 1) % sides
                places = [(start[0] + wide * k / sides, start[1] + run[m]) for k, m in ((i, n), (i + 1, n), (i + 1, n + 1), (i, n + 1))]
                corners = [low[i], low[j], high[j], high[i]]
                self.side_face(corners, sum(corners, Vector()) / 4 - (path[n] + path[n + 1]) / 2, [NONE] * 4, places)
        for ring, outward in () if is_loop else ((rings[0], -ways[0]), (rings[-1], ways[-1])):
            right = off
            self.face(ring, outward, [EDGE] * sides, lambda p, k: self.above(p - ring[0], outward, right, start))


def dome(radius, height, z, rows, start=0., end=90., marks=lambda t: NONE):
    """The outline of a bulging part below z, from its lowest place outward. start, end = degrees from there."""
    turns = [math.radians(start + (end - start) * i / rows) for i in range(rows + 1)]
    return [(radius * math.sin(t), z - height * math.cos(t), marks(t / (math.pi / 2))) for t in turns]


def flush(lamp, low, high):
    """A flat ring of plastic at the ceiling, and a shallow dome of milk glass in it. The middle is closest to the bulb."""
    rim, glass, edge = high.x, high.x - .012, .02
    lamp.lathe('base', [(0, -edge, NONE), (glass, -edge, CORNER), (rim - .0035, -edge, EDGE), (rim, .0035 - edge, EDGE), (rim, 0, CORNER), (0, 0, NONE)], 32, seam=Z, flat=True)
    glass -= .0005  # no point of it is one of the ring
    bowl = dome(glass, -low.z - edge, -edge, 6, 8, marks=lambda t: dim(.35 * t ** 3, (0, .8 * t ** 6)))
    lamp.lathe('glass', [(0, *bowl[0][1:]), *bowl, (glass, .005 - edge, dim(.35)), (0, .005 - edge, dim(.35))], 32, seam=Z, flat=True)


def halogen(lamp, low, high):
    """A ring of chrome that stands out of the ceiling a little, and glass that lies behind its front."""
    r, front, inner = high.x, -.016, .0315
    lamp.lathe('ring', [(inner + .003, front, EDGE), (r - .006, front, NONE), (r - .0015, front + .003, EDGE), (r, front + .008, NONE), (r, 0, CORNER), (inner, 0, NONE),
                        (inner, front + .003, CORNER)], 24, seam=Z, flat=True, is_loop=True)
    lamp.lathe('glass', [(0, -.0125, NONE), (.014, -.0125, NONE), (.025, -.0112, NONE), (inner + .001, -.009, dim(.4, CORNER)), (inner + .001, -.001, NONE), (0, -.001, NONE)], 24, seam=Z, flat=True)


def pendant(lamp, low, high):
    """A cap at the ceiling, a cable, a holder with a bulb, and a cone of cloth that three wires carry. The bulb shines through the cloth, but not
    through its hems. Only cable and wires cast shadows, so cap and holder have a slot of their own."""
    bottom, top, wide, narrow, thick, hem = low.z, -.345, high.x, .11, .003, .06  # hem = its share of the height
    lamp.lathe('holder', [(0, -.03, NONE), (.01, -.03, CORNER), (.04, -.023, EDGE), (.05, -.008, EDGE), (.05, 0, CORNER), (0, 0, NONE)], 16, seam=Z, flat=True)
    lamp.tube('cable', [Vector((0, 0, -.025)), Vector((0, 0, -.34))], .003, 6, -Y)
    lamp.lathe('holder', [(0, -.43, NONE), (.018, -.43, EDGE), (.019, -.352, EDGE), (.008, -.335, NONE), (0, -.335, NONE)], 12)
    for n in range(3):
        out = Vector((math.cos(2 * math.pi * n / 3), math.sin(2 * math.pi * n / 3), 0))
        lamp.tube('cable', [out * .012 + Z * -.36, out * (narrow - .001) + Z * -.352], .0018, 5, Z)
    lamp.lathe('bulb', [(0, -.53, NONE), (.013, -.53, NONE), (.026, -.516, NONE), (.03, -.499, NONE), (.026, -.478, NONE), (.016, -.45, NONE), (.015, -.425, dim(.5)), (0, -.425, NONE)], 14, seam=Z - Y, flat=True)

    def cone(t, inset, mark):
        """A place on the cone, from its lower edge up."""
        return wide + (narrow - wide) * t - inset, bottom + (top - bottom) * t, mark

    # Brightest at the height of the bulb. The edges are hemmed: twice the cloth, so less light, and none that shows what is behind.
    outside = [cone(0, 0, dim(.75, EDGE)), cone(hem, 0, dim(.3)), cone(.36, 0, NONE), cone(.68, 0, dim(.3)), cone(1 - hem, 0, dim(.55)), cone(1, 0, dim(.75, EDGE))]
    inside = [cone(1, thick, dim(.6, EDGE)), cone(1 - hem, thick, dim(.5)), cone(hem, thick, dim(.2)), cone(0, thick, dim(.6, EDGE))]
    first = len(lamp.faces)
    # The outline is a loop too, and doesn't fit where it begins: at the lower edge inside. The outside begins at .06 of the image.
    lamp.lathe('shade', inside[-1:] + outside + inside[:-1], 28, seam=X, turn=FULL_TURN, start=(0, .06 - thick), is_loop=True)
    # One closed surface with one image all over. Only its edges have a slot of their own, for the same cloth without transparency.
    for face in range(first, len(lamp.faces)):
        corners = [lamp.points[i] for i in lamp.faces[face]]
        middle = sum(corners, Vector()) / len(corners)
        if not hem < (middle.z - bottom) / (top - bottom) < 1 - hem:
            lamp.slots[face] = 'hem'
        else:
            out = (corners[1] - corners[0]).cross(corners[2] - corners[0]).dot(Vector((middle.x, middle.y, 0)))
            lamp.order[face] = 1 if out > 0 else 0


def wall(lamp, low, high):
    """A round plate on the wall, a bent arm, and a globe of milk glass in a shallow cup."""
    plate, down, out, r = .05, low.z + .05, .1145, .0855
    middle = Vector((0, out, .0345))
    lamp.lathe('arm', [(0, 0, NONE), (plate, 0, CORNER), (plate, .008, EDGE), (plate - .004, .012, EDGE), (.0125, .015, CORNER), (0, .015, NONE)], 20, Vector((0, 0, down)), Y, seam=-Y, flat=True)
    bend = [Vector((0, out - .03 + .03 * math.sin(t), down + .03 - .03 * math.cos(t))) for t in (math.radians(d) for d in (0, 30, 60, 90))]
    lamp.tube('arm', [Vector((0, .012, down)), *bend], .007, 10, Z)  # and behind it, where it goes up
    lamp.lathe('arm', [(0, -.056, NONE), (.012, -.056, CORNER), (.036, -.05, NONE), (.053, -.036, EDGE), (.054, -.031, EDGE), (.048, -.031, CORNER), (0, -.031, NONE)], 18, Vector((0, out, 0)), seam=Z, flat=True)
    rows, first, last = 10, 34, 174  # one of them is at its widest place
    ball = []
    for i in range(rows + 1):
        t = math.radians(first + (last - first) * i / rows)
        ball.append((r * math.sin(t), -r * math.cos(t), dim(.4 if i == 0 else .15 if i == 1 else 0, CORNER if i == 0 else NONE)))
    lamp.lathe('glass', [(0, ball[0][1], dim(.4)), *ball, (0, ball[-1][1], NONE)], 20, middle, image=globe(middle, r, Y))


SHAPES = {'lamp_flush': flush, 'lamp_halogen': halogen, 'lamp_pendant': pendant, 'lamp_wall': wall}


def build(theme, model_id):
    """Makes one model."""
    catalog, key, asset = load(theme, model_id)
    lamp = Lamp()
    SHAPES[model_id.split('/')[-1]](lamp, Vector(asset['box']['min']), Vector(asset['box']['max']))
    lamp.in_order()
    names = [slot['slot'] for slot in asset['materialSlots']]
    assert set(lamp.slots) == set(names), f'{key} has the slots {names}, but its faces {set(lamp.slots)}'
    for i in range(3):
        low, high = min(p[i] for p in lamp.points), max(p[i] for p in lamp.points)
        assert low >= asset['box']['min'][i] - 1e-6 and high <= asset['box']['max'][i] + 1e-6, f'{key} leaves its box: {"XYZ"[i]} from {low:.4f} to {high:.4f}'
    store(theme, model_id, catalog, asset, lamp, lambda face: lamp.slots[face])


if __name__ == '__main__':
    theme, *ids = sys.argv[sys.argv.index('--') + 1:]
    for model_id in ids:
        build(theme, model_id)
