"""Makes the handle of doors, debug.geo.door.handle: replaces the mesh in the open handle.blend and writes its images.

A round bar goes through the leaf, and at each end of it an oval lever points to the hinges. Brass with faint brush marks.
The material of the .blend stays as it is; it already shows the images. Nothing here is random.

Usage, from the root of the editor repository, with the .blend closed in other Blenders:
  blender --background Art/AdvPlaceholder/Models/doors/debug/handle/handle.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/doors/debug/handle/build-handle.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export doors/debug/handle
"""
import bpy, os, numpy as np
from math import cos, sin, pi, hypot
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 6))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Models/doors/debug/handle')
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

# Meters, in the box of the catalog: X 0.625 to 0.745, Y -0.115 to 0.045, Z around 1. The leaf is from Y -0.055 to -0.015.
HINGE_END, HEIGHT, MIDDLE, FRONT = .625, 1.0, -.035, .045   # MIDDLE = middle of the leaf
BAR_RADIUS, BAR_RIM = .015, .003                            # rim = how far the edge at the end is rounded
LEVER_HEIGHT, LEVER_THICKNESS, LEVER_RIM = .022, .018, .006
LEVER_Y = FRONT - .001 - LEVER_THICKNESS / 2                # the bar ends 1 mm in front of the lever
BAR_X = .745 - BAR_RADIUS
BAR_SIDES, BAR_STEPS, LEVER_SIDES, LEVER_STEPS = 12, 1, 10, 2

# The image: pixels, and the meters it shows. Bar and lever each lie on it once; the other side of the leaf shows the same.
N, S = 128, .17
BAR_AT, LEVER_AT, BAR_CAP_AT, LEVER_CAP_AT = (2, 2), (2, 77), (84, 14), (106, 88)  # corner, corner, middle, middle

faces = []  # each: list of (point, normal, uv)


def rod(start, D, B, a, b, length, rim, sides, steps, at, cap_at):
    """A rod with an oval section, from start along D, its end rounded and closed. a = half its height, b = half its width along B."""
    A = -Z                                     # the seam is below
    assert (B.cross(A) - D).length < 1e-6      # or the image would be mirrored
    angles = [2 * pi * i / sides for i in range(sides + 1)]
    turns = [pi / 2 * i / steps for i in range(steps + 1)]
    rings = [(0, 0, 0, 0)] + [(length - rim + rim * sin(t), rim * (1 - cos(t)), t, length - rim + rim * t) for t in turns]
    around = [0]
    for p, q in zip(angles, angles[1:]):
        around.append(around[-1] + hypot(a * (cos(q) - cos(p)), b * (sin(q) - sin(p))))

    def point(ring, i):
        along, inset, _, _ = ring
        return start + D * along + A * ((a - inset) * cos(angles[i])) + B * ((b - inset) * sin(angles[i]))

    def corner(ring, i):
        out = (A * (cos(angles[i]) / a) + B * (sin(angles[i]) / b)).normalized()
        return point(ring, i), out * cos(ring[2]) + D * sin(ring[2]), ((at[0] + ring[3] / S * N) / N, (at[1] + around[i] / S * N) / N)

    for r, q in zip(rings, rings[1:]):
        for i in range(sides):
            faces.append([corner(r, i), corner(q, i), corner(q, i + 1), corner(r, i + 1)])
    end = []
    for i in reversed(range(sides)):
        p = point(rings[-1], i)
        flat = p - start
        end.append((p, D, (cap_at[0] / N + flat.dot(B) / S, cap_at[1] / N + flat.dot(A) / S)))
    faces.append(end)
    return rings[-1][3], around[-1]


bar = rod(Vector((BAR_X, MIDDLE, HEIGHT)), Y, X, BAR_RADIUS, BAR_RADIUS, FRONT - MIDDLE, BAR_RIM, BAR_SIDES, BAR_STEPS, BAR_AT, BAR_CAP_AT)
lever = rod(Vector((BAR_X, LEVER_Y, HEIGHT)), -X, Y, LEVER_HEIGHT / 2, LEVER_THICKNESS / 2, BAR_X - HINGE_END, LEVER_RIM,
            LEVER_SIDES, LEVER_STEPS, LEVER_AT, LEVER_CAP_AT)
# The other side of the leaf: turned by half a turn around the middle of the leaf, not mirrored.
turned = lambda v: Vector((v.x, -v.y, -v.z))
center = Vector((0, MIDDLE, HEIGHT))
faces += [[(center + turned(p - center), turned(n), uv) for p, n, uv in face] for face in faces]

