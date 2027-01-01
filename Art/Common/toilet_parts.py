"""Makes the models of toilets and what belongs to them: lids, mats, and paper with its holder. Each has a shape of its own, chosen by its model.

It replaces the mesh in the .blend, which "new" has made, and shows the shared materials there. Don't run it for a .blend that was changed by hand.
Nothing here is random.

Usage, from the root of the editor repository, with the theme and the ids of the models:
  blender --background --factory-startup --python-exit-code 1 --python Art/Common/toilet_parts.py -- Home props/home/toilet props/home/toilet_lid
Then export each: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/home/toilet --catalog Home

All toilets have the same rim, seat and hinges, so lids fit all of them. A lid is a model of its own, as the game moves it, with its pivot on the axis
of the hinges: HINGE here, "position" of the moving part in the catalog. Closed, it lies 1 mm above the seat. Open, it leans back by a few degrees, so
nothing of the toilet may be there: what stands behind it begins at OPEN_LID.
Feet of toilets that stand on the floor stay within FOOT, which the cutout of the mats goes around.

Vertex colors: red at edges and green in corners, as in window_parts.py. The image runs on over everything that is one piece (basin of bath_parts.py and
bowl for ceramic, drape for flat things), and begins and ends below, at the back, or under the seat.
"""
import math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bath_parts import Fixture, bend
from door_parts import NONE
from window_parts import CORNER, EDGE, Vector, X, Y, Z, load, store

# Meters.
RIM = .4  # height of the ceramic rim; the seat lies on it
HINGE = Vector((0, -.11, .43))
OPEN_LID = -.175  # Y: at the height of the cistern, an open lid of plastic reaches back to 1 cm in front of it
BARREL, BARREL_AT, BARREL_WIDE = .0105, .07, .018  # radius of the hinges, how far from the middle, and half as wide as the part of the lid
WATER = .185  # height of the water
FOOT = .115, .17  # half the width of the largest foot, and how far it reaches to the front
FINE, COARSE = (24, 5), (16, 4)  # flat parts of the round front of bowl, seat and lid, and of their corners at the back; the second for models with much else
PIPE, PIPE_AT = .016, -.285  # radius of the pipe of a high cistern, and where it is
CISTERN, CISTERN_AT = 1.53, -.25  # height of its lower side, and its middle
POSTS = .12  # how far from the middle posts and brackets are
BOX = -.2  # Y of the front of the tiled box of what hangs
# Rings of the two bowls below their rim, as pan takes them: foot and waist. sink_parts.py makes bidets of the same.
STANDING = (((FOOT[0] - .012, -.3, FOOT[1] - .002, .03, 0, CORNER), (FOOT[0] - .01, -.302, FOOT[1], .03, .004, EDGE), (FOOT[0] - .01, -.302, FOOT[1], .03, .012)),
            ((.098, -.298, .158, .03, .05), (.092, -.296, .148, .03, .12), (.1, -.3, .172, .035, .185), (.115, -.31, .215, .04, .23), (.135, -.322, .262, .04, .275), (.158, -.332, .312, .04, .325)))
HUNG = (((.068, BOX - .003, .085, .03, .083, EDGE), (.08, BOX - .003, .108, .03, .0885, EDGE)),
        ((.1, BOX - .003, .155, .035, .115), (.12, BOX - .003, .205, .04, .16), (.138, BOX - .003, .25, .04, .215), (.154, BOX - .003, .287, .04, .275), (.165, BOX - .003, .318, .04, .33)))


def egg(parts, half, back, front, corner, length, z, mark=NONE):
    """A ring as wide as a toilet: half an ellipse in front, which begins length behind its end, and rounded corners at the back. parts = FINE or COARSE."""
    points, middle = [], front - length
    for i in range(parts[0] + 1):
        t = math.pi * i / parts[0]
        points.append(Vector((half * math.cos(t), middle + length * math.sin(t), z)))
    for side in (-1, 1):
        for i in range(parts[1] + 1):
            t = math.radians((180 if side < 0 else 270) + 90 * i / parts[1])
            points.append(Vector((side * (half - corner) + corner * math.cos(t), back + corner + corner * math.sin(t), z)))
    return points, mark


def oblong(half, deep, corner, z, mark=NONE, sides=3):
    """A ring around the middle: a rectangle with rounded corners, each of so many flat parts. half, deep = half its size along X and Y."""
    points = []
    for number, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for i in range(sides + 1):
            t = math.radians(90 * (number + i / sides))
            points.append(Vector((sx * (half - corner) + corner * math.cos(t), sy * (deep - corner) + corner * math.sin(t), z)))
    return points, mark


LONGEST = .07  # how wide faces of a bowl may be, in meters


