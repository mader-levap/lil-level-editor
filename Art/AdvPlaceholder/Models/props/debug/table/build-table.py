"""Makes the table, debug.ent.table: replaces the mesh in the open .blend and shows the shared material wood/plain in it.

A top and four legs, each a plain box. Nothing here is random.

Usage, from the root of the editor repository:
  blender --background Art/AdvPlaceholder/Models/props/debug/table/table.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/props/debug/table/build-table.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/table
"""
import bpy, os
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 6))
WOOD = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Materials/wood/plain/plain')
COLOR = '966437'  # of debug.mat.table; only for the look in Blender

# Meters, as in the catalog.
X, Y, HEIGHT = .8, .4, .75  # half width, half depth, height
TOP, LEG, INSET = .04, .06, .02  # thickness of top and legs; how far the legs are set back from the edges of the top

UNDER = HEIGHT - TOP
boxes = [('top', (-X, -Y, UNDER), (X, Y, HEIGHT))]
for x in (-X + INSET, X - INSET - LEG):
    for y in (-Y + INSET, Y - INSET - LEG):
        boxes.append((f"leg {'left' if x < 0 else 'right'} {'back' if y < 0 else 'front'}", (x, y, 0), (x + LEG, y + LEG, UNDER)))

model, body = bpy.data.collections['Model'], bpy.data.materials['body']
for old in list(model.objects):
    bpy.data.objects.remove(old)
for old in [m for m in bpy.data.meshes if m.users == 0]:
    bpy.data.meshes.remove(old)
for number, (name, low, high) in enumerate(boxes):
    low, high = Vector(low), Vector(high)
    size, middle = high - low, (low + high) / 2
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(x, y, z) for z in (low.z, high.z) for y in (low.y, high.y) for x in (low.x, high.x)], [],
                     [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)])
    mesh.update()
    mesh.materials.append(body)
    layer = mesh.uv_layers.new(name='UVMap').data
    for polygon in mesh.polygons:
        # 1 unit = 1 m. The grain (V) runs along the longer side, and no face is mirrored.
        normal = Vector(round(c) for c in polygon.normal)
        axis = max((i for i in range(3) if not normal[i]), key=lambda i: size[i])
        along = Vector(float(i == axis) for i in range(3))
        across = along.cross(normal)
        start = Vector(((number * 37 + polygon.index * 53) % 128 / 128, (number * 71 + polygon.index * 29) % 128 / 128))  # each face shows another place
        for loop in polygon.loop_indices:
            corner = mesh.vertices[mesh.loops[loop].vertex_index].co - middle
            layer[loop].uv = (corner.dot(across) + start.x, corner.dot(along) + start.y)
    assert not mesh.validate()
    model.objects.link(bpy.data.objects.new(name, mesh))

# --- Nodes of the material: the shared images, the color tinted as the editor does it.
body.use_nodes = True
nodes, links = body.node_tree.nodes, body.node_tree.links
for old in [n for n in nodes if n.type not in ('BSDF_PRINCIPLED', 'OUTPUT_MATERIAL')]:
    nodes.remove(old)
for old in [i for i in bpy.data.images if i.users == 0]:
    bpy.data.images.remove(old)
shader = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')


def image(kind, y):
    """A node with one of the images."""
    node = nodes.new('ShaderNodeTexImage')
    node.location = (-700, y)
    node.image = bpy.data.images.load(f'{WOOD}_{kind}.png')
    node.image.filepath = bpy.path.relpath(f'{WOOD}_{kind}.png')
    if kind != 'color':
        node.image.colorspace_settings.name = 'Non-Color'
    return node


linear = lambda c: c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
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
links.new(image('specular', -300).outputs[0], shader.inputs['Specular IOR Level'])
links.new(image('roughness', -600).outputs[0], shader.inputs['Roughness'])
nodes.active = color
bpy.ops.wm.save_mainfile()
print('INFO table,', sum(len(p.vertices) - 2 for o in model.objects for p in o.data.polygons), 'triangles')
