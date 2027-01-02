"""Makes the models of windows: fixed frame, casement, handle and inner sill, each from its size in the catalog of its theme.

One script for all sizes: a new size in the catalog needs a .blend made by "new" and a run of this script. It replaces the mesh in the .blend
and shows the shared material there. Don't run it for a .blend that was changed by hand. Nothing here is random.

Usage, from the root of the editor repository, with the theme and the ids of the models:
  blender --background --factory-startup --python-exit-code 1 --python Art/Common/window_parts.py -- Home windows/home/narrow windows/home/narrow_casement
Then export each: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export windows/home/narrow --catalog Home

Vertex colors say where wear begins (see "Wear and degeneration" in Docs/Blender/ASSET-GENERATION.md): red at edges, green in corners, black for none.
On glass, green is where dirt gathers, and red says that the pane goes on in the next window, so that its dirt has to go on there, too.

What a model is follows from its asset: an Opening is a frame, a part with the tag t.window.leaf a casement, and parts named .handle and .sill
are what they say. An asset with the slot "glass" gets a pane: a frame over its clear area, a casement between its bars.

Images run on over the edges of everything that is one piece, and begin and end where nobody looks: in the wall, on the frame, or at the back of a handle.
Each board of a frame has its own, along its grain, and wear follows it. Corruption has second coordinates that take no notice of
boards: they lie over the whole front and back, and go straight on from there into the opening. They break at the pane or where the frame hides it, and in
the corners of the opening. Those of joined windows and their sills say so, so that wear and corruption go on in the next one.

door_parts.py and lamp_parts.py use Mesh, load and store of this script. Marks may have a third number, for blue; only lamps need it.
"""
import bpy, json, math, os, sys
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 2))
GAME = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game')
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
FOLD = 1e-6

# How the parts look, by theme. Meters.
STYLES = {
    'AdvPlaceholder': {'bevel': 0},  # plain boxes, hard edges
    'Home': {'bevel': .008},
}
POST = .06  # width of the post of a window with two casements
SASH = .05  # width of the bars of a casement in the clear area; seen from the room, the lip makes them wider
GAP = .003  # between casement and frame, so that it turns without cutting in; its lip lies on the frame, so nothing shines through
WALL = .3  # thickness of the wall in which a sill has its real proportions; it is stretched in others
EDGE, CORNER = (1, 0), (0, 1)  # marks for wear
MARK_REACH = .012  # a mark between two edges ends at this distance from them
END_REACH = .05  # the same for corners between two bars, along the bars
GLASS = 'glass'  # name of the slot of a pane
GLASS_THICKNESS, GLASS_INSET = .004, .01  # of a pane; how far it reaches into the bars around it
DIRT = {'b': 1, 'l': .8, 'r': .8, 't': .7}  # how much dirt gathers along each side of a pane
DIRT_REACH = .07  # how far from the edge of the pane
SHARP = 40  # degrees; round parts are smooth where their faces turn by less, and always along the edges in Mesh.soft
CORRUPTION_START = 3  # added to coordinates that are only for corruption, so that none is near 0, which means that a model has none. Images of 1 and 1.5 m don't notice
ROW_ACROSS, ROW_ALONG = 30, 60  # the same for the first one of joined windows: it runs along the row, or the second one does (on sills). See WearModel.sdsl
SILL_ROUND, SILL_STEPS = .012, 3  # radius of the front edge, and its parts