class Toilet(Fixture):
    """A mesh with slots, which can also have flat parts of any outline, and bent sheets."""

    @staticmethod
    def unrolled(rings, numbers, way):
        """Where the corners of rings are on an image that lies on the first of these rings from above and goes on from ring to ring. way = 1 outward, -1 inward."""
        count, laid = len(rings[0][0]), {numbers[0]: [Vector((p.x, p.y, 0)) for p in rings[numbers[0]][0]]}
        for a, b in zip(numbers, numbers[1:]):
            ring, laid[b] = rings[a][0], []
            for i in range(count):
                along, step = ring[(i + 1) % count] - ring[i - 1], rings[b][0][i] - ring[i]
                away, flat = Vector((along.y, -along.x, 0)).normalized() * way, Vector((step.x, step.y, 0))
                away = away if flat.length < .5 * step.length else flat.normalized() if flat.dot(away) > 0 else -flat.normalized()
                laid[b].append(laid[a][i] + away * step.length)
        return laid

    @staticmethod
    def unrolled_outward(rings, numbers, spread):
        """Like unrolled with way = 1, for rings that get larger and run around a basin. On a flat top, each corner straight outward squeezes the image into
        the narrow corners at its outside. Going on from the nearest place of the ring at which the flat top begins spreads that over all of it, but folds the
        image over where the top is narrow and the basin is round. spread = how much of the second way is used, from 0 to 1."""
        def nearest(p, ring, places):
            """Where a place beside a flat ring is on the image."""
            best = None
            for i, a in enumerate(ring):
                j = (i + 1) % len(ring)
                side = Vector((ring[j].x - a.x, ring[j].y - a.y, 0))
                off = Vector((p.x - a.x, p.y - a.y, 0))
                t = min(1, max(0, off.dot(side) / side.length_squared)) if side.length > 1e-9 else 0
                far = off - side * t
                if best is None or far.length < best[0] - 1e-9:
                    best = far.length, places[i].lerp(places[j], t) + far
            return best[1]
        laid, begin = {numbers[0]: [Vector((p.x, p.y, 0)) for p in rings[numbers[0]][0]]}, None
        for a, b in zip(numbers, numbers[1:]):
            straight = Toilet.unrolled([(rings[a][0], NONE), (rings[b][0], NONE)], (0, 1), 1)[1]  # each corner straight outward
            laid[b] = [Vector((q.x + was.x - p.x, q.y + was.y - p.y, 0)) for q, was, p in zip(straight, laid[a], rings[a][0])]
            if max(abs(q.z - p.z) for p, q in zip(rings[a][0], rings[b][0])) > 1e-6:
                begin = None
            else:
                begin = a if begin is None else begin
                laid[b] = [q.lerp(nearest(p, rings[begin][0], laid[begin]), spread) for p, q in zip(rings[b][0], laid[b])]
        return laid

    @staticmethod
    def fitted(laid, ring, edge, run, height):
        """Turns an image that lies on a part from above by 180 degrees, so that its up is that of the one around the part, and moves it so that both are at the
        same place in the middle of the front of a ring. edge = where the corners of this ring are on it; run, height = where they are on the one around."""
        count = len(ring)
        crossings = [i for i in range(count) if ring[i].x >= 0 > ring[(i + 1) % count].x]  # one in front, and maybe one at the back
        first = max(crossings, key=lambda i: ring[i].y)
        after = (first + 1) % count
        share = ring[first].x / (ring[first].x - ring[after].x)
        middle = edge[first].lerp(edge[after], share)
        place = Vector((run[first] + (run[first + 1] - run[first]) * share, height, 0))
        return {n: [place + middle - p for p in points] for n, points in laid.items()}

    def rounded(self, rings, is_loop=False):
        """Makes the surface smooth across all rings but corners, and the ends of what is no loop. Their faces often turn by more than SHARP there, and without
        this a rounded edge gets a crease, or only parts of one where the turn is close to that."""
        number = lambda p: self.index[tuple(round(c * 1e5) for c in p + self.shift)]
        for points, mark in rings if is_loop else rings[1:-1]:
            if mark != CORNER:
                numbers = [number(p) for p in points]
                self.soft |= {frozenset(pair) for pair in zip(numbers, numbers[1:] + numbers[:1])}

    def basin(self, slot, rings):
        super().basin(slot, rings)
        self.rounded(rings)

    def bowl(self, slot, rings, brim, inside=None, even=1, fits=False, longest=None, from_below=False, spread=.7, ease=None):
        """A closed part of rings as in basin, whose outside may bulge and have steps, and which may be deep and of any outline.
        One image goes around the outside, follows its surface up, and meets itself at the back, so it is a little wider or narrower than it should be. From ring number
        brim on another one lies on the top from above. inside = number of the ring at which the hollow begins, whose image is laid on it from its lowest place
        outward, a little too small there and too large above: the seat hides where it meets the one on the rim. Without it, the upper image begins on the last
        ring and runs on over everything up to ring brim: for a part without a hollow, or with one that isn't deep. There it gets wider than it should be
        toward the rim, so even = a size for all of it, a little below 1.
        fits = the upper image is turned and moved so that it meets the other one in the middle of the front without a seam. Toward the sides they drift apart.
        For parts on which ring brim is seen.
        longest = faces are not wider than that, in meters. Where a part gets narrower, so does the image, and then its lines bend at the diagonal of each
        face, by as much as the face is wide.
        from_below = no image goes around: what is below ring brim looks down, and an image lies on it from there.
        spread = see unrolled_outward; less for a narrow rim around a round basin, if the export finds mirrored triangles.
        ease = number of a ring above brim: between them the image is eased, so that the one on top can run on far down the outside, for a part that stands or
        hangs free. With brim = 0 it covers everything but the lower side, and no images meet where it can be seen.
        Returns of how many faces its end on the last ring is made; they are the last ones of the mesh."""
        rings = self.from_back(self.split(rings, longest) if longest else rings)
        self.slot = slot
        count, last = len(rings[0][0]), len(rings) - 1
        length = lambda points: sum((q - p).length for p, q in zip(points, points[1:] + points[:1]))
        widest, run, up = max((points for points, _ in rings), key=length), [0.], [0.]
        for p, q in zip(widest, widest[1:] + widest[:1]):
            run.append(run[-1] + (q - p).length)
        run = [r * max(1, round(run[-1])) / run[-1] for r in run]
        for (a, _), (b, _) in zip(rings, rings[1:]):
            up.append(up[-1] + sum((q - p).length for p, q in zip(a, b)) / count)
        laid = {n: [p * even for p in ring] for n, ring in self.unrolled_outward(rings, range(last if inside is None else inside, brim - 1, -1), spread).items()}
        if ease is not None:
            laid.update(self.eased(rings, laid[ease], range(ease, brim - 1, -1)))
        below = self.unrolled_outward(rings, range(brim + 1), spread) if from_below else {}
        if fits:
            laid = self.fitted(laid, rings[brim][0], laid[brim], run, up[brim])
        if inside is not None:
            center = sum(rings[last][0], Vector()) / count
            toward = [(p - center).normalized() for p in rings[last][0]]
            far = {last: [(p - center).length for p in rings[last][0]]}
            for n in range(last - 1, inside - 1, -1):
                far[n] = [far[n + 1][i] + (rings[n][0][i] - rings[n + 1][0][i]).length for i in range(count)]
            shrink = math.sqrt(length(rings[inside][0]) / (2 * math.pi * sum(far[inside]) / count))

        def close(ring, normal, places):
            """The flat end at a ring. With added corners it is made from its middle: they lie on straight lines, between which faces would have no area."""
            points, mark = ring
            if not longest:
                self.face(points, normal, [mark] * count, lambda p, i: places[i])
                return
            middle, place = sum(points, Vector()) / count, sum((Vector(p[:2]) for p in places), Vector((0, 0))) / count
            for i in range(count):
                j = (i + 1) % count
                self.face([points[i], points[j], middle], normal, [mark, mark, NONE], lambda p, k: (places[i], places[j], place)[k])

        close(rings[0], -Z, [self.above(p, -Z, X, (0, 0)) for p in rings[0][0]])
        for n, ((low, m0), (high, m1)) in enumerate(zip(rings, rings[1:])):
            for i in range(count):
                j = (i + 1) % count
                corners = [(n, i), (n, i + 1), (n + 1, i + 1), (n + 1, i)]
                normal = (low[j] - low[i] + high[j] - high[i]).cross(high[i] - low[i] + high[j] - low[j])
                if n < brim and from_below:
                    places = [self.above(below[m][k % count], -Z, X, (0, 0)) for m, k in corners]
                elif n < brim:
                    places = [(run[k], up[m]) for m, k in corners]
                elif inside is None or n < inside:
                    places = [laid[m][k % count][:2] for m, k in corners]
                else:
                    places = [(toward[k % count] * far[m][k % count] * shrink)[:2] for m, k in corners]
                self.face([rings[m][0][k % count] for m, k in corners], normal, [m0, m0, m1, m1], lambda p, k: places[k])
        close(rings[last], Z, [(laid[last][i] if inside is None else toward[i] * far[last][i] * shrink)[:2] for i in range(count)])
        self.rounded(rings)
        return count if longest else 1

    def drape(self, slot, rings, top, below=1, is_loop=False):
        """A flat, closed part of rings around Z, as in basin: over the outside up and inward on top. The image lies on ring number top from above and goes on
        from there over all edges, down to ring number below. What is under that looks down and has an image of its own.
        A loop has a hole: its last ring is inside below, and joins the first one."""
        self.slot = slot
        count = len(rings[0][0])
        laid = {**self.unrolled(rings, range(top, below - 2 if below else -1, -1), 1), **self.unrolled(rings, range(top, len(rings)), -1)}
        pairs = list(zip(range(len(rings)), range(1, len(rings)))) + ([(len(rings) - 1, 0)] if is_loop else [])
        for a, b in pairs:
            (low, m0), (high, m1) = rings[a], rings[b]
            is_below = b < below or b == 0
            for i in range(count):
                j = (i + 1) % count
                corners = [(a, i), (a, j), (b, j), (b, i)]
                points = [rings[r][0][n] for r, n in corners]
                normal = (low[j] - low[i] + high[j] - high[i]).cross(high[i] - low[i] + high[j] - low[j])
                places = [self.above(p, -Z, X, (0, 0)) for p in points] if is_below else [self.above(laid[r][n], Z, X, (0, 0)) for r, n in corners]
                self.face(points, normal, [m0, m0, m1, m1], lambda p, k: places[k])
        if not is_loop:
            self.face(rings[0][0], -Z, [rings[0][1]] * count, lambda p, i: self.above(p, -Z, X, (0, 0)))
            self.face(rings[-1][0], Z, [rings[-1][1]] * count, lambda p, i: self.above(laid[len(rings) - 1][i], Z, X, (0, 0)))
        self.rounded(rings, is_loop)

    def tiled_box(self, slot, low, high):
        """A box covered with tiles. The image begins at the lower corner at the back on the +X side, goes around the box, and from the front on over the top.
        So no tile is cut when the sides are whole numbers of tiles long. The narrow bevel at each edge lies on the joint between two tiles."""
        self.slot = slot
        wide, deep, c, dirt = high.x - low.x, high.y - low.y, .001, .05  # dirt = height up to which it gathers above the floor
        # Around the box from above, counterclockwise: each side with both its ends, and how far they are along the image.
        corners = [Vector((high.x, low.y, 0)), Vector((high.x, high.y, 0)), Vector((low.x, high.y, 0)), Vector((low.x, low.y, 0))]
        sides, run = [], 0
        for n, (p, q) in enumerate(zip(corners, corners[1:] + corners[:1])):
            way, length = (q - p).normalized(), (q - p).length
            sides.append((p + way * c, q - way * c, Vector((way.y, -way.x, 0)), run + c, run + length - c))
            run += length
        flat = lambda points, normal, marks, places: self.face(points, normal, marks, lambda p, i: places[i])
        top = high.z - c
        for n, (p, q, out, u0, u1) in enumerate(sides):
            for z0, z1, mark in ((low.z, low.z + dirt, CORNER), (low.z + dirt, top, NONE)):
                flat([p + Z * z0, q + Z * z0, q + Z * z1, p + Z * z1], out, [mark, mark, NONE, NONE], [(u0, z0), (u1, z0), (u1, z1), (u0, z1)])
            flat([p + Z * top, q + Z * top, q - out * c + Z * high.z, p - out * c + Z * high.z], out + Z, [EDGE] * 4, [(u0, top), (u1, top), (u1, high.z), (u0, high.z)])
            after, _, beside, u2, _ = sides[(n + 1) % 4]
            u2 = u2 if n < 3 else run + c
            for z0, z1 in ((low.z, low.z + dirt), (low.z + dirt, top)):
                flat([q + Z * z0, after + Z * z0, after + Z * z1, q + Z * z1], out + beside, [EDGE] * 4, [(u1, z0), (u2, z0), (u2, z1), (u1, z1)])
            flat([q + Z * top, after + Z * top, q - out * c + Z * high.z], out + beside + Z, [EDGE] * 3, [(u1, top), (u2, top), (u1 + c, high.z)])
        from_front = lambda p, i: (deep + high.x - p.x, high.z + high.y - p.y)
        around = [p - out * c for p, _, out, _, _ in sides]
        self.face([p + Z * high.z for p in around], Z, [NONE] * 4, from_front)
        self.face([p + Z * low.z for side in sides for p in side[:2]], -Z, [NONE] * 8, lambda p, i: self.above(p, -Z, X, (0, 0)))

    def profile(self, slot, outline, steps):
        """A flat, closed part that looks along +Y, such as a plate on a wall: a rectangle whose edge follows steps, from the back over the front and into a
        cutout, if there is one. outline = (x0, x1, z0, z1); steps = (how much larger than it, Y, mark). One image lies on the front and goes on over all edges."""
        self.slot = slot
        x0, x1, z0, z1 = outline
        ring = lambda more, y: [Vector((x1 + more, y, z0 - more)), Vector((x1 + more, y, z1 + more)), Vector((x0 - more, y, z1 + more)), Vector((x0 - more, y, z0 - more))]
        # How much larger the outline is on the image, where all steps lie in one plane. The foremost ring is where it is.
        top = max(range(len(steps)), key=lambda n: steps[n][1])
        length = lambda a, b: math.hypot(a[0] - b[0], a[1] - b[1])
        laid = [steps[top][0] + (1 if n < top else -1) * sum(length(a, b) for a, b in zip(steps[min(n, top):max(n, top)], steps[min(n, top) + 1:max(n, top) + 1])) for n in range(len(steps))]
        on_image = lambda n: [(-p.x, p.z) for p in ring(laid[n], 0)]
        for n, ((m0, y0, a), (m1, y1, b)) in enumerate(zip(steps, steps[1:])):
            low, high, places = ring(m0, y0), ring(m1, y1), (on_image(n), on_image(n + 1))
            for i, out in enumerate((X, Z, -X, -Z)):
                j = (i + 1) % 4
                where = [places[0][i], places[0][j], places[1][j], places[1][i]]
                self.face([low[i], low[j], high[j], high[i]], out * (y1 - y0) - Y * (m1 - m0), [a, a, b, b], lambda p, k: where[k])
        self.face(ring(*steps[0][:2]), -Y, [steps[0][2]] * 4, lambda p, i: self.above(p, -Y, X, (0, 0)))
        self.face(ring(*steps[-1][:2]), Y, [steps[-1][2]] * 4, lambda p, i: on_image(len(steps) - 1)[i])

    def sheet(self, slot, path, half, thick, start=(0, 0), wide=X):
        """A bent sheet, as wide as twice half along wide. path = the middle of it, across that. The image begins at the lower or back side."""
        self.slot, rings = slot, []
        ways = [(b - a).normalized() for a, b in zip(path, path[1:])]
        for n, p in enumerate(path):
            along = (ways[max(n - 1, 0)] + ways[min(n, len(ways) - 1)]).normalized()
            up = wide.cross(along) * thick / 2
            rings.append([p - wide * half - up, p + wide * half - up, p + wide * half + up, p - wide * half + up])
        self.round = True
        self.loft(rings, ways[0], start, 0, has_ends=False)
        for ring, outward in ((rings[0], -ways[0]), (rings[-1], ways[-1])):  # it may end in any direction
            self.add(ring, outward, wide, start)
        self.round = False


