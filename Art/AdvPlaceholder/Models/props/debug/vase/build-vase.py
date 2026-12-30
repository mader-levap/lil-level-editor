"""Makes the vase, debug.ent.vase: replaces the mesh in the open .blend, writes its images and shows them in its material.

Nothing here is random. Usage, from the root of the editor repository:
  blender --background Art/AdvPlaceholder/Models/props/debug/vase/vase.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/props/debug/vase/build-vase.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/vase
"""
import math, os, sys
sys.dont_write_bytecode = True  # no __pycache__ beside the scripts
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from mathutils import Matrix, Vector
from parts import Surface, bar, finish, lathe

glaze = dict(color='B4A0E6', roughness=.25, specular=.5)
even = Surface(**glaze)
# Outline in meters, as (radius, height): foot, belly, neck, rim, and down into the hollow.
outline = [(0, 0), (.042, 0), (.066, .055), (.075, .125), (.066, .205), (.038, .3), (.026, .36), (.042, .45), (.02, .37), (0, .37)]
lathe('vase', outline, 12, [even] * 7 + [Surface(**glaze, shade=(1, .45)), Surface(**glaze, shade=(.35, .45))])
finish((64, 64))