class Mesh:
    """Collects faces. Corners that meet become one vertex."""

    def __init__(self):
        self.index, self.points, self.faces, self.uvs, self.marks, self.panes = {}, [], [], [], [], []
        self.smooth = set()  # faces that belong to something round
        self.corruption = {}  # by face: where its corners are on the images of corruption, if not at the same place as on its own image
        self.corruption_start = None  # what to add to the first coordinate for corruption; None if the model has no such coordinates, or for CORRUPTION_START
        self.soft = set()  # edges, as pairs of vertices, that are smooth however much the faces turn there

    def add(self, points, normal, along, start, scale=1, marks=None, laid=None, corruption=None):
        """One flat face. along = where the grain (V) goes; start = place of the coordinate origin on the image. Coordinates are in meters and never
        mirrored. scale = of the lengths across the grain. marks = for each point how much it is at an edge and in a corner.
        laid = (points, normal) of the same face, unfolded into the plane of another one, so that the image goes on from there without a seam.
        corruption = for each point its place on the images of corruption, in meters, for parts whose boards have images of their own."""
        places, toward = laid or (points, normal)
        turn = sum((a.cross(b) for a, b in zip(points, points[1:] + points[:1])), Vector())
        if turn.length < FOLD:
            return  # nothing left of it, for example at the end of a bevel
        if turn.dot(normal) < 0:
            points, places, marks, corruption = points[::-1], places[::-1], marks and marks[::-1], corruption and corruption[::-1]
        toward = toward.normalized()
        along = (along - toward * along.dot(toward)).normalized()
        across = along.cross(toward)
        corners = []
        for p, place in zip(points, places):
            key = tuple(round(c * 1e5) for c in p)
            if key not in self.index:
                self.index[key] = len(self.points)
                self.points.append(p)
            corners.append(self.index[key])
            self.uvs.append((place.dot(across) * scale + start[0], place.dot(along) + start[1]))
        if corruption:
            self.corruption[len(self.faces)] = corruption
        self.faces.append(corners)
        self.marks += marks or [(0, 0)] * len(points)

    def bar(self, number, profile, origin, along, inward, length, start_joined, end_joined, around=None):
        """A board along one side of a ring. profile = its outline as (distance from the outer edge, Y, mark), clockwise. Joined ends are mitred
        and are corners. At an open end, where the next window of a row goes on, the grain is at 0. The images repeat every meter, and the middle of
        a row is 1 m wide, so the grain runs on across all of its joints.
        around = for corruption, for each side of the profile: how far from the outer edge its two corners are when everything is unfolded into the plane
        of the frame, and 1, or -1 to mirror it (see unrolled). The image then goes on around the corners of the frame on its flat front and back. On the
        sides of the opening it runs straight and breaks in the corners: to go on there, it would have to bend along the whole board."""
        rows, marks, inner, places = [], [], max(u for u, _, _ in profile) + END_REACH, []

        def place(stop, far, sign):
            p = origin + along * stop + inward * far
            return p.x * sign, p.z
        for u, y, mark in profile:
            base = origin + inward * u + Y * y
            stops = [u, inner] if start_joined else [0]
            stops += [length - inner, length - u] if end_joined else [length]
            rows.append([base + along * stop for stop in stops])
            places.append(stops)
            joined = [start_joined] + [False] * (len(stops) - 2) + [end_joined]
            marks.append([(mark[0], 1 if end else mark[1]) for end in joined])
        shift, run = Vector((number * .37 % 1, number * .61 % 1)), 0
        if not start_joined or not end_joined:
            shift.y = 0 if not start_joined else -length
        for i, (u, y, _) in enumerate(profile):
            j = (i + 1) % len(profile)
            du, dy = profile[j][0] - u, profile[j][1] - y
            normal = (inward * -dy + Y * du).normalized()
            across = along.cross(normal)
            # The grain goes on around the edges of the board.
            step, begin = (rows[j][0] - rows[i][0]).dot(across), run - rows[i][0].dot(across)
            for k in range(len(rows[i]) - 1):
                corruption = around and [place(places[r][n], around[i][r != i], around[i][2]) for r, n in ((i, k), (i, k + 1), (j, k + 1), (j, k))]
                self.add([rows[i][k], rows[i][k + 1], rows[j][k + 1], rows[j][k]], normal, along, (shift.x + begin, shift.y - origin.dot(along)),
                         marks=[marks[i][k], marks[i][k + 1], marks[j][k + 1], marks[j][k]], corruption=corruption)
            run += step
        for joined, side, normal in ((start_joined, 0, -along), (end_joined, -1, along)):
            if not joined:
                self.add([row[side] for row in rows], normal, inward, shift)

    @staticmethod
    def unrolled(profile, *parts):
        """For bar: the profile of a board, unfolded into the plane of the frame. parts = sides of the profile that share an image: the first corner, how
        many sides, the corner that stays where it is, 1 when they lead inward and -1 when they lead outward, and -1 to mirror the image."""
        count, around = len(profile), [None] * len(profile)
        for first, sides, fixed, way, sign in parts:
            far = [0.]
            for i in range(first, first + sides):
                (u, y, _), (v, z, _) = profile[i % count], profile[(i + 1) % count]
                far.append(far[-1] + way * math.hypot(v - u, z - y))
            shift = profile[fixed % count][0] - far[fixed - first]
            for n in range(sides):
                around[(first + n) % count] = far[n] + shift, far[n + 1] + shift, sign
        return around

    def ring(self, width, height, profile, sides='brtl', around=None):
        """Boards around a rectangle that starts at the origin. sides = which there are: bottom, right, top, left. around = see bar."""
        O, R, T, L = Vector(), X * width, X * width + Z * height, Z * height
        for number, (side, origin, along, inward, length, before, after) in enumerate((
                ('b', O, X, Z, width, 'l', 'r'), ('r', R, Z, -X, height, 'b', 't'),
                ('t', T, -X, -Z, width, 'r', 'l'), ('l', L, -Z, X, height, 't', 'b'))):
            if side in sides:
                self.bar(number, profile, origin, along, inward, length, before in sides, after in sides, around)

    def pane(self, low, high, y, sides='lbrt', marked=True):
        """Glass from low to high (X and Z): two sides and no edges, so the panes of a row meet without a seam. sides = which have a bar;
        dirt gathers there. Each side of the glass is cut near them, or their marks would reach across the whole pane."""
        stops = [[low[i], low[i] + DIRT_REACH, high[i] - DIRT_REACH, high[i]] for i in (0, 1)]
        across, up = [[DIRT[s] if s in sides else 0 for s in pair] for pair in ('lr', 'bt')]

        def mark(i, k):
            a, b = [(ends[0], 0, 0, ends[1])[n] for ends, n in ((across, i), (up, k))]
            return (float(len(sides) < 4), min(1, max(a, b) + .4 * min(a, b))) if marked else (0, 0)

        for side in (Y, -Y):
            at = y + side.y * GLASS_THICKNESS / 2
            for i in range(3):
                for k in range(3):
                    self.panes.append(len(self.faces))
                    corners = [(i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1)]
                    self.add([Vector((stops[0][n], at, stops[1][m])) for n, m in corners], side, Z, (0, 0), marks=[mark(n, m) for n, m in corners])

    def loft(self, rings, along, start, seam, has_ends=True):
        """A long part: rings of equally many corners, one after the other in the direction along. The image goes around it and on from ring to ring.
        seam = the corner where it begins and ends: its number, or the side, as a direction, near which it is."""
        count, middle = len(rings[0]), sum(rings[0], Vector()) / len(rings[0])
        first = seam if isinstance(seam, int) else max(range(count), key=lambda i: (rings[0][i] - middle).dot(seam))
        rings = [ring[first:] + ring[:first + 1] for ring in rings]
        turn = 1 if sum((a.cross(b) for a, b in zip(rings[0], rings[0][1:])), Vector()).dot(along) > 0 else -1
        # How far around, on the widest ring, and how far along each corner is.
        length = lambda ring: sum((q - p).length for p, q in zip(ring, ring[1:]))
        around, run, widest = [0.], [0.], max(rings, key=length)
        for p, q in zip(widest, widest[1:]):
            around.append(around[-1] + (q - p).length)
        for low, high in zip(rings, rings[1:]):
            run.append(run[-1] + sum((q - p).length for p, q in zip(low, high)) / len(low))
        toward = (X if abs(along.x) < .5 else Z).cross(along).normalized()
        across = along.cross(toward)
        place = lambda r, i: across * around[i] * turn + along * run[r]
        for r, (low, high) in enumerate(zip(rings, rings[1:])):
            for i in range(count):
                corners = [(low[i], r, i), (low[i + 1], r, i + 1), (high[i + 1], r + 1, i + 1), (high[i], r + 1, i)]
                normal = (low[i + 1] - low[i] + high[i + 1] - high[i]).cross(high[i] - low[i] + high[i + 1] - low[i + 1]) * turn
                self.add([p for p, _, _ in corners], normal, along, start, laid=([place(*at) for _, *at in corners], toward))
        for ring, normal in ((rings[0], -along), (rings[-1], along)) if has_ends else ():
            self.add(ring[:-1], normal, toward, start)

    @staticmethod
    def unfolded(rings, toward):
        """Where the corners of the rings are when the sides of a flat part are folded up into the plane of its visible face, the last ring, which looks
        toward this direction. Every ring has the same shape, only smaller or larger."""
        top, count = rings[-1], len(rings[-1])
        edges = [(top[(i + 1) % count] - top[i]).normalized() for i in range(count)]
        middle = sum(top, Vector()) / count
        out = [edge.cross(toward) for edge in edges]
        out = [n if n.dot(p - middle) > 0 else -n for n, p in zip(out, top)]
        # Away from both edges that meet in a corner, by as much from each.
        corners = [(out[i - 1] + out[i]) / (1 + out[i - 1].dot(out[i])) for i in range(count)]
        reach, laid = 0, [top]
        for low, high in zip(rings[-2::-1], rings[:0:-1]):
            step = low[0] + low[1] - high[0] - high[1]
            reach += (step - edges[0] * step.dot(edges[0])).length / 2
            laid.append([p + corner * reach for p, corner in zip(top, corners)])
        return laid[::-1]


