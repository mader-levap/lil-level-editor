"""Makes the images of the shared materials for sanitary ware: seamless, 1 m wide and high, 1 pixel is about 1 mm.

ceramic/glazed (normal, roughness, specular). Its color is the same all over, so it is only a number in the catalog.
plastic/curtain (color, normal). How much shows through and its roughness are numbers in the catalog. Nothing here is random.
All sizes are in millimeters, so the images keep their look when N follows another "textureRes" of the catalog.
The tiles of bathrooms are patterns of walls and floors: Art/Home/Geometry/build-bathroom-patterns.py.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-bathroom-materials.py
Their Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material ceramic/glazed --catalog Home, and the same with plastic/curtain
"""
import os, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home/Materials')
sys.path.insert(0, os.path.join(ROOT, 'Art/Common'))
from seamless import *  # N, u, v, noise, blur and so on


def save(material, height, **images):
    """height = relief in mm."""
    images['normal'], slopes = relief(height)
    for kind, values in images.items():
        store(os.path.join(OUT, material, f'{material.split("/")[-1]}_{kind}.png'), values)
    slope = np.degrees(np.arctan(slopes))
    print('INFO', material, 'slope', round(float(slope.mean()), 2), 'to', round(float(slope.max()), 2))


# Glaze that ran a little before it hardened: slow waves of a few centimeters and a faint skin like that of an orange. Only reflections show them.
rng = np.random.default_rng(101)
waves, skin = noise(rng, 16, 16), noise(rng, 3.2, 3.2)
save('ceramic/glazed', .035 * waves + .003 * skin, roughness=.14 + .012 * noise(rng, 11, 11), specular=.55)

# Thin plastic of a shower curtain: thin upright stripes, a wide one and a narrow one in turn, and soft creases from having been folded in its package.
# The folds in which it hangs are part of the model.
rng = np.random.default_rng(102)
PITCH, BLUE = 50, (.74, .85, .94)  # mm from stripe to stripe
off = lambda shift: np.abs((u * 1000 + shift) % (2 * PITCH) - PITCH)  # mm from the middle of every second stripe
stripe = np.maximum(1 - step(off(0), 3.5, 1.2), 1 - step(off(PITCH), 1.25, 1.2))[..., None]
crease = np.abs(noise(rng, 30, 45)) ** .7
save('plastic/curtain', .45 * crease + .10 * noise(rng, 12, 18), color=.965 * (1 - stripe) + np.array(BLUE) * stripe)
