"""Makes the images of the shared materials that came with toilets and what belongs to them: seamless, and nearly white, because the editor multiplies them
with the color of the catalog.

metal/cast (color, normal, roughness), 1 m wide and high: thick paint on cast iron.
cloth/terry (color, normal, ao), 0.5 m: the loops of fluffy mats.
paper/soft (color, normal), 0.25 m: toilet paper.
paper/cardboard (color, normal), 0.25 m: the tube in it, with its spiral seam.
tile/mosaic (color, normal, roughness, specular, ao), 1 m: the blue glass mosaic of walls, for models that are tiled like them. Only copied from Geometry/Tile,
  where Art/Home/Geometry/build-bathroom-patterns.py makes it. It has its own colors, so the catalog gives it white.
The widths are "repeat" in the catalog; roughness of cloth and paper is a number there. Sizes are in millimeters of the real thing. Nothing here is random.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-toilet-materials.py
Their Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material metal/cast --catalog Home, and so on
"""
import os, shutil, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home/Materials')
sys.path.insert(0, os.path.join(ROOT, 'Art/Common'))
from seamless import *  # N, u, v, noise, blur and so on


def save(material, height, repeat=1, **images):
    """height = relief in mm; repeat = width of the image in meters."""
    images['normal'], slopes = relief(height / repeat)  # the helpers of seamless.py measure as if the image were 1 m wide
    for kind, values in images.items():
        store(os.path.join(OUT, material, f'{material.split("/")[-1]}_{kind}.png'), values)
    slope = np.degrees(np.arctan(slopes))
    print('INFO', material, 'color', round(float(images['color'].mean()), 3), 'slope', round(float(slope.mean()), 1), 'to', round(float(slope.max()), 1))


# Thick paint on cast iron: the lumps of the casting, softened by the paint, and runs that go down a few centimeters and end in a drop.
rng = np.random.default_rng(151)
lumps, skin, broad = noise(rng, 5, 5), noise(rng, 1.8, 2.2), noise(rng, 45, 60)
runs = np.zeros((N, N))
for _ in range(70):
    width, length, x0, y0 = rng.uniform(2, 3.5), rng.uniform(15, 55), rng.random(), rng.random()  # mm, mm, and where it ends
    x, y = wrap(u - x0) * 1000, wrap(v - y0) * 1000
    line = np.exp(-(x / width) ** 2) * step(y, 0, width * 2) * np.clip(1 - y / length, 0, 1) ** .7
    drop = np.exp(-(x / (width * 1.2)) ** 2 - ((y - width) / (width * 1.5)) ** 2)
    runs = np.maximum(runs, np.maximum(.55 * line, drop) * rng.uniform(.4, 1))
save('metal/cast', .11 * lumps + .012 * skin + .32 * runs, color=tone(.955 + .010 * broad + .006 * lumps + .01 * runs), roughness=.36 + .02 * broad + .012 * skin)

# Terry cloth: loops that stand close together, each leaning its own way and of its own height.
REPEAT, LOOP = .5, 4.2  # m, and mm from loop to loop
rng = np.random.default_rng(152)
count = round(REPEAT * 1000 / LOOP)
at = np.stack(np.meshgrid(np.arange(count), np.arange(count)), -1) + rng.uniform(.05, .95, (count, count, 2))
high, lean = rng.uniform(.7, 1, (count, count)), rng.uniform(-.35, .35, (count, count, 2))
shade = rng.normal(0, 1, (count, count))
x, y = u * count, v * count
column, row = np.floor(x).astype(int), np.floor(y).astype(int)
height, tint = np.zeros((N, N)), np.zeros((N, N))
for dy in range(-2, 3):
    for dx in range(-2, 3):
        i, k = (column + dx) % count, (row + dy) % count
        px, py = x - (at[k, i, 0] - i + column + dx), y - (at[k, i, 1] - k + row + dy)
        bulge = np.sqrt(np.clip(1 - (px ** 2 + py ** 2) / .92 ** 2, 0, 1)) * high[k, i] * (1 + px * lean[k, i, 0] + py * lean[k, i, 1])
        tint = np.where(bulge > height, shade[k, i], tint)
        height = np.maximum(height, bulge)
height = blur(height, .32 / REPEAT)
deep = 1 - np.clip(height / .8, 0, 1)  # between the loops
broad = noise(rng, 30 / REPEAT, 30 / REPEAT)
save('cloth/terry', 1.4 * height + .25 * broad, REPEAT, color=tone(.93 + .018 * tint + .012 * broad - .10 * deep), ao=1 - .55 * deep)

# Soft paper: fibers, and dots that were pressed into it, in slanted rows.
REPEAT, PITCH = .25, 5.208  # m; mm between dots, a whole number of which fits
rng = np.random.default_rng(153)
x, y = u * REPEAT * 1000 / PITCH, v * REPEAT * 1000 / PITCH
dots = lambda dx: np.exp(-((((x + dx) % 1) - .5) ** 2 + (((y + dx) % 1) - .5) ** 2) / (2 * .13 ** 2))
pressed = np.maximum(dots(0), dots(.5))
fibers, clouds = noise(rng, .35 / REPEAT, .6 / REPEAT), noise(rng, 6 / REPEAT, 6 / REPEAT)
save('paper/soft', -.16 * pressed + .012 * fibers + .03 * clouds, REPEAT, color=tone(.975 + .005 * fibers + .004 * clouds - .012 * pressed))

# Cardboard of a tube that is wound from a strip. Its seam climbs 83 mm in one turn. It comes twice in the width of the image, so that the image fits together
# on a tube that is half as far around (turn=.125 in lathe).
rng = np.random.default_rng(154)
fibers, flecks, clouds = noise(rng, 2.2 / REPEAT, .25 / REPEAT), noise(rng, .5 / REPEAT, .35 / REPEAT), noise(rng, 14 / REPEAT, 9 / REPEAT)
across = ((2 * u + 3 * v + .25) % 1 - .5) * REPEAT / 2 * 1000 * np.cos(np.arctan(1.5))  # mm from the seam, square to it
gap = np.exp(-(across / .35) ** 2)
lap = np.where(across > 0, np.exp(-across / 9), 0)  # the upper edge of the strip lies on the lower one, and sinks back
fleck = np.clip(flecks - 1.5, 0, 1)
save('paper/cardboard', .014 * fibers + .02 * clouds + .10 * lap * step(across, .15, .5) - .08 * gap, REPEAT,
     color=tone(.94 + .016 * fibers + .016 * clouds - .10 * fleck - .26 * gap + .02 * lap))

# The mosaic of the walls. Git stores equal files only once.
os.makedirs(os.path.join(OUT, 'tile/mosaic'), exist_ok=True)
for ending, kind in (('', 'color'), ('_N', 'normal'), ('_R', 'roughness'), ('_S', 'specular'), ('_AO', 'ao')):
    shutil.copyfile(os.path.join(OUT, f'../Geometry/Tile/TileMosaic{ending}.png'), os.path.join(OUT, f'tile/mosaic/mosaic_{kind}.png'))