# --- Mesh.
verts, index, polygons = [], {}, []
for face in faces:
    polygon = []
    for p, _, _ in face:
        key = tuple(round(c * 1e5) for c in p)
        if key not in index:
            index[key] = len(verts)
            verts.append(p)
        polygon.append(index[key])
    polygons.append(polygon)
old = [o for o in bpy.data.collections['Model'].objects]
for o in old:
    bpy.data.objects.remove(o)
for m in [m for m in bpy.data.meshes if m.users == 0]:
    bpy.data.meshes.remove(m)
me = bpy.data.meshes.new('handle')
me.from_pydata(verts, [], polygons)
corners = [c for face in faces for c in face]
layer = me.uv_layers.new(name='UVMap')
for i, (_, _, uv) in enumerate(corners):
    assert 0 <= uv[0] <= 1 and 0 <= uv[1] <= 1, uv
    layer.data[i].uv = uv
me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
me.normals_split_custom_set([tuple(n) for _, n, _ in corners])
assert not me.validate()
for p in me.polygons:  # faces must look the way their normals do
    assert all(p.normal.dot(corners[i][1]) > .5 for i in p.loop_indices)
me.materials.append(bpy.data.materials['body'])
bpy.data.collections['Model'].objects.link(bpy.data.objects.new('handle', me))

# --- Images, rows from below.
rng = np.random.default_rng(5)
kx, ky = np.fft.fftfreq(N)[None] * N, np.fft.fftfreq(N)[:, None] * N
f = np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-2 * (pi * kx * 22 / N) ** 2 - 2 * (pi * ky * .8 / N) ** 2)  # long to the right
f[0, 0] = 0
brush = np.fft.ifft2(f).real
brush /= brush.std()
height = brush * .00001
dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * N / S / 2
dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * N / S / 2
normal = np.dstack([-dx, -dy, np.ones_like(height)])
normal /= np.linalg.norm(normal, axis=2, keepdims=True)

# Shadow where lever and bar meet.
ao = np.ones((N, N))
shadow = lambda d, reach, depth: 1 - depth * (1 - d / np.hypot(d, reach))
yy, xx = np.mgrid[0:N, 0:N] + .5
part = lambda at, size: (slice(at[1] - 2, int(at[1] + size[1] / S * N) + 3), slice(0, int(at[0] + size[0] / S * N) + 3))
along, around = (xx - LEVER_AT[0]) / N * S, (yy - LEVER_AT[1]) / N * S
sel = part(LEVER_AT, lever)
ao[sel] = shadow(np.maximum(along - BAR_RADIUS, 0), .008, .45)[sel]
along, angle = (xx - BAR_AT[0]) / N * S, (yy - BAR_AT[1]) / N * S / bar[1] * 2 * pi
y, z, x = MIDDLE + along, -BAR_RADIUS * np.cos(angle), BAR_RADIUS * np.sin(angle)
oval = np.hypot((y - LEVER_Y) / (LEVER_THICKNESS / 2), z / (LEVER_HEIGHT / 2))
near = np.hypot(np.maximum(oval - 1, 0) * LEVER_THICKNESS / 2, np.maximum(x + .005, 0))  # the lever is on the side of -X
sel = part(BAR_AT, bar)
ao[sel] = shadow(near, .008, .45)[sel]

brass = np.array([0xC8, 0xA0, 0x3C]) / 255
images = {'color': np.clip(brass * (1 + .012 * brush[..., None]), 0, 1), 'normal': normal * .5 + .5, 'metal': np.ones((N, N)),
          'roughness': np.clip(.35 + .02 * brush, .27, .43), 'ao': ao}
for kind, values in images.items():
    values = values if values.ndim == 3 else np.repeat(values[..., None], 3, 2)
    image = bpy.data.images.new('tmp', N, N, alpha=False)
    image.pixels.foreach_set(np.dstack([np.rint(values * 255) / 255, np.ones((N, N))]).astype(np.float32).ravel())
    image.filepath_raw = os.path.join(OUT, f'handle_body_{kind}.png')
    image.file_format = 'PNG'
    image.save()
    bpy.data.images.remove(image)
for image in bpy.data.images:
    if image.source == 'FILE':
        image.reload()
low, high = [min(v[i] for v in verts) for i in range(3)], [max(v[i] for v in verts) for i in range(3)]
bpy.ops.wm.save_mainfile()
print('INFO triangles', sum(len(p) - 2 for p in polygons), 'box', [round(v, 4) for v in low], [round(v, 4) for v in high], 'strips px',
      [round(v / S * N, 1) for v in bar + lever], 'ao', round(float(ao.min()), 2), 'nodes', [n.image.name for n in bpy.data.materials['body'].node_tree.nodes if n.type == 'TEX_IMAGE'])
