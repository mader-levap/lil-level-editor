"""Makes the patterns of walls, floors and ceilings of bathrooms and toilets in Home: tiles, linoleum, plaster, paint. Seamless, clean: the
shader adds wear (Art/Common/build-wear-sets.py).

Each has five images: color, normal (_N, green up), roughness (_R), ambient occlusion (_AO), specular (_S, 0 to 1 for 0 to 8 %). Their
Stride assets are made by the asset tool. SurfacePatterns.cs names them and says how many meters one repeat is, which has to be the size given here. The upper edge of an
image is up on a wall. Joints lie on the edges of the image, so on whole repeats in the level.

Colors: most are nearly white, because the editor multiplies them with the color of the catalog. Those with colors of their own aren't
multiplied; their average has to be near the color of the catalog, since the simple view shows only that. A test checks it.

Slopes below about half a degree get lost in the 8 bits of a normal map and leave steps in reflections, so no relief is weaker.

All sizes are in millimeters. The random numbers are always the same.

Usage, from the root of the editor repository; without names it makes all:
  blender --background --factory-startup --python-exit-code 1 --python Art/Home/Geometry/build-bathroom-patterns.py -- tile_small lino_marbled
After adding an image, run the command assets of the asset tool. Then build the editor.
"""
import os, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/Home/Geometry')
sys.path.insert(0, os.path.join(ROOT, 'Art/Common'))
import seamless
from seamless import N, u, v, even, step, relief, store


def noise(rng, repeat, reach):
    """Seamless noise; the helpers count in millimeters of an image of 1 m, this one in those of an image of any size."""
    return seamless.noise(rng, reach / repeat, reach / repeat)


def save(name, repeat, height, color, roughness, specular, occlusion=1.):
    """name = with the folder of its group, repeat = meters the image shows, height = relief in mm."""
    normal, slopes = relief(height / repeat)
    for suffix, values in {'': color, '_N': normal, '_R': roughness, '_AO': occlusion, '_S': specular}.items():
        store(os.path.join(OUT, f'{name}{suffix}.png'), values)
    slope = np.degrees(np.arctan(slopes))
    mean = np.round(np.asarray(color).reshape(-1, np.shape(color)[-1] if np.ndim(color) == 3 else 1).mean(0) * 255).astype(int)
    print('INFO', name, 'color', mean, 'slope', round(float(slope.mean()), 1), 'to', round(float(slope.max()), 1), 'pixels per meter', round(N / repeat))


def tiles(repeat, wide, high, joint, bevel, corner=1.):
    """Tiles in straight rows. Returns the column and row of each pixel's tile, the place on it (-1 to 1), and how much of the pixel is tile."""
    x, y = u * repeat * 1000, v * repeat * 1000
    column, row = np.floor(x / wide).astype(int), np.floor(y / high).astype(int)
    dx, dy = np.abs(x - (column + .5) * wide), np.abs(y - (row + .5) * high)
    # Distance to the edge of the tile with its round corners, positive inside.
    qx, qy = dx - (wide - joint) / 2 + corner, dy - (high - joint) / 2 + corner
    inside = corner - np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) - np.minimum(np.maximum(qx, qy), 0)
    pixel = repeat * 1000 / N
    cover = np.clip(inside / pixel + .5, 0, 1)
    edge = np.clip(inside / bevel, 0, 1)
    return column, row, (x / wide - column) * 2 - 1, (y / high - row) * 2 - 1, cover, np.sqrt(1 - (1 - edge) ** 2)


def each(rng, column, row, spread=1.):
    """One random number for each tile, between about -2 and 2."""
    numbers = np.clip(rng.standard_normal((row.max() + 1, column.max() + 1)), -2, 2) * spread
    return (numbers - numbers.mean())[row, column]


def tilted(rng, column, row, across, up, wide, high, degrees):
    """Height in mm of tiles that aren't quite in one plane."""
    slope = np.tan(np.radians(degrees))
    return each(rng, column, row, slope) * across * wide / 2 + each(rng, column, row, slope) * up * high / 2


