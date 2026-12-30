"""Makes a book, debug.ent.book*: replaces the mesh in the open .blend, writes its images and shows them in its material.

All books are built the same way and differ in size, cover and whether the pages are set back. Nothing here is random.

Usage, from the root of the editor repository, for novel, children, encyclopedia or paperback:
  blender --background Art/AdvPlaceholder/Models/props/debug/books/novel/novel.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/props/debug/books/build-books.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/books/novel
"""
import bpy, os, numpy as np
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 6))
NAME = os.path.splitext(os.path.basename(bpy.data.filepath))[0]
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Models/props/debug/books', NAME)
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

# Size in meters, as in the catalog: height (X), depth (Y), thickness (Z). Cover = thickness of the covers, and setback of the
# pages behind them; none for a plain block. Pixels = size on the image, about 128 per meter.
BOOKS = {
    'novel': dict(size=(.25, .18, .05), pixels=(32, 23, 6), cover=.006, setback=.008),
    'children': dict(size=(.24, .24, .02), pixels=(32, 32, 3)),
    'encyclopedia': dict(size=(.30, .22, .08), pixels=(38, 28, 10), cover=.01, setback=.01),
    'paperback': dict(size=(.18, .12, .03), pixels=(24, 16, 4)),
}
BOOK = BOOKS[NAME]
(L, D, T), (PH, PW, PT) = BOOK['size'], BOOK['pixels']
C, S = BOOK.get('cover', 0), BOOK.get('setback', 0)
WIDTH, HEIGHT, GAP = 128, 64, 4  # pixels; the gaps keep colors from running into each other

# --- Image. Each part is a rectangle on it: left, bottom, width, height. Seen from the front, the top of the book is up.
parts, left = {}, 2
for part, width in (('front', PW), ('back', PW), ('spine', PT), ('edge', PT), ('plain', PW if C else 0)):
    if width:
        parts[part] = (left, 2, width, PH)
        left += width + GAP
parts['end'] = (2, 2 + PH + GAP, PW, PT)  # pages at top and bottom of the book
assert left - GAP <= WIDTH - 2 and 2 + PH + GAP + PT <= HEIGHT - 2

rgb = lambda text: np.array([int(text[i:i + 2], 16) for i in (0, 2, 4)]) / 255
color = {part: np.zeros((r[3], r[2], 3)) for part, r in parts.items()}
relief = {part: np.zeros((r[3], r[2])) for part, r in parts.items()}  # meters
rough = {part: np.zeros((r[3], r[2])) for part, r in parts.items()}
specular = {part: np.zeros((r[3], r[2])) for part, r in parts.items()}  # 0 to 1 for 0 to 8 %
shade = {part: np.ones((r[3], r[2])) for part, r in parts.items()}
COVERS, PAGES = [p for p in parts if p not in ('edge', 'end')], ['edge', 'end']


def fill(names, value, roughness, reflection):
    """One surface on whole parts."""
    for part in names:
        color[part][:], rough[part][:], specular[part][:] = rgb(value), roughness, reflection


def paint(part, rows, columns, value, roughness=None, reflection=None, height=0):
    """Another color on some pixels; rows are counted from the top of the book."""
    at = (slice(PH - rows.stop, PH - rows.start), columns)
    color[part][at] = rgb(value)
    relief[part][at] += height
    if roughness is not None:
        rough[part][at], specular[part][at] = roughness, reflection


def groove(column, depth):
    """A groove along the spine on both covers, some pixels away from it."""
    relief['front'][:, column] -= depth
    relief['back'][:, PW - 1 - column] -= depth


ALL = slice(0, None)
if NAME == 'novel':
    fill(COVERS, '00968C', .85, .2)
    fill(PAGES, 'EDE3C8', .9, .2)
    paint('spine', slice(4, 8), ALL, 'EDE3C8')
    groove(2, .0015)
