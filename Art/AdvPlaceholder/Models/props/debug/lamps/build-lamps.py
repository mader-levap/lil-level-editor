"""Makes a lamp, debug.ent.lamp.*: replaces the mesh in the open .blend, writes its images and shows them in its material.

Every lamp is a set of closed round parts. All sides of a part show the same place of the image. Nothing here is random.

Usage, from the root of the editor repository, for ceiling, standing or wall:
  blender --background Art/AdvPlaceholder/Models/props/debug/lamps/wall/wall.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/props/debug/lamps/build-lamps.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/lamps/wall
"""
import bpy, os, math, numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 6))
NAME = os.path.splitext(os.path.basename(bpy.data.filepath))[0]
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Models/props/debug/lamps', NAME)
DENSITY = 128  # pixels per meter
GAP = 4  # pixels between the places on the image; keeps colors from running into each other
SIZE = {'ceiling': (128, 64), 'standing': (128, 128), 'wall': (64, 64)}[NAME]  # of the image

rgb = lambda text: np.array([int(text[i:i + 2], 16) for i in (0, 2, 4)]) / 255


class Surface:
    """What a place on the image looks like. glow = color it glows in; level = how strongly, 0 to 1, along the part from its start to its end."""

    def __init__(self, color, roughness, specular=0, metal=0, glow=None, level=(1, 1), shade=(1, 1), relief=0, uneven=0):
        self.color, self.roughness, self.specular, self.metal = rgb(color), roughness, specular, metal
        self.glow, self.level, self.shade = glow and rgb(glow), level, shade
        self.relief, self.uneven = relief, uneven  # meters, and share of the color


class Island:
    """A place on the image, as large as the first face that uses it."""

    def __init__(self, surface, width, height, lengthwise):
        self.surface, self.lengthwise = surface, lengthwise
        self.width, self.height = max(2, math.ceil(width * DENSITY)), max(2, math.ceil(height * DENSITY))


islands, verts, polygons, uvs = {}, [], [], []


def face(points, normal, up, surface, key, lengthwise=False, longest=None):
    """One face, laid flat on the image as it is seen from the front, with up at the top. Longer ones than longest are pressed together."""
    normal, up = normal.normalized(), up.normalized()
    right = up.cross(normal)
    flat = [(p.dot(right), p.dot(up)) for p in points]
    low, high = [min(p[i] for p in flat) for i in (0, 1)], [max(p[i] for p in flat) for i in (0, 1)]
    height = high[1] - low[1]
    press = min(1, longest / height) if longest else 1
    island = islands.setdefault(key, Island(surface, high[0] - low[0], height * press, lengthwise))
    assert (points[1] - points[0]).cross(points[2] - points[0]).dot(normal) > 0, key
    start = len(verts)
    verts.extend(points)
    polygons.append(tuple(range(start, start + len(points))))
    uvs.extend((island, (x - (low[0] + high[0]) / 2) * DENSITY, (y - (low[1] + high[1]) / 2) * press * DENSITY) for x, y in flat)


def lathe(part, profile, sides, surfaces, place=Matrix(), longest=None):
    """A closed round part. profile = its outline as (radius, height), going up on the outside; a radius of 0 closes it with a flat end.
    surfaces = one for each step of the outline."""
    rings = [[place @ Vector((r * math.sin(2 * math.pi * i / sides), r * math.cos(2 * math.pi * i / sides), z)) for i in range(sides)] for r, z in profile]
    axis = (place.to_3x3() @ Vector((0, 0, 1))).normalized()
    side = (place.to_3x3() @ Vector((1, 0, 0))).normalized()
    for step, surface in enumerate(surfaces):
        (r0, z0), (r1, z1) = profile[step], profile[step + 1]
        low, high, key = rings[step], rings[step + 1], f'{part} {step}'
        if r0 == 0 or r1 == 0:  # a flat end
            outward = axis if r1 == 0 else -axis
            ring = high if r0 == 0 else low
            points = ring[::-1] if r1 == 0 else ring
            face(points, outward, side, surface, f'{part} end {max(r0, r1)} {id(surface)}')  # equal ends share a place
            continue
        for i in range(sides):
            j = (i + 1) % sides
            points = [low[j], low[i], high[i], high[j]]
            along = (high[i] + high[j] - low[i] - low[j]) / 2
            across = low[i] - low[j]
            face(points, across.cross(along), along, surface, key, lengthwise=True, longest=longest)


