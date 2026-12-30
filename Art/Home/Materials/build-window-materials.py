"""Makes the images of the shared materials for windows of Home: seamless, 1 m wide and high, 1 pixel is about 1 mm.

wood/painted, wood/varnished, plastic/laminate and metal/brushed. All of them clean: the shader adds wear (build-wear-sets.py). Grain and marks run along V.
The colors are nearly white, because the editor multiplies them with the color of the catalog. Nothing here is random.
All sizes are in millimeters, so the images keep their look when N follows another "textureRes" of the catalog.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-window-materials.py
Their Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material wood/painted --catalog Home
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


def wood(rng, count):
    """Straight grain: wide bands, fibers between them, and pores. Grain between about -2 and 2, pores 0 to 1."""
    sway = noise(rng, 60, 260) * .004  # the bands bend a little
    rows, columns = np.mgrid[0:N, 0:N]
    bands = .9 * noise(rng, 2.2, 260) + .7 * noise(rng, 7, 320) + .4 * noise(rng, 22, 320)
    bands = bands[rows, (columns + np.rint(sway * N).astype(int)) % N]
    return even(even(bands) + .55 * noise(rng, .5, 26)), strokes(pores(rng, count, .003, .016))


# White paint on wood: smooth, with faint marks of the brush.
rng = np.random.default_rng(41)
marks = even(.8 * noise(rng, .7, 55) + .7 * noise(rng, 2.2, 90))
peel, broad = noise(rng, 1.6, 2.2), noise(rng, 40, 90)
save('wood/painted', .012 * marks + .006 * peel, color=tone(.965 + .006 * marks + .004 * broad), specular=.4, roughness=.42 + .015 * marks + .012 * broad)

# Varnished wood: grain and pores under a smooth coat.
rng = np.random.default_rng(47)
grain, holes = wood(rng, 5200)
save('wood/varnished', .004 * grain - .03 * holes + .004 * noise(rng, 2.5, 4), color=tone((.86 + .055 * grain) * (1 - .3 * holes)), specular=.38 - .1 * holes,
     roughness=.38 - .012 * grain + .12 * holes)

# Laminate: even, with a very fine pearl grain.
rng = np.random.default_rng(53)
pearl = even(noise(rng, .9, .9) + .5 * noise(rng, 2, 2))
save('plastic/laminate', .016 * pearl, color=tone(.965 + .004 * pearl), specular=.4, roughness=.4 + .012 * pearl)

# Brushed metal. Shallow marks: on a flat plate, deeper ones reflect the room in streaks that look like wood.
rng = np.random.default_rng(61)
marks = even(.9 * noise(rng, .45, 14) + .3 * noise(rng, 1.4, 30))
save('metal/brushed', .005 * marks, color=tone(.95 + .008 * marks), metal=1., roughness=.36 + .015 * marks)
