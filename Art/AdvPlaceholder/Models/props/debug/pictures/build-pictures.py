"""Makes a framed picture, debug.ent.painting or debug.ent.picture: replaces the mesh in the open .blend, writes its images and shows
them in its material.

Both are a flat frame with mitred corners around a motif that is set back a little. One image of 512 x 512 pixels has motif and frame.
The motifs are drawn in still-life.svg and girl.svg; the .png beside each is that drawing at twice the size it has on the image. After
changing a drawing, render it again with any browser, for example from this folder:
  msedge --headless=new --user-data-dir=<empty folder> --hide-scrollbars --window-size=1008,712 --screenshot=<full path>/still-life.png file:///<full path>/still-life.svg
  msedge --headless=new --user-data-dir=<empty folder> --hide-scrollbars --window-size=756,936 --screenshot=<full path>/girl.png file:///<full path>/girl.svg
This script repaints the still life with brush strokes. Nothing here is random.

Usage, from the root of the editor repository, for painting or picture:
  blender --background Art/AdvPlaceholder/Models/props/debug/pictures/painting/painting.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/props/debug/pictures/build-pictures.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/pictures/painting
"""
import bpy, os, numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, *['..'] * 6))
NAME = os.path.splitext(os.path.basename(bpy.data.filepath))[0]
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Models/props/debug/pictures', NAME)
IS_PAINTING = NAME == 'painting'
N, GAP = 512, 4  # pixels of the image; gap between the places on it, which keeps colors from running into each other

# Meters, as in the catalog: half width, half height, depth; width of the frame, and how far the motif is set back behind its front.
HX, HZ, DEPTH, FRAME, SETBACK = (.4, .3, .05, .06, .01) if IS_PAINTING else (.125, .15, .02, .02, .006)
MOTIF, FILE = ((504, 356), 'still-life.png') if IS_PAINTING else ((378, 468), 'girl.png')  # pixels
DENSITY = 620 if IS_PAINTING else 1600  # of the frame, pixels per meter
rgb = lambda text: np.array([int(text[i:i + 2], 16) for i in (0, 2, 4)]) / 255
rng = np.random.default_rng(5)