def mix(low, high, share):
    """From one gray or color to another."""
    if any(np.ndim(end) in (1, 3) for end in (low, high)): share = np.asarray(share)[..., None]
    return low + (np.asarray(high) - low) * share


def rgb(*color):
    return np.array(color) / 255


def warped(values, along_u, along_v):
    """The same image, pulled about by so many pixels."""
    y, x = np.mgrid[0:N, 0:N]
    return values[np.rint(y + along_v).astype(int) % N, np.rint(x + along_u).astype(int) % N]


def own(rng, values, column, row):
    """Cuts noise up, so that each tile has some of its own and none runs on across a joint."""
    along_u, along_v = [rng.integers(0, N, (row.max() + 1, column.max() + 1))[row, column] for _ in range(2)]
    return warped(values, along_u, along_v)


def tile_small():
    """10 cm, white glaze, a little wavy."""
    rng, repeat = np.random.default_rng(301), 1.
    column, row, across, up, cover, edge = tiles(repeat, 100, 100, 2.4, 2.2)
    waves, sand = noise(rng, repeat, 14), noise(rng, repeat, .8)
    height = edge * .8 + .012 * waves * edge + tilted(rng, column, row, across, up, 100, 100, .16) + .03 * sand * (1 - cover)
    color = mix(.87 + .012 * sand, .972 + .006 * each(rng, column, row), cover)
    save('Tile/TileSmall', repeat, height, color, mix(.88, .17 + .008 * waves, cover), mix(.3, .58, cover), mix(.86, 1., edge))


def tile_large():
    """60 x 30 cm, lying, satin, joints of nearly the same white."""
    rng, repeat = np.random.default_rng(307), .6
    column, row, across, up, cover, edge = tiles(repeat, 600, 300, 1.8, 1.2, .6)
    fine, broad = noise(rng, repeat, 1.6), noise(rng, repeat, 45)
    height = edge * .6 + .008 * fine + .05 * broad * edge
    color = mix(.90, .975 + .002 * fine + .002 * broad, cover)
    save('Tile/TileLarge', repeat, height, color, mix(.8, .36 + .012 * fine, cover), mix(.35, .5, cover), mix(.8, 1., edge))


def tile_mosaic():
    """2.5 cm, glass in several close blues. The stones aren't quite level, so each one shines a little differently."""
    rng, repeat = np.random.default_rng(311), 1.
    column, row, across, up, cover, edge = tiles(repeat, 25, 25, 1.9, 1.6, 1.4)
    blues = np.stack([rgb(*c) for c in ((62, 116, 158), (78, 134, 172), (92, 148, 184), (70, 126, 160), (112, 162, 192), (52, 104, 148), (88, 140, 170))])
    choice = rng.choice(len(blues), (row.max() + 1, column.max() + 1), p=(.16, .2, .18, .16, .1, .08, .12))[row, column]
    cloud, sand = noise(rng, repeat, 5), noise(rng, repeat, .8)
    stones = blues[choice] * (1 + .03 * each(rng, column, row) + .02 * cloud)[..., None]
    height = edge * .8 + tilted(rng, column, row, across, up, 25, 25, .9) + .01 * cloud * edge + .03 * sand * (1 - cover)
    color = mix(rgb(206, 211, 210) * (1 + .015 * sand)[..., None], stones, cover)
    save('Tile/TileMosaic', repeat, height, color, mix(.88, .14 + .015 * cloud, cover), mix(.3, .6, cover), mix(.75, 1., edge))