def pan(shape, parts, back, foot, waist):
    """The ceramic bowl, in one piece from its foot over the rim down to the outlet, and the water in it. back = its end behind.
    foot, waist = rings below the rim, each as (half width, back, front, radius of the corners, height, mark)."""
    ring = lambda half, y0, y1, corner, z, mark=NONE, length=None: egg(parts, half, y0, y1, corner, length or min(.24, (y1 - y0) * .55), z, mark)
    rings = [ring(*place) for place in foot + waist]
    rings += [ring(*place) for place in (
        (.170, back, .335, .04, .362), (.1755, back, .3425, .04, .385),
        (.1765, back, .3435, .04, .393, EDGE), (.1745, back + .002, .3415, .04, .3985, EDGE), (.170, back + .006, .337, .04, RIM))]
    brim, inside = len(rings) - 3, len(rings)
    hollow = lambda half, y0, y1, z, mark=NONE: egg(parts, half, y0, y1, half * .93, (y1 - y0) * .5, z, mark)
    rings += [hollow(*place) for place in (
        (.122, -.061, .287, RIM), (.117, -.056, .282, .396, EDGE), (.113, -.052, .275, .37), (.107, -.047, .262, .325), (.094, -.04, .23, .27),
        (.076, -.033, .185, .225), (.062, -.028, .148, WATER, CORNER), (.049, -.022, .1, .14), (.036, -.014, .065, .1))]
    end = shape.bowl('body', rings, brim, inside, fits=True, longest=LONGEST)
    shape.slots[-end:] = ['hole'] * end  # what is seen of the outlet: the last ring
    # The water ends inside the ceramic, so no gap can show. The outside may have a ring at this height as well.
    around = next(points for points, _ in rings[inside:] if abs(points[0].z - WATER) < 1e-6)
    center = sum(around, Vector()) / len(around)
    shape.slot = 'water'
    shape.order[len(shape.faces)] = 0
    shape.panes.append(len(shape.faces))
    shape.face([center + (p - center) * 1.02 for p in around], Z, [NONE] * len(around), lambda p, i: shape.above(p, Z, X, (0, 0)))