def frame(mesh, asset, style):
    """The fixed frame: a board on each side that has one, and a post between two casements."""
    clear, edge, half, b = asset['clear'], asset['frame'], asset['depth'] / 2, style['bevel']
    sides = {'l': edge['minU'], 'b': edge['minV'], 'r': edge['maxU'], 't': edge['maxV']}
    widths = {w for w in sides.values() if w > 0}
    assert len(widths) == 1, 'boards of different width need other joints'
    w = widths.pop()
    # Beveled on the inside; at the front only a little. The lip of a casement covers the bevel at the back.
    none = (0, 0)
    profile = [(0, -half, CORNER), (0, half, CORNER), (w - b / 2, half, EDGE), (w, half - b / 2, EDGE), (w, half - b / 2 - MARK_REACH, none), (w, b - half + MARK_REACH, none),
               (w, b - half, EDGE), (w - b, -half, EDGE)] if b else [(0, -half, none), (0, half, none), (w, half, none), (w, -half, none)]
    around = None
    if b and has_glass(asset):
        # Corruption breaks at the pane. The side in the wall belongs to the outer part, which is mirrored, so that both run along a row alike.
        profile.insert(5, (w, 0, none))
        around = mesh.unrolled(profile, (0, 5, 1, 1, 1), (5, 4, 8, -1, 1))
        mesh.corruption_start = ROW_ACROSS if min(sides.values()) == 0 else CORRUPTION_START
    elif b:
        # It breaks at the bevel on the side of the room, which is behind the lip of the casement.
        around = mesh.unrolled(profile, (0, 6, 1, 1, -1), (6, 2, 7, -1, 1))
    width, height = clear['width'] + sides['l'] + sides['r'], clear['height'] + sides['b'] + sides['t']
    mesh.ring(width, height, profile, ''.join(s for s in 'brtl' if sides[s] > 0), around)
    if sum('.casement' in c['asset'] for c in asset.get('components', [])) == 2:
        # A millimeter less deep than the frame, so that its ends disappear in it.
        at, d, start = sides['l'] + clear['width'] / 2 - POST / 2, half - .001, w - b
        across = [(0, b - d), (0, d - b / 2), (b / 2, d), (POST - b / 2, d), (POST, d - b / 2), (POST, b - d), (POST - b, -d), (b, -d)]
        first = len(mesh.faces)
        mesh.loft([[Vector((at + x, y, z)) for x, y in across] for z in (start, height - start)], Z, (.45, .77), X)  # its sides are behind the casements
        if b:
            # Corruption goes on from the boards to the front and the back of the post, and breaks as on the boards.
            sides_of = mesh.unrolled([(x, y, none) for x, y in across], (0, 5, 2, 1, -1), (5, 3, 6, -1, 1))
            corner = lambda p: min(range(len(across)), key=lambda i: math.dist((p.x - at, p.y), across[i]))
            for number in range(first, len(mesh.faces)):
                points = [mesh.points[i] for i in mesh.faces[number]]
                near = [corner(p) for p in points]
                if len(set(near)) != 2:
                    continue  # an end, inside the boards
                i = next(i for i in set(near) if (i + 1) % len(across) in near)
                mesh.corruption[number] = [((at + sides_of[i][n != i]) * sides_of[i][2], p.z) for n, p in zip(near, points)]
    if has_glass(asset):
        # At an open side it ends with the frame.
        l, b, r, t = (sides[s] - GLASS_INSET if sides[s] else 0 for s in 'lbrt')
        mesh.pane((l, b), (width - r, height - t), 0, ''.join(s for s in 'lbrt' if sides[s]), style['bevel'] > 0)


