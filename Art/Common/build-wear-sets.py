"""Makes the images of the wear sets, which the shader WearSurface lays over clean materials: seamless, into Resources/Game/Wear/<set>/.

Each set has a mask (red: when a pixel is lost, green: when something settles on it, blue: roughness of what is beneath), a color and a normal.
Red and green are evenly spread: at 0.3, 30 % of the pixels are reached. What comes first is dark. Nothing here is random.
Grain runs up; only in wood_floor it runs to the right, as in the pattern of floors.
The numbers that go with the images are in the catalogs (`wearSets`), also how many pixels they have; those of corruption are in
Services/LevelReal/Conversion/WearSets.cs.

Usage, from the root of the editor repository, for all sets or some:
  blender --background --factory-startup --python-exit-code 1 --python Art/Common/build-wear-sets.py -- wood_paint meat
"""
import glob, json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from seamless import *

GAME = os.path.join(HERE, '../../LostInLimbo.LevelEditor.Game/Resources/Game')
OUT = os.path.join(GAME, 'Wear')
CORRUPTION = {'meat': 1024, 'veins': 1024}  # in no catalog


def sizes():
    """Pixels along each side of the images of each set, as the catalogs say. All of them share the images."""
    found = dict(CORRUPTION)
    for file in sorted(glob.glob(os.path.join(GAME, '*/Catalog/_assets*.json'))):
        with open(file, encoding='utf-8-sig') as text:
            sets = json.load(text).get('wearSets', {})
        for name, entry in sets.items():
            if found.setdefault(name, entry['textureSize']) != entry['textureSize']:
                sys.exit(f'{file}: "textureSize" of {name} is {entry["textureSize"]}, but {found[name]} elsewhere.')
    for name, size in found.items():
        if size < 1 or N % size: sys.exit(f'"textureSize" of {name} is {size}, but {N} has to be a multiple of it.')
    return found


SIZES = sizes()


def first(values):
    """The order in which pixels are reached: the highest first. Evenly spread from 0 to 1."""
    order = np.empty(values.size)
    order[np.argsort(-values, axis=None, kind='stable')] = (np.arange(values.size) + .5) / values.size
    return order.reshape(values.shape)


def color(low, high, t):
    """A color between two sRGB ones (0 to 255)."""
    t = np.clip(t, 0, 1)[..., None]
    return (np.array(low) * (1 - t) + np.array(high) * t) / 255


def over(below, above, share):
    """Lays a color over another."""
    share = np.clip(share, 0, 1)[..., None]
    return below * (1 - share) + np.asarray(above) / 255 * share


def branches(rng, count, length, width, bend, fork, depth=3):
    """Lines that fork, wander and get thinner. Lengths in meters. They are strongest where they start, so that they grow from there."""
    def grow(at, angle, length, width, start, level):
        steps = max(8, int(length * N * 1.2))
        turns = angle + np.cumsum(rng.standard_normal(steps)) * bend + .5 * np.sin(np.linspace(0, rng.uniform(3, 9), steps) + rng.uniform(0, 6)) * bend * 12
        us, vs = at[0] + np.cumsum(np.cos(turns)) / N / 1.2, at[1] + np.cumsum(np.sin(turns)) / N / 1.2
        t = np.linspace(0, 1, steps)
        # The first quarter of a line comes at once and starts with a tip: else lines would begin as round dots.
        age = start + (1 - start) * np.clip((t - .25) / .75, 0, 1)
        tip = np.clip(t * 6, .1, 1) if level == 0 else 1
        yield us, vs, width * (1 - .75 * t) * tip, 1 - .85 * age
        if level < depth:
            for _ in range(rng.poisson(fork)):
                i = int(rng.uniform(.1, .85) * steps)
                yield from grow((us[i], vs[i]), turns[i] + rng.choice([-1, 1]) * rng.uniform(.35, 1.1), length * rng.uniform(.3, .65), width * (1 - .75 * t[i]) * .7, age[i], level + 1)
    for _ in range(count):
        yield from grow(rng.random(2), rng.uniform(0, 2 * np.pi), length * rng.uniform(.5, 1), width, 0, 0)


def cells(rng, across, bend=0.):
    """An irregular net of cells, seamless: distance to the closest border in mm, and a number from 0 to 1 for each cell. bend: how much borders wander, in mm."""
    points, numbers = rng.random((across, across, 2)) * .9 + .05, rng.random((across, across))
    x, y = [(at + bend / 1000 * noise(rng, 9, 9)) * across for at in (u, v)]
    ix, iy = np.floor(x).astype(int), np.floor(y).astype(int)
    near, far, number = np.full((N, N), 9.), np.full((N, N), 9.), np.zeros((N, N))
    for dy in range(-2, 3):
        for dx in range(-2, 3):
            cx, cy = (ix + dx) % across, (iy + dy) % across
            d = np.hypot(ix + dx + points[cy, cx, 0] - x, iy + dy + points[cy, cx, 1] - y)
            closer = d < near
            far = np.where(closer, near, np.minimum(far, d))
            number, near = np.where(closer, numbers[cy, cx], number), np.where(closer, d, near)
    return (far - near) / 2 / across * 1000, number