def seat(shape, parts, hinge_slot):
    """The ring that lies on the rim, and what the lid turns in: beside each of its barrels two short ones on feet."""
    out = lambda d, z, mark=NONE: egg(parts, .182 - d, -.096 + d, .3495 - d, .05, .24 - d, z, mark)
    inner = lambda d, z, mark=NONE: egg(parts, .106 + d, -.045 - d, .266 + d, .098 + d, .155 + d, z, mark)
    low, high = RIM + .0004, RIM + .0178
    shape.drape('seat', [out(.004, low, CORNER), out(0, low + .004), out(0, high - .006, EDGE), out(.0035, high - .0015, EDGE), out(.012, high), inner(.012, high),
                         inner(.0035, high - .0015, EDGE), inner(0, high - .006, EDGE), inner(.003, low, CORNER)], 4, is_loop=True)
    for side in (-1, 1):
        for way in (-1, 1):
            a, b = sorted((side * BARREL_AT + way * (BARREL_WIDE + .0008), side * BARREL_AT + way * (BARREL_WIDE + .0128)))
            shape.lathe(hinge_slot, [(0, a, NONE), (BARREL, a, EDGE), (BARREL, b, EDGE), (0, b, NONE)], 12, HINGE, X, seam=-Z)
            shape.beam(hinge_slot, (a + .0004, HINGE.y - .0085, RIM - .002), (b - .0004, HINGE.y + .0085, HINGE.z), 2, -Y)


