"""Helpers for seamless images made by script: noise, cracks, scratches, pores. For 1 m, 1 pixel is about 1 mm. Sizes are in millimeters.

Used by Art/Home/Materials/build-window-materials.py and Art/Common/build-wear-sets.py, which run in Blender.
"""
import os
import bpy, numpy as np

N = 1024  # pixels, for 1 m: "textureRes" of the catalog
MM = N / 1000  # pixels per millimeter
ky, kx = np.fft.fftfreq(N)[:, None], np.fft.fftfreq(N)[None]
v, u = (np.mgrid[0:N, 0:N] + .5) / N  # place in meters


def noise(rng, across, along):
    """Seamless noise between about -2 and 2; how far it reaches across and along the grain, in mm."""
    f = np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-2 * (np.pi * kx * across * MM) ** 2 - 2 * (np.pi * ky * along * MM) ** 2)
    f[0, 0] = 0
    return even(np.fft.ifft2(f).real)


def even(values):
    """The same values with a middle of 0 and a usual distance of 1 from it, without extremes."""
    values = values - values.mean()
    return np.clip(values / values.std(), -2.5, 2.5)


def blur(values, size):
    """Seamless blur, in mm."""
    return np.fft.ifft2(np.fft.fft2(values) * np.exp(-2 * (np.pi * size * MM) ** 2 * (kx ** 2 + ky ** 2))).real


def step(values, edge, width):
    """0 below the edge, 1 above it, with a soft change."""
    t = np.clip((values - edge) / width + .5, 0, 1)
    return t * t * (3 - 2 * t)


def wrap(d):
    """Distance on an image that repeats every meter."""
    return (d + .5) % 1 - .5


def strokes(paths):
    """How much each pixel is covered by thin lines. paths = for each its points (u, v in meters), its width in mm and its strength, both along it."""
    layer = np.zeros((N, N))
    for at_u, at_v, width, strength in paths:
        x, y, w = at_u * N - .5, at_v * N - .5, np.maximum(width * MM / 2, .45)
        ix, iy, reach = np.floor(x).astype(int), np.floor(y).astype(int), int(np.ceil(2.2 * w.max())) + 1
        for dy in range(-reach, reach + 1):
            for dx in range(-reach, reach + 1):
                d2 = (ix + dx - x) ** 2 + (iy + dy - y) ** 2
                np.maximum.at(layer, ((iy + dy) % N, (ix + dx) % N), strength * np.exp(-d2 / (2 * (w * .7) ** 2)))
    return layer


def cracks(rng, count, shortest, longest, wander):
    """Lines along the grain that wander a little and get thin at their ends. Lengths in meters."""
    for _ in range(count):
        length = rng.uniform(shortest, longest) if rng.random() < .3 else rng.uniform(shortest, (shortest + longest) / 3)
        t = np.linspace(0, 1, max(8, int(length * N * 1.5)))
        way = np.cumsum(np.convolve(rng.standard_normal(t.size + 24), np.ones(25) / 25, 'valid')) * wander / N
        taper = np.sin(np.pi * np.clip(t, .001, .999)) ** .5
        yield rng.random() + way, rng.random() + t * length, rng.uniform(.7, 1.6) * taper, rng.uniform(.35, 1) * taper


def scratches(rng, count, longest):
    """Nearly straight hairlines in all directions."""
    for _ in range(count):
        length, angle, bend = rng.uniform(.008, longest) * rng.uniform(.3, 1), rng.uniform(0, np.pi), rng.normal(0, .15)
        t = np.linspace(0, 1, max(8, int(length * N * 1.5)))
        turn = angle + bend * t
        yield (rng.random() + np.cumsum(np.cos(turn)) * length / t.size, rng.random() + np.cumsum(np.sin(turn)) * length / t.size,
               np.full(t.size, .6), rng.uniform(.15, 1) ** 1.5 * np.sin(np.pi * np.clip(t, .001, .999)) ** .3)


def pores(rng, count, shortest, longest):
    """Short dark dashes in wood, along the grain."""
    for _ in range(count):
        length = rng.uniform(shortest, longest)
        t = np.linspace(0, 1, max(4, int(length * N * 1.3)))
        yield np.full(t.size, rng.random()), rng.random() + t * length, np.full(t.size, .7), rng.uniform(.2, 1) * np.sin(np.pi * np.clip(t, .02, .98)) ** .5


def tone(gray, stain=0, strength=.12):
    """A gray image with a yellow-brown tinge where stain (0 to 1) says so."""
    w = np.broadcast_to(stain, gray.shape) * strength
    return np.clip(np.dstack([gray, gray * (1 - .35 * w), gray * (1 - w)]), 0, 1)


def relief(height):
    """Normal map (green up) of a relief in mm, and its slopes."""
    dx, dy = [(np.roll(height, -1, axis) - np.roll(height, 1, axis)) * MM / 2 for axis in (1, 0)]
    normal = np.dstack([-dx, -dy, np.ones_like(height)])
    return normal / np.linalg.norm(normal, axis=2, keepdims=True) * .5 + .5, np.hypot(dx, dy)


def shrink(values, size):
    """The same image with fewer pixels along each side, as averages. N has to be a multiple of size."""
    some = N // size
    return values.reshape(size, some, size, some, *values.shape[2:]).mean((1, 3))


def shrink_normal(normal, size):
    """The same for a normal map."""
    normal = shrink(normal * 2 - 1, size)
    return normal / np.linalg.norm(normal, axis=2, keepdims=True) * .5 + .5


def store(path, values, size=N):
    """Saves numbers from 0 to 1, gray or in three channels, as a PNG with this many pixels along each side. The first row is the lowest one of the picture."""
    values = np.broadcast_to(np.asarray(values, float), (size, size)) if np.ndim(values) < 3 else values
    values = values if values.ndim == 3 else np.repeat(values[..., None], 3, 2)
    picture = bpy.data.images.new('tmp', size, size, alpha=False)
    picture.pixels.foreach_set(np.dstack([np.rint(np.clip(values, 0, 1) * 255) / 255, np.ones((size, size))]).astype(np.float32).ravel())
    os.makedirs(os.path.dirname(path), exist_ok=True)
    picture.filepath_raw = path
    picture.file_format = 'PNG'
    picture.save()
    bpy.data.images.remove(picture)
