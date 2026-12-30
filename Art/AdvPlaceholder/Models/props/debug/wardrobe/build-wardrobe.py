"""Makes the wardrobe, debug.ent.wardrobe: replaces the mesh in the open .blend and shows the shared materials wood/plain and metal/plain in it.

A base, a body, two doors that lie on its front, and a knob on each. Nothing here is random.

Usage, from the root of the editor repository:
  blender --background Art/AdvPlaceholder/Models/props/debug/wardrobe/wardrobe.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/props/debug/wardrobe/build-wardrobe.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/wardrobe
"""
import bpy, math, os
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 6))
WOOD = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Materials/wood/plain/plain')
METAL = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Materials/metal/plain/plain')
WOOD_COLOR, METAL_COLOR = '784C2A', 'C8A03C'  # of debug.mat.wardrobe and debug.mat.wardrobe.knob; only for the look in Blender

# Meters, as in the catalog.
X, Y, HEIGHT = .5, .3, 2  # half width, half depth, height
BASE, SIDE_SETBACK, FRONT_SETBACK = .08, .02, .04  # height of the base; how far it is set back from the body
DOOR, GAP, EDGE = .025, .01, .01  # thickness of the doors, gap between them, and distance from the edges of the body
KNOB, KNOB_NECK, KNOB_HEAD, KNOB_SIDES = .03, .012, .02, 8  # length, radius at the door and at the front
KNOB_X, KNOB_Z = .05, 1.05  # distance from the middle, and height

door = Y - KNOB  # front of the doors
body_front = door - DOOR
boxes = [
    ('base', (-X + SIDE_SETBACK, -Y, 0), (X - SIDE_SETBACK, body_front - FRONT_SETBACK, BASE)),
    ('body', (-X, -Y, BASE), (X, body_front, HEIGHT)),
    ('door left', (-X + EDGE, body_front, BASE + EDGE), (-GAP / 2, door, HEIGHT - EDGE)),
    ('door right', (GAP / 2, body_front, BASE + EDGE), (X - EDGE, door, HEIGHT - EDGE)),
]
parts = []  # name, corners, faces
for name, low, high in boxes:
    parts.append((name, [(x, y, z) for z in (low[2], high[2]) for y in (low[1], high[1]) for x in (low[0], high[0])],
                  [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]))
for side, x in (('left', -KNOB_X), ('right', KNOB_X)):
    turns = [2 * math.pi * (i + .5) / KNOB_SIDES for i in range(KNOB_SIDES)]
    corners = [(x + r * math.sin(a), y, KNOB_Z + r * math.cos(a)) for r, y in ((KNOB_NECK, door), (KNOB_HEAD, Y)) for a in turns]
    n = KNOB_SIDES
    parts.append((f'knob {side}', corners, [tuple(range(n))[::-1], tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]))

model = bpy.data.collections['Model']
body, knobs = [bpy.data.materials.get(name) or bpy.data.materials.new(name) for name in ('body', 'knobs')]  # the slots of the catalog
for old in list(model.objects):
    bpy.data.objects.remove(old)
for old in [m for m in bpy.data.meshes if m.users == 0]:
    bpy.data.meshes.remove(old)
for number, (name, points, faces) in enumerate(parts):
    size = [max(p[i] for p in points) - min(p[i] for p in points) for i in range(3)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    mesh.update()
    mesh.materials.append(knobs if name.startswith('knob') else body)
    layer = mesh.uv_layers.new(name='UVMap').data
    for polygon in mesh.polygons:
        # 1 unit = 1 m. The grain or the brush marks (V) run along the longer side of the part, on knobs up, and no face is mirrored.
        normal, middle = polygon.normal.copy(), polygon.center.copy()
        flat = max(range(3), key=lambda i: abs(normal[i]))
        axis = max((i for i in range(3) if i != flat), key=lambda i: size[i])
        along = Vector(float(i == axis) for i in range(3))
        along = (along - normal * along.dot(normal)).normalized()
        across = along.cross(normal)
        start = Vector(((number * 37 + polygon.index * 53) % 128 / 128, (number * 71 + polygon.index * 29) % 128 / 128))  # each face shows another place
        for loop in polygon.loop_indices:
            corner = mesh.vertices[mesh.loops[loop].vertex_index].co - middle
            layer[loop].uv = (corner.dot(across) + start.x, corner.dot(along) + start.y)
    assert not mesh.validate()
    model.objects.link(bpy.data.objects.new(name, mesh))

# --- Nodes of the materials: the shared images, the color tinted as the editor does it.
for old in (body, knobs):
    old.use_nodes = True
    for node in [n for n in old.node_tree.nodes if n.type not in ('BSDF_PRINCIPLED', 'OUTPUT_MATERIAL')]:
        old.node_tree.nodes.remove(node)
for old in [i for i in bpy.data.images if i.users == 0]:
    bpy.data.images.remove(old)
linear = lambda c: c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def show(material, path, tint_color, reflection, socket):
    """Shows a shared material. reflection = its image for that, which goes into socket."""
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')

    def image(kind, y):
        node = nodes.new('ShaderNodeTexImage')
        node.location = (-700, y)
        node.image = bpy.data.images.load(f'{path}_{kind}.png')
        node.image.filepath = bpy.path.relpath(f'{path}_{kind}.png')
        if kind != 'color':
            node.image.colorspace_settings.name = 'Non-Color'
        return node

    tint = nodes.new('ShaderNodeMix')
    tint.data_type, tint.blend_type, tint.location, tint.label = 'RGBA', 'MULTIPLY', (-300, 300), 'Tint: color of the catalog'
    tint.inputs[0].default_value = 1
    tint.inputs[7].default_value = [*(linear(int(tint_color[i:i + 2], 16) / 255) for i in (0, 2, 4)), 1]
    color = image('color', 300)
    links.new(color.outputs[0], tint.inputs[6])
    links.new(tint.outputs[2], shader.inputs['Base Color'])
    bump = nodes.new('ShaderNodeNormalMap')
    bump.location = (-300, 0)
    links.new(image('normal', 0).outputs[0], bump.inputs['Color'])
    links.new(bump.outputs[0], shader.inputs['Normal'])
    links.new(image(reflection, -300).outputs[0], shader.inputs[socket])
    links.new(image('roughness', -600).outputs[0], shader.inputs['Roughness'])
    nodes.active = color


show(body, WOOD, WOOD_COLOR, 'specular', 'Specular IOR Level')
show(knobs, METAL, METAL_COLOR, 'metal', 'Metallic')
bpy.ops.wm.save_mainfile()
print('INFO wardrobe,', sum(len(p.vertices) - 2 for o in model.objects for p in o.data.polygons), 'triangles')