def barrels(shape, slot):
    """The parts of a lid that turn around the axis, which is at the origin, with a short arm to it."""
    for side in (-1, 1):
        a, b = side * BARREL_AT - BARREL_WIDE, side * BARREL_AT + BARREL_WIDE
        shape.lathe(slot, [(0, a, NONE), (BARREL, a, EDGE), (BARREL, b, EDGE), (0, b, NONE)], 12, axis=X, seam=-Z)
        shape.beam(slot, (a + .003, .002, -.0075), (b - .003, .03, .0065), 1, -Z)


def lid(shape, low, high):
    """A lid of plastic: slightly arched, and hollow below, with a rim that goes around."""
    ring = lambda d, z, mark=NONE: egg(FINE, high.x - d, .0125 + d, high.y - d, .05 - min(d, .02), .24 - d, z, mark)
    shape.drape('body', [ring(.016, .004, CORNER), ring(.0125, -.004), ring(.0095, low.z, EDGE), ring(.003, low.z, EDGE), ring(0, low.z + .0035, EDGE), ring(.0012, .003), ring(.0055, .0085, EDGE),
                         ring(.013, .0115), ring(.035, .0142), ring(.07, high.z)], 7, 4)
    barrels(shape, 'body')


def wooden_lid(shape, low, high):
    """A lid of wood: a flat board with rounded edges. The first and the last ring keep both sides flat up to the edge: without them, the shading of the edge
    would reach across the whole board."""
    ring = lambda d, z, mark=NONE: egg(FINE, high.x - d, .0125 + d, high.y - d, .05, .24 - d, z, mark)
    shape.drape('body', [ring(.014, low.z), ring(.006, low.z), ring(.0015, low.z + .002, EDGE), ring(0, low.z + .006, EDGE), ring(0, high.z - .006, EDGE), ring(.0015, high.z - .002, EDGE), ring(.006, high.z), ring(.014, high.z)], 6, 2)
    barrels(shape, 'metal')


def low_cistern(shape, low, high):
    """A bowl on the floor whose rim goes on to the back, a ceramic cistern on it, its lid, and a knob to pull."""
    pan(shape, FINE, low.y + .012, *STANDING)
    top, middle = high.z - .022, (low.y + OPEN_LID) / 2
    deep = OPEN_LID - middle
    shape.shift = Vector((0, middle, 0))
    shape.basin('body', [oblong(.176, deep - .011, .03, RIM - .001, CORNER), oblong(.179, deep - .008, .03, RIM + .012), oblong(.187, deep - .004, .03, top - .024), oblong(.187, deep - .004, .03, top - .0235)])
    shape.basin('body', [oblong(high.x - .006, deep - .006, .028, top - .025, CORNER), oblong(high.x, deep, .032, top - .022, EDGE), oblong(high.x, deep, .032, top - .009), oblong(high.x - .002, deep - .002, .031, top - .0035, EDGE),
                         oblong(high.x - .007, deep - .007, .029, top - .0008, EDGE), oblong(high.x - .02, deep - .02, .025, top)])
    shape.lathe('knob', [(0, top - .001, NONE), (.021, top - .001, CORNER), (.021, top + .0015, EDGE), (.019, top + .003, EDGE), (.0085, top + .0035, CORNER), (.0085, top + .009, CORNER), (.018, top + .0115, EDGE),
                         (.0195, top + .015, EDGE), (.018, high.z - .0015, EDGE), (.013, high.z, NONE), (0, high.z, NONE)], 18, flat=True, seam=-Z)
    shape.shift = Vector()
    seat(shape, FINE, 'seat')


