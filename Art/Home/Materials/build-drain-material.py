"""Makes the images of metal/drain: covers over drains, of satin stainless steel.

The image is 0.25 m wide and high ("repeat" in the catalog), so 1 pixel is about a quarter of a millimeter. Models take a cover from its place on it, which
Art/Common/fittings.py has. They are round plates with a screw in the middle: a large one for shower trays, with two rings of slots, and a small one for
sinks and bidets, with one ring. The rest is plain steel, with room for covers of tubs. The images are color, normal, roughness and metal; the dark in the slots is no metal.
Nothing here is random.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-drain-material.py
Its Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material metal/drain --catalog Home
"""
import os, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home/Materials/metal/drain')
sys.path.insert(0, os.path.join(ROOT, 'Art/Common'))
from seamless import *  # N, u, v, noise, blur and so on
from fittings import DRAIN, DRAIN_SMALL, REPEAT

ZOOM = 1 / REPEAT  # the helpers of seamless.py measure as if the image were 1 m wide, so all lengths are this much larger for them
# Covers: the middle; for each ring how many slots, and between which distances from the middle; how wide they are, with round ends; radius of the
# screw's head, and half the width and length of each arm of the cross in it. In mm but for the middle.
COVERS = ((DRAIN, ((8, 10.5, 19.5), (16, 25, 35)), 4, 4.5, (.55, 2.8)),
          (DRAIN_SMALL, ((8, 6.5, 15),), 2.8, 3.4, (.45, 2.1)))
DEEP = .8  # mm the relief goes down into a slot; what is below is only dark

rng = np.random.default_rng(137)
height = .010 * noise(rng, 14 * ZOOM, 14 * ZOOM)  # mm; the steel
roughness = .27 + .025 * noise(rng, 9 * ZOOM, 9 * ZOOM)
metal = np.ones((N, N))
color = np.full((N, N, 3), .84)


def lay(share, tint, rough, is_metal):
    """Covers a share of each pixel with something else."""
    global color, roughness, metal
    color = color * (1 - share[..., None]) + np.broadcast_to(tint, 3) * share[..., None]
    roughness, metal = roughness * (1 - share) + rough * share, metal * (1 - share) + is_metal * share


for middle, rings, width, screw, notch in COVERS:
    x, y = u * REPEAT * 1000 - middle[0] * 1000, v * REPEAT * 1000 - middle[1] * 1000  # place in mm, from the middle of the cover
    # The slots: how far each pixel is from the nearest line in the middle of one.
    to_slot = np.full((N, N), 1e3)
    for count, first, last in rings:
        for a in 2 * np.pi * (np.arange(count) + .5) / count:
            along, across = x * np.cos(a) + y * np.sin(a), y * np.cos(a) - x * np.sin(a)
            ends = first + width / 2, last - width / 2
            to_slot = np.minimum(to_slot, np.hypot(along - np.clip(along, *ends), across))
    height -= DEEP * (1 - step(to_slot, width / 2, 1.1))
    lay(1 - step(to_slot, width / 2 - .1, .5), .015, .9, 0)

    # The screw: a head that bulges, in a narrow groove, with a cross in it.
    from_middle = np.hypot(x, y)
    height = np.where(from_middle < screw, height + .35 * (1 - (from_middle / screw) ** 2), height)
    groove = 1 - step(np.abs(from_middle - screw - .2), .3, .4)
    cross = np.maximum(*((1 - step(np.abs(a), notch[0], .4)) * (1 - step(np.abs(b), notch[1], .4)) for a, b in ((x, y), (y, x))))
    height -= .35 * groove + .5 * cross
    lay(.8 * np.maximum(groove, cross), .12, .6, 1)

normal, slopes = relief(height * ZOOM)
os.makedirs(OUT, exist_ok=True)
for kind, values in dict(color=color, normal=normal, roughness=roughness, metal=metal).items():
    store(os.path.join(OUT, f'drain_{kind}.png'), values)
print('INFO metal/drain slope up to', round(float(np.degrees(np.arctan(slopes.max()))), 1))