def runs(values, length):
    """Smears values downward, as water carries them; length in mm."""
    fall = np.exp(-(np.arange(N)[::-1] + .5) / (length * MM))  # row 0 is the lowest, so what is above comes from later rows
    kernel = np.roll(fall, 1)[:, None] / fall.sum()
    return np.fft.ifft(np.fft.fft(values, axis=0) * np.fft.fft(kernel, axis=0), axis=0).real


def rings(values, *levels):
    """Edges that drying water leaves: lines where values pass a level, darker toward the inside."""
    return sum(np.exp(-((values - level) / .05) ** 2) + .45 * step(values, level + .1, .3) for level in levels)


def save(name, lost, settled, height, picture, roughness):
    """The helpers always reckon with N pixels along each side; a set can have fewer."""
    size = SIZES[name]
    folder = os.path.join(OUT, name)
    normal, slopes = relief(height)
    if size != N:  # before first(), so that the mask stays evenly spread
        lost, settled, picture, roughness = [shrink(np.broadcast_to(values, lost.shape) if np.ndim(values) < 3 else values, size) for values in (lost, settled, picture, roughness)]
        normal = shrink_normal(normal, size)
    store(os.path.join(folder, f'{name}_mask.png'), np.dstack([first(lost), first(settled), np.broadcast_to(np.clip(roughness, 0, 1), lost.shape)]), size)
    store(os.path.join(folder, f'{name}_color.png'), picture, size)
    store(os.path.join(folder, f'{name}_normal.png'), normal, size)
    linear = np.where(picture <= .04045, picture / 12.92, ((picture + .055) / 1.055) ** 2.4).reshape(-1, 3).mean(0)
    print('INFO', name, 'color of the loss', '#' + ''.join(f'{int(round(c * 255)):02X}' for c in np.where(linear <= .0031308, linear * 12.92, 1.055 * linear ** (1 / 2.4) - .055)))
    print('INFO', name, 'steepest slope', round(float(np.degrees(np.arctan(slopes.max()))), 1))


def wood_paint():
    """Paint or varnish on wood: cracks along the grain, then chips beside them, down to grey wood."""
    rng = np.random.default_rng(101)
    lines = np.maximum(strokes(cracks(rng, 260, .012, .2, .22)), .7 * strokes(cracks(rng, 300, .008, .06, .3)))
    near = np.clip(blur(lines, 3) * 3, 0, 1)
    loose = .8 * noise(rng, 6, 20) + .55 * noise(rng, 18, 70) + .3 * noise(rng, 1.1, 2.8) + .12 * noise(rng, .6, .8) + 1.5 * near
    fibers = even(.8 * noise(rng, .5, 22) + .6 * noise(rng, 2.5, 60))
    holes = strokes(pores(rng, 5000, .003, .02))
    grime = .8 * noise(rng, 35, 90) + .5 * noise(rng, 7, 30) + .25 * noise(rng, 1.5, 6) + 1.2 * near
    bare = over(color((112, 100, 84), (164, 152, 134), .5 + .2 * fibers + .07 * noise(rng, 30, 120)), (52, 44, 36), .7 * holes)
    save('wood_paint', loose + 6 * lines, grime, .045 * fibers - .12 * holes, bare, .82 + .04 * fibers)


def plaster():
    """Paint or wallpaper on a wall, for 2 m: long hairline cracks, patches that came off beside them, stains that ran down."""
    rng = np.random.default_rng(103)
    lines = strokes(branches(rng, 15, .4, 1.1, .11, 1.8))
    near = np.clip(blur(lines, 5) * 5, 0, 1)
    loose = .85 * noise(rng, 34, 34) + .4 * noise(rng, 9, 9) + .28 * noise(rng, 2.6, 2.6) + .16 * noise(rng, .9, .9) + 1.3 * near
    rough, lumps = noise(rng, .8, .8), noise(rng, 4, 4)
    stains = noise(rng, 60, 60) + .45 * noise(rng, 5, 70) + .35 * noise(rng, 14, 14) + .15 * noise(rng, 2, 2) + .8 * near
    sand = strokes(pores(rng, 5000, .0004, .0012))
    bare = over(color((142, 130, 112), (186, 175, 156), .5 + .13 * rough + .16 * lumps + .12 * noise(rng, 40, 40)), (92, 82, 70), .7 * sand)
    save('plaster', loose + 6 * lines, stains, .16 * rough + .5 * lumps - .2 * sand, bare, .93 + .02 * rough)


def flow(values, angle, length):
    """Smears values along a field of directions, so that they become fibers. Length in mm."""
    steps, total = int(length * MM / 2), np.zeros((N, N))
    rows, columns = np.mgrid[0:N, 0:N].astype(float)
    for way in (-1, 1):
        y, x = rows.copy(), columns.copy()
        for _ in range(steps):
            iy, ix = np.rint(y).astype(int) % N, np.rint(x).astype(int) % N
            total += values[iy, ix]
            y += way * np.sin(angle[iy, ix])
            x += way * np.cos(angle[iy, ix])
    return even(total)


