"""Makes the images of the materials that lamps need: seamless, 1 m wide and high, 1 pixel is about 1 mm.

metal/chrome (normal, roughness), cloth/lampshade and cloth/lampshade_flowers (color, normal), and the same images once more for
their opaque edges, cloth/lampshade_hem and cloth/lampshade_flowers_hem: each material has its images in a folder of its own, and Git stores equal files
only once. Milk glass (glass/milk) is perfectly even and has no images. Metalness, the roughness of cloth and all glow are numbers in the catalog. Nothing here is random.
All sizes are in millimeters, so the images keep their look when N follows another "textureRes" of the catalog.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-lamp-materials.py
Their Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material metal/chrome --catalog Home
"""
import os, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home/Materials')
sys.path.insert(0, os.path.join(ROOT, 'Art/Common'))
from seamless import *  # N, u, v, noise, blur and so on

THREADS = 341  # in each direction on 1 m; about 3 mm apart, the finest that the image can show
COLUMNS, ROWS = 6, 8  # flowers along U and V. The rows are 12.5 cm apart, and every other one is moved by half a flower
FLOWER = .068  # radius of a flower, meters


def save(material, **images):
    for kind, values in images.items():
        store(os.path.join(OUT, material, f'{material.split("/")[-1]}_{kind}.png'), values)
        print('INFO', material, kind, round(float(values.min()), 2), 'to', round(float(values.max()), 2))


def weave(rng):
    """Threads over and under each other, some thicker than others. Gives a height from about -2 to 2."""
    warp, weft = noise(rng, .7, 22), noise(rng, 22, .7)
    over = np.sin(2 * np.pi * THREADS * u) * np.sin(2 * np.pi * THREADS * v)
    return even(warp + weft + .7 * over)


def flowers(rng):
    """How light the print is: a light ground, and flowers with brown petals, light ones on them and a brown middle."""
    print_ = np.full((N, N), .93)
    for row in range(ROWS):
        for column in range(COLUMNS):
            at_u, at_v = (column + .5 * (row % 2) + .25) / COLUMNS, (row + .5) / ROWS
            du, dv = wrap(u - at_u - rng.uniform(-.006, .006)), wrap(v - at_v - rng.uniform(-.004, .004))
            r, angle = np.hypot(du, dv), np.arctan2(dv, du) + rng.uniform(0, 2 * np.pi)
            size, petals = FLOWER * rng.uniform(.9, 1.04), rng.integers(6, 9)
            petal = lambda turn, deep: 1 - deep + deep * np.abs(np.cos(petals / 2 * (angle + turn))) ** .6
            for reach, turn, deep, light in ((1, 0, .3, .5), (.8, 0, .32, .74), (.52, np.pi / petals, .3, .97), (.2, 0, 0, .42)):
                inside = step(size * reach * petal(turn, deep) - r, 0, .0016)
                print_ = print_ * (1 - inside) + light * inside
    return blur(print_, .5)


# Polished, so only its slow waves and a breath of haze keep it from being a perfect mirror.
rng = np.random.default_rng(83)
save('metal/chrome', normal=relief(.012 * noise(rng, 14, 14))[0], roughness=.12 + .015 * noise(rng, 9, 9))

# The same weave for both, so that only the print differs.
threads = weave(np.random.default_rng(89))
cloth, bumps = .93 + .03 * threads, relief(.09 * threads)[0]
for name, print_ in ('lampshade', cloth), ('lampshade_flowers', cloth * flowers(np.random.default_rng(97)) / .93):
    for part in name, f'{name}_hem':
        save(f'cloth/{part}', color=tone(print_), normal=bumps)
