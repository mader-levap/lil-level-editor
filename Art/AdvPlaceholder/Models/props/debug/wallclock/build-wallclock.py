"""Makes the wall clock, debug.ent.wallclock: replaces the mesh in the open .blend, writes its images and shows them in its material.

Nothing here is random. Usage, from the root of the editor repository:
  blender --background Art/AdvPlaceholder/Models/props/debug/wallclock/wallclock.blend --python-exit-code 1 --python Art/AdvPlaceholder/Models/props/debug/wallclock/build-wallclock.py
Then export it: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/wallclock
"""
import math, os, sys
sys.dont_write_bytecode = True  # no __pycache__ beside the scripts
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from mathutils import Matrix, Vector
from parts import Surface, bar, finish, lathe

plastic = dict(roughness=.6, specular=.3)
dark, white = Surface('26262A', **plastic), Surface('F0F0F0', **plastic, shade=(1, 1, 1, .95, .65))
RADIUS, DEPTH, RIM, FACE = .15, .05, .025, .03  # of the clock; width of the rim; how far the face is from the wall. Meters.
to_room = Matrix.Rotation(-math.pi / 2, 4, 'X')  # height of the outline goes to +Y
lathe('clock', [(0, 0), (RADIUS, 0), (RADIUS, DEPTH), (RADIUS - RIM, FACE), (0, FACE)], 24, [dark, dark, dark, white], to_room)
# Hands: time on a dial of 12 hours, length, how far they reach behind the middle, width and thickness. Both start 1 mm inside the face.
HOUR, MINUTE = 10 + 10 / 60, 10 / 60 * 12
for part, time, length, behind, width, thickness in (('hour hand', HOUR, .07, .015, .016, .007), ('minute hand', MINUTE, .1, .02, .011, .012)):
    turn = 2 * math.pi * time / 12
    along = Vector((-math.sin(turn), 0, math.cos(turn)))  # seen from the front, +X is on the left
    bar(part, Vector((0, FACE - .001, 0)) + along * (length - behind) / 2, along, Vector((0, 1, 0)), length + behind, width, thickness, dark)
lathe('cap', [(0, FACE - .001), (.013, FACE - .001), (.013, FACE + .015), (0, FACE + .015)], 8, [dark] * 3, to_room)  # where the hands meet
finish((128, 64))
