"""Makes the images of the shared materials of small things at sinks. They are 0.25 m wide and high ("repeat" in the catalog).

soap/bar (color, normal), 512 pixels wide and high, because nothing large has it: soap that was used a little. Nearly white, because the editor multiplies it with the color of the catalog.
Sizes are in millimeters of the real thing. Nothing here is random.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-sink-things-materials.py
Their Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material soap/bar --catalog Home
"""
import os, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home/Materials')
sys.path.insert(0, os.path.join(ROOT, 'Art/Common'))
from seamless import *  # N, u, v, noise, blur and so on
from sink_things import REPEAT

ZOOM = 1 / REPEAT  # the helpers of seamless.py measure as if the image were 1 m wide, so all lengths are this much larger for them


def save(material, size, height, **images):
    """size = pixels along each side; height = relief in mm."""
    normal, slopes = relief(height * ZOOM)
    images = {kind: shrink(values, size) for kind, values in images.items()} | {'normal': shrink_normal(normal, size)}
    for kind, values in images.items():
        store(os.path.join(OUT, material, f'{material.split("/")[-1]}_{kind}.png'), values, size)
    slope = np.degrees(np.arctan(slopes))
    print('INFO', material, 'color', round(float(images['color'].mean()), 3), 'slope', round(float(slope.mean()), 1), 'to', round(float(slope.max()), 1))


# Soap: soft streaks along the bar, as it was pressed through a nozzle, a skin worn smooth, and a few tiny dents.
rng = np.random.default_rng(155)
streaks, clouds, skin = noise(rng, 2.2 * ZOOM, 30 * ZOOM), noise(rng, 9 * ZOOM, 14 * ZOOM), noise(rng, 1.4 * ZOOM, 1.8 * ZOOM)
dents = np.zeros((N, N))
for _ in range(110):
    x, y, size = wrap(u - rng.random()) * REPEAT * 1000, wrap(v - rng.random()) * REPEAT * 1000, rng.uniform(.35, .9)
    dents = np.maximum(dents, np.exp(-(x ** 2 + y ** 2) / (2 * size ** 2)) * rng.uniform(.3, 1))
save('soap/bar', 512, .05 * clouds + .012 * skin + .018 * streaks - .16 * dents, color=tone(.95 + .012 * streaks + .008 * clouds - .05 * dents))