def flush_plate(shape, wall, across, up):
    """A plate with two buttons that looks along +Y. The buttons lie in one cutout of the plate, level with its surface, with a narrow groove around each.
    Who looks at it has the larger one on the left. wall = Y of the surface it is on; across, up = where it begins and ends along X and Z."""
    surface, floor, frame, groove, edge = wall + .006, wall + .001, .008, .002, .0007  # edge = width of the bevels
    (x0, x1), (z0, z1) = across, up
    shape.profile('plate', (x0, x1, z0, z1), [(0, wall - .002, NONE), (0, surface - .0012, EDGE), (-.0012, surface, EDGE), (edge - frame, surface, EDGE), (-frame, surface - edge, EDGE), (-frame, floor, CORNER)])
    shape.slots[-1] = 'hole'  # the floor of the cutout: dark, as in a deep gap
    x0, x1, z0, z1 = x0 + frame + groove, x1 - frame - groove, z0 + frame + groove, z1 - frame - groove
    between = x0 + (x1 - x0 - groove) * .4
    for a, b in ((x0, between), (between + groove, x1)):
        shape.profile('plate', (a, b, z0, z1), [(0, floor - .0005, CORNER), (0, surface - edge, EDGE), (-edge, surface, EDGE)])


def enclosed(shape, low, high):
    """A bowl that hangs on a tiled box for the cistern, with a flush plate."""
    front = BOX
    pan(shape, FINE, front - .003, *HUNG)
    shape.tiled_box('box', low, Vector((high.x, front, high.z)))
    # Far above an open lid, which ends at 0.89 m.
    flush_plate(shape, front, (-.085, .085), (1.039, 1.147))
    seat(shape, FINE, 'seat')


def band(shape, z, back):
    """A ring around the pipe of a high cistern, and what holds it from behind."""
    r = PIPE + .0035
    shape.lathe('iron', [(PIPE - .001, z - .009, CORNER), (r, z - .009, EDGE), (r, z + .009, EDGE), (PIPE - .001, z + .009, CORNER)], 12, Y * PIPE_AT, is_loop=True)
    shape.beam('iron', (-.007, back, z - .007), (.007, PIPE_AT - PIPE + .002, z + .007), 1, -Z)