elif NAME == 'children':
    fill(COVERS, '46AAE6', .45, .35)
    fill(PAGES, 'F2F2EE', .7, .25)
    paint('front', slice(24, 32), ALL, '4CB43C')
    # The sun, about 10 cm wide and in the middle of the sky; its edge is smooth.
    samples, radius, middle = 8, .05 * PW / D, (16, 20)
    yy, xx = (np.mgrid[0:PH * samples, 0:PW * samples] + .5) / samples
    inside = (np.hypot(xx - middle[0], yy - middle[1]) < radius).reshape(PH, samples, PW, samples).mean((1, 3))[..., None]
    color['front'] = color['front'] * (1 - inside) + rgb('FFD21E') * inside
    for block, value in enumerate(('E63C32', 'FFD21E', '4CB43C', '2D6EDC')):
        paint('spine', slice(8 * block, 8 * block + 8), ALL, value)
elif NAME == 'encyclopedia':
    gold = dict(value='C8A03C', roughness=.45, reflection=.4)
    fill(COVERS, '5A1E1E', .55, .3)
    fill(PAGES, 'A88A3E', .6, .3)
    for part in ('front', 'back'):
        for rows, columns in ((slice(2, 3), slice(2, PW - 2)), (slice(PH - 3, PH - 2), slice(2, PW - 2)),
                              (slice(2, PH - 2), slice(2, 3)), (slice(2, PH - 2), slice(PW - 3, PW - 2))):
            paint(part, rows, columns, **gold)
    paint('spine', slice(3, 5), ALL, height=.0015, **gold)
    paint('spine', slice(PH - 5, PH - 3), ALL, height=.0015, **gold)
    paint('spine', slice(8, 18), slice(1, PT - 1), '1E1416')
    paint('spine', slice(12, 13), slice(3, PT - 3), **gold)
    groove(1, .002)
else:
    fill(COVERS, 'E07832', .6, .25)
    fill(PAGES, 'D2C8B0', .9, .2)
    for part in ('front', 'spine', 'back'):
        paint(part, slice(2, 7), ALL, 'F0E6CD')
    groove(1, .0006)

# The surface isn't perfectly even: cloth, leather, card and the edges of the pages.
rng = np.random.default_rng(7)
UNEVEN = {'novel': (.02, .0002), 'children': (.004, 0), 'encyclopedia': (.05, .0004), 'paperback': (.012, .0001)}[NAME]
for part in parts:
    noise = np.clip(rng.standard_normal(relief[part].shape), -2, 2)
    amount, depth = UNEVEN if part in COVERS else (.02, 0)
    color[part] = np.clip(color[part] * (1 + amount * noise[..., None]), 0, 1)
    relief[part] += depth * noise

if C:  # Pages are darker beside the covers.
    shade['edge'][:, [0, -1]] = .7
    shade['end'][[0, -1], :] = .7


def image(values):
    """The whole image from its parts. What is between them takes the color of the nearest one."""
    first = next(iter(values.values()))
    result = np.zeros((HEIGHT, WIDTH) + first.shape[2:])
    distance = np.full((HEIGHT, WIDTH), np.inf)
    yy, xx = np.mgrid[0:HEIGHT, 0:WIDTH]
    for part, (x, y, w, h) in parts.items():
        nx, ny = np.clip(xx, x, x + w - 1), np.clip(yy, y, y + h - 1)
        d = np.hypot(xx - nx, yy - ny)
        near = d < distance
        result[near], distance[near] = values[part][ny[near] - y, nx[near] - x], d[near]
    return result


height, pixel = image(relief), L / PH
dx, dy = [(np.roll(height, -1, axis) - np.roll(height, 1, axis)) / (2 * pixel) for axis in (1, 0)]
normal = np.dstack([-dx, -dy, np.ones_like(dx)])
normal /= np.linalg.norm(normal, axis=2, keepdims=True)
images = {'color': image(color), 'specular': image(specular), 'roughness': image(rough)}
if NAME != 'children':
    images['normal'] = normal * .5 + .5
if C:
    images['ao'] = image(shade)