def has_glass(asset):
    return any(slot['slot'] == GLASS for slot in asset['materialSlots'])


def lip(key, catalog):
    """How far a casement lies on its frame on every side, and how deep that part is: what its hinge in the catalog says."""
    window, part = next((a, c) for a in catalog['assets'].values() for c in a.get('components', []) if c['asset'] == key)
    x, y, z = part['hinge']['offset']
    assert abs(x) == -z, f'{key} has to overlap its frame alike on every side'
    return -z, -y - window['depth'] / 2


def casement(mesh, asset, style, overlap, lip_depth):
    """Four boards around the pane, whose middle is at half the depth. The inner part is a lip that lies on the frame, the rest is in the opening."""
    low, high = asset['box']['min'], asset['box']['max']
    depth, b = high[1], style['bevel']
    pane, body, inner, slope = depth / 2, overlap + GAP, overlap + SASH, b * 1.4
    # It begins where the lip lies on the frame, because the image does, too, and doesn't fit there.
    profile = [(0, lip_depth, EDGE), (body, lip_depth, CORNER), (body, depth, CORNER), (inner - b, depth, EDGE), (inner, depth - slope, EDGE),
               (inner, pane + .006, CORNER), (inner, pane, CORNER), (inner, pane - .006, CORNER), (inner, slope, EDGE), (inner - b * .75, 0, EDGE), (b / 2, 0, EDGE), (0, b / 2, EDGE)]
    width, height, inset = high[0] - low[0], high[2], inner - GLASS_INSET
    # Corruption breaks at the pane, and in the corner where the lip begins, which lies on the frame.
    mesh.ring(width, height, profile, around=mesh.unrolled(profile, (1, 5, 2, 1, -1), (6, 7, 10, -1, 1)) if b else None)
    if has_glass(asset):
        mesh.pane((inset, inset), (width - inset, height - inset), pane, marked=style['bevel'] > 0)
    mesh.points[:] = [p + X * low[0] for p in mesh.points]