# --- The lamps, in meters as in the catalog.
if NAME == 'ceiling':
    green = dict(color='2F8556', roughness=.5, specular=.35)
    white = dict(color='F2EAD8', roughness=.4, specular=.5)
    warm, bulb = 'FFE0A8', 'FFF4DC'
    paint, thin = Surface(**green), .012
    lathe('disc', [(0, -.02), (.06, -.02), (.06, 0), (0, 0)], 12, [paint] * 3)
    lathe('rod', [(0, -.205), (.01, -.205), (.01, -.015), (0, -.015)], 8, [paint, Surface(**green, shade=(.6, .75)), paint], longest=.1)
    lathe('shade', [(.25 - thin, -.4), (.25, -.4), (.05, -.2), (0, -.2)], 12, [Surface(**white), paint, paint])
    # The inside goes on from the lower edge, up to the closed top.
    lathe('inside', [(0, -.21), (.05 - thin / 2, -.21), (.25 - thin, -.4)], 12,
          [Surface(**white, glow=warm, level=(.5, .5)), Surface(**white, glow=warm, level=(.5, .2), shade=(.7, 1))])
    light = Surface('FFF8EC', .3, .4, glow=bulb)
    lathe('bulb', [(0, -.335), (.025, -.335), (.045, -.305), (.045, -.27), (.02, -.205), (0, -.205)], 8, [light] * 5)
elif NAME == 'standing':
    black = dict(color='2A2826', roughness=.45, specular=.4)
    cloth, warm, thin = dict(color='EBD9B4', roughness=.95, specular=.15, relief=.0004, uneven=.02), 'FFC67C', .01
    paint = Surface(**black)
    lathe('foot', [(0, 0), (.15, 0), (.15, .025), (0, .025)], 12, [paint] * 3)
    lathe('pole', [(0, .02), (.0125, .02), (.0125, 1.695), (0, 1.695)], 8, [paint, Surface(**black, shade=(.75, .9)), paint], longest=.4)
    lathe('shade', [(.2 - thin, 1.35), (.2, 1.35), (.16, 1.7), (0, 1.7)], 12,
          [Surface(**cloth, glow=warm, level=(.3, .3)), Surface(**cloth, glow=warm, level=(.25, .6, .5)), Surface(**cloth, glow=warm, level=(.35, .35))])
    lathe('inside', [(0, 1.69), (.16 - thin, 1.69), (.2 - thin, 1.35)], 12,
          [Surface(**cloth, glow=warm, level=(1, 1), shade=(.7, .7)), Surface(**cloth, glow=warm, level=(1, 1, .7), shade=(.7, 1))])
else:
    metal = dict(color='C8A03C', roughness=.35, metal=1)
    glass, warm = dict(color='F6F2EA', roughness=.2, specular=.5), 'FFEACC'
    brass = Surface(**metal)
    to_room = lambda y, z: Matrix.Translation((0, y, z)) @ Matrix.Rotation(-math.pi / 2, 4, 'X')  # height of the outline goes to +Y
    lathe('plate', [(0, 0), (.05, 0), (.05, .015), (0, .015)], 12, [brass] * 3, to_room(0, -.1))
    lathe('arm', [(0, .01), (.01, .01), (.01, .125), (0, .125)], 8, [brass, Surface(**metal, shade=(.7, .7)), brass], to_room(0, -.1))
    lathe('holder', [(0, -.115), (.04, -.115), (.04, -.075), (0, -.075)], 12, [brass, Surface(**metal, shade=(1, .7)), brass], Matrix.Translation((0, .125, 0)))
    glowing = lambda *level: Surface(**glass, glow=warm, level=level)
    lathe('shade', [(0, -.08), (.075, -.08), (.075, .15), (0, .15)], 12, [glowing(.8, .8), glowing(.8, 1, 1, .8), glowing(.8, .8)],
          Matrix.Translation((0, .125, 0)))

