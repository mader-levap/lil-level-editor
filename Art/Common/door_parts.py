"""Makes the models of doors: frame, lining, threshold, leaf and handle, each from its size in the catalog of its theme.

One script for all, like window_parts.py, whose Mesh, load and store it uses. A new door in the catalog needs a .blend made by "new" and a run of
this script. It replaces the mesh in the .blend and shows the shared material there. Don't run it for a .blend that was changed by hand.
Nothing here is random.

Usage, from the root of the editor repository, with the theme and the ids of the models:
  blender --background --factory-startup --python-exit-code 1 --python Art/Common/door_parts.py -- Home doors/home/frame doors/home/leaf
Then export each: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export doors/home/frame --catalog Home

What a model is follows from its asset: an Opening is a frame, a Seam a threshold, a part with the tag t.door.leaf a leaf, and parts named .handle
and .lining are what they say. A leaf with the slot "grille" is a plain board with a grille, any other has two panels. With the slot "glass", the
first also has a small window, and the upper panel of the other is a pane. A handle with the slot
"keyhole" has keyholes, any other a knob in front and a slotted disc at the back. A model whose box is at -X is a mirrored twin: only its shape is
mirrored, never the images on it. Images run on over the edges of everything that is one piece, and begin and end where nobody looks: levers toward the
leaf, plates on it, and the leaf at the edge between its narrow side and its back. Only boards that meet have images of their own, for the sake of the grain.
Wear follows it too. Corruption must not break there, so it has coordinates of its own: around the whole leaf, over its moldings and panels, from the hinges to the
hinges; from the front over all boards of the frame; and along the lining. Vertex colors are those of window_parts.py: red at edges, green in corners.
"""
import math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from window_parts import CORNER, EDGE, GLASS, GLASS_INSET, MARK_REACH, Mesh, Vector, X, Y, Z, load, store

NONE = (0, 0)
# Meters.
WALL = .15  # thickness of the wall in which stretched parts have their real proportions; inner walls have 0.12 or 0.2
WIDTH, STEP = .84, .015  # size of the gap in which a threshold has its real proportions
DROP = .02  # how far the sides of frame and lining go down below their box, to the floor
FRAME_BEVEL, LEAF_BEVEL = .003, .002
LOCK_SLANT = .003  # how much narrower the leaf gets at the lock toward its back, so that it turns without touching the lining
STILE, BOTTOM_RAIL, LOCK_RAIL, TOP_RAIL = .11, .2, (.86, 1.), .13  # flat strips of a leaf around its panels; the lock rail from where to where
# A panel from its edge inward: how far, how deep, and the mark for wear there.
MOLDING = [(0, 0, EDGE), (.007, .006, CORNER), (.02, .006, CORNER), (.032, .002, EDGE), (.032 + MARK_REACH, .002, NONE)]
GLASS_RAIL = (.6, .7)  # the rail between a panel and the pane above it, from where to where
# The same around glass; where None is, the wood ends in the middle of the leaf, inside the pane.
GLASS_MOLDING = [(0, 0, EDGE), (.007, .006, CORNER), (.014, .006, EDGE), (.02, None, CORNER)]
GRILLE = (.17, .57, .12, .22)  # from where to where, along X and Z
WINDOW = (.3, 1.4, 1.8)  # width of a small window in the middle of the leaf, and from where to where it goes
RIM, RIM_INSET = .008, .001  # width of the grille's rim, and how far it lies behind the faces of the leaf
SLATS, SLAT = 6, .0025  # their number and thickness
PLATE, PLATE_ROUND, PLATE_RIM = .003, .008, .0008  # thickness of a plate, radius of its corners, and how much its edge is broken
PLATE_WIDTH, PLATE_HEIGHT, PLATE_TOP, LOCK_DROP = .04, .19, .05, .07  # size; from the bar up to its end; from the bar down to the lock
BAR, LEVER_HEIGHT, LEVER_DEPTH, LEVER_RIM = .008, .02, .012, .003  # radius of the bar; section of the lever, and how far its ends are rounded
HOLE = .002  # depth of a keyhole
TURNS = 12  # sides of round parts
WRAP = 1.5  # size of the images of corruption. An image that goes around a multiple of it meets itself


