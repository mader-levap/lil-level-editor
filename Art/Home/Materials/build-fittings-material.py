"""Makes the images of metal/fittings: the parts of taps and showers that are more than plain chrome, all on one image.

It is 0.25 m wide and high ("repeat" in the catalog), so 1 pixel is about a quarter of a millimeter. Models take their parts from fixed places on it, which
Art/Common/fittings.py has. They are:
- ribs of a shower hose: a strip that repeats along V and is as wide as a hose is around
- the face of a shower head: a disc with rings of rubber nozzles. A smaller head shows its middle; the gaps between the rings suit both sizes
- the sides of two tap knobs, one above the other: plain chrome with a red mark for hot, and with a blue one for cold
- the round ends of two taps with a handle on top, one above the other: chrome with a large disc of enamel, red for hot and blue for cold
Between them is chrome like metal/chrome. The images are color, normal, roughness and metal; paint and rubber are no metal. Nothing here is random.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-fittings-material.py
Its Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material metal/fittings --catalog Home
"""
import os, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home/Materials/metal/fittings')
sys.path.insert(0, os.path.join(ROOT, 'Art/Common'))
from seamless import *  # N, u, v, noise, blur and so on
from fittings import CAPS, FACE, FACE_RADIUS, HOSE, HOSE_WIDTH, KNOB_LENGTH, KNOB_WIDTH, KNOBS, MARK, REPEAT

ZOOM = 1 / REPEAT  # the helpers of seamless.py measure as if the image were 1 m wide, so all lengths are this much larger for them
RIB, RIB_HEIGHT = 5, .75  # mm from rib to rib of the hose, and how high they are. A whole number of them fits on the image
RINGS, RING, NOZZLE = 9, 8.5, 1.75  # rings of nozzles, mm from ring to ring, radius of a nozzle; ring n has 6n of them
MARK_RADIUS, DISC_RADIUS = 4.5, 6.5  # mm, on the side of a knob and on the end of a tap
RED, BLUE = (.86, .07, .05), (.06, .22, .78)
RUBBER, PLATE = (.17, .175, .18), .80

x, y = u * REPEAT * 1000, v * REPEAT * 1000  # place in mm
rng = np.random.default_rng(131)
height = .012 * noise(rng, 14 * ZOOM, 14 * ZOOM)  # mm; the chrome
roughness = .12 + .015 * noise(rng, 9 * ZOOM, 9 * ZOOM)
metal = np.ones((N, N))
color = np.ones((N, N, 3))


def lay(share, tint, rough, is_metal):
    """Covers a share of each pixel with something else."""
    global color, roughness, metal
    color = color * (1 - share[..., None]) + np.broadcast_to(tint, 3) * share[..., None]
    roughness, metal = roughness * (1 - share) + rough * share, metal * (1 - share) + is_metal * share


# The hose: bulging ribs with narrow, dull grooves between them.
strip = (x > HOSE[0] * 1000 - 1.5) & (x < (HOSE[0] + HOSE_WIDTH) * 1000 + 1.5)
across = np.abs(y / RIB % 1 - .5) * 2  # 0 on top of a rib, 1 in a groove
height = np.where(strip, RIB_HEIGHT * (1 - across ** 2.4), height)
lay(np.where(strip, step(across, .8, .35), 0), .30, .45, 1)

# The face of the head: a satin plate, and nozzles of dark rubber that stand out, each with a hole.
from_middle = np.hypot(x - FACE[0] * 1000, y - FACE[1] * 1000)
face = from_middle < FACE_RADIUS * 1000
lay(np.where(face, 1., 0), PLATE, .32, 1)
places = [(0., 0.)] + [(n * RING * np.cos(a), n * RING * np.sin(a)) for n in range(1, RINGS + 1) for a in 2 * np.pi * (np.arange(6 * n) + .5 * (n % 2)) / (6 * n)]
nearest = np.min([np.hypot(x - FACE[0] * 1000 - a, y - FACE[1] * 1000 - b) for a, b in places], 0)
height = np.where(face, height + .7 * (1 - step(nearest, NOZZLE * .85, NOZZLE * .5)) - .6 * (1 - step(nearest, .6, .5)), height)
lay(1 - step(nearest, NOZZLE + .25, .5), RUBBER, .6, 0)
lay(1 - step(nearest, .6, .4), .01, .9, 0)

# The knobs: a mark of enamel on each, a little sunk in.
for (left, low), tint in zip(KNOBS, (RED, BLUE)):
    d = np.hypot(x - (left + MARK * KNOB_WIDTH) * 1000, y - (low + KNOB_LENGTH / 2) * 1000)
    height = height - .25 * (1 - step(d, MARK_RADIUS, .6))
    lay(1 - step(d, MARK_RADIUS - .2, .4), tint, .22, 0)

# The ends of taps: the same, but the enamel bulges a little in its groove.
for (left, low), tint in zip(CAPS, (RED, BLUE)):
    d = np.hypot(x - left * 1000, y - low * 1000)
    height = height - .25 * (1 - step(np.abs(d - DISC_RADIUS), .2, .5)) + .2 * np.clip(1 - (d / DISC_RADIUS) ** 2, 0, 1)
    lay(1 - step(d, DISC_RADIUS - .2, .4), tint, .22, 0)

normal, slopes = relief(height * ZOOM)
for kind, values in dict(color=color, normal=normal, roughness=roughness, metal=metal).items():
    store(os.path.join(OUT, f'fittings_{kind}.png'), values)
print('INFO metal/fittings slope up to', round(float(np.degrees(np.arctan(slopes.max()))), 1), 'nozzles', len(places))