# --- Mesh.
verts, polygons, uvs = [], [], []


def face(corner, U, V, w, h, part, size=None):
    """A rectangle seen from the front, U to the right and V up. size = pixels it takes of its part; none for the whole part."""
    x, y, pw, ph = parts[part]
    pw, ph = size or (pw, ph)
    start, corner = len(verts), Vector(corner)
    verts.extend([corner, corner + U * w, corner + U * w + V * h, corner + V * h])
    polygons.append(tuple(range(start, start + 4)))
    uvs.extend([(u / WIDTH, v / HEIGHT) for u, v in ((x, y), (x + pw, y), (x + pw, y + ph), (x, y + ph))])


bottom, top, back, front = -L / 2, L / 2, -D / 2, D / 2  # of the book: X and Y; the spine is at the front
px = lambda length: length / L * PH
face((bottom, front, T), -Y, X, D, L, 'front')
face((bottom, back, 0), Y, X, D, L, 'back')
face((bottom, front, 0), Z, X, T, L, 'spine')
if not C:
    face((bottom, back, T), -Z, X, T, L, 'edge')
    face((top, back, 0), Y, Z, D, T, 'end')
    face((bottom, front, 0), -Y, Z, D, T, 'end')
else:
    # Covers and spine are one piece. Edges and insides of the covers show the plain cover.
    for z in (0, T - C):
        face((bottom, back, z + C), -Z, X, C, L, 'plain', (px(C), PH))
    face((bottom, front - C, C), -Y, X, D - C, L, 'plain')
    face((bottom, back, T - C), Y, X, D - C, L, 'plain')
    face((bottom, front - C, T - C), -Z, X, T - 2 * C, L, 'plain', (px(T - 2 * C), PH))
    outline = [(back, 0), (front, 0), (front, T), (back, T), (back, T - C), (front - C, T - C), (front - C, C), (back, C)]
    for x, sign in ((top, 1), (bottom, -1)):
        start = len(verts)
        points = outline if sign > 0 else outline[::-1]
        verts.extend(Vector((x, y, z)) for y, z in points)
        polygons.append(tuple(range(start, start + len(points))))
        px0, py0 = parts['plain'][:2]
        uvs.extend(((px0 + px(y - back if sign > 0 else front - y)) / WIDTH, (py0 + px(z)) / HEIGHT) for y, z in points)
    # The pages are a block of their own that reaches 1 mm into covers and spine.
    e = .001
    x0, x1, y0, y1, z0, z1 = bottom + S, top - S, back + S, front - C + e, C - e, T - C + e
    face((x0, y0, z1), -Z, X, z1 - z0, x1 - x0, 'edge')
    face((x1, y0, z0), Y, Z, y1 - y0, z1 - z0, 'end')
    face((x0, y1, z0), -Y, Z, y1 - y0, z1 - z0, 'end')
    face((x0, y1, z1), -Y, X, y1 - y0, x1 - x0, 'plain')  # these three can't be seen
    face((x0, y0, z0), Y, X, y1 - y0, x1 - x0, 'plain')
    face((x0, y1, z0), Z, X, z1 - z0, x1 - x0, 'plain', (px(z1 - z0), PH))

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

# --- Images, rows from below, and the nodes of the material that show them.
os.makedirs(OUT, exist_ok=True)
for kind, values in images.items():
    values = values if values.ndim == 3 else np.repeat(values[..., None], 3, 2)
    picture = bpy.data.images.new('tmp', WIDTH, HEIGHT, alpha=False)
    picture.pixels.foreach_set(np.dstack([np.rint(values * 255) / 255, np.ones((HEIGHT, WIDTH))]).astype(np.float32).ravel())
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
for row, (kind, socket) in enumerate((('color', 'Base Color'), ('normal', 'Normal'), ('specular', 'Specular IOR Level'), ('roughness', 'Roughness'), ('ao', None))):
    if kind not in images:
        continue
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
      'slope', round(float(np.degrees(np.arctan(np.hypot(dx, dy).max())))))
