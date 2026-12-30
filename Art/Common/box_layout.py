"""Lays shared images out on simple parts that are one piece: boxes, and bars made of rings. The image goes around each part and doesn't fit together only
at one of its edges, where nobody looks (see "Texture coordinates and seams" in Docs/Blender/ASSET-GENERATION.md). Coordinates are in meters.

Scripts import wrap(), fold() and wrap_rings(). For a model that is made of boxes only and has no script, run this one; it changes nothing but the
texture coordinates of the open .blend, and saves it. From the root of the editor repository:
  blender --background Art/AdvPlaceholder/Models/props/debug/bookcase/bookcase.blend --python-exit-code 1 --python Art/Common/box_layout.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/bookcase
"""
import bpy
from mathutils import Vector

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def start_of(number):
    """Where on the image a part begins, so that every part shows another place."""
    return Vector((number * 37 % 128 / 128, number * 71 % 128 / 128))


def layer_of(mesh):
    return (mesh.uv_layers.get('UVMap') or mesh.uv_layers.new(name='UVMap')).data


def flat(mesh, polygon, along, start):
    """Lays the image on one face as it is, with V in the direction along."""
    normal = polygon.normal.normalized()
    along = (along - normal * along.dot(normal)).normalized()
    across = along.cross(normal)
    for loop in polygon.loop_indices:
        corner = mesh.vertices[mesh.loops[loop].vertex_index].co
        layer_of(mesh)[loop].uv = corner.dot(across) + start.x, corner.dot(along) + start.y


def wrap(mesh, number, seam=None):
    """A box whose sides are parallel to the axes: the image goes around its longest axis, with the grain (V) along it. Its two ends are cut faces with a
    place of their own. seam = the side, as a direction, near whose edge the image begins and ends; without it, back, below and toward the middle."""
    assert len(mesh.vertices) == 8 and len(mesh.polygons) == 6, f'{mesh.name} is no box'
    points = [v.co for v in mesh.vertices]
    low, high = [Vector(f(p[i] for p in points) for i in range(3)) for f in (min, max)]
    size, middle, start = high - low, (low + high) / 2, start_of(number)
    seam = seam or -Y - Z * .5 - X * (.25 if middle.x > 0 else -.25)
    axis = max(range(3), key=lambda i: size[i])
    one, two = (axis + 1) % 3, (axis + 2) % 3
    # The corners of a cut across it, counterclockwise around the axis, from the seam on, and how far around each is.
    corners = [(low[one], low[two]), (high[one], low[two]), (high[one], high[two]), (low[one], high[two])]
    first = max(range(4), key=lambda i: (corners[i][0] - middle[one]) * seam[one] + (corners[i][1] - middle[two]) * seam[two])
    corners = corners[first:] + corners[:first + 1]
    around = [0.]
    for (a, b), (c, d) in zip(corners, corners[1:]):
        around.append(around[-1] + abs(c - a) + abs(d - b))
    along = Vector(float(i == axis) for i in range(3))
    for polygon in mesh.polygons:
        if abs(polygon.normal[axis]) > .5:
            flat(mesh, polygon, X if axis else Z, start_of(number + 13))
            continue
        places = [(mesh.vertices[mesh.loops[loop].vertex_index].co, loop) for loop in polygon.loop_indices]
        on = lambda p, corner: abs(p[one] - corner[0]) + abs(p[two] - corner[1]) < 1e-5
        side = next(i for i in range(4) if all(on(p, corners[i]) or on(p, corners[i + 1]) for p, _ in places))
        for p, loop in places:
            layer_of(mesh)[loop].uv = around[side if on(p, corners[side]) else side + 1] + start.x, p.dot(along) + start.y


def fold(mesh, number, front, along):
    """A box of which mostly one face is seen: the image lies on that one, which looks toward front, and goes on over its four edges. along = V there."""
    start, depth = start_of(number), max(v.co.dot(front) for v in mesh.vertices)
    across = along.cross(front)
    for polygon in mesh.polygons:
        if polygon.normal.dot(front) < -.5:
            flat(mesh, polygon, along, start_of(number + 13))
            continue
        out = Vector() if polygon.normal.dot(front) > .5 else polygon.normal
        for loop in polygon.loop_indices:
            p = mesh.vertices[mesh.loops[loop].vertex_index].co
            p = p + out * (depth - p.dot(front))
            layer_of(mesh)[loop].uv = p.dot(across) + start.x, p.dot(along) + start.y


def wrap_rings(mesh, rings, number, seam, along):
    """A bar: rings of equally many vertices, given by their numbers, one after the other. The image goes around it, with V from ring to ring. seam = the
    side, as a direction, near which it begins and ends. along = V on both ends."""
    points, count, start = [v.co for v in mesh.vertices], len(rings[0]), start_of(number)
    middle = sum((points[i] for i in rings[0]), Vector()) / count
    first = max(range(count), key=lambda i: (points[rings[0][i]] - middle).dot(seam))
    wide = max(sum((points[a] - points[b]).length for a, b in zip(ring, ring[1:] + ring[:1])) for ring in rings)
    run, place = 0, {}
    for r, ring in enumerate(rings):
        if r:
            run += sum((points[a] - points[b]).length for a, b in zip(ring, rings[r - 1])) / count
        for i, vertex in enumerate(ring):
            place[vertex] = (i - first) % count, run
    for polygon in mesh.polygons:
        if len(polygon.vertices) == count:
            flat(mesh, polygon, along, start_of(number + 13))
            continue
        steps = [place[i][0] for i in polygon.vertices]
        steps = [s + count if s == 0 and count - 1 in steps else s for s in steps]  # the face before the seam
        uvs = [Vector((s * wide / count, place[i][1])) for s, i in zip(steps, polygon.vertices)]
        area = sum(a.x * b.y - a.y * b.x for a, b in zip(uvs, uvs[1:] + uvs[:1]))
        for uv, loop in zip(uvs, polygon.loop_indices):
            layer_of(mesh)[loop].uv = (uv.x if area > 0 else -uv.x) + start.x, uv.y + start.y  # never mirrored


if __name__ == '__main__':
    for number, model in enumerate(sorted(bpy.data.collections['Model'].all_objects, key=lambda o: o.name)):
        wrap(model.data, number)
        print('INFO', model.name, 'laid out')
    bpy.ops.wm.save_mainfile()