def handle(mesh, asset, style):
    """Base plate, neck and lever. The lever lies along the longer side of the box."""
    low, high = Vector(asset['box']['min']), Vector(asset['box']['max'])
    size, middle = high - low, (low + high) / 2
    upright = size.z > size.x
    length, width, depth = max(size.x, size.z), min(size.x, size.z), size.y
    down = -Z if upright else X
    side = X if upright else Z
    top = Vector((middle.x, 0, high.z)) if upright else Vector((low.x, 0, middle.z))
    at = lambda a, out, l: top + side * a - Y * out + down * l
    plate, neck, reach = .055, .0275, depth - .012

    def outline(half, near, far, cut):
        """A rectangle with cut corners, across and along the lever."""
        return [(-half + cut, near), (half - cut, near), (half, near + cut), (half, far - cut), (half - cut, far), (-half + cut, far), (-half, far - cut), (-half, near + cut)]

    # The image lies on the plate from the front and goes on around its edges.
    rings = [[at(a, out, l) for a, l in outline(width / 2 - inset, inset, plate - inset, .005)] for out, inset in ((0, 0), (.004, 0), (.006, .002))]
    laid, start = mesh.unfolded(rings, -Y), (.58, .11)
    for r in range(2):
        for i in range(8):
            j = (i + 1) % 8
            corners = [(r, i), (r, j), (r + 1, j), (r + 1, i)]
            normal = (rings[r][i] + rings[r][j]) / 2 - at(0, 0, plate / 2)
            mesh.add([rings[m][n] for m, n in corners], normal - Y * (.004 if r else 0), down, start, laid=([laid[m][n] for m, n in corners], -Y))
    mesh.add(rings[-1], -Y, down, start)
    mesh.add(rings[0], Y, down, start)
    turns = [2 * math.pi * (i + .5) / 8 for i in range(8)]
    mesh.loft([[at(.0065 * math.cos(t), out, neck + .0065 * math.sin(t)) for t in turns] for out in (.005, reach + .002)], -Y, (.27, .64), down)
    mesh.loft([[at(a, out, l) for a, out in outline(half - inset, reach + inset, depth - inset, .0035 - inset / 2)]
               for l, half, inset in ((neck - .011, .009, .002), (neck - .009, .009, 0), (length - .002, .007, 0), (length, .007, .002))], down, (.83, .35), Y)


