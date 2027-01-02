"""Makes the image of the shared material label/household: all labels of bottles in one image, of which the level picks one for each bottle.

Where each label is, how large it is on a bottle and what it shows is in the catalog ("textureSets" in _assets-helpers.json). This script draws the labels
of LABELS there, in the same order. Around each, its edge is repeated up to the next one, so that colors don't run into each other when it is seen from afar.
Names of brands are made up. Lettering is Inter, a free font that comes with Blender. Nothing here is random.

A label is drawn in units of 1/64 of its width: x from -32 to 32, y from -42 (below) to 42.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Materials/build-labels.py
Its Stride assets were created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material label/household --catalog Home
"""
import json, math, os, sys
import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
GAME = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home')
OUT = os.path.join(GAME, 'Materials/label/household/household_color.png')
FINE = 4  # so many times larger it is drawn, for smooth edges
WIDE = 64  # units
WHITE = (.97, .97, .96)


class Label:
    """One label. Colors are sRGB, 0 to 1. What is drawn later covers what was there."""
    font = None

    def __init__(self, width, height):
        self.width, self.height = width * FINE, height * FINE
        self.scale = self.width / WIDE  # pixels per unit
        columns, rows = np.meshgrid(np.arange(self.width) + .5, np.arange(self.height) + .5)
        self.x, self.y = (columns - self.width / 2) / self.scale, (self.height / 2 - rows) / self.scale
        self.image = np.ones((self.height, self.width, 3))

    def fill(self, mask, color, share=1.):
        """mask = where, as a yes or no, or as 0 to 1."""
        rows, columns = (np.flatnonzero(np.any(mask, axis)) for axis in (1, 0))
        if len(rows):  # most shapes are small
            part = np.s_[rows[0]:rows[-1] + 1, columns[0]:columns[-1] + 1]
            share = (np.asarray(mask[part], float) * share)[..., None]
            self.image[part] = self.image[part] * (1 - share) + np.array(color) * share

    def ground(self, low, high, start=-42, end=42):
        """Colors that change from below to above."""
        share = np.clip((self.y - start) / (end - start), 0, 1)[..., None]
        self.image = np.array(low) * (1 - share) + np.array(high) * share

    def turned(self, x, y, degrees):
        """Coordinates around a point, turned."""
        a, dx, dy = math.radians(degrees), self.x - x, self.y - y
        return dx * math.cos(a) + dy * math.sin(a), dy * math.cos(a) - dx * math.sin(a)

    def oval(self, x, y, wide, high, degrees=0.):
        """Inside of an oval with these half sizes."""
        a, b = self.turned(x, y, degrees)
        return (a / wide) ** 2 + (b / high) ** 2 < 1

    def disk(self, x, y, r):
        return self.oval(x, y, r, r)

    def leaf(self, x, y, long, wide, degrees):
        """Inside of a leaf that points away from a place: two arcs that meet in a tip at both ends."""
        a, b = self.turned(x, y, degrees)
        return (a > 0) & (a < long) & (np.abs(b) < wide * np.sin(np.clip(a / long, 0, 1) * np.pi))

    def shape(self, points):
        """Inside of a polygon."""
        inside = np.zeros(self.x.shape, bool)
        for (x0, y0), (x1, y1) in zip(points, points[1:] + points[:1]):
            if y0 != y1:
                inside ^= ((y0 > self.y) != (y1 > self.y)) & (self.x < (x1 - x0) * (self.y - y0) / (y1 - y0) + x0)
        return inside

    def star(self, x, y, points, far, near, degrees=90.):
        turns = [math.radians(degrees) + math.pi * i / points for i in range(2 * points)]
        return self.shape([(x + (near if i % 2 else far) * math.cos(t), y + (near if i % 2 else far) * math.sin(t)) for i, t in enumerate(turns)])

    def text(self, words, y, wide, high, color, bold=0., x=0., under=None):
        """A line of text around a place, as large as fits into wide and high (of a capital letter). bold = how much thicker. under = color of a shadow."""
        curve = bpy.data.curves.new('text', 'FONT')
        curve.body = words  # its own offset would lose the bar of an A
        curve.font = Label.font = Label.font or bpy.data.fonts.load(os.path.join(bpy.utils.system_resource('DATAFILES'), 'fonts', 'Inter.woff2'))
        item = bpy.data.objects.new('text', curve)
        bpy.context.scene.collection.objects.link(item)
        mesh = item.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        mesh.calc_loop_triangles()
        points = np.array([v.co[:2] for v in mesh.vertices])
        corners = [tuple(t.vertices) for t in mesh.loop_triangles]
        bpy.data.objects.remove(item)
        low, large = points.min(0), points.max(0)
        size = min(wide / (large[0] - low[0]), high / .727)  # a capital letter is .727 of the size of the font
        points = (points - [(low[0] + large[0]) / 2, .727 / 2]) * size + [x, y]
        mask = np.zeros(self.x.shape, bool)
        for a, b, c in (points[list(t)] for t in corners):
            # Only the pixels around the triangle are looked at.
            first = np.floor([(min(a[0], b[0], c[0]) + WIDE / 2) * self.scale, self.height / 2 - max(a[1], b[1], c[1]) * self.scale]).astype(int) - 1
            last = np.ceil([(max(a[0], b[0], c[0]) + WIDE / 2) * self.scale, self.height / 2 - min(a[1], b[1], c[1]) * self.scale]).astype(int) + 1
            part = np.s_[max(first[1], 0):max(last[1], 0), max(first[0], 0):max(last[0], 0)]
            px, py = self.x[part], self.y[part]
            sides = [(q[0] - p[0]) * (py - p[1]) - (q[1] - p[1]) * (px - p[0]) for p, q in ((a, b), (b, c), (c, a))]
            mask[part] |= np.all([s >= 0 for s in sides], 0) | np.all([s <= 0 for s in sides], 0)
        reach = bold * size * self.scale
        near = range(-math.ceil(reach), math.ceil(reach) + 1)
        mask = np.any([np.roll(mask, (i, j), (0, 1)) for i in near for j in near if math.hypot(i, j) <= reach], 0)
        if under:
            moved = round(.5 * self.scale)
            self.fill(np.roll(mask, (moved, moved), (0, 1)), under)
        self.fill(mask, color)

    def name(self, words, y, color, under=None):
        self.text(words, y, 55, 10.5, color, .018, under=under)

    def foot(self, words, color, y=-36.5):
        self.text(words, y, 50, 3.1, color, .004)

    def bubble(self, x, y, r, rim, glass, share=.55):
        self.fill(self.disk(x, y, r), glass, share)
        self.fill(self.disk(x, y, r) & ~self.disk(x, y, r - max(.5, r * .08)), rim)
        self.fill(self.oval(x - .38 * r, y + .4 * r, .26 * r, .17 * r, 45), (1, 1, 1))

    def shine(self, x, y, size, color=(1, 1, 1)):
        self.fill(self.star(x, y, 4, size, size * .17), color)

    def done(self):
        return self.image.reshape(self.height // FINE, FINE, self.width // FINE, FINE, 3).mean((1, 3))


def blixoda(l):
    l.ground((.05, .20, .52), (.16, .47, .82))
    l.fill(l.y < -21 + 2.4 * np.sin(l.x / 9), (.55, .80, .94))
    l.fill(l.y < -27 + 2 * np.sin(l.x / 8 + 2), (.90, .96, .98))
    for x, y, r in ((-9, -4, 12), (12, 6, 8.5), (13, -12, 6), (-22, 12, 4.5), (0, 14, 4), (-24, -15, 4), (25, 15, 3), (25, -3, 3.2), (3, -18, 3)):
        l.bubble(x, y, r, (.93, .98, 1), (.60, .85, .98), .4)
    l.name('BLIXODA', 28, WHITE, (.03, .12, .36))
    l.foot('WASHING-UP LIQUID  ·  1 L', (.07, .22, .52))


def zitrella(l):
    l.ground((.99, .93, .55), (.995, .98, .86))
    l.fill(l.leaf(7, 7, 25, 6.5, 32), (.24, .55, .22))
    l.fill(l.leaf(7, 7, 25, .5, 32), (.62, .80, .42))
    l.fill(l.disk(-3, -5, 18.5), (.95, .74, .06))
    l.fill(l.disk(-3, -5, 16.8), (.995, .97, .82))
    a, b = l.x + 3, l.y + 5
    far, turn = np.hypot(a, b), np.mod(np.arctan2(b, a), math.pi / 4) - math.pi / 8
    l.fill((far < 15.4) & (far > 2) & (far * np.abs(np.sin(math.pi / 8 - np.abs(turn))) > .75), (.985, .83, .20))
    l.fill((far < 14.2) & (far > 5) & (np.abs(turn) < .05), (.995, .91, .45))
    l.fill(l.y < -30, (.13, .44, .20))
    l.name('ZITRELLA', 28, (.10, .42, .18))
    l.foot('KITCHEN CLEANER WITH LEMON', WHITE)


def plimso(l):
    l.ground((.02, .42, .47), (.10, .64, .66))
    l.fill(l.oval(0, -23.5, 27, 4), (.02, .33, .38))
    for i in range(5):  # a stack of plates, seen from the side
        y = -20 + 3.5 * i
        l.fill(l.oval(0, y - .7, 23 - .2 * i, 3.4), (.58, .74, .77))
        l.fill(l.oval(0, y, 23 - .2 * i, 3.3), WHITE)
        l.fill(l.oval(0, y + .3, 15, 1.9), (.86, .92, .93))
    l.fill(l.disk(8, 7, 13.2), (.45, .70, .73))  # and one that stands on it
    l.fill(l.disk(7.4, 7.5, 13), WHITE)
    l.fill(l.disk(7.4, 7.5, 8.6) & ~l.disk(7.4, 7.5, 8), (.20, .62, .66))
    l.shine(-17, 9, 7)
    l.shine(-8, 15, 3.6)
    l.name('PLIMSO', 29, WHITE, (.01, .30, .35))
    l.foot('FOR SPARKLING DISHES', WHITE)


def foamundo(l):
    l.ground((.30, .15, .50), (.58, .42, .77))
    rows = (((-25, -25, 9), (-10, -23, 11), (8, -23, 11), (24, -25, 9)), ((-17, -13, 9), (-1, -10, 11), (15, -13, 9)), ((-8, -1, 8), (6, 0, 8.5)), ((0, 8, 6), (-19, 3, 3.5), (20, 4, 4), (12, 13, 2.5), (-9, 14, 2)))
    for row in rows[::-1]:
        for x, y, r in row:
            l.fill(l.disk(x, y, r), (.74, .66, .86))
            l.fill(l.disk(x - .05 * r, y + .07 * r, r * .93), (.97, .96, .99))
            l.fill(l.oval(x - .4 * r, y + .45 * r, .2 * r, .13 * r, 45), (.80, .73, .90))
    l.fill(l.y > 19, (.96, .94, .98))
    l.fill((l.y > 17.6) & (l.y < 19), (.98, .80, .22))
    l.fill(l.y < -31, (.24, .11, .42))
    l.name('FOAMUNDO', 30, (.35, .17, .55))
    l.foot('ACTIVE FOAM  ·  1 L', WHITE)


def klarvo(l):
    l.ground((.70, .87, .96), (.97, .99, 1))
    for r, share in ((34, .25), (27, .35)):
        l.fill(l.disk(0, -6, r), (1, 1, 1), share)
    drop = lambda x, y, s: l.disk(x, y, s) | l.shape([(x - s * .87, y + s * .5), (x, y + s * 2), (x + s * .87, y + s * .5)])
    l.fill(drop(0, -11, 15), (.05, .33, .68))
    l.fill(drop(0, -11.3, 13.4), (.15, .55, .88))
    l.fill(l.oval(4.5, -15.5, 7, 5.5, 35), (.42, .76, .96), .8)
    l.fill(l.oval(-6.5, -7.5, 1.7, 5, -18), (1, 1, 1))
    l.shine(20, 6, 6, (.15, .50, .85))
    l.shine(-21, -19, 4, (.15, .50, .85))
    l.name('KLARVO', 30, (.05, .28, .62))
    l.foot('GLASS AND TILES', (.05, .28, .62))


def grundex(l):
    l.ground((.60, .06, .07), (.86, .14, .11))
    a, b = l.x, l.y + 7
    l.fill(np.mod(np.arctan2(b, a), math.pi / 8) < math.pi / 16, (.93, .27, .14), .55)
    l.fill(l.star(0, -7, 12, 24, 17, 90), (.99, .79, .11))
    l.fill(l.star(0, -7, 12, 19.5, 14, 90), (1, .90, .36))
    l.fill(l.star(0, -7, 4, 19, 4, 90), (.72, .08, .08))
    l.fill(l.star(0, -7, 4, 16, 3.2, 90), WHITE)
    l.fill(l.y > 19, (.45, .03, .05))
    l.fill((l.y > 17.8) & (l.y < 19), (.99, .79, .11))
    l.name('GRUNDEX', 30, (1, .85, .16), (.20, .01, .02))
    l.foot('GREASE REMOVER  ·  EXTRA STRONG', WHITE)


def blankitol(l):
    l.ground((.55, .76, .92), (.84, .93, .98))
    l.fill(l.disk(0, -7, 25), (.95, .98, 1), .75)
    half = [(4, 10), (10, 8.5), (21, -1), (15, -8.5), (11.5, -5.5), (11.5, -25), (0, -25)]  # right half of a shirt
    grow = lambda s: [((x + math.copysign(s, x)) if x else 0, y + (s if y > 0 else -s)) for x, y in half]
    for points, color in ((grow(.9), (.10, .27, .58)), (half, (.99, .99, .99))):
        l.fill(l.shape(points + [(-x, y) for x, y in points[::-1]]), color)
    l.fill(l.shape([(-4, 10), (4, 10), (0, 3.5)]), (.70, .82, .92))
    l.fill((np.abs(l.x) < .35) & (l.y < 3.5) & (l.y > -25), (.45, .60, .78))
    for y in (-1, -7, -13, -19):
        l.fill(l.disk(1.6, y, .75), (.45, .60, .78))
    l.fill(l.shape([(4, -2), (9, -2), (9, -7), (6.5, -8.4), (4, -7)]) & ~l.shape([(4.5, -2.6), (8.5, -2.6), (8.5, -6.7), (6.5, -7.8), (4.5, -6.7)]), (.45, .60, .78))
    l.shine(20, 9, 6)
    l.shine(-21, -19, 4.5)
    l.fill(l.y < -30.5, (.10, .27, .58))
    l.fill((l.y > -30.5) & (l.y < -29.3), (.88, .22, .20))
    l.name('BLANKITOL', 29, (.10, .27, .58))
    l.foot('FOR WHITE LAUNDRY  ·  1 L', WHITE)


def melunda(l):
    l.ground((.95, .66, .14), (.995, .88, .48))
    for column in range(-3, 4):
        for row in range(-3, 3):
            x, y = column * 9.3, row * 10.74 + (5.37 if column % 2 else 0) - 5
            if math.hypot(x, y + 7) < 23:
                filled = (column * 5 + row * 3) % 4
                l.fill(l.star(x, y, 3, 6.2, 6.2, 0), (.60, .32, .06))
                l.fill(l.star(x, y, 3, 5.1, 5.1, 0), ((.98, .74, .18), (.90, .52, .08), (.99, .82, .36), (.94, .60, .12))[filled])
                l.fill(l.oval(x - 1.6, y + 1.9, 1.6, .7, 35), (1, .93, .66))
    l.name('MELUNDA', 29, (.36, .18, .05))
    l.foot('LIQUID SOAP  ·  HONEY', (.36, .18, .05))


def lavinelle(l):
    l.ground((.84, .77, .93), (.97, .95, .99))
    for x, lean, size in ((-7, 9, 1.), (8, -8, .88)):
        a, b = l.turned(x, -29, lean)
        l.fill((np.abs(a) < .5) & (b > 0) & (b < 40 * size), (.36, .52, .30))
        for side in (-1, 1):
            turn = lean + 90 - side * 32
            l.fill(l.leaf(x - 4 * math.sin(math.radians(lean)), -25, 14 * size, 1.5, turn), (.42, .60, .34))
        for i in range(8):
            up = (17 + 3.3 * i) * size
            px, py = x - up * math.sin(math.radians(lean)), -29 + up * math.cos(math.radians(lean))
            reach = (3.4 - .25 * i) * size
            for side, color in ((-1, (.47, .31, .70)), (1, (.56, .40, .78)), (0, (.66, .52, .86))):
                l.fill(l.oval(px + side * reach * .75, py + (.9 if not side else 0), 1.9 * size, 2.3 * size, lean - side * 30), color)
    l.name('LAVINELLE', 29, (.34, .20, .55))
    l.foot('LIQUID SOAP  ·  LAVENDER', (.34, .20, .55))


def camomilda(l):
    l.ground((.33, .55, .30), (.56, .74, .44))
    for x, y, size in ((-2, -4, 1.), (19, -21, .45), (-21, -22, .38)):
        for color, grow in (((.74, .84, .72), 1.05), ((.99, .99, .97), .97)):
            for i in range(13):
                turn = 360 * i / 13 + 7
                px, py = (x + 11.5 * size * math.cos(math.radians(turn)), y + 11.5 * size * math.sin(math.radians(turn)))
                l.fill(l.oval(px, py, 7.6 * size * grow, 2.6 * size * grow, turn), color)
        l.fill(l.disk(x, y, 6.6 * size), (.87, .58, .06))
        l.fill(l.disk(x - .5 * size, y + .6 * size, 5.6 * size), (.98, .78, .16))
        for i in range(40):  # grains
            far, turn = 5 * size * math.sqrt((i + .5) / 40), i * 2.39996
            l.fill(l.disk(x - .4 * size + far * math.cos(turn), y + .5 * size + far * math.sin(turn), .42 * size), (.90, .62, .08))
    l.fill(l.y > 19.5, (.97, .97, .90))
    l.fill(l.y < -31, (.20, .38, .20))
    l.name('CAMOMILDA', 30.5, (.20, .42, .20))
    l.foot('LIQUID SOAP  ·  CHAMOMILE', WHITE)


def petaluna(l):
    l.ground((.95, .72, .78), (.995, .93, .94))
    for x, y, size, turn, color in ((-9, -14, 1.25, 20, 0), (8, -3, 1.45, 130, 1), (14, -20, 1., 75, 2), (-18, 5, .95, 160, 1), (0, 11, .8, 45, 2), (23, 9, .7, 10, 0), (-23, -23, .8, 100, 2), (-3, -25, .6, 150, 1)):
        a, b = l.turned(x, y, turn)
        a, b = a / size, b / size
        petal = (a / 9) ** 2 + (b / (6.4 * np.clip(.62 + a / 22, .2, 1.1))) ** 2 < 1
        dark, light = (((.72, .12, .30), (.88, .30, .46)), ((.80, .20, .38), (.94, .44, .57)), ((.86, .36, .50), (.97, .62, .71)))[color]
        l.fill(petal, dark)
        l.fill(((a - .4) / 8) ** 2 + ((b - .5) / (5.4 * np.clip(.62 + a / 22, .2, 1.1))) ** 2 < 1, light)
        l.fill(petal & (np.abs(b - .25 * np.sin(a / 2)) < .25) & (a < 5), dark, .6)
    l.name('PETALUNA', 29, (.62, .08, .26))
    l.foot('LIQUID SOAP  ·  ROSE PETALS', (.62, .08, .26))


LABELS = {'label.detergent': (blixoda, zitrella, plimso, foamundo, klarvo, grundex, blankitol), 'label.soap': (melunda, lavinelle, camomilda, petaluna)}


if __name__ == '__main__':
    with open(os.path.join(GAME, 'Catalog/_assets-helpers.json'), encoding='utf-8') as file:
        sets = json.load(file)['textureSets']
    wide, high = sets['label.detergent']['image']
    places = [(label.__name__, label, *entry['rect']) for key, labels in LABELS.items() for label, entry in zip(labels, sets[key]['textures'], strict=True)]
    image, free = np.full((high, wide, 3), .5), np.full((high, wide), np.inf)
    rows, columns = np.mgrid[:high, :wide]
    for name, draw, left, top, width, height in places:
        label = Label(width, height)
        draw(label)
        # Every pixel belongs to the nearest label and shows its nearest pixel.
        row, column = np.clip(rows, top, top + height - 1), np.clip(columns, left, left + width - 1)
        far = np.hypot(rows - row, columns - column)
        nearer = far < free
        image[nearer], free[nearer] = label.done()[row[nearer] - top, column[nearer] - left], far[nearer]
        print('INFO', name, 'at', left, top, 'mean', label.image.mean((0, 1)).round(2))
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    result = bpy.data.images.new('labels', wide, high, alpha=False)
    result.pixels.foreach_set(np.dstack([image[::-1], np.ones((high, wide))]).astype(np.float32).ravel())
    result.filepath_raw, result.file_format = OUT, 'PNG'
    result.save()
    print('INFO', OUT)