# --- Places on the image, the highest first, in rows.
WIDTH, HEIGHT = SIZE
x = y = 2
row = 0
for island in sorted(islands.values(), key=lambda i: (-i.height, -i.width)):
    if x + island.width > WIDTH - 2:
        x, y, row = 2, y + row + GAP, 0
    island.x, island.y, row = x, y, max(row, island.height)
    x += island.width + GAP
    assert island.x + island.width <= WIDTH - 2 and island.y + island.height <= HEIGHT - 2, 'the image is too small'

images = {kind: np.zeros((HEIGHT, WIDTH, 3)) for kind in ('color', 'specular', 'metal', 'roughness', 'ao', 'emissive')}
relief, distance = np.zeros((HEIGHT, WIDTH)), np.full((HEIGHT, WIDTH), np.inf)
yy, xx = np.mgrid[0:HEIGHT, 0:WIDTH]
rng = np.random.default_rng(7)
for island in islands.values():
    s, shape = island.surface, (island.height, island.width)
    along = (np.arange(island.height) + .5) / island.height if island.lengthwise else np.zeros(island.height)
    steps = lambda values: np.repeat(np.interp(along, np.linspace(0, 1, len(values)), values)[:, None], island.width, 1)
    noise = np.clip(rng.standard_normal(shape), -2, 2)
    glow = np.zeros(shape + (3,)) if s.glow is None else s.glow * (steps(s.level) ** (1 / 2.2))[..., None]
    even = lambda value: np.full(shape + (3,), float(value))
    values = {'color': np.clip(s.color * (1 + s.uneven * noise[..., None]), 0, 1), 'specular': even(s.specular), 'metal': even(s.metal),
              'roughness': even(s.roughness), 'ao': np.repeat(steps(s.shade)[..., None], 3, 2), 'emissive': glow}
    # What is between the places takes the color of the nearest one.
    nx, ny = np.clip(xx, island.x, island.x + island.width - 1), np.clip(yy, island.y, island.y + island.height - 1)
    d = np.hypot(xx - nx, yy - ny)
    near = d < distance
    at = ny[near] - island.y, nx[near] - island.x
    for kind in images:
        images[kind][near] = values[kind][at]
    relief[near], distance[near] = s.relief * noise[at], d[near]
del images['specular' if images['metal'].any() else 'metal']
if relief.any():
    dx, dy = [(np.roll(relief, -1, axis) - np.roll(relief, 1, axis)) / 2 * DENSITY for axis in (1, 0)]
    normal = np.dstack([-dx, -dy, np.ones_like(dx)])
    images['normal'] = normal / np.linalg.norm(normal, axis=2, keepdims=True) * .5 + .5

# --- Mesh. Corners of one part that meet are one vertex.
index, shared, corners = {}, [], []
for v in verts:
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
for i, (island, u, v) in enumerate(uvs):
    layer.data[i].uv = ((island.x + island.width / 2 + u) / WIDTH, (island.y + island.height / 2 + v) / HEIGHT)
assert not mesh.validate()
body = bpy.data.materials['body']
mesh.materials.append(body)
model.objects.link(bpy.data.objects.new(NAME, mesh))

# --- Images, rows from below, and the nodes of the material that show them.
os.makedirs(OUT, exist_ok=True)
for kind, values in images.items():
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
shader.inputs['Emission Strength'].default_value = 1
SOCKETS = {'color': 'Base Color', 'normal': 'Normal', 'specular': 'Specular IOR Level', 'metal': 'Metallic', 'roughness': 'Roughness', 'emissive': 'Emission Color', 'ao': None}
for row, (kind, socket) in enumerate((k, s) for k, s in SOCKETS.items() if k in images):
    node = nodes.new('ShaderNodeTexImage')
    node.location = (-700, 300 - 300 * row)
    path = os.path.join(OUT, f'{NAME}_body_{kind}.png')
    node.image = bpy.data.images.load(path)
    node.image.filepath = bpy.path.relpath(path)
    if kind == 'color':
        nodes.active = node
    elif kind != 'emissive':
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
