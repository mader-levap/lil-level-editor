"""Makes the image of the shared material print/cans: what is printed on the tin of cans of shaving foam, all around them, of which the level picks one for each.

Where each print is, how large it is on a can and what it shows is in the catalog ("textureSets" in _assets-helpers.json). This script draws the prints of
IMAGES there, in the same order. Names of brands are made up, and the small lettering on the back means nothing. Lettering is Inter, a free font that comes
with Blender. Nothing here is random.

The image is transparent where nothing is printed: the color of the can is seen there, and mixes with ink that covers only a part of it. Each can draws its
color, so what has to be read lies on ink that covers everything, or has an outline. Transparent places have the color of the ink around them,
or it would get a dark edge when it is seen from afar.

A print is drawn in units of 1/192 of its width, 0.81 mm on a can: x from -96 to 96 with the front in the middle, y from -82 (below) to 82. About -32 to 32
is seen well from the front. It begins and ends at the back with a strip without ink, as at the seam of the tin, so that nobody sees where it does.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-prints.py
The Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material print/cans --catalog Home
"""
import copy, importlib.util, json, math, os, sys
import bpy
import numpy as np

spec = importlib.util.spec_from_file_location('labels', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build-labels.py'))
labels = importlib.util.module_from_spec(spec)
spec.loader.exec_module(labels)
Label, WHITE = labels.Label, labels.WHITE

OUT = os.path.join(labels.GAME, 'Materials/print')
WIDE, FINE = 192, 3  # units, and so many times larger it is drawn
SEAM = 1.25  # half of the strip without ink, in units
SYLLABLES = 'ba de fi go lu ma ne pi ro su ta ve zi ko la mu ni po ra se tu vo li do'.split()


class Print(Label):
    """One print. Its image is multiplied by how much ink covers, so that prints can be mixed and made smaller."""

    def __init__(self, width, height):
        super().__init__(width, height, WIDE, FINE)
        self.x, self.y = self.x.astype(np.float32), self.y.astype(np.float32)
        self.image, self.cover = np.zeros((self.height, self.width, 3), np.float32), np.zeros((self.height, self.width), np.float32)

    def fill(self, mask, color, share=1.):
        """share = how much of what is below the ink covers. Without a color, ink is taken away."""
        rows, columns = (np.flatnonzero(np.any(mask, axis)) for axis in (1, 0))
        if len(rows):
            part = np.s_[rows[0]:rows[-1] + 1, columns[0]:columns[-1] + 1]
            share = np.asarray(mask[part], np.float32) * share
            self.image[part] *= 1 - share[..., None]
            self.cover[part] *= 1 - share
            if color:
                self.image[part] += share[..., None] * np.array(color, np.float32)
                self.cover[part] += share

    def zone(self, x, y, wide, high):
        """The part around a place, with these half sizes, to draw small things faster. Not for lettering."""
        left, right = (round(np.clip((x + side * wide) * self.scale + self.width / 2, 0, self.width)) for side in (-1, 1))
        top, low = (round(np.clip(self.height / 2 - (y + side * high) * self.scale, 0, self.height)) for side in (1, -1))
        part, here = copy.copy(self), np.s_[top:low, left:right]
        part.x, part.y, part.image, part.cover = self.x[here], self.y[here], self.image[here], self.cover[here]
        return part

    def zone_of(self, x, y, half):
        """The same of a part."""
        here = tuple(slice(*(near[0], near[-1] + 1) if len(near) else (0, 0)) for near in (np.flatnonzero(np.abs(line - at) < half) for line, at in ((self.y[:, 0], y), (self.x[0], x))))
        part = copy.copy(self)
        part.x, part.y, part.image, part.cover = self.x[here], self.y[here], self.image[here], self.cover[here]
        return part

    def box(self, x, y, wide, high, r=0.):
        """Inside of a rectangle with these half sizes and rounded corners."""
        a, b = np.maximum(np.abs(self.x - x) - wide + r, 0), np.maximum(np.abs(self.y - y) - high + r, 0)
        return a * a + b * b <= r * r if r else (np.abs(self.x - x) < wide) & (np.abs(self.y - y) < high)

    def title(self, words, y, wide, high, color, edge, thick=.9):
        """A line of lettering with an outline, so that it can be read on any color."""
        points, corners = self.letters(words)
        low, large = points.min(0), points.max(0)
        size = min(wide / (large[0] - low[0]), high / .727)
        mask = self.stamp((points - [(low[0] + large[0]) / 2, .727 / 2]) * size + [0, y], corners)
        rows, columns = (np.flatnonzero(np.any(mask, axis)) for axis in (1, 0))
        rim = math.ceil((thick + .4) * self.scale) + 1
        part = np.s_[max(rows[0] - rim, 0):rows[-1] + rim, max(columns[0] - rim, 0):columns[-1] + rim]
        letters = mask[part]

        def grown(units):
            reach = units * self.scale
            near = range(-math.ceil(reach), math.ceil(reach) + 1)
            return np.any([np.roll(letters, (i, j), (0, 1)) for i in near for j in near if math.hypot(i, j) <= reach], 0)
        zone = copy.copy(self)
        zone.image, zone.cover = self.image[part], self.cover[part]
        if edge:
            zone.fill(grown(thick + .35), edge)
        zone.fill(grown(.35), color)

    def lines(self, words, x, y, high, color):
        """Lines of small lettering below each other, from this left edge and this upper edge on. Returns where the last one ends."""
        points, corners = self.letters('\n'.join(words), 2)
        size = high / .727
        points = (points - [0, points[:, 1].max()]) * size + [x, y]
        self.fill(self.stamp(points, corners), color)
        return points[:, 1].min()

    def back(self, field, ink, sign, high):
        """Two columns of small text, one on each side of the seam, on a field that grows out of the band at the foot. sign = color of a heading."""
        self.fill((np.abs(self.x) > 56) & (self.y > -66) & (self.y < high) & ~((np.abs(self.x) < 61) & (self.y > high - 5)
                                                                                   & ((np.abs(self.x) - 61) ** 2 + (self.y - high + 5) ** 2 > 25)), field)
        number = 0
        for side in (-1, 1):
            x, y, low = 59.5 if side > 0 else -92.5, high - 4., -38
            while y > low + 9:
                number += 1
                y = self.lines([' '.join(babble(number * 5 + 3, 2 + number % 2)).upper()], x, y, 1.5, sign) - 1.4
                count = min(5 + number * 5 % 7, int((y - low) / 1.92))
                text = []
                for line in range(count):
                    words, room = '', 54 if line < count - 1 else 12 + number * 11 % 30
                    for word in babble(number * 97 + line * 13, 24):
                        if len(words) + len(word) > room:
                            break
                        words += word + ' '
                    text.append(words.strip())
                y = self.lines([*text[:-1], text[-1] + '.'], x, y, 1.15, ink) - 2.8
            (self.warnings if side < 0 else self.bars)(x + 16.5, -50, ink)

    def warnings(self, x, y, ink):
        """A flame in a red square on its tip, a hand that is not to touch, and an open jar with the months it lasts."""
        zone, ink = self.zone(x, y, 18, 9), (.08, .08, .08)
        zone.fill(zone.box(x, y, 16.2, 7.2, 1), WHITE)
        for reach, color in ((6, (.80, .10, .10)), (4.9, WHITE)):
            zone.fill(np.abs(zone.x - x + 9.4) + np.abs(zone.y - y) < reach, color)
        zone.fill(zone.leaf(x - 9.4, y - 2.6, 5.4, 1.5, 90), (.08, .08, .08))
        zone.fill(zone.leaf(x - 10.6, y - 2.6, 3.4, .9, 105), (.08, .08, .08))
        zone.fill(zone.leaf(x - 8.3, y - 2.6, 3.2, .9, 75), (.08, .08, .08))
        zone.fill(zone.disk(x + 1, y, 4.6) & ~zone.disk(x + 1, y, 3.8), (.80, .10, .10))
        zone.fill(zone.box(x + 1, y - .8, 1.5, 1.5, .6), ink)
        for i in range(4):
            zone.fill(zone.box(x - .2 + .8 * i, y + 1.2, .28, 1.4, .25), ink)
        slant, _ = zone.turned(x + 1, y, -45)
        zone.fill((np.abs(slant) < .4) & zone.disk(x + 1, y, 4.2), (.80, .10, .10))
        for grow, color in ((.45, ink), (0, None)):
            zone.fill(zone.box(x + 10.5, y - 1.2, 3 + grow, 2.6 + grow, .8), color or WHITE)
        zone.fill(zone.box(x + 10.5, y + 3.1, 3.4, .5), ink)
        self.fill(self.stamp(*self.placed('12M', x + 10.5, y - 1.2, 1.5)), ink)

    def placed(self, words, x, y, high):
        """Corners and triangles of a word around a place."""
        points, corners = self.letters(words)
        return (points - [(points[:, 0].min() + points[:, 0].max()) / 2, .727 / 2]) * high / .727 + [x, y], corners

    def bars(self, x, y, _):
        """A field with bars, as on everything that is sold."""
        zone = self.zone(x, y, 14, 8)
        zone.fill(zone.box(x, y, 12.5, 7.2, 1), WHITE)
        at, number = x - 11, 0
        while at < x + 11:
            thick = (1, 2, 1, 3, 1, 1, 2)[number % 7] * .22
            zone.fill(zone.box(at + thick / 2, y + .6, thick / 2, 5), (.05, .05, .05))
            at, number = at + thick + (1, 1, 2, 1, 3)[number % 5] * .24, number + 1

    def done(self):
        """Colors of the ink and how much it covers, without ink at the seam."""
        self.fill(np.abs(self.x) > WIDE / 2 - SEAM, None)
        small = lambda image: image.reshape(self.height // FINE, FINE, self.width // FINE, FINE, -1).mean((1, 3))
        return np.concatenate([small(self.image), small(self.cover)], 2)


def scattered(i, low, high):
    """Place number i of many that lie all around the can, evenly but in no rows."""
    return (i * .7548777 % 1) * WIDE - WIDE / 2, low + (i * .5698403 % 1) * (high - low)


def babble(seed, count):
    """Words that mean nothing, always the same ones for a number."""
    words = []
    for i in range(count):
        n = pow(seed * 211 + i + 5, 5, 1000003)  # jumps about without a pattern
        words.append(''.join(SYLLABLES[n // 24 ** k % 24] for k in range(1 + n // 24 ** 3 % 3)))
    return words


def rasello(l):
    """Stripes wind around the can as around the pole of a barber, and every third one is bare."""
    navy, gold, red = (.09, .15, .36), (.84, .64, .25), (.77, .11, .14)
    turn = np.mod(l.y - .75 * l.x, 36)  # 4 times around
    wound = (l.y > -60) & (l.y < 24) & (np.abs(l.x) > 21 + 5 * np.cos((l.y + 18) / 42 * math.pi / 2))
    l.fill(wound & (turn < 12), red)
    l.fill(wound & (turn >= 12) & (turn < 24), WHITE)
    for low, high in ((27, 62), (-90, -60)):  # bands all around, with a gold line along them
        l.fill((l.y > low) & (l.y < high), navy)
        for y in (low, high):
            l.fill(np.abs(l.y - y) < 1.5, gold)
            l.fill(np.abs(l.y - y + (3 if y == high else -3)) < .35, gold)
    pole = l.zone(0, -18, 14, 40)
    shaft = pole.box(0, -18, 9, 25)
    pole.fill(pole.box(0, -18, 10.2, 25), navy)
    pole.fill(shaft, WHITE)
    for start, color in ((0, red), (11, (.12, .26, .60))):
        pole.fill(shaft & (np.mod(pole.y - .9 * pole.x - 2.5 * np.sin(pole.x / 6) + start, 22) < 6.5), color)
    pole.fill(shaft & (pole.x > 5), navy, .22)
    pole.fill(shaft & (np.abs(pole.x + 5) < 1.1), (1, 1, 1), .55)
    for y, side in ((7, 1), (-43, -1)):  # its ends, with an edge that is seen on any color
        for grow, tones in ((.8, (navy,) * 3), (0, (gold, (.62, .44, .14), gold))):
            pole.fill(pole.disk(0, y + side * 10, 4.6 + grow), tones[2])
            for wide, near, far, color in ((13, 0, 4, tones[0]), (10, 4, 6.5, tones[1])):
                pole.fill((np.abs(pole.x) < wide + grow) & ((pole.y - y) * side >= near - grow) & ((pole.y - y) * side < far + grow), color)
        pole.fill(pole.oval(-1.4, y + side * 10 + 1.5, 1.4, .9, 40), (1, .93, .70))
    l.title('RASELLO', 46.5, 58, 13, WHITE, None)
    l.text('BARBER FOAM  ·  SINCE EVER', 34, 46, 2.7, gold, .012)
    l.text('SHAVING FOAM', -67, 44, 4.2, WHITE, .012)
    l.text('CLASSIC  ·  200 ml', -74.5, 40, 3.1, gold, .01)
    l.back(navy, (.95, .92, .84), gold, 25.6)
    for side in (-1, 1):  # small stars on the band
        for x in (46, 58, 70, 82):
            zone = l.zone(side * x, 44.5, 5, 5)
            zone.fill(zone.star(side * x, 44.5, 5, 3.6, 1.5), gold)


def glattero(l):
    """Foam all around the can, in which the razor has left a track of bare tin."""
    dark, steel = (.12, .13, .16), (.72, .76, .80)
    slant = np.mod(l.x + .6 * l.y, 6)
    l.fill((l.y > 8) & (slant < 1.1), (.55, .60, .66), .5)
    track = (np.abs(l.x) < 15 + .5 * np.sin(l.y / 2.3)) & (l.y < 8)
    edge = 9 + 1.9 * np.sin(l.x / 3.1) + 1.4 * np.sin(l.x / 1.7 + 1) + 2 * np.sin(l.x / 11)
    foam = (l.y < edge) & (l.y > -62) & ~track
    l.fill((l.y < edge + 1.1) & (l.y > -62) & ~((np.abs(l.x) < 13.9 + .5 * np.sin(l.y / 2.3)) & (l.y < 8)), (.45, .55, .64))  # its edge
    l.fill(foam, (.95, .97, .98))
    for i in range(330):  # soft bubbles in it
        x, y = scattered(i, -62, 10)
        zone = l.zone(x, y, 4, 4)
        bubble = zone.disk(x, y, 1. + i % 5 * .55) & (np.abs(zone.x) > 16.5) & (zone.y < 9 + 1.9 * np.sin(zone.x / 3.1) + 1.4 * np.sin(zone.x / 1.7 + 1) + 2 * np.sin(zone.x / 11) - .5)
        zone.fill(bubble, (.80, .86, .91), .55)
        zone.fill(bubble & zone.disk(x - .3, y + .3, .7 + i % 5 * .45), (.97, .98, .99), .7)
    razor = l.zone(0, 15, 24, 28)
    for grow, tint in ((.9, (.03, .05, .07)), (0, None)):  # the razor: head, neck and handle, with an edge around it
        razor.fill(razor.box(0, 24, 3.4 + grow, 14 + grow, 3.4), tint or (.08, .56, .72))
        razor.fill(razor.shape([(-4 - grow, 13 + grow), (4 + grow, 13 + grow), (10 + grow, 6), (-10 - grow, 6)]), tint or (.05, .36, .48))
        razor.fill(razor.box(0, 3.5, 19 + grow, 4.8 + grow, 1), tint or steel)
    razor.fill(razor.box(-1.3, 25, .7, 10, .7), (.62, .90, .96))
    for y in (15, 18, 21, 24):
        razor.fill(razor.box(0, y, 3.4, .5), (.03, .28, .38))
    for y in (5.6, 3.3, 1):
        razor.fill(razor.box(0, y, 17, .6), (.20, .23, .27))
    l.fill(l.y < -62, dark)
    l.fill((l.y < -61) & (l.y > -62.2), (.10, .60, .76))
    l.title('GLATTERO', 54, 62, 13, WHITE, dark, 1.5)
    l.text('SHAVING FOAM', -68, 44, 4.2, WHITE, .012)
    l.text('EXTRA SMOOTH  ·  200 ml', -75.5, 44, 3.1, (.45, .82, .93), .01)
    l.back(dark, (.93, .95, .96), (.45, .82, .93), 66)


def skumbrisa(l):
    """Waves all around the can. The upper ones let its color through, and above them it is bare."""
    deep = (.02, .15, .31)
    around = lambda turns, lean: np.sin(l.x * math.pi / 96 * turns + lean)
    waves = ((-20, 5, 0., (.12, .55, .74), .45), (-30, 6, 2.2, (.07, .44, .66), .65), (-41, 5, 4.1, (.04, .31, .52), .85), (-53, 7, 6., deep, 1.))
    for top, turns, lean, color, share in waves[:1]:
        wave = top + 3 * around(turns, lean)
        l.fill(l.y < wave, color, share)
        l.fill((l.y < wave) & (l.y > wave - 1.1), (.86, .96, .98))
    rows = (((0, 24, 6.5), (-4, 18.5, 7)), ((-10, 10, 9), (8, 11, 10)), ((-18, -2, 9.5), (0, 0, 12), (18, -2, 9.5)), ((-24, -14, 9), (-8, -13, 11), (9, -13, 11), (23, -14, 9)))
    heaps = [(x * size + middle, (y + 23) * size - 23, r * size) for middle, size in ((-40, .5), (41, .44)) for row in rows[1:] for x, y, r in row]
    heaps += [ball for row in rows for ball in row]
    for grow in (1.1, 0):  # an edge first, so that the foam is seen on a white can, too
        for x, y, r in heaps:
            zone = l.zone(x, y, r + 2, r + 2)
            if grow:
                zone.fill(zone.disk(x, y, r + grow), (.10, .42, .60))
                continue
            zone.fill(zone.disk(x, y, r), (.70, .85, .92))
            zone.fill(zone.disk(x - .05 * r, y + .07 * r, r * .94), (.97, .99, 1))
            zone.fill(zone.oval(x - .4 * r, y + .45 * r, .2 * r, .12 * r, 45), (.78, .89, .94))
    for top, turns, lean, color, share in waves[1:]:
        wave = top + 3 * around(turns, lean)
        l.fill(l.y < wave, color, share)
        l.fill((l.y < wave) & (l.y > wave - 1.1), (.86, .96, .98))
    for i in range(60):  # bubbles that rise
        (x, y), r = scattered(i, 2, 78), 1.3 + i * 5 % 7 * .4
        if abs(x) < 36 and y < 68 or 51 < abs(x) and y < 71:
            continue
        zone = l.zone(x, y, 5, 5)
        zone.fill(zone.disk(x, y, r + .45), (.10, .42, .60))
        zone.bubble(x, y, r, (.90, .97, 1), (.66, .88, .96), 1.)
    l.title('SKUMBRISA', 50, 64, 13, WHITE, (.03, .25, .43), 1.5)
    l.text('SHAVING FOAM', -66, 44, 4.2, WHITE, .012)
    l.text('SEA BREEZE  ·  200 ml', -73.5, 42, 3.1, (.62, .88, .96), .01)
    l.back(deep, (.90, .96, .98), (.62, .88, .96), 66)


def cactella(l):
    """A desert all around the can, with the color of the can as its sky."""
    dark, green, light, sand = (.08, .29, .17), (.24, .58, .33), (.52, .78, .46), (.88, .73, .47)
    l.fill(l.disk(0, -4, 31), (1., .84, .42), .6)
    l.fill(l.disk(0, -4, 25), (1., .88, .52), .5)
    for top, turns, lean, color in ((-27, 3, 1., (.78, .58, .34)), (-38, 4, 3., sand)):
        l.fill(l.y < top + 4 * np.sin(l.x * math.pi / 96 * turns + lean), color)
    for i in range(150):  # grains of sand
        x, y = pow(i + 9, 5, 100003) % 1920 / 10 - 96, -60 + pow(i + 5, 7, 100003) % 170 / 10  # a low strip, in which even places would lie in rows
        zone = l.zone(x, y, 1, 1)
        zone.fill(zone.disk(x, y, .45), (.66, .48, .27))

    def cactus(middle, foot, size, arms):
        """A cactus with its arms (x, where it begins, top, as for the large one) and a flower on each."""
        z = l.zone(middle, foot + 32 * size, 27 * size, 38 * size)
        x, y = (z.x - middle) / size, (z.y - foot) / size
        disk = lambda a, b, r: (x - a) ** 2 + (y - b) ** 2 < r * r

        def stem(at, low, high, r, grow):
            return ((np.abs(x - at) < r + grow) & (y > low - grow) & (y < high)) | disk(at, high, r + grow) | disk(at, low, r + grow)
        parts = [(at, low, high, 4.2) for at, low, high in arms] + [(0, 2, 50, 8)]
        joint = lambda at, low, grow: (np.abs(y - low) < 4.2 + grow) & (x * np.sign(at) > 0) & (np.abs(x) < abs(at))
        for grow, color in ((1.2, WHITE), (.7, dark), (0, green)):  # the white edge is seen on a green can
            for at, low, high, r in parts:
                if r < 8:
                    z.fill(joint(at, low, grow) | stem(at, low, high, r, grow), color)
            z.fill(stem(*parts[-1], grow), color)
        for at, low, high, r in parts:
            for rib in (-.6, 0, .6):
                z.fill(stem(at, low, high, r, -.6) & (np.abs(x - at - rib * r) < .5), light)
            for i in range(int((high - low) / 4.5) + 1):  # spines
                for side in (-1, 1):
                    a, b = middle + (at + side * .3 * r) * size, foot + (low + 4.5 * i + 1.2 * side) * size
                    near = z.zone_of(a, b, 2 * size)
                    near.fill(near.star(a, b, 3, 1.3 * size, .35 * size), WHITE)
            a, b, large = middle + at * size, foot + (high + r + 1) * size, size * (1. if r > 5 else .62)
            near = l.zone(a, b, 9 * large, 9 * large)
            for long, wide, color in ((7.8, 2.5, WHITE), (7, 2, (.88, .24, .47)), (5.5, 1.1, (.98, .58, .72))):
                for i in range(8):
                    near.fill(near.leaf(a, b, long * large, wide * large, 45 * i + 20), color)
            near.fill(near.disk(a, b, 1.8 * large), (.99, .84, .26))

    cactus(-43, -41, .5, ((15, 20, 34),))
    cactus(40.5, -43, .56, ((-16, 16, 30), (15, 24, 38)))
    cactus(0, -46, 1., ((-17, 26, 38), (17, 33, 45)))
    for x in (-29, 27, -50, 51):  # round ones on the ground
        y = -49 - abs(x) % 4
        zone = l.zone(x, y, 7, 6)
        zone.fill(zone.oval(x, y, 4.9, 4.2), dark)
        zone.fill(zone.oval(x, y, 4.2, 3.5), green)
        for rib in (-2.4, 0, 2.4):
            zone.fill(zone.oval(x, y, 3.9, 3.2) & (np.abs(zone.x - x - rib) < .3), light)
    l.fill(l.y < -61, dark)
    l.fill((l.y < -60) & (l.y > -61.2), light)
    l.title('CACTELLA', 54, 62, 13, (.10, .36, .21), (.98, .97, .88), 1.6)
    l.text('SHAVING FOAM', -67, 44, 4.2, WHITE, .012)
    l.text('SENSITIVE SKIN  ·  200 ml', -74.5, 46, 3.1, (.80, .93, .66), .01)
    l.back(dark, (.95, .96, .88), (.80, .93, .66), 66)


IMAGES = {'cans': {'print.shavingfoam': (rasello, glattero, skumbrisa, cactella)}}  # the images, and for each the texture sets that are in it


def spread(image):
    """Colors of the ink, and around it those of the nearest ink: from smaller and smaller copies of the image, each of which reaches farther."""
    colors, cover = image[..., :3], image[..., 3:]
    if min(cover.shape[:2]) > 1:
        half = lambda a: (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4
        far = spread(np.concatenate([half(colors), half(cover)], 2)).repeat(2, 0).repeat(2, 1)
    else:
        far = np.full(colors.shape, .5, np.float32)
    return np.where(cover > 1 / 512, colors / np.maximum(cover, 1 / 512), far)


def build(name, prints, sets):
    """Makes one image."""
    (wide, high), = {tuple(sets[key]['image']) for key in prints}
    image = np.zeros((high, wide, 4), np.float32)
    for key, drawn in prints.items():
        for draw, entry in zip(drawn, sets[key]['textures'], strict=True):
            left, top, width, height = entry['rect']
            new = Print(width, height)
            draw(new)
            done, rim = new.done(), 8
            # Above and below, its edge goes on into the space between the prints. At the sides there is no ink anyway.
            image[top - rim:top + height + rim, left:left + width] = np.pad(done, ((rim, rim), (0, 0), (0, 0)), 'edge')
            print('INFO', draw.__name__, 'at', left, top, 'covers', done[..., 3].mean().round(2))
    out = os.path.join(OUT, name, f'{name}_color.png')
    os.makedirs(os.path.dirname(out), exist_ok=True)
    result = bpy.data.images.new(name, wide, high, alpha=True)
    result.pixels.foreach_set(np.concatenate([spread(image), image[..., 3:]], 2)[::-1].astype(np.float32).ravel())
    result.filepath_raw, result.file_format = out, 'PNG'
    result.save()
    print('INFO', out)


if __name__ == '__main__':
    with open(os.path.join(labels.GAME, 'Catalog/_assets-helpers.json'), encoding='utf-8') as file:
        sets = json.load(file)['textureSets']
    for name in IMAGES:
        build(name, IMAGES[name], sets)
