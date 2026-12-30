"""Makes the images of the shared materials for doors of Home: seamless, 1 m wide and high, 1 pixel is about 1 mm.

wood/rolled and wood/glossy, two kinds of paint. Doors of oak share wood/varnished with the windows. Both clean: the shader adds wear
(build-wear-sets.py). Brush marks run along V. The colors are nearly white, because the editor multiplies them with the color of the catalog.
Nothing here is random. All sizes are in millimeters, so the images keep their look when N follows another "textureRes" of the catalog.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-door-materials.py
Their Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material wood/rolled --catalog Home
"""
import os, sys
import numpy as np


ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home/Materials')
sys.path.insert(0, os.path.join(ROOT, 'Art/Common'))
from seamless import *  # N, u, v, noise, cracks and so on


def save(material, height, **images):
    """height = relief in mm."""
    name = material.split('/')[-1]
    images['normal'], slopes = relief(height)
    for kind, values in images.items():
        store(os.path.join(OUT, material, f'{name}_{kind}.png'), values)
    slope = np.degrees(np.arctan(slopes))
    print('INFO', material, 'color', round(float(images['color'].mean()), 3), 'slope', round(float(slope.mean()), 1), 'to', round(float(slope.max()), 1))


# White paint from a roller: tiny flat bumps without a direction, and a satin shine that varies a little.
rng = np.random.default_rng(67)
bumps = even(.8 * noise(rng, 1.1, 1.1) + .5 * noise(rng, 2.4, 2.4))
broad = noise(rng, 60, 90)
save('wood/rolled', .014 * bumps, color=tone(.968 + .004 * bumps + .004 * broad), specular=.4, roughness=.44 + .012 * bumps + .012 * broad)

# Thick oil paint: it runs smooth before it dries, so the marks of the brush are wide, soft and shallow. Glossy. Stronger marks look like the
# grain of varnished wood.
rng = np.random.default_rng(71)
marks = even(.7 * noise(rng, 1.3, 90) + .8 * noise(rng, 4, 160))
waves = noise(rng, 9, 14)
save('wood/glossy', .008 * marks + .02 * waves, color=tone(.965 + .003 * marks), specular=.5, roughness=.22 + .006 * marks)