class Part(Mesh):
    """A mesh with slots, whose shape can be mirrored to -X."""

    def __init__(self, slot, mirrored):
        super().__init__()
        self.slot, self.slots, self.round, self.side = slot, [], False, Vector((-1 if mirrored else 1, 1, 1))

    def add(self, points, normal, along, start, scale=1, marks=None, laid=None, corruption=None):
        """As in Mesh, for the slot that is set now. The coordinates on the image follow from the mirrored points, so they are never mirrored."""
        before = len(self.faces)
        super().add([p * self.side for p in points], normal * self.side, along * self.side, start, scale, marks,
                    laid and ([p * self.side for p in laid[0]], laid[1] * self.side), corruption)
        if len(self.faces) > before:
            self.slots.append(self.slot)
            if self.round:
                self.smooth.add(before)

    def strip(self, rows, normals, along, start=(0, 0), marks=None):
        """Faces between rows of equally many points, which go around something. The image goes on from face to face."""
        run = start[0]
        for i, normal in enumerate(normals):
            low, high = rows[i], rows[i + 1]
            grain = along - normal * along.dot(normal)
            across = (grain * self.side).normalized().cross((normal * self.side).normalized())
            width = ((high[0] - low[0]) * self.side).dot(across)
            for k in range(len(low) - 1):
                self.add([low[k], low[k + 1], high[k + 1], high[k]], normal, along, (run - (low[0] * self.side).dot(across), start[1]),
                         marks=marks and [marks[i][k], marks[i][k + 1], marks[i + 1][k + 1], marks[i + 1][k]])
            run += width

    def rod(self, start, along, first, second, radii, rings, offset, seam):
        """A round or oval bar with closed ends. first, second, radii = its section; rings = places along it as (distance, how much thinner).
        seam = the side, as a direction, where the image begins and ends."""
        a, b = radii
        angles = [2 * math.pi * i / TURNS for i in range(TURNS + 1)]
        # Equal turns of the surface, not of the angle, so an oval looks as round as a circle.
        size = [math.hypot(a * math.cos(t), b * math.sin(t)) for t in angles]
        rows = [[start + along * at + first * (math.cos(t) * (a * a / s - less)) + second * (math.sin(t) * (b * b / s - less)) for at, less in rings]
                for t, s in zip(angles, size)]
        self.round = True
        self.loft([[row[k] for row in rows[:-1]] for k in range(len(rings))], along, offset, seam, has_ends=False)
        self.round = False
        for end, normal in ((0, -along), (-1, along)):
            self.add([row[end] for row in rows[:-1]], normal, first, offset)

    def plate(self, place, outward, outline, rim, thickness, offset, hole=None, depth=HOLE, bottom=None):
        """A flat piece that lies on the leaf. place = gives the point for (x, z, distance from the leaf). outline, hole = points around it, as (x, z),
        starting at the top and symmetric to the middle between left and right. depth, bottom = of the hole: how deep it is, and its slot.
        The image lies on its face and goes on around its edges."""
        outer = outline(0)
        rings = [[place(*p, 0) for p in outer], [place(*p, thickness - rim) for p in outer], [place(*p, thickness) for p in outline(rim)]]
        count = len(outer)
        side = [place(*outer[(i + 1) % count], 0) - place(*outer[i], 0) for i in range(count)]
        out = [s.cross(outward) for s in side]
        center = sum(rings[0], Vector()) / count
        out = [(n if n.dot(p - center) > 0 else -n).normalized() for n, p in zip(out, rings[0])]
        laid = self.unfolded(rings, outward)
        for r in (0, 1):
            self.round = r == 0
            for i in range(count):
                j = (i + 1) % count
                corners = [(r, i), (r, j), (r + 1, j), (r + 1, i)]
                self.add([rings[m][n] for m, n in corners], out[i] + outward * r, Z, offset, marks=[EDGE] * 4 if r else None, laid=([laid[m][n] for m, n in corners], outward))
        self.add(rings[0], -outward, Z, offset)
        if not hole:
            self.add(rings[2], outward, Z, offset)
            return
        # Two halves, left and right of the hole.
        top, low = [place(*p, thickness) for p in hole], [place(*p, thickness - depth) for p in hole]
        half, middle = count // 2, len(hole) // 2
        self.add(rings[2][:half + 1] + top[:middle + 1][::-1], outward, Z, offset)
        self.add(rings[2][half:] + rings[2][:1] + top[:1] + top[middle:][::-1], outward, Z, offset)
        # A keyhole isn't convex, but its corners go around it all the same, so the first side tells where the inside is.
        turn = 1 if (top[1] - top[0]).cross(outward).dot(top[middle] - top[0]) > 0 else -1
        for i in range(len(hole)):
            j = (i + 1) % len(hole)
            self.add([top[i], top[j], low[j], low[i]], (top[j] - top[i]).cross(outward) * turn, outward, offset)
        before, self.slot = self.slot, bottom or self.slot
        self.add(low, outward, Z, offset)
        self.slot = before