def sill(mesh, asset, style, is_in_row):
    """A board with a rounded front edge at -Y, stretched along Y to the wall. The grain runs along it, and so does damage, which goes on in the next sill of
    a row."""
    low, high = asset['box']['min'], asset['box']['max']
    front, top, r = low[1], high[2], SILL_ROUND
    corner = lambda t: (front + (r - r * math.sin(t)) / WALL, top - r + r * math.cos(t))
    outline = [(high[1], 0), (high[1], top)] + [corner(math.pi / 2 * i / SILL_STEPS) for i in range(SILL_STEPS + 1)] + [(front, .004), (front + .004 / WALL, 0)]
    mesh.corruption_start = ROW_ALONG if is_in_row else CORRUPTION_START
    run = 0
    for i, (y, z) in enumerate(outline):
        yy, zz = outline[(i + 1) % len(outline)]
        normal = Vector((0, -(zz - z), yy - y)).normalized() * -1  # of the stretched shape
        ends = [Vector((x, a, b)) for x, a, b in ((low[0], y, z), (high[0], y, z), (high[0], yy, zz), (low[0], yy, zz))]
        across = X.cross(normal)
        scale = WALL if abs(normal.z) > .5 else 1
        # On the image, the back edge of the top (the second face) is at 0 and the front edge a little behind half the thickness of the wall.
        # The rounded front is an edge, the back a corner, where the sill meets the window.
        mark = lambda place: EDGE if place < front + 2 * r / WALL else CORNER
        mesh.add(ends, normal, X, (run - ends[0].dot(across) * scale, 0), scale, [mark(a) for a in (y, y, yy, yy)])
        run = run + (ends[3] - ends[0]).dot(across) * scale if i else 0
    # On the ends, the image goes on from the top.
    for x, normal in ((low[0], -X), (high[0], X)):
        mesh.add([Vector((x, y, z)) for y, z in outline], normal, X, (high[1] * WALL, 0), WALL, laid=([Vector((x, y, top)) + normal * (top - z) for y, z in outline], Z))