# --- Images. Arrays have their first row at the bottom, as Blender does.
def blur(a, sigma):
    """Gaussian blur of the first two axes."""
    r = max(1, int(3 * sigma))
    kernel = np.exp(-.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    kernel /= kernel.sum()
    for axis in (0, 1):
        pad = [(r, r) if i == axis else (0, 0) for i in range(a.ndim)]
        b, size = np.pad(a, pad, mode='edge'), a.shape[axis]
        a = sum(k * np.take(b, np.arange(i, i + size), axis) for i, k in enumerate(kernel))
    return a


def halve(a):
    """Half the size, each pixel the average of four."""
    return (a[0::2, 0::2] + a[1::2, 0::2] + a[0::2, 1::2] + a[1::2, 1::2]) / 4


def paint(motif):
    """Repaints a picture with brush strokes, large ones first and small ones where detail is missing. Returns it with the height of the paint, 0 to 1."""
    h, w = motif.shape[:2]
    canvas, height = blur(motif, 20) * .9, np.full((h, w), .3)
    gray = blur(motif.mean(2), 2)
    gy, gx = np.gradient(gray)
    xx, yy, xy = [blur(v, 9) for v in (gx * gx, gy * gy, gx * gy)]
    angle = .5 * np.arctan2(2 * xy, xx - yy) + np.pi / 2  # strokes follow the outlines
    clear = np.hypot(xx - yy, 2 * xy) / (xx + yy + 1e-7) * np.clip((xx + yy) / 2e-5, 0, 1)
    for radius, limit in ((17, 0), (9, .045), (4.5, .05), (2.4, .055)):
        wanted = blur(motif, radius * .5)
        missing = np.abs(blur(canvas, radius * .3) - wanted).max(2)
        step = radius * .9
        spots = [(y, x) for y in np.arange(0, h, step) for x in np.arange(0, w, step)]
        for number in rng.permutation(len(spots)):
            y, x = [int(np.clip(c + rng.uniform(-.5, .5) * step, 0, size - 1)) for c, size in zip(spots[number], (h, w))]
            if missing[y, x] < limit:
                continue
            c = clear[y, x]
            turn = angle[y, x] + rng.normal(0, .08 + .5 * (1 - c)) if c > .25 else .35 + rng.normal(0, .5)
            length, reach = radius * rng.uniform(2, 3.4), int(radius * 4.6)
            y0, y1, x0, x1 = max(0, y - reach), min(h, y + reach + 1), max(0, x - reach), min(w, x + reach + 1)
            v, u = np.mgrid[y0 - y:y1 - y, x0 - x:x1 - x]
            along, across = u * np.cos(turn) + v * np.sin(turn), -u * np.sin(turn) + v * np.cos(turn)
            across = across + .012 / radius * rng.uniform(-3, 3) * along ** 2  # slightly bent
            distance = np.hypot(np.maximum(np.abs(along) - length + radius, 0), across) / radius
            bristles = rng.uniform(0, 1, 64)[np.clip((across / radius * 7 + 32).astype(int), 0, 63)]
            cover = np.clip((1 - distance) * radius * .7, 0, 1) * (.72 + .28 * bristles)
            color = np.clip(wanted[y, x] * (1 + rng.normal(0, .035)) + rng.normal(0, .012, 3), 0, 1) * (.96 + .08 * bristles[..., None])
            place = slice(y0, y1), slice(x0, x1)
            canvas[place] += (color - canvas[place]) * cover[..., None]
            thick = .35 + .35 * bristles + .3 * np.clip(distance, 0, 1) ** 3  # paint piles up at the edges of a stroke
            height[place] += (thick - height[place]) * cover
    return np.clip(canvas, 0, 1), height


def grain(length, width):
    """Dark and light along a board, about -1 to 1, as (across, along)."""
    lines = blur(rng.standard_normal((width, length)), .6)
    kernel = 60
    padded = np.pad(lines, ((0, 0), (kernel, kernel)), mode='reflect')
    total = np.cumsum(padded, 1)
    lines = total[:, 2 * kernel:] - total[:, :-2 * kernel]
    return np.clip(lines / lines.std() / 2, -1, 1)


places = {}  # name -> left, bottom, width, height
maps = {kind: np.zeros((N, N, 3)) for kind in ('color', 'specular', 'roughness', 'ao')}
relief, nearest = np.zeros((N, N)), np.full((N, N), np.inf)
yy, xx = np.mgrid[0:N, 0:N]


def put(name, left, bottom, layers):
    """Puts one part on the images. What is between the parts takes the color of the nearest one."""
    h, w = layers['color'].shape[:2]
    assert left >= 0 and bottom >= 0 and left + w <= N and bottom + h <= N, name
    places[name] = left, bottom, w, h
    nx, ny = np.clip(xx, left, left + w - 1), np.clip(yy, bottom, bottom + h - 1)
    d = np.hypot(xx - nx, yy - ny)
    near = d < nearest
    at = ny[near] - bottom, nx[near] - left
    for kind in maps:
        maps[kind][near] = layers[kind][at] if kind == 'color' else layers[kind][at][:, None]
    relief[near], nearest[near] = layers['relief'][at], d[near]


picture = bpy.data.images.load(os.path.join(HERE, FILE))
w, h = picture.size
assert (w, h) == (2 * MOTIF[0], 2 * MOTIF[1]), f'{FILE} has to be {2 * MOTIF[0]} x {2 * MOTIF[1]} pixels'
pixels = np.empty(w * h * 4, np.float32)
picture.pixels.foreach_get(pixels)
bpy.data.images.remove(picture)
motif, thickness = pixels.reshape(h, w, 4)[..., :3].astype(float), np.zeros((h, w))
if IS_PAINTING:
    motif, thickness = paint(motif)
motif, thickness = halve(motif), halve(thickness)
w, h = MOTIF
mx, mz = HX - FRAME, HZ - FRAME  # half size of the motif
v, u = np.mgrid[0:h, 0:w] + .5
shadow = np.ones((h, w))
for d in (u / w * 2 * mx, (1 - u / w) * 2 * mx, v / h * 2 * mz, (1 - v / h) * 2 * mz):  # beside the four edges of the frame
    shadow *= 1 - .45 * (1 - d / np.hypot(d, SETBACK))
even = lambda value: np.full((h, w), value)
put('motif', 2, 2, {'color': motif, 'specular': even(.3 if IS_PAINTING else .4), 'roughness': even(.6 if IS_PAINTING else .4), 'ao': shadow,
                    'relief': thickness * .0011})

wood, joint = (rgb('6B4527'), rgb('2E1C10')) if IS_PAINTING else (rgb('2A272C'), rgb('121014'))
start = (h if IS_PAINTING else w) + 2 + GAP
for name, length, width in (('long', 2 * max(HX, HZ), FRAME), ('short', 2 * min(HX, HZ), FRAME), ('outside', 2 * max(HX, HZ), DEPTH), ('inside', 2 * max(mx, mz), SETBACK)):
    w, h = round(length * DENSITY), max(3, round(width * DENSITY))
    lines = grain(w, h) if IS_PAINTING else np.zeros((h, w))
    v, u = np.mgrid[0:h, 0:w] + .5
    miter = np.zeros((h, w), bool)
    if name in ('long', 'short'):  # v goes from the inner to the outer edge
        miter = np.minimum(u, w - u) < h - v + 1.2
    color = np.where(miter[..., None], joint, wood * (1 + .22 * lines[..., None]))
    layers = {'color': np.clip(color, 0, 1), 'specular': np.where(miter, .1, .25 if IS_PAINTING else .4), 'roughness': np.where(miter, .9, .55 - .04 * lines),
              'ao': np.where(miter, .7, .75 if name == 'inside' else 1), 'relief': .00012 * lines}
    if not IS_PAINTING:
        layers = {kind: a.swapaxes(0, 1) for kind, a in layers.items()}
    put(name, *((2, start) if IS_PAINTING else (start, 2)), layers)
    start += h + GAP
images = dict(maps)
if IS_PAINTING:
    pixel = 2 * mx / MOTIF[0]  # meters; the frame's pixels are a little larger, which its faint relief doesn't show
    dx, dy = [(np.roll(relief, -1, axis) - np.roll(relief, 1, axis)) / (2 * pixel) for axis in (1, 0)]
    apart = nearest > 0  # no steps between the parts
    for i in (-1, 1):
        for axis in (0, 1):
            apart |= np.roll(nearest > 0, i, axis)
    dx[apart] = dy[apart] = 0
    normal = np.dstack([-dx, -dy, np.ones_like(dx)])
    images['normal'] = normal / np.linalg.norm(normal, axis=2, keepdims=True) * .5 + .5

# --- Mesh, one closed body. The front is at +Y; seen from there, +X is on the left.
verts, polygons, uvs = [], [], []
Y = Vector((0, 1, 0))


def face(points, right, up, name):
    """One face, laid on the middle of its place as it is seen from the front."""
    left, bottom, w, h = places[name]
    scale = Vector((w / (2 * mx), h / (2 * mz))) if name == 'motif' else Vector((DENSITY, DENSITY))
    points = [Vector(p) for p in points]
    flat = [(p.dot(right), p.dot(up)) for p in points]
    middle = [(min(p[i] for p in flat) + max(p[i] for p in flat)) / 2 for i in (0, 1)]
    normal = (points[1] - points[0]).cross(points[2] - points[0])
    assert normal.dot(right.cross(up)) > 0, name
    polygons.append(tuple(range(len(verts), len(verts) + 4)))
    verts.extend(points)
    uvs.extend(((left + w / 2 + (a - middle[0]) * scale[0]) / N, (bottom + h / 2 + (b - middle[1]) * scale[1]) / N) for a, b in flat)


front, back = DEPTH - SETBACK, 0
for outward, along, half, other in ((Vector((0, 0, 1)), Vector((-1, 0, 0)), HZ, HX), (Vector((0, 0, -1)), Vector((1, 0, 0)), HZ, HX),
                                    (Vector((1, 0, 0)), Vector((0, 0, 1)), HX, HZ), (Vector((-1, 0, 0)), Vector((0, 0, -1)), HX, HZ)):
    # Of each side of the frame: front, outside, inside. along = to the right, seen from the front with outward up.
    at = lambda a, o, y: along * a + outward * o + Y * y
    side = 'long' if other > half else 'short'
    # On the image, boards lie along U with the outer edge up, or along V with the outer edge at the right.
    laid = (lambda right, up: (right, up)) if IS_PAINTING else (lambda right, up: (up, -right))
    inner, short = half - FRAME, other - FRAME
    face([at(-short, inner, DEPTH), at(short, inner, DEPTH), at(other, half, DEPTH), at(-other, half, DEPTH)], *laid(along, outward), side)
    face([at(-other, half, DEPTH), at(other, half, DEPTH), at(other, half, back), at(-other, half, back)], *laid(along, -Y), 'outside')
    face([at(-short, inner, front), at(short, inner, front), at(short, inner, DEPTH), at(-short, inner, DEPTH)], *laid(along, Y), 'inside')
left, up = Vector((-1, 0, 0)), Vector((0, 0, 1))
face([(mx, front, -mz), (-mx, front, -mz), (-mx, front, mz), (mx, front, mz)], left, up, 'motif')
face([(-HX, 0, -HZ), (HX, 0, -HZ), (HX, 0, HZ), (-HX, 0, HZ)], -left, up, 'motif')  # at the wall, never seen
uvs[-4:] = [(places['motif'][0] + a * 8 + 40, places['motif'][1] + b * 8 + 40) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))]
uvs[-4:] = [(a / N, b / N) for a, b in uvs[-4:]]