def meat():
    """Holes with flesh: fibers with fat between them, small vessels, wet."""
    rng = np.random.default_rng(107)
    loose = noise(rng, 38, 38) + .45 * noise(rng, 11, 11) + .2 * noise(rng, 3, 3) + .08 * noise(rng, 1, 1)
    angle = .9 + .8 * noise(rng, 75, 75) + .15 * noise(rng, 15, 15)
    fine, strands = flow(noise(rng, .7, .7), angle, 26), flow(noise(rng, 2.6, 2.6), angle, 60)
    lumps = noise(rng, 9, 9)
    fat = step(flow(noise(rng, 2, 2), angle, 44) + .7 * noise(rng, 20, 20), 1.75, .9)
    vessels = strokes(branches(rng, 22, .2, 1.6, .16, 1.5, 2))
    flesh = color((72, 6, 9), (172, 36, 34), .46 + .13 * strands + .07 * fine + .1 * lumps + .08 * noise(rng, 45, 45))
    flesh = over(over(flesh, (206, 150, 128), .38 * fat), (52, 4, 16), .7 * np.clip(vessels * 1.4, 0, 1))
    save('meat', loose, blur(loose, 7) + .1 * noise(rng, 5, 5), .3 * strands + .1 * fine + 1.3 * lumps + .3 * fat + .6 * vessels, flesh, np.clip(.36 + .05 * noise(rng, 14, 14) + .1 * fat, .2, .6))


def veins():
    """Dark vessels that fork and spread under the surface."""
    rng = np.random.default_rng(109)
    lines = np.maximum(strokes(branches(rng, 12, .55, 5, .06, 2.8)), .8 * strokes(branches(rng, 20, .3, 2.2, .1, 2.2)))
    # Around the lines everything follows their distance: noise there would come up as round spots.
    halo = blur(lines, 9) + .3 * blur(lines, 40)
    height = 1.6 * blur(lines, 1.2)
    tone = .4 + .3 * noise(rng, 5, 5) * .5
    save('veins', lines + .25 * blur(lines, 3) + .4 * halo, halo, height, color((22, 12, 26), (62, 30, 58), tone), .3 + .05 * noise(rng, 6, 6))


def ceramic(name='ceramic', seed=113, flat=False):
    """Glaze: a net of hairline cracks that gets denser, then chips down to the clay; limescale and dirt that ran down, or lies there."""
    rng = np.random.default_rng(seed)
    wide, _ = cells(rng, 9, 5)
    fine, _ = cells(rng, 26, 3)
    place = noise(rng, 70, 70)
    net = np.maximum(np.exp(-(wide / .8) ** 2) * step(place, -.3, 1.6), .75 * np.exp(-(fine / .6) ** 2) * step(place + .3 * noise(rng, 20, 20), .7, 1.2))
    chips = .9 * noise(rng, 15, 15) + .5 * noise(rng, 5, 5) + .16 * noise(rng, 1.4, 1.4) + .8 * np.exp(-wide / 9)
    grain = noise(rng, .8, .8)
    clay = over(color((158, 138, 114), (198, 180, 154), .5 + .14 * grain + .16 * noise(rng, 6, 6)), (58, 46, 36), .85 * np.clip(net * 1.3, 0, 1))
    if flat: dirt = .9 * noise(rng, 50, 50) + .4 * noise(rng, 11, 11) + .25 * noise(rng, 2, 2) + 1.4 * blur(net, 2)
    else: dirt = .8 * even(runs(np.maximum(noise(rng, 5, 5), 0) ** 2, 90)) + .6 * noise(rng, 45, 60) + .2 * noise(rng, 2, 2) + 1.4 * blur(net, 2)
    save(name, chips + 5 * net, dirt, .1 * grain + .35 * noise(rng, 7, 7), clay, .85 + .03 * grain)


def ceramic_flat():
    """The same for floors: nothing runs down there."""
    ceramic('ceramic_flat', 211, True)


def metal_paint():
    """Paint or enamel on iron: blisters that burst, rust beneath, brown water that runs down from them."""
    rng = np.random.default_rng(127)
    loose = .8 * noise(rng, 22, 26) + .6 * noise(rng, 6, 7) + .35 * noise(rng, 2, 2) + .15 * noise(rng, .8, .8) + .7 * np.maximum(noise(rng, 3, 3) - 1.2, 0)
    fine, lumps = noise(rng, .8, .8), noise(rng, 3, 3)
    heat = .42 + .13 * lumps + .1 * fine + .13 * noise(rng, 16, 16)
    rust = over(color((56, 28, 17), (156, 82, 38), heat), (44, 36, 34), .6 * step(noise(rng, 7, 7), 1., .8))
    start = step(loose, 1.1, .6)
    stains = 1.5 * even(runs(start, 70)) + .8 * blur(start, 4) + .35 * noise(rng, 12, 40) + .12 * noise(rng, 2, 2)
    save('metal_paint', loose, stains, .16 * fine + .4 * lumps, rust, .88 + .03 * fine)


