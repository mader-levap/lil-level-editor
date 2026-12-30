"""Makes the images of the pattern metal.smooth: seamless smooth painted metal, slightly satin, 2 m wide and high.

The paint is nearly even, with a very faint, broad unevenness and no marks, so that the repeat isn't noticed on large surfaces. The color
is nearly white, because the editor multiplies it with the color of the catalog. The paint covers the metal everywhere, so there is no
image for metal. The random numbers are always the same.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/AdvPlaceholder/Geometry/build-smooth-metal.py
Then build the editor. These images are not Stride assets; SurfacePatterns.cs names them.
"""
import bpy, os, numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 3))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Geometry')
N, SIZE = 256, 2  # pixels, and meters they show
SLOPE = .012  # of the paint's relief, on average

rng = np.random.default_rng(17)
frequency = np.hypot(np.fft.fftfreq(N)[:, None], np.fft.fftfreq(N)[None])


def noise(reach):
    """Seamless noise with an average of 0 and a spread of 1; reach = size of its spots, in pixels."""
    f = np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-2 * (np.pi * frequency * reach) ** 2)
    f[0, 0] = 0
    values = np.fft.ifft2(f).real
    return np.clip(values / values.std(), -2.5, 2.5)


height = noise(3)
dx, dy = [(np.roll(height, -1, axis) - np.roll(height, 1, axis)) / 2 for axis in (1, 0)]  # the first row is the lowest, so green points up
scale = SLOPE / np.hypot(dx, dy).mean()
normal = np.dstack([-dx * scale, -dy * scale, np.ones_like(height)])
normal /= np.linalg.norm(normal, axis=2, keepdims=True)
images = {
    '': .97 + .006 * noise(5) + .003 * noise(.6),
    '_N': normal * .5 + .5,
    '_R': .42 + .012 * noise(5),
    '_S': np.full((N, N), .5),  # 4 %, as paint
    '_AO': np.ones((N, N)),
}
for suffix, values in images.items():
    values = np.clip(values if values.ndim == 3 else np.repeat(values[..., None], 3, 2), 0, 1)
    picture = bpy.data.images.new('tmp', N, N, alpha=False)
    picture.pixels.foreach_set(np.dstack([np.rint(values * 255) / 255, np.ones((N, N))]).astype(np.float32).ravel())
    picture.filepath_raw = os.path.join(OUT, f'SmoothMetal{suffix}.png')
    picture.file_format = 'PNG'
    picture.save()
print('INFO smooth metal,', N / SIZE, 'pixels per meter, color', round(images[''].min(), 3), 'to', round(images[''].max(), 3))