def tile_soviet():
    """15 cm, beige glaze of uneven color, laid not very exactly, with wide joints of grey cement."""
    rng, repeat = np.random.default_rng(313), .9
    column, row, across, up, cover, edge = tiles(repeat, 150, 150, 3.4, 3., 1.5)
    waves, cloud, sand, dots = noise(rng, repeat, 11), own(rng, noise(rng, repeat, 28), column, row), noise(rng, repeat, .8), noise(rng, repeat, 1.1)
    rim = np.clip(1 - edge, 0, 1)  # the glaze is thinner there, so the clay shows a little
    tone = 1 + .022 * each(rng, column, row) + .012 * cloud - .05 * step(dots, 2.1, .5) * cover
    warm = 1 + np.stack([np.zeros((N, N)), np.zeros((N, N)), -.016 * each(rng, column, row)], 2)
    glaze = mix(rgb(210, 192, 150) * tone[..., None] * warm, rgb(186, 158, 116), .5 * rim)
    height = edge * 1.3 + .022 * waves * edge + tilted(rng, column, row, across, up, 150, 150, .22) + .06 * sand * (1 - cover)
    color = mix(rgb(146, 143, 136) * (1 + .03 * sand)[..., None], glaze, cover)
    save('Tile/TileSoviet', repeat, height, color, mix(.92, .2 + .015 * waves, cover), mix(.25, .56, cover), mix(.68, 1., edge))


def tile_floor():
    """30 cm, unglazed stoneware, matte, with fine grain and darker joints."""
    rng, repeat = np.random.default_rng(317), .9
    column, row, across, up, cover, edge = tiles(repeat, 300, 300, 4., 2.)
    grain, cloud, sand = noise(rng, repeat, .7), own(rng, noise(rng, repeat, 22), column, row), noise(rng, repeat, 1.)
    height = edge * 1.1 + .012 * grain + tilted(rng, column, row, across, up, 300, 300, .08) + .05 * sand * (1 - cover)
    color = mix(.62 + .02 * sand, .955 + .012 * grain + .007 * cloud + .009 * each(rng, column, row), cover)
    save('Tile/TileFloor', repeat, height, color, mix(.93, .56 + .02 * grain + .015 * cloud, cover), mix(.25, .45, cover), mix(.7, 1., edge))


def tile_checker():
    """20 cm, black and white by turns, slightly glossy."""
    rng, repeat = np.random.default_rng(331), .8
    column, row, across, up, cover, edge = tiles(repeat, 200, 200, 2.4, 1.6)
    grain, cloud, sand = noise(rng, repeat, .8), own(rng, noise(rng, repeat, 16), column, row), noise(rng, repeat, 1.)
    is_white = ((column + row) % 2 == 0).astype(float)
    white = rgb(231, 229, 222) * (1 + .008 * cloud + .008 * each(rng, column, row))[..., None]
    black = rgb(43, 43, 46) * (1 + .05 * cloud + .05 * grain + .05 * each(rng, column, row))[..., None]
    height = edge * .8 + .005 * grain + .015 * cloud * edge + tilted(rng, column, row, across, up, 200, 200, .1) + .04 * sand * (1 - cover)
    color = mix(rgb(134, 132, 127) * (1 + .03 * sand)[..., None], mix(black, white, is_white), cover)
    save('Tile/TileChecker', repeat, height, color, mix(.9, .3 + .012 * grain + .012 * cloud, cover), mix(.3, .52, cover), mix(.74, 1., edge))


def lino_marbled():
    """Swirls of lighter and darker color, drawn out by the rollers. No place stands out, or the repeat of 1 m would show."""
    rng, repeat = np.random.default_rng(337), 1.
    a, b = noise(rng, repeat, 26), noise(rng, repeat, 26)
    streaks = seamless.noise(rng, 2.2, 15)
    veins = warped(even(streaks + .5 * seamless.noise(rng, 5, 24)), 17 * a, 17 * b)
    threads = warped(seamless.noise(rng, .7, 9), 17 * a, 17 * b)
    grain = noise(rng, repeat, .7)
    marble = even(veins + .35 * threads)
    color = np.clip(.915 + .036 * marble + .004 * grain, .78, 1)
    save('Lino/LinoMarbled', repeat, .008 * grain + .05 * noise(rng, repeat, 5), color, .36 + .01 * grain, .48)