def metal():
    """Bare metal: dull stains, then pits of rust that spread."""
    rng = np.random.default_rng(131)
    place = noise(rng, 45, 45)
    pits = .75 * noise(rng, 2.6, 2.6) + .5 * noise(rng, 7, 7) + .3 * noise(rng, 1.1, 1.1) + .75 * place
    fine = noise(rng, .8, .8)
    rust = color((52, 28, 18), (138, 74, 36), .42 + .15 * fine + .16 * noise(rng, 4, 4))
    dull = .7 * noise(rng, 26, 26) + .45 * noise(rng, 7, 7) + .25 * noise(rng, 1.8, 1.8) + .7 * place + .6 * blur(step(pits, 1.4, .4), 3)
    save('metal', pits, dull, .12 * fine + .22 * noise(rng, 3, 3), rust, .85 + .04 * fine)


def dots(rng, count, smallest, largest, crowd):
    """Round spots, widths in mm. They crowd where the values of crowd (0 to 1) are high."""
    left = count
    while left:
        at = rng.random(2)
        if rng.random() > crowd[int(at[1] * N), int(at[0] * N)]: continue
        left -= 1
        yield at[:1], at[1:], np.array([smallest + (largest - smallest) * rng.random() ** 3]), rng.uniform(.45, 1)


def chrome():
    """Chrome on brass or steel, for 0.5 m, so all sizes here are twice the real ones: rims of dried drops and limescale, then crowds of small pits,
    then flakes that come off beside them, down to dull metal. Chrome itself never rusts, so there is only a little rust around the pits."""
    rng = np.random.default_rng(229)
    place = noise(rng, 48, 48)
    crowd = step(place + .5 * noise(rng, 16, 16), .5, 1.8)
    pits = np.maximum(strokes(dots(rng, 2600, 1.2, 6, crowd)), .8 * strokes(dots(rng, 500, 1, 3, np.ones((N, N)))))
    flakes = .85 * noise(rng, 13, 13) + .45 * noise(rng, 5, 5) + .16 * noise(rng, 2, 2) + .55 * place
    loose = flakes + 9 * pits
    fine, lumps = noise(rng, .8, .8), noise(rng, 5, 5)
    metal = color((100, 94, 78), (152, 143, 118), .5 + .12 * fine + .17 * lumps + .12 * noise(rng, 24, 24))
    metal = over(metal, (88, 108, 92), .5 * step(noise(rng, 9, 9) + .3 * noise(rng, 2, 2), 1.5, .8))  # brass gets green spots
    around = np.clip(blur(pits, 2.5) * 2.2, 0, 1)
    metal = over(over(metal, (98, 56, 32), .8 * around), (40, 29, 23), .9 * step(pits, .35, .5))
    drops = np.maximum(strokes(circles(rng, 420, 3, 16, 1)), .8 * strokes(circles(rng, 900, 1.2, 4, 1)))
    # Within a drop, a thin haze is left; it ends at the rim.
    scale = .6 * noise(rng, 48, 48) + .3 * noise(rng, 9, 9) + .25 * noise(rng, 1.6, 1.6) + 5 * drops + 1.5 * blur(drops, 3) + .4 * place
    save('chrome', loose, scale, .05 * fine + .12 * lumps - .3 * pits, metal, .74 + .05 * fine + .12 * around)


def plastic():
    """Plastic: scratches with dirt in them, dull rubbed patches, greasy grime, dots of mould."""
    rng = np.random.default_rng(137)
    lines = np.maximum(strokes(scratches(rng, 420, .16)), .6 * strokes(scratches(rng, 700, .05)))
    rubbed = .8 * noise(rng, 14, 14) + .5 * noise(rng, 4, 4) + .4 * noise(rng, 1.2, 1.2) + .6 * blur(lines, 4) * 4
    fine = noise(rng, .8, .8)
    beneath = over(color((168, 154, 124), (204, 192, 164), .5 + .15 * fine + .15 * noise(rng, 8, 8)), (66, 56, 44), .8 * np.clip(lines * 1.4, 0, 1))
    mould = np.maximum(noise(rng, 1.6, 1.6) - 1., 0) * step(noise(rng, 30, 30), .5, 1.2)
    grime = .8 * noise(rng, 42, 42) + .4 * noise(rng, 10, 14) + .25 * noise(rng, 2.5, 2.5) + .9 * mould + .5 * lines
    save('plastic', rubbed + 5 * lines, grime, .06 * fine - .1 * lines, beneath, .75 + .04 * fine)


