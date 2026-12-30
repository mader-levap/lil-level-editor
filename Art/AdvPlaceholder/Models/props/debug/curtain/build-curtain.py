"""Makes the curtain, debug.dress.curtain: replaces the mesh in the open .blend, writes its images and shows them in its material.

One closed piece of cloth, 1 cm thick, in vertical folds. The front lies on the left half of the image and the back on the right half; the
narrow edges show pixels of the front. The editor stretches the model to the size of the window, so there is nothing across the folds.
The threads come from random numbers that are always the same.

Usage, from the root of the editor repository:
  blender --background Art/AdvPlaceholder/Models/props/debug/curtain/curtain.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/props/debug/curtain/build-curtain.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/curtain
"""
import math, os, sys, numpy as np
sys.dont_write_bytecode = True  # no __pycache__ beside the scripts
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from mathutils import Vector
from parts import bumps, rgb, store

DEPTH, THICK = .04, .01  # meters; the box of the catalog is 1 x DEPTH x 1
FOLDS = (.17, .155, .185, .16, .175, .155)  # widths, not quite equal
STEPS = 6  # faces of one fold
N, MARGIN = 256, 4  # pixels
COLOR = rgb('B45A5A')

# --- Outline of the cloth from above: x, and how far it is from the wall, 0 to 1. It starts and ends at the wall.
assert abs(sum(FOLDS) - 1) < 1e-9
outline, start = [], 0
for width in FOLDS:
    outline += [(start + width * i / STEPS, .5 - .5 * math.cos(2 * math.pi * i / STEPS)) for i in range(STEPS)]
    start += width
outline.append((1, 0))
back = [Vector((x, out * (DEPTH - THICK), 0)) for x, out in outline]
front = [v + Vector((0, THICK, 0)) for v in back]
UP = Vector((0, 0, 1))

# --- Images. The front is seen from +Y, so x runs to the left on it; on the back it runs to the right.
half = N // 2
SPAN = half - 2 * MARGIN  # pixels of the width
u_front = lambda x: (half - MARGIN - x * SPAN) / N
u_back = lambda x: (half + MARGIN + x * SPAN) / N
v = lambda z: (MARGIN + z * (N - 2 * MARGIN)) / N
xs, outs = zip(*outline)
column = np.arange(N) + .5
away = np.where(column < half, np.interp(half - MARGIN - column, np.array(xs) * SPAN, outs), 1 - np.interp(column - half - MARGIN, np.array(xs) * SPAN, outs))
rng = np.random.default_rng(11)
# Threads only along the folds, changing slowly from top to bottom: single dots would become streaks when stretched.
slow = rng.standard_normal((N, N))
slow = sum(np.roll(slow, i, 0) for i in range(48)) / 48 ** .5
thread = np.clip(.8 * rng.standard_normal(N) + .6 * slow, -2, 2) / 2
gray = lambda values: np.repeat(np.broadcast_to(values, (N, N))[..., None], 3, 2)
images = {
    'color': np.clip(COLOR * (1 + .05 * thread[..., None]), 0, 1),
    'normal': bumps(thread * .0004),
    'specular': gray(.12),
    'roughness': gray(.95 + .03 * thread),
    'ao': gray(.55 + .45 * away),  # darker deep in the folds
}

# --- Mesh.
verts, polygons, uvs = [], [], []


def quad(points, places):
    """One face, counterclockwise as seen from outside."""
    polygons.append(tuple(range(len(verts), len(verts) + 4)))
    verts.extend(points)
    uvs.extend(places)


for i in range(len(outline) - 1):
    (f0, f1), (b0, b1), (x0, x1) = front[i:i + 2], back[i:i + 2], (xs[i], xs[i + 1])
    quad([f1, f0, f0 + UP, f1 + UP], [(u_front(x1), v(0)), (u_front(x0), v(0)), (u_front(x0), v(1)), (u_front(x1), v(1))])
    quad([b0, b1, b1 + UP, b0 + UP], [(u_back(x0), v(0)), (u_back(x1), v(0)), (u_back(x1), v(1)), (u_back(x0), v(1))])
    # The upper and lower edge, turned so that they aren't mirrored.
    edge = lambda x, y: (u_front(x), v(.5) - (y - DEPTH / 2) * SPAN / N)
    quad([b0 + UP, b1 + UP, f1 + UP, f0 + UP], [edge(xs[j], p.y) for j, p in ((i, b0), (i + 1, b1), (i + 1, f1), (i, f0))])
    edge = lambda x, y: (u_front(x), v(.5) + (y - DEPTH / 2) * SPAN / N)
    quad([b1, b0, f0, f1], [edge(xs[j], p.y) for j, p in ((i + 1, b1), (i, b0), (i, f0), (i + 1, f1))])
for f, b, sign in ((front[0], back[0], -1), (front[-1], back[-1], 1)):
    left, right = (f, b) if sign < 0 else (b, f)
    u = [u_front(.5) + s * THICK / 2 * SPAN / N for s in (-1, 1)]
    quad([left, right, right + UP, left + UP], [(u[0], v(0)), (u[1], v(0)), (u[1], v(1)), (u[0], v(1))])
store(verts, polygons, uvs, images)