def show(material, catalog, theme, key):
    """The nodes of the material: the shared images, tinted with the color of the catalog as the editor does it, or its numbers without images.
    Of a color set it shows the first color and of a texture set the first picture, because the level chooses only when it is generated."""
    entry = catalog['materials'][key]['params']
    shared = entry.get('material')
    stem = shared and os.path.join(GAME, theme, 'Materials', shared, shared.split('/')[-1])
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    for old in [n for n in nodes if n.type not in ('BSDF_PRINCIPLED', 'OUTPUT_MATERIAL')]:
        nodes.remove(old)
    for old in [i for i in bpy.data.images if i.users == 0]:
        bpy.data.images.remove(old)
    shader = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
    linear = lambda c: c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
    chosen = entry['color']
    if not chosen.startswith('#'):  # upper and lower case make no difference in keys
        chosen = next(colors for name, colors in catalog['colorSets'].items() if name.lower() == chosen.lower())[0]['color']
    color = [*(linear(int(chosen[i:i + 2], 16) / 255) for i in (1, 3, 5)), 1]
    shader.inputs['Base Color'].default_value = color
    material.diffuse_color = color[:3] + [float(entry.get('opacity', 1))]
    for name, socket in {'opacity': 'Alpha', 'roughness': 'Roughness'}.items():
        if name in entry:
            shader.inputs[socket].default_value = float(entry[name])
    # Scale and offset from texture coordinates, in meters, to those in the image. Pictures of a set are counted from above, Blender counts from below.
    scaling, offset = [1 / float(entry.get('repeat', 1))] * 2, (0, 0)
    if 'textureSet' in entry:
        pictures = next(s for name, s in catalog['textureSets'].items() if name.lower() == entry['textureSet'].lower())
        (left, top, width, height), (wide, high) = pictures['textures'][0]['rect'], pictures['image']
        scaling = width / wide / pictures['size'][0], height / high / pictures['size'][1]
        offset = left / wide, 1 - (top + height) / high
    sockets = {'color': 'Base Color', 'normal': 'Normal', 'specular': 'Specular IOR Level', 'metal': 'Metallic', 'roughness': 'Roughness'}
    for row, (kind, socket) in enumerate(sockets.items()):
        path = f'{stem}_{kind}.png'
        if not shared or not os.path.exists(path):
            continue
        node = nodes.new('ShaderNodeTexImage')
        node.location = (-700, 300 - 300 * row)
        node.image = bpy.data.images.load(path)
        node.image.filepath = bpy.path.relpath(path)
        output = node.outputs[0]
        if 'repeat' in entry or 'textureSet' in entry:
            place, scale = nodes.new('ShaderNodeTexCoord'), nodes.new('ShaderNodeMapping')
            place.location, scale.location = (-1200, 300 - 300 * row), (-950, 300 - 300 * row)
            scale.inputs['Scale'].default_value = [*scaling, 1]
            scale.inputs['Location'].default_value = [*offset, 0]
            links.new(place.outputs['UV'], scale.inputs['Vector'])
            links.new(scale.outputs['Vector'], node.inputs['Vector'])
        if kind == 'color':
            tint = nodes.new('ShaderNodeMix')
            tint.data_type, tint.location, tint.label = 'RGBA', (-300, 300), 'Tint: color of the catalog'
            if entry.get('printed') == 'true':  # the image lies over the color
                tint.inputs[6].default_value = color
                links.new(node.outputs[1], tint.inputs[0])
                links.new(output, tint.inputs[7])
            else:
                tint.blend_type = 'MULTIPLY'
                tint.inputs[0].default_value = 1
                tint.inputs[7].default_value = color
                links.new(output, tint.inputs[6])
            output = tint.outputs[2]
            nodes.active = node
        else:
            node.image.colorspace_settings.name = 'Non-Color'
        if kind == 'normal':
            bump = nodes.new('ShaderNodeNormalMap')
            bump.location = (-300, 0)
            links.new(output, bump.inputs['Color'])
            output = bump.outputs[0]
        links.new(output, shader.inputs[socket])


def load(theme, model_id):
    """The catalog, joined from all its files, and the first asset that uses the model."""
    folder = os.path.join(GAME, theme, 'Catalog')
    catalog = {}
    for name in sorted(os.listdir(folder)):
        if name != '_assets.json' and not (name.startswith('_assets-') and name.endswith('.json')):
            continue
        with open(os.path.join(folder, name), encoding='utf-8') as file:
            part = json.load(file)
        for field, value in part.items():
            if isinstance(value, dict) and field != 'meta':
                table = catalog.setdefault(field, {})
                twice = table.keys() & value.keys()
                assert not twice, f'{name}: {field} {sorted(twice)} is in another file too'
                table.update(value)
            else:
                assert field == 'catalogVersion' or field not in catalog, f'{name}: {field} is in another file too'
                catalog[field] = value
    return (catalog, *next((k, a) for k, a in catalog['assets'].items() if a.get('model') == model_id))


