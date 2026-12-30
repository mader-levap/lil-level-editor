"""Makes the padlock, debug.dress.lock: replaces the mesh in the open .blend and shows the shared material metal/plain in it.

A plain box with a U-shaped shackle, a bent round bar whose ends stand on the box. Nothing here is random.

Usage, from the root of the editor repository:
  blender --background Art/AdvPlaceholder/Models/doors/debug/lock/lock.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/doors/debug/lock/build-lock.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export doors/debug/lock
"""
import bpy, math, os
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 6))
METAL = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Materials/metal/plain/plain')
COLOR = 'FFC800'  # of debug.mat.lock; only for the look in Blender

# Meters, as in the catalog: the box is 10 x 4 x 10 cm around the pivot, with its back at Y = 0.
HALF, DEPTH = .05, .04
BODY_TOP = .005
BAR, SIDES = .007, 8  # radius of the shackle's bar, and its sides
BEND, STEPS = .028, 6  # radius of its bend, to the middle of the bar, and the bend's parts

# --- Parts: name, corners, faces.
low, high = (-HALF, 0, -HALF), (HALF, DEPTH, BODY_TOP)
box = [(x, y, z) for z in (low[2], high[2]) for y in (low[1], high[1]) for x in (low[0], high[0])]
box_faces = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
bend_z = HALF - BAR - BEND  # the top of the bar reaches the top of the box
path = [(Vector((BEND, 0, BODY_TOP)), Vector((1, 0, 0)))]  # middle of the bar, and the way out of the U
for i in range(STEPS + 1):
    out = Vector((math.cos(math.pi * i / STEPS), 0, math.sin(math.pi * i / STEPS)))
    path.append((Vector((0, 0, bend_z)) + out * BEND, out))
path.append((Vector((-BEND, 0, BODY_TOP)), Vector((-1, 0, 0))))
bar, bar_faces = [], []
turns = [2 * math.pi * (i + .5) / SIDES for i in range(SIDES)]
reach = BAR / math.cos(math.pi / SIDES)  # corners, so that the flat sides touch the box
for middle, out in path:
    bar += [tuple(middle + Vector((0, DEPTH / 2, 0)) + out * reach * math.cos(a) + Vector((0, reach * math.sin(a), 0))) for a in turns]
for ring in range(len(path) - 1):
    for i in range(SIDES):
        j = (i + 1) % SIDES
        a, b = ring * SIDES, (ring + 1) * SIDES
        bar_faces.append((a + i, a + j, b + j, b + i))
bar_faces += [tuple(range(SIDES))[::-1], tuple(range(len(bar) - SIDES, len(bar)))]

model, body = bpy.data.collections['Model'], bpy.data.materials['body']
for old in list(model.objects):
    bpy.data.objects.remove(old)
for old in [m for m in bpy.data.meshes if m.users == 0]:
    bpy.data.meshes.remove(old)
for number, (name, points, faces) in enumerate((('body', box, box_faces), ('shackle', bar, bar_faces))):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    mesh.update()
    mesh.materials.append(body)
    center = sum((Vector(p) for p in points), Vector()) / len(points)
    layer = mesh.uv_layers.new(name='UVMap').data
    for polygon in mesh.polygons:
        # 1 unit = 1 m. The brush marks (V) run across the box and along the shackle, and no face is mirrored.
        normal, middle = polygon.normal.copy(), polygon.center.copy()
        if name == 'shackle' and len(polygon.vertices) == 4:
            v = [mesh.vertices[i].co for i in polygon.vertices]
            along = v[2] - v[1]
        else:
            along = Vector((1, 0, 0)) if abs(normal.x) < .5 else Vector((0, 0, 1))
        along = (along - normal * along.dot(normal)).normalized()
        across = along.cross(normal)
        start = Vector(((number * 37 + polygon.index * 53) % 128 / 128, (number * 71 + polygon.index * 29) % 128 / 128))  # each face shows another place
        for loop in polygon.loop_indices:
            corner = mesh.vertices[mesh.loops[loop].vertex_index].co - middle
            layer[loop].uv = (corner.dot(across) + start.x, corner.dot(along) + start.y)
    assert not mesh.validate()
    volume = sum((p.center - center).dot(p.normal) * p.area for p in mesh.polygons)
    assert volume > 0, f'{name} is inside out'
    model.objects.link(bpy.data.objects.new(name, mesh))

# --- Nodes of the material: the shared images, the color tinted as the editor does it.
body.use_nodes = True
nodes, links = body.node_tree.nodes, body.node_tree.links
for old in [n for n in nodes if n.type not in ('BSDF_PRINCIPLED', 'OUTPUT_MATERIAL')]:
    nodes.remove(old)
for old in [i for i in bpy.data.images if i.users == 0]:
    bpy.data.images.remove(old)
shader = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
linear = lambda c: c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def image(kind, y):
    """A node with one of the images."""
    node = nodes.new('ShaderNodeTexImage')
    node.location = (-700, y)
    node.image = bpy.data.images.load(f'{METAL}_{kind}.png')
    node.image.filepath = bpy.path.relpath(f'{METAL}_{kind}.png')
    if kind != 'color':
        node.image.colorspace_settings.name = 'Non-Color'
    return node


tint = nodes.new('ShaderNodeMix')
tint.data_type, tint.blend_type, tint.location, tint.label = 'RGBA', 'MULTIPLY', (-300, 300), 'Tint: color of the catalog'
tint.inputs[0].default_value = 1
tint.inputs[7].default_value = [*(linear(int(COLOR[i:i + 2], 16) / 255) for i in (0, 2, 4)), 1]
color = image('color', 300)
links.new(color.outputs[0], tint.inputs[6])
links.new(tint.outputs[2], shader.inputs['Base Color'])
bump = nodes.new('ShaderNodeNormalMap')
bump.location = (-300, 0)
links.new(image('normal', 0).outputs[0], bump.inputs['Color'])
links.new(bump.outputs[0], shader.inputs['Normal'])
links.new(image('metal', -300).outputs[0], shader.inputs['Metallic'])
links.new(image('roughness', -600).outputs[0], shader.inputs['Roughness'])
nodes.active = color
bpy.ops.wm.save_mainfile()
corners = [v.co for o in model.objects for v in o.data.vertices]
print('INFO lock,', sum(len(p.vertices) - 2 for o in model.objects for p in o.data.polygons), 'triangles, box',
      [round(min(v[i] for v in corners), 4) for i in range(3)], [round(max(v[i] for v in corners), 4) for i in range(3)])