def scuffs(rng, count, reach, longest, crowd):
    """Bundles of short scratches side by side, where a thing rubbed against another one. reach = how far they spread, in meters. They crowd as in dots."""
    for at_u, at_v, _, strength in dots(rng, count, 1, 2, crowd):
        angle, wide = rng.uniform(0, np.pi), reach * rng.uniform(.4, 1)
        for _ in range(int(rng.uniform(5, 22))):
            length, turn = longest * rng.uniform(.2, 1), angle + rng.normal(0, .06)
            t = np.linspace(-.5, .5, max(6, int(length * N * 1.5)))
            along, across = rng.normal(0, .5) * wide, rng.normal(0, .5) * wide
            yield (at_u[0] + np.cos(angle) * along - np.sin(angle) * across + np.cos(turn) * length * t, at_v[0] + np.sin(angle) * along + np.cos(angle) * across + np.sin(turn) * length * t,
                   np.full(t.size, rng.uniform(.4, .9)), strength * rng.uniform(.2, 1) * np.cos(np.pi * t * .98) ** .5)


def plastic_colored():
    """Small things of plastic that is colored all the way through, for 0.5 m, so all sizes here are twice the real ones: pale scratches, scuffs and
    whitened creases, dust, and drips that ran down and dried. What is beneath is light and gray; the shader mixes the color of the thing into it. Only the
    deepest scratches hold dirt."""
    rng = np.random.default_rng(241)
    place = noise(rng, 34, 34)
    crowd = step(place + .6 * noise(rng, 12, 12), .3, 2.2)
    rubbed = strokes(scuffs(rng, 420, .03, .04, crowd))
    lines = np.maximum(strokes(scratches(rng, 420, .2)), .8 * strokes(scratches(rng, 900, .07)))
    deep = strokes(scratches(rng, 60, .12))
    creases = strokes(branches(rng, 22, .07, 1.8, .05, .8, 1))
    near = np.clip(blur(np.maximum(rubbed, creases), 2.5) * 2.5, 0, 1)
    fine = noise(rng, .8, .8)
    # Lines first, then the plastic between them, close to where there are many.
    loose = 4.5 * rubbed + 4 * lines + 6 * deep + 5 * creases + .9 * near + .3 * place + .25 * noise(rng, 3, 3) + .35 * noise(rng, .7, .7)
    beneath = color((190, 190, 186), (240, 240, 236), .45 + .1 * fine + .45 * np.clip(rubbed + lines + creases, 0, 1))
    beneath = over(beneath, (70, 62, 50), .85 * np.clip(deep * 1.3, 0, 1))
    # Drips begin as drops, get thinner on their way down, and dry with a rim.
    sources = strokes(dots(rng, 150, 2, 7, step(place, -1, 1.5)))
    trails = runs(sources, 110)
    wet = blur(np.clip(sources + 2.2 * trails / trails.max(), 0, 1), .7)
    drips = step(wet, .25, .3) * (.6 + .5 * wet) + .5 * np.exp(-((wet - .3) / .1) ** 2)
    dust = .8 * noise(rng, 45, 45) + .35 * noise(rng, 12, 12) + .12 * noise(rng, 1.6, 1.6)
    save('plastic_colored', loose, dust + 2.6 * drips, .05 * fine - .05 * np.maximum(rubbed, lines) - .12 * deep, beneath, .7 + .04 * fine)


def weave(threads):
    """A plain weave with this many threads on 1 m: its height from 0 to 1, and how much each pixel belongs to upright threads."""
    a, b = np.sin(np.pi * u * threads) ** 2, np.sin(np.pi * v * threads) ** 2
    odd = (np.floor(u * threads) + np.floor(v * threads)) % 2
    return np.where(odd > 0, a * (.45 + .55 * b), b * (.45 + .55 * a)), odd


def cloth():
    """Cloth and carpet: rubbed thin until the coarse threads show, stains with dark rims."""
    rng = np.random.default_rng(139)
    height, upright = weave(256)
    fine, wander = noise(rng, .8, .8), noise(rng, 40, 40)
    thin = .85 * noise(rng, 36, 36) + .5 * noise(rng, 10, 10) + .3 * noise(rng, 2.5, 2.5) + .45 * (height - .5) + .2 * fine
    threads = color((64, 54, 42), (158, 144, 120), .12 + .75 * height + .07 * upright + .06 * fine + .06 * wander)
    wet = noise(rng, 48, 48) + .25 * noise(rng, 12, 12) + .06 * noise(rng, 3, 3)
    save('cloth', thin, .75 * wet + .9 * rings(wet, .5, 1.25) + .12 * fine, .5 * height, threads, .97)