def store(theme, model_id, catalog, asset, shape, slot_of):
    """Replaces the mesh of one .blend and saves it. slot_of = name of the slot of a face, by its number."""
    name = model_id.split('/')[-1]
    bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, 'Art', theme, 'Models', model_id, f'{name}.blend'))
    model = bpy.data.collections['Model']
    for old in list(model.objects):
        bpy.data.objects.remove(old)
    for old in [m for m in bpy.data.meshes if m.users == 0]:
        bpy.data.meshes.remove(old)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(shape.points, [], shape.faces)
    layer = mesh.uv_layers.new(name='UVMap')
    for i, uv in enumerate(shape.uvs):
        layer.data[i].uv = uv
    if shape.corruption or shape.corruption_start:
        # The shader for damage (WearModel.sdsl) uses these coordinates for corruption. Faces without any stay as they are.
        own, corner, start = mesh.uv_layers.new(name='Corruption'), 0, shape.corruption_start or CORRUPTION_START
        for number, face in enumerate(shape.faces):
            for u, v in shape.corruption.get(number) or shape.uvs[corner:corner + len(face)]:
                assert .6 < u + CORRUPTION_START < ROW_ACROSS / 2, 'the shader takes coordinates near 0 for missing ones, and large ones for rows'
                own.data[corner].uv = u + start, v + CORRUPTION_START
                corner += 1
        mesh.uv_layers.active = layer
    # Black at every corner of a face without marks, so linear numbers and no palette of colors.
    colors = mesh.color_attributes.new(name='Wear', type='FLOAT_COLOR', domain='CORNER')
    for i, mark in enumerate(shape.marks):
        colors.data[i].color = (*mark, 0)[:3] + (1,)
    assert not mesh.validate()
    for index, slot in enumerate(asset['materialSlots']):
        # A .blend from before glass was part of models doesn't have it.
        material = bpy.data.materials.get(slot['slot']) or bpy.data.materials.new(slot['slot'])
        material.use_fake_user = True
        mesh.materials.append(material)
        show(material, catalog, theme, slot['material'])
        for face in range(len(shape.faces)):
            if slot_of(face) == slot['slot']:
                mesh.polygons[face].material_index = index
    if shape.smooth:
        for face in shape.smooth:
            mesh.polygons[face].use_smooth = True
        mesh.set_sharp_from_angle(angle=math.radians(SHARP))
        for edge in mesh.edges:
            if frozenset(edge.vertices) in shape.soft:
                edge.use_edge_sharp = False
    model.objects.link(bpy.data.objects.new(name, mesh))
    bpy.ops.wm.save_mainfile()
    edges = {}
    for polygon in mesh.polygons:
        for edge in polygon.edge_keys if polygon.index not in shape.panes else ():
            edges[edge] = edges.get(edge, 0) + 1
    print('INFO', model_id, sum(len(f) - 2 for f in shape.faces), 'triangles, open edges', sum(n != 2 for n in edges.values()), 'box',
          [round(min(p[i] for p in shape.points), 4) for i in range(3)], [round(max(p[i] for p in shape.points), 4) for i in range(3)])


def is_sill_of_row(key, catalog):
    """Whether a window that is joined to others has this sill."""
    windows = catalog['assets']
    joined = {part for window in windows.values() for part in window.get('parts', {}).values()}
    return any(component['asset'] == key for part in joined for component in windows[part].get('components', []))


def build(theme, model_id):
    """Makes one model."""
    catalog, key, asset = load(theme, model_id)
    make = frame if asset['kind'] == 'Opening' else casement if 't.window.leaf' in asset['tags'] else handle if '.handle' in key else sill if key.endswith('.sill') else None
    assert make, f'{key} is no part of a window'
    shape = Mesh()
    make(shape, asset, STYLES[theme], *(lip(key, catalog) if make is casement else [is_sill_of_row(key, catalog)] if make is sill else ()))
    names = [slot['slot'] for slot in asset['materialSlots']]
    bodies = [name for name in names if name != GLASS]
    assert len(bodies) == 1 and (GLASS in names) == bool(shape.panes), f'{key} has other slots than one body and glass'
    store(theme, model_id, catalog, asset, shape, lambda face: GLASS if face in shape.panes else bodies[0])


if __name__ == '__main__':
    theme, *ids = sys.argv[sys.argv.index('--') + 1:]
    for model_id in ids:
        build(theme, model_id)