index, shared, corners = {}, [], []
for v in verts:  # corners that meet are one vertex
    key = tuple(round(c * 1e5) for c in v)
    if key not in index:
        index[key] = len(shared)
        shared.append(v)
    corners.append(index[key])
model = bpy.data.collections['Model']
for old in list(model.objects):
    bpy.data.objects.remove(old)
for old in [m for m in bpy.data.meshes if m.users == 0]:
    bpy.data.meshes.remove(old)
mesh = bpy.data.meshes.new(NAME)
mesh.from_pydata(shared, [], [[corners[i] for i in polygon] for polygon in polygons])
layer = mesh.uv_layers.new(name='UVMap')
for i, uv in enumerate(uvs):
    layer.data[i].uv = uv
assert not mesh.validate()
body = bpy.data.materials['body']
mesh.materials.append(body)
model.objects.link(bpy.data.objects.new(NAME, mesh))

# --- Files of the images, and the nodes of the material that show them.
os.makedirs(OUT, exist_ok=True)
for kind, values in images.items():
    picture = bpy.data.images.new('tmp', N, N, alpha=False)
    picture.pixels.foreach_set(np.dstack([np.rint(np.clip(values, 0, 1) * 255) / 255, np.ones((N, N))]).astype(np.float32).ravel())
    picture.filepath_raw = os.path.join(OUT, f'{NAME}_body_{kind}.png')
    picture.file_format = 'PNG'
    picture.save()
    bpy.data.images.remove(picture)