def paper():
    """Soft paper, for 0.5 m, so all sizes here are twice the real ones: torn patches with frayed edges, beneath which the next layer shows, yellowed and
    creased; rims that damp left, and rusty specks in crowds."""
    rng = np.random.default_rng(233)
    frayed = flow(noise(rng, .9, .9), 2.5 * noise(rng, 7, 7), 7)
    tears = strokes(branches(rng, 16, .16, 1.4, .09, .8, 1))
    near = np.clip(blur(tears, 5) * 5, 0, 1)
    loose = .7 * noise(rng, 22, 30) + .45 * noise(rng, 6, 9) + .25 * noise(rng, 2.4, 3) + .22 * frayed + 1.1 * near
    creases = blur(np.abs(noise(rng, 11, 11)), .6)
    beneath = color((176, 158, 122), (226, 212, 180), .55 + .1 * frayed + .16 * noise(rng, 16, 16) - .25 * np.exp(-creases / .12))
    wet = noise(rng, 34, 34) + .3 * noise(rng, 10, 10) + .07 * noise(rng, 2.5, 2.5)
    rims = sum(np.exp(-((wet - level) / .11) ** 2) for level in (.5, 1.25))
    specks = strokes(dots(rng, 1100, 1.4, 6, step(noise(rng, 26, 26), .5, 1.6)))
    save('paper', loose + 6 * tears, .6 * wet + 2.4 * rims + 3.2 * specks + .12 * frayed, .1 * frayed + .5 * np.minimum(creases, .8), beneath, .96)


def cardboard():
    """Cardboard, for 0.5 m, so all sizes here are twice the real ones: its smooth top layer peels off in strips along the fibers, which run to the right,
    down to rough, fuzzy pulp, a bit paler; it softens in dark patches of damp, with mould."""
    rng = np.random.default_rng(239)
    fuzz = flow(noise(rng, .7, .7), .45 * noise(rng, 7, 7), 7)
    strips = noise(rng, 34, 9)
    loose = .9 * strips + .5 * noise(rng, 14, 4) + .25 * noise(rng, 3, 1.4) + .22 * fuzz
    flecks = step(noise(rng, 2, .9), 1.7, .6)
    beneath = over(color((116, 92, 62), (172, 144, 106), .5 + .15 * fuzz + .15 * noise(rng, 18, 9)), (84, 64, 42), .3 * flecks)
    damp = noise(rng, 40, 40) + .35 * noise(rng, 11, 11) + .12 * noise(rng, 2.5, 2.5)
    mould = strokes(dots(rng, 1500, 1, 4.5, step(damp, .4, 1.4)))
    save('cardboard', loose, damp + .35 * rings(damp, .8) + 1.6 * mould, .22 * fuzz + .25 * noise(rng, 5, 2.5), beneath, .98)


def soap():
    """Soap, for 0.25 m, so all sizes here are four times the real ones. It doesn't crack: water washes round, shallow hollows into it, whose swollen
    surface dries dull, and lays open bubbles in it. Suds and dirt dry on it as a film. The shader mixes the color of the bar into what is beneath.
    Nothing here may be a line, or it would look like a crack."""
    rng = np.random.default_rng(251)
    place = noise(rng, 34, 34)
    dimples = strokes(dots(rng, 420, 9, 34, step(place, -.6, 2.6)))
    hollows = even(1.5 * dimples + .28 * noise(rng, 11, 11) + .2 * place)
    bubbles = strokes(dots(rng, 800, 3, 13, step(hollows, -.4, 2.6)))
    fine, waves = noise(rng, 1.6, 1.6), noise(rng, 7, 7)
    drops = strokes(circles(rng, 60, 7, 24, 1))
    film = .8 * noise(rng, 24, 24) + .45 * noise(rng, 9, 9) + .16 * noise(rng, 2.5, 2.5) + .5 * blur(drops, 1.5)
    # The shader shows neither film nor age on what is beneath, so the image has both: else old soap would be cleanest where it is worn most.
    beneath = color((84, 72, 52), (196, 185, 156), .62 + .12 * waves + .05 * fine - .22 * np.clip(film, -1, 2))
    beneath = over(beneath, (16, 12, 8), step(bubbles, .4, .6))
    save('soap', hollows + 1.6 * bubbles, film + .5 * np.clip(hollows, 0, None), .03 * fine + .3 * waves - 3.4 * dimples - 2.8 * bubbles, beneath, .78 + .03 * fine)


def lino():
    """Linoleum: cracks that tear open, pieces gone down to the dark felt, black scuffs."""
    rng = np.random.default_rng(149)
    tears = strokes(branches(rng, 9, .4, 1.3, .035, 1.2, 2))
    near = np.clip(blur(tears, 6) * 6, 0, 1)
    loose = .9 * noise(rng, 32, 32) + .4 * noise(rng, 9, 9) + .13 * noise(rng, 2.2, 2.2) + 1.5 * near
    hair = flow(noise(rng, .6, .6), 2 * noise(rng, 9, 9), 9)
    felt = over(color((58, 46, 36), (112, 92, 68), .45 + .14 * hair + .12 * noise(rng, 14, 14)), (150, 134, 106), .5 * step(noise(rng, 13, 13) + .25 * hair, 1.35, .5))
    scuffs = strokes(scratches(rng, 160, .12))
    grime = .8 * noise(rng, 55, 55) + .4 * noise(rng, 12, 12) + .25 * noise(rng, 2, 2) + 1.6 * scuffs + .5 * near
    save('lino', loose + 6 * tears, grime, .16 * hair + .25 * noise(rng, 6, 6), felt, .95)


