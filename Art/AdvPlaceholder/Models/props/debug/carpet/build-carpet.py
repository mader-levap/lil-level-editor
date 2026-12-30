"""Makes the carpet, debug.ent.carpet: replaces the mesh in the open .blend, writes its images and shows them in its material.

A plain slab. The top fills the whole image; the sides show the outermost pixels of it, and the underside the same as the top. The
pattern is made of blocks of 2 x 2 pixels and is the same in all four quarters. The pile comes from random numbers that are always the same.

Usage, from the root of the editor repository:
  blender --background Art/AdvPlaceholder/Models/props/debug/carpet/carpet.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/props/debug/carpet/build-carpet.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/carpet
"""
import os, sys, numpy as np
sys.dont_write_bytecode = True  # no __pycache__ beside the scripts
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from mathutils import Vector
from parts import DENSITY, bumps, rgb, store

HALF, THICK = 1, .01  # meters, as in the catalog
N, BLOCK = 2 * HALF * DENSITY, 2  # pixels
RED, DARK, NAVY, GOLD = [rgb(c) for c in ('8C141E', '5C0C14', '232A48', 'C89B50')]

# --- Pattern, in blocks of one quarter. x and y = distance from the middle, edge = distance from the nearer edge.
half = N // 2 // BLOCK  # 64 blocks of 1.6 cm: the outer 16 are the border, 25 cm
x, y = np.meshgrid(np.arange(half), np.arange(half))
edge, along = half - 1 - np.maximum(x, y), np.minimum(x, y)
quarter = np.full((half, half, 3), RED)


def paint(where, color):
    quarter[where] = color


# Field: a lattice of small diamonds, darker red on red, and a large stepped diamond in the middle.
cell = np.abs(x % 16 - 8) + np.abs(y % 16 - 8)  # whole ones up to the border
paint((cell == 8), DARK)
paint(cell <= 1, GOLD)
middle = x + y
paint(middle <= 33, RED)
paint((middle >= 31) & (middle <= 33), DARK)
paint((middle >= 28) & (middle <= 29), GOLD)
paint(middle <= 24, NAVY)
paint(middle <= 18, RED)
paint((middle >= 12) & (middle <= 13), GOLD)
paint(middle <= 5, NAVY)
paint(middle <= 2, GOLD)
# Border: a dark blue band with gold diamonds between two gold lines, dark red outside.
paint(edge < 16, DARK)
paint((edge == 15) | (edge == 3), GOLD)
paint((edge >= 4) & (edge <= 14), NAVY)
diamond = np.abs(edge - 9) + np.abs(along % 12 - 6)  # the last one is in the corner
paint((edge >= 4) & (edge <= 14) & (diamond <= 4), RED)
paint((edge >= 4) & (edge <= 14) & (diamond <= 1), GOLD)
corner = (x >= half - 16) & (y >= half - 16)
corner_diamond = np.abs(half - 1 - x - 9) + np.abs(half - 1 - y - 9)
inside = corner & (np.minimum(half - 1 - x, half - 1 - y) >= 4) & (half - 1 - x <= 14) & (half - 1 - y <= 14)
paint(inside, NAVY)
paint(inside & (corner_diamond <= 5), RED)
paint(inside & (corner_diamond <= 2), GOLD)
top = np.concatenate([quarter[::-1], quarter])
pattern = np.concatenate([top[:, ::-1], top], 1).repeat(BLOCK, 0).repeat(BLOCK, 1)

# --- Pile: every pixel is a small tuft.
rng = np.random.default_rng(3)
tuft = np.clip(rng.standard_normal((N, N)), -2, 2) / 2  # -1 to 1
gray = lambda values: np.repeat(np.broadcast_to(values, (N, N))[..., None], 3, 2)
images = {
    'color': np.clip(pattern * (1 + .07 * tuft[..., None]), 0, 1),
    'normal': bumps(tuft * .001),
    'specular': gray(.1),
    'roughness': gray(.96 + .03 * tuft),
    'ao': gray(.9 + .1 * tuft),
}

# --- Mesh.
verts, polygons, uvs = [], [], []


def quad(normal, up, uv):
    """A side of the slab, uv = lower left and upper right corner on the image as it is seen from outside."""
    right, size, middle = up.cross(normal), Vector((HALF, HALF, THICK / 2)), Vector((0, 0, THICK / 2))
    at = lambda a, b: middle + Vector((right * a + up * b + normal)[i] * size[i] for i in range(3))
    polygons.append(tuple(range(len(verts), len(verts) + 4)))
    verts.extend([at(-1, -1), at(1, -1), at(1, 1), at(-1, 1)])
    (left, low), (far, high) = uv
    uvs.extend([(left, low), (far, low), (far, high), (left, high)])


X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
strip = THICK * DENSITY / N
quad(Z, Y, ((0, 0), (1, 1)))
quad(-Z, Y, ((0, 0), (1, 1)))
for side in (X, -X, Y, -Y):
    quad(side, Z, ((0, 0), (1, strip)))
store(verts, polygons, uvs, images)
