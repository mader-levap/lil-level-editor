"""Makes the images of the shared material wood/plain: seamless plain wood with very faint straight grain, 1 m wide and high.

The grain runs along V. The color is nearly white, because the editor multiplies it with the color of the catalog. Nothing here is random.

Usage, from the root of the editor repository:
  blender --background --factory-startup --python-exit-code 1 --python Art/AdvPlaceholder/Materials/wood/plain/build-plain.py
Its Stride asset was created once with: dotnet run --project LostInLimbo.LevelEditor.AssetGen -- material wood/plain
"""
import bpy, os, numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 5))
OUT = os.path.join(ROOT, 'LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Materials/wood/plain')
N = 128  # pixels, for 1 m
DEPTH = .0003  # of the grain, meters

rng = np.random.default_rng(23)
ky, kx = np.fft.fftfreq(N)[:, None], np.fft.fftfreq(N)[None]


def noise(across, along):
    """Seamless noise between about -2 and 2; how far it reaches across and along the grain, in pixels."""
    f = np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-2 * (np.pi * kx * across) ** 2 - 2 * (np.pi * ky * along) ** 2)
    f[0, 0] = 0
    values = np.fft.ifft2(f).real
    return values / values.std()


grain = .7 * noise(.7, 30) + .8 * noise(2.2, 45) + .5 * noise(6, 60)  # fine lines, wider ones, and broad bands
grain = np.clip(grain / grain.std(), -2.2, 2.2)
height = grain * DEPTH
dx, dy = [(np.roll(height, -1, axis) - np.roll(height, 1, axis)) * N / 2 for axis in (1, 0)]
normal = np.dstack([-dx, -dy, np.ones_like(height)])
normal /= np.linalg.norm(normal, axis=2, keepdims=True)
images = {
    'color': np.clip(.93 + .022 * grain, 0, 1),
    'normal': normal * .5 + .5,
    'specular': np.full((N, N), .25),
    'roughness': np.clip(.56 - .015 * grain, 0, 1),
}
os.makedirs(OUT, exist_ok=True)
for kind, values in images.items():
    values = values if values.ndim == 3 else np.repeat(values[..., None], 3, 2)
    picture = bpy.data.images.new('tmp', N, N, alpha=False)
    picture.pixels.foreach_set(np.dstack([np.rint(values * 255) / 255, np.ones((N, N))]).astype(np.float32).ravel())
    picture.filepath_raw = os.path.join(OUT, f'plain_{kind}.png')
    picture.file_format = 'PNG'
    picture.save()
print('INFO plain, color', round(images['color'].min(), 3), 'to', round(images['color'].max(), 3), 'slope', round(float(np.degrees(np.arctan(np.hypot(dx, dy).max()))), 1))