def wood_floor():
    """Varnished floorboards: trodden off in wide patches down to grey wood, scratches, black water stains. The grain runs to the right, as in the pattern of floors."""
    rng = np.random.default_rng(151)
    lines = strokes(scratches(rng, 330, .14))
    fibers = even(.8 * noise(rng, .5, 24) + .6 * noise(rng, 2.5, 60))
    splits = strokes(cracks(rng, 150, .02, .16, .12))
    trodden = .9 * noise(rng, 55, 80) + .5 * noise(rng, 9, 34) + .4 * noise(rng, 1.2, 14) + .15 * noise(rng, .7, .9)
    bare = over(color((104, 92, 78), (160, 146, 126), .5 + .2 * fibers + .1 * noise(rng, 30, 80)), (44, 36, 30), .85 * np.clip(splits * 1.3, 0, 1))
    wet = noise(rng, 50, 60) + .3 * noise(rng, 8, 22) + .1 * noise(rng, 1, 7)
    turn = lambda values: np.swapaxes(values, 0, 1)
    save('wood_floor', turn(trodden + 1.1 * lines + 2.5 * splits), turn(wet + .5 * rings(wet, .9)), turn(.05 * fibers - .3 * splits), turn(bare), turn(.86 + .04 * fibers))


def brick():
    """Bricks, for 2 m: faces that burst off, sandy and crumbling beneath, damp that rises in dark patches."""
    rng = np.random.default_rng(157)
    edge, number = cells(rng, 15, 8)
    loose = .8 * noise(rng, 26, 26) + 1.1 * (number - .5) + .4 * noise(rng, 5, 5) + .28 * noise(rng, 1.6, 1.6) + .12 * noise(rng, .8, .8)
    fine, lumps = noise(rng, .8, .8), noise(rng, 5, 5)
    holes = step(noise(rng, 1.8, 1.8), 1.5, .5)
    crumbs = over(color((112, 62, 44), (172, 112, 82), .5 + .13 * fine + .17 * lumps + .12 * noise(rng, 30, 30)), (62, 38, 30), .7 * holes)
    damp = noise(rng, 65, 65) + .4 * noise(rng, 14, 18) + .3 * noise(rng, 3, 3) + .15 * fine
    save('brick', loose, damp, .3 * fine + .9 * lumps - .7 * holes, crumbs, .95)


def concrete(name='concrete', seed=163, flat=False):
    """Concrete and stone, for 2 m: long cracks, then pieces that broke off down to the pebbles, brown from the iron inside; damp that ran down, or stains."""
    rng = np.random.default_rng(seed)
    lines = strokes(branches(rng, 9, .6, 1.2, .07, 1.6))
    near = np.clip(blur(lines, 8) * 8, 0, 1)
    loose = .9 * noise(rng, 34, 34) + .5 * noise(rng, 9, 9) + .3 * noise(rng, 2.6, 2.6) + .15 * noise(rng, .9, .9) + 1.2 * near
    edge, number = cells(rng, 75, 1)
    pebble, fine = np.clip(edge / 3.2, 0, 1) ** .6 * (number > .35), noise(rng, .8, .8)
    stones = color((92, 86, 78), (170, 162, 148), number * 1.3 - .3 + .08 * fine)
    mortar = color((112, 106, 96), (150, 143, 130), .5 + .2 * fine)
    broken = np.where((pebble > .3)[..., None], stones, mortar)
    broken = over(broken, (118, 66, 34), .75 * step((noise(rng, 14, 14) if flat else noise(rng, 11, 30)) + .3 * noise(rng, 3, 3), 1.1, .9))
    if flat: damp = .9 * noise(rng, 60, 60) + .4 * noise(rng, 15, 15) + .25 * noise(rng, 3, 3) + .6 * near
    else: damp = .9 * even(runs(np.maximum(noise(rng, 9, 9), 0) ** 2, 140)) + .6 * noise(rng, 55, 55) + .25 * noise(rng, 4, 4) + .6 * near
    save(name, loose + 6 * lines, damp, 1.5 * pebble + .2 * fine, broken, .94)


def concrete_flat():
    """The same for floors, ceilings and steps: nothing runs down there."""
    concrete('concrete_flat', 223, True)


def mirror():
    """Mirror: the silver goes in black spots that grow together, dust and dried drops."""
    rng = np.random.default_rng(167)
    place = noise(rng, 55, 55)
    spots = np.maximum(noise(rng, 5, 5), .7 * noise(rng, 2, 2)) + .3 * noise(rng, .9, .9) + 1.1 * place + .5 * noise(rng, 14, 14)
    dark = color((14, 12, 12), (74, 58, 42), .25 + .2 * noise(rng, 3, 3) + .15 * noise(rng, .9, .9))
    drops = np.maximum(noise(rng, 1.8, 1.8) - 1.3, 0)
    dust = .7 * noise(rng, 50, 50) + .5 * even(runs(drops, 30)) + .3 * noise(rng, 1, 1) + .4 * noise(rng, 9, 9)
    save('mirror', spots, dust, .01 * noise(rng, 3, 3), dark, .35 + .06 * noise(rng, 2, 2))