def high_cistern(shape, low, high, walls):
    """A bowl on a foot with a plinth, and high up a cistern of cast iron with its pipe, a lever and a chain. walls = the sides where a wall stands: with one
    behind it the cistern stands on brackets there, otherwise on two posts."""
    width, front = FOOT
    pan(shape, COARSE, low.y + .1, [(width, -.225, front, .03, 0, CORNER), (width, -.225, front, .03, .026, EDGE), (width - .004, -.221, front - .004, .03, .031, EDGE), (width - .017, -.21, front - .017, .03, .036, CORNER)],
        [(.088, -.2, .137, .03, .075), (.08, -.195, .134, .03, .14), (.09, -.205, .167, .035, .195), (.11, -.22, .214, .04, .235), (.135, -.238, .262, .04, .275), (.158, -.246, .312, .04, .325)])
    seat(shape, COARSE, 'metal')

    # The cistern: walls that lean out a little, with a raised band near each end, and a flat lid that lies over their edge.
    top, deep = high.z - .025, CISTERN_AT - low.y
    shape.shift = Vector((0, CISTERN_AT, 0))
    size = lambda z: .172 + .01 * (z - CISTERN) / (top - CISTERN)
    wall = lambda more, z, mark=NONE: oblong(size(z) + more, size(z) + more - .1 + .0085, .02, z, mark, 2)
    rings = [wall(-.014, CISTERN), wall(-.004, CISTERN + .003, EDGE), wall(0, CISTERN + .012)]
    for z in (CISTERN + .035, top - .075):
        rings += [wall(0, z, CORNER), wall(.0045, z + .003, EDGE), wall(.0045, z + .019, EDGE), wall(0, z + .022, CORNER)]
    shape.bowl('iron', rings + [wall(0, top - .022, CORNER), wall(0, top - .0215)], len(rings))
    shape.basin('iron', [oblong(high.x - .005, deep - .005, .02, top - .024, CORNER, 2), oblong(high.x, deep, .022, top - .021, EDGE, 2), oblong(high.x, deep, .022, top - .005, EDGE, 2), oblong(high.x - .004, deep - .004, .02, top - .0008, EDGE, 2),
                         oblong(high.x - .012, deep - .012, .018, top, NONE, 2)])
    shape.shift = Vector()

    # The pipe goes straight down and bends into the bowl, with a nut at the cistern and a collar at the bowl.
    into = Vector((0, low.y + .11, .35))
    corner = Vector((0, PIPE_AT, .35))
    shape.tube('iron', [Vector((0, PIPE_AT, CISTERN + .005)), *bend([corner + Z * .06, corner + Z * .02, corner + Y * .015, into], 5)], PIPE, 12, seam=-Y)
    shape.lathe('iron', [(0, CISTERN - .032, NONE), (.021, CISTERN - .032, EDGE), (.024, CISTERN - .029, EDGE), (.024, CISTERN - .006, NONE), (.027, CISTERN - .004, CORNER), (.027, CISTERN + .004, NONE), (0, CISTERN + .004, NONE)], 14, Y * PIPE_AT)
    shape.lathe('body', [(0, -.016, NONE), (.023, -.016, EDGE), (.0255, -.013, EDGE), (.0255, .008, CORNER), (0, .008, NONE)], 16, Vector((0, low.y + .1, .35)), Y, flat=True, seam=Y - Z)

    # What carries it.
    for side in (-1, 1):
        x = side * POSTS
        if 'back' in walls:
            shape.beam('iron', (x - .012, low.y, CISTERN - .17), (x + .012, low.y + .007, CISTERN + .001), 2, -Y)
            shape.beam('iron', (x - .01, low.y + .003, CISTERN - .011), (x + .01, -.175, CISTERN + .001), 1, Z)
            shape.tube('iron', [Vector((x, low.y + .0065, CISTERN - .15)), Vector((x, -.2, CISTERN - .006))], .0065, 8, seam=-Z)
        else:
            y = low.y + .026
            shape.beam('iron', (x - .011, low.y + .006, CISTERN - .013), (x + .011, -.175, CISTERN + .001), 1, Z)
            shape.lathe('iron', [(0, 0, NONE), (.026, 0, CORNER), (.026, .006, EDGE), (.0115, .012, CORNER), (.0115, CISTERN - .008, NONE), (0, CISTERN - .008, NONE)], 10, Vector((x, y, 0)), seam=-Y)
    if 'back' in walls:
        for z in (.72, 1.2):
            band(shape, z, low.y)
    else:
        y = low.y + .026
        for z in (.72, 1.2):
            shape.beam('iron', (-POSTS, y - .0045, z - .009), (POSTS, y + .0045, z + .009), 0, -Y)
            band(shape, z, y)

    # A lever on the lid reaches over its front edge. A chain hangs from it, with a handle.
    x, end, z = .135, -.118, high.z - .008
    for side in (-1, 1):
        shape.beam('metal', (x + side * .0092 - .0034, CISTERN_AT - .012, top - .001), (x + side * .0092 + .0034, CISTERN_AT + .012, high.z), 2, -Y)
    shape.lathe('metal', [(0, -.013, NONE), (.004, -.013, EDGE), (.004, .013, EDGE), (0, .013, NONE)], 8, Vector((x, CISTERN_AT, z)), X, seam=-Z)
    shape.beam('metal', (x - .0045, CISTERN_AT - .05, z - .0045), (x + .0045, end + .006, z + .0045), 1, -Z)
    first, last, link = z, 1.1, .038
    count = round((first - last) / (link - .005))
    pitch = (first - last) / count
    shape.slot = 'metal'
    for n in range(count):
        up = first - pitch * n + (.004 if n else 0)
        wide, thin = (X, Y) if n % 2 else (Y, X)
        ring = lambda at: [Vector((x, end, at)) + wide * .0038 * a + thin * .0014 * b for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        shape.loft([ring(up - link), ring(up)], Z, (n * .13 % 1, up), -Y)
    shape.lathe('body', [(0, last - .1, NONE), (.008, last - .1, EDGE), (.0135, last - .095, EDGE), (.0155, last - .078, NONE), (.013, last - .045, NONE), (.0085, last - .018, NONE), (.0075, last - .002, EDGE), (0, last - .002, NONE)],
                12, Vector((x, end, 0)), seam=-Y)


def mat(shape, low, high, has_cutout=True):
    """A fluffy mat, with a round cutout at the back for the foot of a toilet, or without one."""
    half, back, front, corner, heel, lip = high.x, low.y, high.y, .07, .035, .012  # radius of the corners in front, of those at the back, and of those at the cutout
    cut, deep = FOOT[0] + .01, .09
    outline = []

    def arc(x, y, r, first, last, parts):
        for i in range(parts + 1):
            t = math.radians(first + (last - first) * i / parts)
            outline.append(Vector((x + r * math.cos(t), y + r * math.sin(t), 0)))
    if has_cutout:
        arc(cut + lip, back + lip, lip, 180, 270, 2)
    else:
        heel = corner
    arc(half - heel, back + heel, heel, 270, 360, 3 if has_cutout else 4)
    arc(half - corner, front - corner, corner, 0, 90, 4)
    arc(corner - half, front - corner, corner, 90, 180, 4)
    arc(heel - half, back + heel, heel, 180, 270, 3 if has_cutout else 4)
    if has_cutout:
        arc(-cut - lip, back + lip, lip, 270, 360, 2)
        for i in range(1, 9):  # half an ellipse
            t = math.pi * i / 9
            outline.append(Vector((-cut * math.cos(t), back + lip + (deep - lip) * math.sin(t), 0)))
    count = len(outline)

    def ring(inset, z, mark=NONE):
        points = []
        for i, p in enumerate(outline):
            a, b = [Vector((w.y, -w.x, 0)).normalized() for w in (p - outline[i - 1], outline[(i + 1) % count] - p)]
            points.append(p - (a + b) / (1 + a.dot(b)) * inset + Z * z)
        return points, mark
    shape.drape('body', [ring(.002, 0, CORNER), ring(0, .0045), ring(.0025, .0085, EDGE), ring(.0085, high.z)], 3)


BAR, BORE, CARDBOARD = .005, .02, .0015  # radius of the bar of a paper holder, radius of the hole of a roll without its tube, and how thick that is
AXIS = Vector((0, .06, .0045))  # the middle of the bar
ROLL = AXIS + Z * (BAR - BORE + CARDBOARD)  # the middle of a roll whose tube lies on the bar
TURN = .125  # meters of the image of cardboard that go around a tube, so that its spiral seam goes on where the image begins and ends


def paper_holder(shape, low, high):
    """A plate on the wall, a flap that covers a roll from above, and a round rod below it. The rod comes out of the plate on the right, seen from the
    front, through a small flange, and is bent to a bar in front, on which the roll hangs. On the left it ends, or no roll could be put on it."""
    axis = AXIS
    shape.beam('body', (low.x, 0, -.012), (high.x, .0065, high.z), 0, -Y)
    outer, thin = high.y - axis.y - .0006, .0012
    top = [axis + Y * y + Z * outer for y in (-.0555, -.025)]
    shape.sheet('body', top + [axis + (Y * math.sin(t) + Z * math.cos(t)) * outer for t in (math.radians(75 * i / 9) for i in range(10))], .0665, thin)
    out, turn, steps, end = .0595, .0085, 6, .058  # how far from the middle its side is, radius of its bend, and the steps of that; where the tip begins
    way = [axis + X * (turn - out - turn * math.cos(t)) + Y * (turn * math.sin(t) - turn) for t in (math.pi / 2 * i / steps for i in range(steps + 1))]
    shape.tube('body', [Vector((-out, .005, axis.z)), *way, axis + X * end], BAR, 18, seam=Z)  # the roll and the flap hide its upper side
    tip = [(BAR * math.cos(t), .0045 * math.sin(t), NONE) for t in (math.radians(20 * i) for i in range(5))]
    shape.lathe('body', [(0, -.0015, NONE), (BAR - .0001, -.0015, NONE), *tip, (0, tip[-1][1], NONE)], 18, axis + X * (end + .0001), X, seam=Z)  # begins in the rod
    shape.lathe('body', [(0, .005, NONE), (.0074, .005, CORNER), (.0074, .0076, EDGE), (.0062, .0089, EDGE), (0, .0089, NONE)], 16, Vector((-out, 0, axis.z)), Y, seam=Z)


def hanging_roll(shape, low, high):
    """A roll that hangs on the bar of a holder. Its pivot is the middle of its tube."""
    r, bore, half, middle, sides = .046, BORE, .05, Vector(), 32
    shape.lathe('paper', [(bore, -half, CORNER), (r - .001, -half, EDGE), (r, .001 - half, EDGE), (r, half - .001, EDGE), (r - .001, half, EDGE), (bore, half, CORNER)], sides, middle, X, seam=-Y, is_loop=True)
    shape.lathe('tube', [(bore - CARDBOARD, -half - .0004, EDGE), (bore + .0005, -half - .0004, NONE), (bore + .0005, half + .0004, NONE), (bore - CARDBOARD, half + .0004, EDGE)], 20, middle, X, seam=Z, turn=TURN, is_loop=True)
    # The last sheet comes from the back of the roll over its top, leaves it in front and hangs down. So its edge is at the back, where the seam of the roll is,
    # and the image runs on over all that can be seen from the front. Its bends lie on those of the roll, or the roll would show through.
    on_roll = [middle + (Y * math.cos(t) + Z * math.sin(t)) * (r + .0004) for t in (2 * math.pi * i / sides for i in range(sides // 2 + 2, -1, -1))]
    hang = [Vector((0, on_roll[-1].y + y, z)) for y, z in ((.0002, -.022), (-.0008, -.042), (-.0025, low.z + .0002))]
    shape.sheet('paper', (on_roll + hang)[::-1], half - .0005, .0006)


def empty_tube(shape, low, high):
    """The tube of a used up roll, on the bar of a holder. It hangs like the full one, so its pivot is the same."""
    r, half = BORE, .05
    shape.lathe('tube', [(r - CARDBOARD, -half, EDGE), (r, -half, EDGE), (r, half, EDGE), (r - CARDBOARD, half, EDGE)], 40, Vector(), X, seam=-Y, turn=TURN, is_loop=True)


def paper_roll(shape, low, high):
    """A full roll that stands on one of its ends. The loose end of the paper is at the back, where it covers the seam of the roll."""
    thin, bore, sides = .0006, .02, 32
    r, middle = high.x - thin - .0002, Z * high.z / 2
    half = high.z / 2
    shape.lathe('paper', [(bore, -half, CORNER), (r - .001, -half, EDGE), (r, .001 - half, EDGE), (r, half - .001, EDGE), (r - .001, half, EDGE), (bore, half, CORNER)], sides, middle, Z, seam=-Y, is_loop=True)
    shape.lathe('tube', [(bore - .0015, .0004 - half, EDGE), (bore + .0005, .0004 - half, NONE), (bore + .0005, half - .0004, NONE), (bore - .0015, half - .0004, EDGE)], 20, middle, Z, seam=-Y, turn=TURN, is_loop=True)
    # It comes out of the roll, so that only its edge can be seen, and bends where the roll does.
    around = [middle + (X * math.sin(t) - Y * math.cos(t)) * (r + out) for t, out in ((2 * math.pi * n / sides, out) for n, out in ((-3, -.0012), (-2, .0002), (-1, .0003), (0, .0003), (.5, .0004)))]
    shape.sheet('paper', around, half - .0008, thin, wide=Z)


def shape_of(model_id, shape, low, high, needed):
    """Makes the shape of a model. needed = its needsWalls, as in bath_parts.py."""
    name = model_id.split('/')[-1]
    if name.startswith('toiletmat_whole'):
        mat(shape, low, high, has_cutout=False)
    elif name.startswith('toilet_highcistern'):
        high_cistern(shape, low, high, {'back'} if needed == 'YMinus' else set())
    else:
        {'toilet': low_cistern, 'toilet_enclosed': enclosed, 'toilet_lid': lid, 'toilet_lid_wood': wooden_lid, 'toiletmat': mat, 'toiletmat_narrow': mat, 'paperholder': paper_holder, 'paperroll': paper_roll,
         'paperroll_hung': hanging_roll, 'paperroll_tube': empty_tube}[name](shape, low, high)


def build(theme, model_id):
    """Makes one model."""
    catalog, key, asset = load(theme, model_id)
    shape = Toilet()
    shape_of(model_id, shape, Vector(asset['box']['min']), Vector(asset['box']['max']), asset.get('needsWalls', ''))
    for part in asset.get('movingParts', []):
        assert (Vector(part['position']) - HINGE).length < 1e-6, f'the lid of {key} turns somewhere else'
    for hold in asset.get('holds', []):
        assert (Vector(hold['position']) - ROLL).length < 1e-6, f'the bar of {key} holds the roll somewhere else'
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
