"""Makes the images of the glass with a surface that isn't even: seamless, 1 m wide and high, 1 pixel is about 1 mm.

glass/frosted (fine grain), glass/shower (the same, but fainter) and glass/rippled (pressed dimples). Only normal maps: color, opacity, roughness and frost are numbers in the catalog.
The shader of frosted glass bends the view by the slopes, so they decide how strongly the pattern distorts what is behind. Nothing here is random.
All sizes are in millimeters, so the images keep their look when N follows another "textureRes" of the catalog.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-glass-materials.py
Their Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material glass/rippled --catalog Home
"""
import os, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home/Materials')
sys.path.insert(0, os.path.join(ROOT, 'Art/Common'))
from seamless import *  # N, u, v, noise, blur and so on


def save(material, height):
    """height = relief in mm."""
    normal, slopes = relief(height)
    store(os.path.join(OUT, material, f'{material.split("/")[-1]}_normal.png'), normal)
    slope = np.degrees(np.arctan(slopes))
    print('INFO', material, 'slope', round(float(slope.mean()), 1), 'to', round(float(slope.max()), 1))


def dimples(rng, count, soft):
    """Round hollows side by side, count along each side of the image: 0 in their middles, about .3 between them. A higher soft has sharper ridges."""
    middle_u, middle_v = [(np.arange(count) + offset + rng.uniform(-.33, .33, (count, count))) for offset in (.5, .5)]
    middle_v = middle_v.T  # rows go along V
    at_u, at_v = u * count, v * count
    column, row = np.floor(at_u).astype(int), np.floor(at_v).astype(int)
    total = np.zeros((N, N))
    for dy in (-2, -1, 0, 1, 2):
        for dx in (-2, -1, 0, 1, 2):
            x, y = column + dx, row + dy
            to_u = middle_u[y % count, x % count] + x - x % count - at_u
            to_v = middle_v[y % count, x % count] + y - y % count - at_v
            total += np.exp(-soft * (to_u ** 2 + to_v ** 2))
    return -np.log(total) / soft


# Etched: grain of about a millimeter, as fine as the image can show.
rng = np.random.default_rng(71)
grain = even(noise(rng, .6, .6) + .5 * noise(rng, 1.3, 1.3))
save('glass/frosted', .06 * grain)

# Lightly etched: the same grain, so faint that it only softens what is behind.
save('glass/shower', .02 * grain)

# Pressed between rollers: dimples of about a centimeter.
rng = np.random.default_rng(73)
save('glass/rippled', blur(2.6 * dimples(rng, 95, 7), .8) + .02 * noise(rng, 18, 18))
