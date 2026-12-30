"""Where the parts of taps and showers are on the images of the shared material metal/fittings. Art/Home/Materials/build-fittings-material.py draws them, and
scripts for models take them. All places are in meters, from the lower left corner."""
import math

REPEAT = .25  # how wide and high the image is; "repeat" in the catalog
HOSE, HOSE_RADIUS = (.0022, 0), .0065  # where the ribs begin; they go on along V without an end
HOSE_WIDTH = 2 * math.pi * HOSE_RADIUS
FACE, FACE_RADIUS = (.158, .085), .0835  # middle of the face of a shower head, and the largest that fits
KNOB_RADIUS, KNOB_LENGTH = .0235, .04
KNOB_WIDTH = 2 * math.pi * KNOB_RADIUS
KNOBS = (.075, .17), (.075, .21)  # lower left corner of the sides of a hot and a cold knob
MARK = .61  # where around a knob its mark is, from the lathe's seam at the wall downward and around: a little above the front, toward somebody who stands