def frame(part, asset):
    """Boards at the sides and on top that lie on the wall. It is symmetric, and its outer edge is straight and closed."""
    clear, edge = asset['clear'], asset['frame']
    w, front = edge['minU'], asset['frameProtrusion']
    back, b = front - asset['depth'], FRAME_BEVEL
    assert edge['maxU'] == w and edge['maxV'] == w and edge['minV'] == 0, 'boards of different width need other joints'
    profile = [(0, back, CORNER), (0, front - b, EDGE), (b, front, EDGE), (b + MARK_REACH, front, NONE), (w - b - MARK_REACH, front, NONE), (w - b, front, EDGE),
               (w, front - b, EDGE), (w, back, CORNER)]
    width, height = clear['width'] + 2 * w, clear['height'] + w + DROP
    part.ring(width, height, profile, 'rtl')

    def place(p):
        """Corruption lies on the front of all boards. Over the edges it goes on away from them, from corners in both directions."""
        over, x, z = front - p.y, p.x, p.z
        if over > 1e-6:
            over += b * (math.sqrt(2) - 2)  # over the broken edge it is shorter than along both sides of it
            x += sum(way * over for at, way in ((0, -1), (w, 1), (width - w, -1), (width, 1)) if abs(x - at) < 1e-6)
            z += sum(way * over for at, way in ((height - w, -1), (height, 1)) if abs(z - at) < 1e-6)
        return -x, z
    part.corruption = {number: [place(part.points[corner]) for corner in face] for number, face in enumerate(part.faces)}
    part.points[:] = [p - Z * DROP for p in part.points]


def lining(part, asset, opening):
    """Boards as wide as those of the frame, from one side of the wall to the other. The model is 1 m deep and gets stretched."""
    clear, w, half = opening['clear'], opening['frame']['minU'], WALL / 2
    part.ring(clear['width'] + 2 * w, clear['height'] + w + DROP, [(0, -half, NONE), (0, half, NONE), (w, half, NONE), (w, -half, NONE)], 'rtl')
    top, right = clear['height'] + DROP, clear['width'] + w  # Z and X of the inner faces, the only ones that are seen

    def along(p, points):
        """Corruption runs up one side, along the top and down the other."""
        return p.z if all(q.x < w + 1e-6 for q in points) else top + right - w + top - p.z if all(q.x > right - 1e-6 for q in points) else top + p.x - w
    for number, face in enumerate(part.faces):
        points = [part.points[corner] for corner in face]
        if all(w - 1e-6 < p.x < right + 1e-6 and p.z < top + 1e-6 for p in points):
            part.corruption[number] = [(-p.y, along(p, points)) for p in points]
    part.points[:] = [Vector((p.x, p.y / WALL, p.z - DROP)) for p in part.points]