def lino_speckled():
    """Fine speckles, lighter and darker than the ground."""
    rng, repeat = np.random.default_rng(347), 1.
    dark, light, fine = noise(rng, repeat, 1.1), noise(rng, repeat, 1.1), noise(rng, repeat, .7)
    small = noise(rng, repeat, .8)
    color = .925 + .008 * fine - .17 * step(dark, 1.75, .35) - .09 * step(small, 1.6, .4)
    color = mix(color, 1., step(light, 1.7, .35))
    save('Lino/LinoSpeckled', repeat, .008 * fine + .05 * noise(rng, repeat, 5), color, .45 + .012 * fine, .45)


def lino_parquet():
    """Print of parquet: squares of 12.5 cm with five staves, laid by turns lying and upright. Flat, as it is only printed."""
    rng, repeat = np.random.default_rng(349), 1.
    square, staves = 125, 5
    x, y = u * 1000, v * 1000
    column, row = np.floor(x / square).astype(int), np.floor(y / square).astype(int)
    lies = (column + row) % 2 == 0
    across, along = np.where(lies, y, x), np.where(lies, x, y)
    stave = np.floor((across % square) / (square / staves)).astype(int)
    tone = rng.standard_normal((8, 8, staves)).clip(-1.6, 1.6)[row, column, stave]
    fibers = np.where(lies, seamless.noise(rng, 16, .8), seamless.noise(rng, .8, 16)) + .6 * np.where(lies, seamless.noise(rng, 40, 2.4), seamless.noise(rng, 2.4, 40))
    d_stave = np.abs((across + square / staves / 2) % (square / staves) - square / staves / 2)
    d_square = np.minimum(np.abs((x + square / 2) % square - square / 2), np.abs((y + square / 2) % square - square / 2))
    line = np.maximum(.6 * (1 - step(d_stave, .7, 1.)), 1 - step(d_square, .9, 1.))
    wood = mix(rgb(160, 132, 82), rgb(204, 182, 132), np.clip(.5 + .2 * tone + .09 * fibers, 0, 1))
    grain = noise(rng, repeat, .7)
    color = mix(wood, rgb(104, 76, 46), .8 * line)
    save('Lino/LinoParquet', repeat, .008 * grain + .05 * noise(rng, repeat, 5), color, .37 + .01 * grain, .48)


def plaster_textured():
    """Small bumps in nearly regular rows, softened by paint."""
    rng, repeat, count = np.random.default_rng(353), 1., 84
    pitch = 1000 / count
    at = rng.uniform(-.24, .24, (count, count, 2))
    size = rng.uniform(.75, 1.15, (count, count))
    x, y = u * count, v * count
    column, row = np.floor(x).astype(int), np.floor(y).astype(int)
    bumps = np.zeros((N, N))
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            c, r = column + dx, row + dy
            shift = at[r % count, c % count]
            d = np.hypot(x - c - .5 - shift[..., 0], y - r - .5 - shift[..., 1]) * pitch
            s = size[r % count, c % count]
            bumps = np.maximum(bumps, s * np.exp(-(d / (3.6 * s)) ** 2))
    grain = noise(rng, repeat, 1.2)
    height = 1.15 * seamless.blur(bumps, .6) + .02 * grain
    save('Plaster/PlasterTextured', repeat, height, .955 + .02 * np.clip(bumps, 0, 1) + .004 * grain, .86 + .015 * grain, .4, np.clip(.8 + .25 * bumps, 0, 1))


def paint():
    """Emulsion from a roller: tiny flat bumps without a direction. Nothing broad, or the repeat would show on large walls."""
    rng, repeat = np.random.default_rng(359), 1.
    bumps = even(.7 * noise(rng, repeat, 1.5) + .7 * noise(rng, repeat, 3.2))
    fine = noise(rng, repeat, .7)
    save('Plaster/Paint', repeat, .03 * bumps + .004 * fine, .968 + .004 * bumps + .002 * fine, .8 + .015 * bumps, .42)


ALL = {make.__name__: make for make in (tile_small, tile_large, tile_mosaic, tile_soviet, tile_floor, tile_checker, lino_marbled, lino_speckled, lino_parquet, plaster_textured, paint)}
wanted = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
for name in wanted or ALL:
    ALL[name]()
