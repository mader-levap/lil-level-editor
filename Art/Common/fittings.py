"""Where the parts of taps and showers are on the images of the shared materials metal/fittings and metal/drain. build-fittings-material.py and
build-drain-material.py in Art/Home/Materials/ draw them, and scripts for models take them. All places are in meters, from the lower left corner."""
import math

REPEAT = .25  # how wide and high each image is; "repeat" in the catalog
HOSE, HOSE_RADIUS = (.0022, 0), .0065  # where the ribs begin; they go on along V without an end
HOSE_WIDTH = 2 * math.pi * HOSE_RADIUS
FACE, FACE_RADIUS = (.158, .085), .0835  # middle of the face of a shower head, and the largest that fits
KNOB_RADIUS, KNOB_LENGTH = .0235, .04
KNOB_WIDTH = 2 * math.pi * KNOB_RADIUS
KNOBS = (.075, .17), (.075, .21)  # lower left corner of the sides of a hot and a cold knob
MARK = .61  # where around a knob its mark is, from the lathe's seam at the wall downward and around: a little above the front, toward somebody who stands
CAPS, CAP_RADIUS = ((.236, .187), (.236, .217)), .011  # middle of the round end of a hot and a cold tap, with a disc of enamel, and the largest that fits
DRAIN = .06, .06  # on metal/drain: middle of the cover of a shower tray, which has a radius of 5 cm
DRAIN_SMALL, DRAIN_SMALL_RADIUS = (.15, .035), .021  # the same for sinks and bidets, and its radius