def circles(rng, count, smallest, largest, strength):
    """Rims of round drops; radii in mm."""
    for _ in range(count):
        radius = smallest + (largest - smallest) * rng.random() ** 2.5
        t = np.linspace(0, 2 * np.pi, max(12, int(radius * 9)))
        around = radius / 1000 * (1 + .07 * np.sin(2 * t + rng.uniform(0, 6)) + .04 * np.sin(3 * t + rng.uniform(0, 6)))
        yield rng.random() + around * np.cos(t), rng.random() + around * np.sin(t), np.full(t.size, rng.uniform(.6, 1.3)), strength * rng.uniform(.35, 1) * (.75 + .25 * np.sin(t + 4.5))


def fingers(rng, hands):
    """Marks of finger tips, in groups as a hand leaves them: how much grease is there, with the lines of the skin."""
    layer = np.zeros((N, N))
    for _ in range(hands):
        at, tilt = rng.random(2), rng.uniform(-.5, .5)
        for finger in range(rng.integers(2, 5)):
            across, along = (finger - 1.5) * rng.uniform(19, 23), -4 * (finger - 1.4) ** 2 + rng.normal(0, 3)
            x, y = [wrap(place - start) * 1000 for place, start in zip((u, v), at)]
            x, y = x * np.cos(tilt) + y * np.sin(tilt) - across, y * np.cos(tilt) - x * np.sin(tilt) - along
            tip = np.hypot(x / rng.uniform(6.5, 8), y / rng.uniform(9, 12))
            skin = .5 + .5 * np.sin(2 * np.pi * np.hypot(x, (y + 3) * .75) / 1.7)
            layer = np.maximum(layer, step(tip, 1, -.35) * (.55 + .45 * skin) * rng.uniform(.5, 1))
    return layer


def glass():
    """Window glass: a haze of dust, wiped smears, marks of fingers, rims of dried drops, streaks that ran down; few fine scratches."""
    rng = np.random.default_rng(179)
    wiped = flow(noise(rng, 1.3, 1.3), .35 + .9 * noise(rng, 110, 110), 70) * step(noise(rng, 70, 70), .3, 1.6)
    drops = strokes(circles(rng, 650, 1.2, 7, 1))
    # Some wide streaks and more thin ones, each from a few places only: evenly spread they would look like cloth.
    start = lambda size, least: np.maximum(noise(rng, size, size) - least, 0) * step(noise(rng, 45, 45), .6, 1)
    streaks = even(runs(start(4, 1.2), 170)) + .6 * even(runs(start(1.6, 1.5), 110))
    dust = noise(rng, 70, 90) + .35 * noise(rng, 18, 22) + .22 * noise(rng, .8, .8) + .2 * noise(rng, 4, 4)
    dirt = .75 * dust + .3 * wiped + 1.9 * drops + .5 * streaks + 1.5 * fingers(rng, 5)
    lines = strokes(scratches(rng, 200, .13))
    # Beside the lines their distance decides, or spots would come up there.
    save('glass', lines + .05 * blur(lines, 1.5) + .002 * blur(lines, 30), dirt, -.03 * lines, color((196, 200, 200), (222, 226, 226), .5 + .2 * noise(rng, 3, 3)), .75)


def roof():
    """Roofs, for 2 m: cushions of moss that stand out, dark lichen around them."""
    rng = np.random.default_rng(173)
    edge, number = cells(rng, 42, 4)
    cushion = np.clip(edge / 9, 0, 1) ** .5
    place = noise(rng, 42, 42) + .5 * noise(rng, 13, 13)
    moss = .9 * place + .5 * (number - .5) + .55 * cushion + .25 * noise(rng, 2, 2)
    fine = noise(rng, .7, .7)
    green = color((40, 41, 22), (114, 113, 64), .12 + .45 * cushion + .12 * fine + .16 * (number - .5) + .09 * noise(rng, 30, 30))
    lichen = .7 * blur(place, 6) + .7 * noise(rng, 8, 8) + .4 * noise(rng, 2.5, 2.5) + .2 * fine
    save('roof', moss, lichen, 2.6 * cushion + .3 * fine, green, .97)


ALL = {make.__name__: make for make in (wood_paint, wood_floor, plaster, brick, concrete, concrete_flat, ceramic, ceramic_flat, metal_paint, metal, chrome, plastic, plastic_colored, soap, lino, cloth, paper, cardboard, mirror, glass, roof, meat, veins)}
wanted = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
for name in wanted or ALL:
    if name not in ALL: sys.exit(f'There is no way to draw "{name}".')
    if name not in SIZES: sys.exit(f'No catalog has the wear set "{name}".')
for name in wanted or ALL:
    ALL[name]()