body.use_nodes = True
nodes, links = body.node_tree.nodes, body.node_tree.links
for old in [n for n in nodes if n.type in ('TEX_IMAGE', 'NORMAL_MAP')]:
    nodes.remove(old)
for old in [i for i in bpy.data.images if i.users == 0]:
    bpy.data.images.remove(old)
shader = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
SOCKETS = {'color': 'Base Color', 'normal': 'Normal', 'specular': 'Specular IOR Level', 'roughness': 'Roughness', 'ao': None}
for row, (kind, socket) in enumerate((k, s) for k, s in SOCKETS.items() if k in images):
    node = nodes.new('ShaderNodeTexImage')
    node.location = (-700, 300 - 300 * row)
    path = os.path.join(OUT, f'{NAME}_body_{kind}.png')
    node.image = bpy.data.images.load(path)
    node.image.filepath = bpy.path.relpath(path)
    if kind == 'color':
        nodes.active = node
    else:
        node.image.colorspace_settings.name = 'Non-Color'
    output = node.outputs[0]
    if kind == 'normal':
        bump = nodes.new('ShaderNodeNormalMap')
        bump.location = (-300, 0)
        links.new(output, bump.inputs['Color'])
        output = bump.outputs[0]
    if socket:
        links.new(output, shader.inputs[socket])
    else:
        node.label = 'Ambient occlusion: only for Stride'
edges = {}
for p in mesh.polygons:
    for key in p.edge_keys:
        edges[key] = edges.get(key, 0) + 1
bpy.ops.wm.save_mainfile()
print('INFO', NAME, 'triangles', sum(len(p) - 2 for p in polygons), 'open edges', sum(n != 2 for n in edges.values()), 'images', *images,
      'box', [round(min(v[i] for v in shared), 4) for i in range(3)], [round(max(v[i] for v in shared), 4) for i in range(3)])
if IS_PAINTING:
    print('INFO steepest slope', round(float(np.degrees(np.arctan(np.hypot(dx, dy).max())))), 'degrees, typical', round(float(np.degrees(np.arctan(np.median(np.hypot(dx, dy))))), 1))