def threshold(part, asset):
    """A flat board. The model is a cube of 1 m and gets stretched."""
    half = WALL / 2
    profile = [(0, -half, CORNER), (0, half, CORNER), (STEP, half, EDGE), (STEP, half - MARK_REACH, NONE), (STEP, MARK_REACH - half, NONE), (STEP, -half, EDGE)]
    part.bar(0, profile, Vector(), X, Z, WIDTH, False, False)
    part.points[:] = [Vector((p.x / WIDTH, p.y / WALL, p.z / STEP)) for p in part.points]


def leaf(part, asset):
    """A board with panels, panes or a grille in it, from the hinges at X = 0. Both faces are cut in the same way, and the edges join them.
    Corruption runs around it: from the back edge at the hinges over the narrow side there, the front, the lock and the back. Above and below, that of the front
    goes on up to the back."""
    low, high = asset['box']['min'], asset['box']['max']
    width, height, back, front = high[0] - low[0], high[2], low[1], high[1]
    m, b = MARK_REACH, LEAF_BEVEL
    has_grille, has_glass = [any(slot['slot'] == name for slot in asset['materialSlots']) for name in ('grille', GLASS)]
    panes = []
    if has_grille:
        x0, x1, z0, z1 = GRILLE
        panels, xs, zs = [(x0, x1, z0, z1)], [b, m, x0, x1, width - m, width - b], [b, m, z0, z1, height - m, height - b]
        if has_glass:
            panes = [((width - WINDOW[0]) / 2, (width + WINDOW[0]) / 2, *WINDOW[1:])]
            panels, xs, zs = panels + panes, sorted(xs + [*panes[0][:2]]), sorted(zs + [*panes[0][2:]])
    elif has_glass:
        x0, x1 = STILE, width - STILE
        panes = [(x0, x1, GLASS_RAIL[1], height - TOP_RAIL)]
        panels = [(x0, x1, BOTTOM_RAIL, GLASS_RAIL[0]), *panes]
        xs, zs = [b, m, x0, x1, width - m, width - b], [b, m, *panels[0][2:], *panels[1][2:], height - m, height - b]
    else:
        x0, x1 = STILE, width - STILE
        panels = [(x0, x1, BOTTOM_RAIL, LOCK_RAIL[0]), (x0, x1, LOCK_RAIL[1], height - TOP_RAIL)]
        xs, zs = [b, m, x0, x1, width - m, width - b], [b, m, *panels[0][2:], *panels[1][2:], height - m, height - b]
    ends = {'x': (xs[0], xs[-1]), 'z': (zs[0], zs[-1])}
    # The back is narrower at the lock.
    narrow = lambda x, slant: x - (LOCK_SLANT * slant if x > width - 2 * m else 0)

    def board(x, z, number):
        """Direction of the grain, and place on the image, of the board at a place of a face. Each board has its own. number = 0 in front, 1 at the back."""
        is_rail = not has_grille and x0 <= x < x1
        n = (1 + sum(top <= z for top in (panels[0][3], panels[-1][3])) if is_rail else 5 if x >= x1 and not has_grille else 0) + number * 7
        return X if is_rail else Z, (n * .37 % 1, n * .61 % 1)

    # How far it is over a broken edge, and over a narrow side with the first of its broken edges. Then the place of the back: around the leaf, X = 0 of its
    # back is this far from that of its front.
    fold, side = b * math.sqrt(2), b * math.sqrt(2) + front - back - 2 * b
    edge, at_lock = width - LOCK_SLANT * (front - back - b) / (front - back), width - b - LOCK_SLANT  # of the back: where its broken edge ends and begins
    around = width - b + side + at_lock + (edge - at_lock) * math.sqrt(2)
    length = around + 2 * (fold - b) + side - fold
    size = max(1, round(length / WRAP)) * WRAP / length
    size = size if .9 < size < 1.1 else 1

    def put(points, normal, grain, marks=None, laid=None, places=None, is_back=None):
        """Adds a face, and its place for corruption. grain = its direction, and place on the image. places = where the corners would be in the plane of the front
        or the back, if they are not there."""
        is_back = normal.y < 0 if is_back is None else is_back
        corruption = [(-part.side.x * size * (around - p.x if is_back else p.x), p.z) for p in places or points]
        part.add(points, normal, *grain, marks=marks, laid=laid, corruption=corruption)

    for y, normal, slant, number in ((front, Y, 0, 0), (back, -Y, 1, 1)):
        for i in range(len(xs) - 1):
            for k in range(len(zs) - 1):
                if any(p[0] <= xs[i] < p[1] and p[2] <= zs[k] < p[3] for p in panels):
                    continue
                corners = [(xs[i], zs[k]), (xs[i + 1], zs[k]), (xs[i + 1], zs[k + 1]), (xs[i], zs[k + 1])]
                marks = [EDGE if x in ends['x'] or z in ends['z'] else NONE for x, z in corners]
                put([Vector((narrow(x, slant), y, z)) for x, z in corners], normal, board(xs[i], zs[k], number), marks)
        for count, area in enumerate(panels):
            a, b1, c, d = area[0], area[2], area[1], area[3]
            beside = [board(at_x, at_z, number) for at_x, at_z in (((a + c) / 2, b1 - m), (c, (b1 + d) / 2), ((a + c) / 2, d), (a - m, (b1 + d) / 2))]
            if area in panes:
                molding = [(d, (front - back) / 2 if deep is None else deep, mark) for d, deep, mark in GLASS_MOLDING]
                panel(put, area, y, normal, count + 2 * number, beside, molding, False)
            elif not has_grille:
                panel(put, area, y, normal, count + 2 * number, beside)

    # The narrow sides, with broken edges. The image goes on from the front, around the narrow side, up to the edge at the back; the broken edge there
    # belongs to the back.
    loop = [(x, zs[0], 'z') for x in xs] + [(xs[-1], z, 'x') for z in zs[1:]] + [(x, zs[-1], 'z') for x in xs[-2::-1]] + [(xs[0], z, 'x') for z in zs[-2:0:-1]]
    grow = lambda x, z: (0 if x == xs[0] else width if x == xs[-1] else x, 0 if z == zs[0] else height if z == zs[-1] else z)
    slant_at = lambda y: (front - y) / (front - back)
    rows = []
    for y, is_outer, slant in ((front, False, 0), (front - b, True, slant_at(front - b)), (back + b, True, slant_at(back + b)), (back, False, 1)):
        rows.append([Vector((narrow((grow(x, z) if is_outer else (x, z))[0], slant), y, (grow(x, z) if is_outer else (x, z))[1])) for x, z, _ in loop])
    for i, (x, z, _) in enumerate(loop):
        j = (i + 1) % len(loop)
        nx, nz, _ = loop[j]
        out = -Z if z == nz == zs[0] else Z if z == nz == zs[-1] else X if x == nx == xs[-1] else -X
        # The board beside it: the one that begins at the lower of both ends, and at the upper and right side the last before the edge.
        beside = min(x, nx) if out.z else xs[-2] if out.x > 0 else xs[0], min(z, nz) if out.x else zs[-2] if out.z > 0 else zs[0]
        for r, lean in ((0, Y), (1, Vector()), (2, -Y)):
            face, inner, outer = (rows[3], 3, 2) if r == 2 else (rows[0], 0, 1)
            unfolded = lambda k: face[k] + (rows[outer][k] - face[k]) * Vector((1, 0, 1)) * math.sqrt(2)  # of the broken edge
            places = {(inner, k): face[k] for k in (i, j)} | {(outer, k): unfolded(k) for k in (i, j)}
            places |= {(2, k): unfolded(k) + out * (front - back - 2 * b) for k in (i, j)} if r == 1 else {}
            corners = [(r, i), (r, j), (r + 1, j), (r + 1, i)]
            there = [places[c] for c in corners]
            put([rows[m][k] for m, k in corners], out + lean, board(*beside, r // 2), [EDGE] * 4 if r != 1 else [NONE] * 4, (there, -Y if r == 2 else Y), there, r == 2)
    if has_grille:
        grille(part, GRILLE, back, front, xs, put)
    part.slot, inset = GLASS, GLASS_MOLDING[-1][0] - GLASS_INSET
    for x0, x1, z0, z1 in panes:
        part.pane((x0 + inset, z0 + inset), (x1 - inset, z1 - inset), (front + back) / 2)


def panel(put, area, y, normal, number, around, molding=MOLDING, has_board=True):
    """A shallow panel with a frame of molding around it, or only the molding. put = adds a face, as in leaf. around = grain and place on the image of the
    boards below, right, above and left. The molding is cut into them, so their image goes on over it, unless the grain runs across.
    Corruption lies flat on all of it, so it goes on from the leaf into the panel. Around glass the molding is deep, and there it follows its surface instead."""
    x0, x1, z0, z1 = area
    ring = lambda d, deep: [Vector((x, y, z)) - normal * deep for x, z in ((x0 + d, z0 + d), (x1 - d, z0 + d), (x1 - d, z1 - d), (x0 + d, z1 - d))]
    rings = [ring(d, deep) for d, deep, _ in molding]
    inward = [Z, -X, -Z, X]
    start = (number * .31 + .15) % 1, (number * .47 + .2) % 1
    over = [0.]  # how far it is over the molding, up to each ring
    for (d, deep, _), (dd, deeper, _) in zip(molding, molding[1:]):
        over.append(over[-1] + math.hypot(dd - d, deeper - deep))
    flat = rings if has_board else [ring(far, 0) for far in over]  # for corruption
    for r, (outer, inner) in enumerate(zip(rings, rings[1:])):
        step, drop = molding[r + 1][0] - molding[r][0], molding[r + 1][1] - molding[r][1]
        a, b = molding[r][2], molding[r + 1][2]
        for i in range(4):
            j = (i + 1) % 4
            corners, lean, places = [outer[i], outer[j], inner[j], inner[i]], normal * step + inward[i] * drop, [flat[r][i], flat[r][j], flat[r + 1][j], flat[r + 1][i]]
            if has_board and r == len(rings) - 2:  # the last ring belongs to the panel itself
                put(corners, lean, (Z, start), [a, a, b, b], (corners, normal), places, normal.y < 0)
                continue
            way = X if inward[i].z else Z
            low, high = [inward[i] * (over[k] - molding[k][0]) for k in (r, r + 1)]
            put(corners, lean, around[i] if around[i][0] == way else (way, start), [a, a, b, b], ([outer[i] + low, outer[j] + low, inner[j] + high, inner[i] + high], normal), places, normal.y < 0)
    if has_board:
        put(rings[-1], normal, (Z, start))


def grille(part, area, back, front, stops, put):
    """A hole through the leaf with a rim and bent slats in it. They are higher in the middle than half a gap, so nobody sees through.
    stops = where the faces of the leaf are cut along X, so that the sides of the hole have corners there, too. put = adds a face of the leaf; corruption
    goes on from its front into the hole."""
    x0, x1, z0, z1 = area
    corners = [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
    for i, normal in enumerate((Z, -X, -Z, X)):
        (xa, za), (xb, zb) = corners[i], corners[(i + 1) % 4]
        cuts = [xa, *sorted((x for x in stops if min(xa, xb) < x < max(xa, xb)), reverse=xb < xa), xb]
        for xc, xd in zip(cuts, cuts[1:]) if normal.z else [(xa, xb)]:
            sides = [Vector((xc, front, za)), Vector((xd, front, zb)), Vector((xd, back, zb)), Vector((xc, back, za))]
            put(sides, normal, (X if normal.z else Z, (.43, .19)), places=[p + normal * (front - p.y) for p in sides], is_back=False)
    part.slot = 'grille'
    low, high = back + RIM_INSET, front - RIM_INSET
    outer, inner = corners, [(x0 + RIM, z0 + RIM), (x1 - RIM, z0 + RIM), (x1 - RIM, z1 - RIM), (x0 + RIM, z1 - RIM)]
    for i, inward in enumerate((Z, -X, -Z, X)):
        j, along = (i + 1) % 4, X if inward.z else Z
        for (loop_a, y_a, mark_a), (loop_b, y_b, mark_b), normal in (
                ((outer, high, NONE), (inner, high, EDGE), Y), ((outer, low, NONE), (inner, low, EDGE), -Y),
                ((inner, low, CORNER), (inner, high, CORNER), inward), ((outer, low, NONE), (outer, high, NONE), -inward)):
            at = lambda loop, y, n: Vector((loop[n][0], y, loop[n][1]))
            corners = [at(loop_a, y_a, i), at(loop_a, y_a, j), at(loop_b, y_b, j), at(loop_b, y_b, i)]
            # The rim is one piece of plastic, so one image lies on its front and goes on into the hole.
            laid = ([p + inward * (high - p.y) for p in corners], Y) if normal == inward else None
            part.add(corners, normal, along if normal == -inward else Z, (0, 0), marks=[mark_a, mark_a, mark_b, mark_b], laid=laid)

    middle, deep, pitch = (low + high) / 2, (high - low) / 2 - .002, (z1 - z0 - 2 * RIM) / SLATS
    rise, left, right = pitch * 1.15, x0 + RIM / 2, x1 - RIM / 2  # the ends of the slats are inside the rim
    for n in range(SLATS):
        z = z0 + RIM + pitch * (n + .5) - (rise + SLAT) / 2
        outline = [(middle - deep, z), (middle, z + rise), (middle + deep, z), (middle + deep, z + SLAT), (middle, z + rise + SLAT), (middle - deep, z + SLAT)]
        part.loft([[Vector((x, y, h)) for y, h in outline] for x in (left, right)], X, (.1 * n, .23 * n), 1, has_ends=False)  # from the fold below
        for x, normal in ((left, -X), (right, X)):
            for half in ([outline[i] for i in (0, 1, 4, 5)], outline[1:5]):
                part.add([Vector((x, y, h)) for y, h in half], normal, Y, (0, 0))


def handle(part, asset, leaf_box):
    """A bar through the leaf, and on both sides of it a plate and a lever to the hinges."""
    low, high = Vector(asset['box']['min']), Vector(asset['box']['max'])
    if part.side.x < 0:
        low.x, high.x = -high.x, -low.x
    keyhole = any(slot['slot'] == 'keyhole' for slot in asset['materialSlots'])
    x, z, back, front = high.x - PLATE_WIDTH / 2, high.z - PLATE_TOP, leaf_box['min'][1], leaf_box['max'][1]
    assert abs(high.z - low.z - PLATE_HEIGHT) < 1e-6 and abs((high.y + low.y) - (back + front)) < 1e-6, 'the plate or the leaf has another size than the box'

    lever = high.y - LEVER_DEPTH / 2
    middle = (back + front) / 2
    part.rod(Vector((x, 2 * middle - lever, z)), Y, X, Z, (BAR, BAR), [(0, 0), (2 * (lever - middle), 0)], (.2, .1), -Z)
    start, length, r = x + BAR + .004, x + BAR + .004 - low.x, LEVER_RIM
    for outward, face, number in ((Y, front, 0), (-Y, back, 1)):
        y = middle + outward.y * (lever - middle)
        place = lambda px, pz, out, face=face, outward=outward: Vector((px, face + outward.y * out, pz))
        part.rod(Vector((start, y, z)), -X, Z, Y, (LEVER_HEIGHT / 2, LEVER_DEPTH / 2),
                 [(0, r), (r * .3, r * .3), (r, 0), (length - r, 0), (length - r * .3, r * .3), (length, r)], (.31 + .4 * number, .15), -outward)
        lock = z - LOCK_DROP
        outline = lambda inset: rounded(x, (low.z + high.z) / 2, PLATE_WIDTH / 2 - inset, PLATE_HEIGHT / 2 - inset, PLATE_ROUND - inset)
        offset = (.55 + .2 * number, .4)
        if keyhole:
            part.plate(place, outward, outline, PLATE_RIM, PLATE, offset, key_shape(x, lock), HOLE, 'keyhole')
            continue
        part.plate(place, outward, outline, PLATE_RIM, PLATE, offset)
        above = lambda px, pz, out, place=place: place(px, pz, out + PLATE)
        disc = lambda inset: [(x + (.011 - inset) * math.sin(t), lock + (.011 - inset) * math.cos(t)) for t in (2 * math.pi * i / TURNS for i in range(TURNS))]
        if number:
            slot = [(x, lock + .0075), (x + .002, lock + .0075), (x + .002, lock - .0075), (x, lock - .0075), (x - .002, lock - .0075), (x - .002, lock + .0075)]
            part.plate(above, outward, disc, .0006, .0035, offset, slot, .0032)
        else:
            part.plate(above, outward, disc, .0006, .0025, offset)
            part.rod(place(x, lock, PLATE + .002), outward, Z, X, (.0105, .0045), [(0, 0), (.0135, 0), (.0155, .0018)], (.8, .7), -Z)


def rounded(x, z, half_width, half_height, radius):
    """A rectangle with round corners as points around it, from the middle of the top."""
    points = [(0, half_height)]
    for sx, sz, turn in ((1, 1, 0), (1, -1, 90), (-1, -1, 180), (-1, 1, 270)):
        for step in range(4):
            t = math.radians(turn + 30 * step)
            points.append((sx * (half_width - radius) + radius * math.sin(t), sz * (half_height - radius) + radius * math.cos(t)))
        if turn == 90:
            points.append((0, -half_height))
    return [(x + px, z + pz) for px, pz in points]


def key_shape(x, z):
    """A keyhole as points around it, from the middle of the top: round above, a slit below. Its middle is that of the whole lock."""
    r, slit, bottom, up = .0042, .0016, -.0095, .0035
    turns = [math.radians(t) for t in (0, 40, 80, 120, 156)]
    right = [(r * math.sin(t), up + r * math.cos(t)) for t in turns] + [(slit, bottom)]
    return [(x + px, z + pz) for px, pz in right + [(0, bottom)] + [(-px, pz) for px, pz in right[:0:-1]]]


def build(theme, model_id):
    """Makes one model."""
    catalog, key, asset = load(theme, model_id)
    assets = catalog['assets']
    part = Part(asset['materialSlots'][0]['slot'], asset.get('box', {'max': [1]})['max'][0] <= 0)
    if asset['kind'] == 'Opening':
        frame(part, asset)
    elif asset['kind'] == 'Seam':
        threshold(part, asset)
    elif 't.door.leaf' in asset['tags']:
        leaf(part, asset)
    elif key.endswith('.lining'):
        lining(part, asset, next(a for a in assets.values() if any(c['asset'] == key for c in a.get('components', []))))
    elif '.handle' in key:
        handle(part, asset, assets[key.replace('.handle', '.leaf')]['box'])
    else:
        raise SystemExit(f'{key} is no part of a door')
    names = [slot['slot'] for slot in asset['materialSlots']]
    assert set(part.slots) == set(names), f'{key} has the slots {names}, but its faces {set(part.slots)}'
    store(theme, model_id, catalog, asset, part, lambda face: part.slots[face])


if __name__ == '__main__':
    theme, *ids = sys.argv[sys.argv.index('--') + 1:]
    for model_id in ids:
        build(theme, model_id)
