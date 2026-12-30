"""Makes a picture of the light that gets out of a lamp in each direction. The editor lets the lamp shine through it.

As "AssetGen light" does it:
  blender --background --factory-startup --python light.py -- model.glb light.json picture.png

- The picture goes once around the lamp from left to right, starting at +X toward +Y, and from straight down (top row) to straight up.
- From the light, a ray goes through each pixel. Where it hits nothing, all light gets out; otherwise the share that the catalog gives the
  material, in its color and with its image. The image keeps the share in total: it only makes some places brighter than others.
- The opacity of the picture says how much of its light comes out without having to get through the lamp: the editor dims only the rest when
  the shade is dirty. It doesn't hide anything.
- A bulb isn't a point, so the picture is blurred, each part as much as the catalog says. Parts with the same blur hide each other; those
  with another one are added on top.
"""

import json
import math
import struct
import sys
import zlib

import bpy
import numpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

SAMPLES = 160  # Directions averaged for each blurred pixel.
GOLDEN_ANGLE = 2.39996  # Between neighboring samples; spreads them evenly over a disc.
LUMINANCE = numpy.array([0.2126, 0.7152, 0.0722])


def linear(stored):
    """Light of stored (sRGB) values."""
    return numpy.where(stored <= 0.04045, stored / 12.92, ((stored + 0.055) / 1.055) ** 2.4)


def stored(light):
    """Stored (sRGB) values of light."""
    return numpy.where(light <= 0.0031308, light * 12.92, 1.055 * numpy.maximum(light, 0.0) ** (1 / 2.4) - 0.055)


def directions(width, height):
    """Unit vectors through the middle of each pixel, with one to the right and one toward the top of the lamp for each."""
    down = numpy.pi * (numpy.arange(height) + 0.5) / height
    around = 2 * numpy.pi * (numpy.arange(width) + 0.5) / width
    down, around = numpy.meshgrid(down, around, indexing="ij")
    out = numpy.stack([numpy.sin(down) * numpy.cos(around), numpy.sin(down) * numpy.sin(around), -numpy.cos(down)], -1)
    up = numpy.stack([numpy.cos(down) * numpy.cos(around), numpy.cos(down) * numpy.sin(around), numpy.sin(down)], -1)
    right = numpy.stack([-numpy.sin(around), numpy.cos(around), numpy.zeros_like(around)], -1)
    return out, up, right


def color_of(slot):
    """The color of a material times its image, as light: a list of rows of pixels, whose mean luminance is 1."""
    pixels = numpy.ones((1, 1, 3))
    if slot["image"] is not None:
        image = bpy.data.images.load(slot["image"])
        values = numpy.empty(len(image.pixels), dtype=numpy.float32)
        image.pixels.foreach_get(values)
        pixels = linear(values.reshape(image.size[1], image.size[0], -1)[..., :3].astype(numpy.float64))
    if slot["color"] is not None:
        pixels = pixels * linear(numpy.array([int(slot["color"][i:i + 2], 16) / 255 for i in (1, 3, 5)]))
    mean = (pixels @ LUMINANCE).mean()
    return pixels / mean if mean > 0 else pixels


def triangles():
    """All triangles of the model as (slot, corners, corners on the image)."""
    found = []
    for item in bpy.context.scene.objects:
        if item.type != "MESH":
            continue
        mesh = item.data
        mesh.calc_loop_triangles()
        layer = mesh.uv_layers[0].data if mesh.uv_layers else None
        places = [item.matrix_world @ vertex.co for vertex in mesh.vertices]
        names = [material.name.split(".")[0] for material in mesh.materials]
        for triangle in mesh.loop_triangles:
            on_image = [layer[loop].uv.to_3d() if layer else Vector() for loop in triangle.loops]
            found.append((names[triangle.material_index], [places[i] for i in triangle.vertices], on_image))
    return found


def trace(slots, faces, light, rays):
    """How much light gets past parts of the lamp, for each ray, and whether nothing is in its way (last column)."""
    names = {slot["name"]: slot for slot in slots}
    faces = [face for face in faces if face[0] in names]
    result = numpy.ones(rays.shape[:2] + (4,))
    if not faces:
        return result
    colors = {name: color_of(slot) for name, slot in names.items()}
    tree = BVHTree.FromPolygons([place for face in faces for place in face[1]], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(faces))], all_triangles=True)
    for row in range(rays.shape[0]):
        for column in range(rays.shape[1]):
            hit, _, index, _ = tree.ray_cast(light, Vector(rays[row, column]))
            if hit is None:
                continue
            name, corners, on_image = faces[index]
            pixels = colors[name]
            place = barycentric_transform(hit, *corners, *on_image)
            x = int(place[0] % 1 * pixels.shape[1]) % pixels.shape[1]
            y = int(place[1] % 1 * pixels.shape[0]) % pixels.shape[0]
            result[row, column, :3] = names[name]["through"] * pixels[y, x]
            result[row, column, 3] = 0
    return result


def blur(picture, degrees, axes):
    """Averages a disc of directions around each one."""
    if degrees == 0:
        return picture
    height, width = picture.shape[:2]
    out, up, right = axes
    total = numpy.zeros_like(picture)
    for sample in range(SAMPLES):
        radius = math.tan(math.radians(degrees)) * math.sqrt((sample + 0.5) / SAMPLES)
        angle = sample * GOLDEN_ANGLE
        to = out + radius * (math.cos(angle) * up + math.sin(angle) * right)
        to /= numpy.linalg.norm(to, axis=-1, keepdims=True)
        rows = numpy.clip((numpy.arccos(numpy.clip(-to[..., 2], -1, 1)) / numpy.pi * height).astype(int), 0, height - 1)
        columns = (numpy.arctan2(to[..., 1], to[..., 0]) / (2 * numpy.pi) * width).astype(int) % width
        total += picture[rows, columns]
    return total / SAMPLES


def write(path, picture, stamp):
    """Writes a PNG with a text that says what it was made from. Blender's own can't have such a text. The last column is the opacity."""
    height, width = picture.shape[:2]
    pixels = numpy.rint(numpy.clip(numpy.dstack([stored(picture[..., :3]), picture[..., 3]]), 0, 1) * 255).astype(numpy.uint8)
    rows = b"".join(b"\0" + pixels[row].tobytes() for row in range(height))

    def block(name, content):
        return struct.pack(">I", len(content)) + name + content + struct.pack(">I", zlib.crc32(name + content))

    with open(path, "wb") as file:
        file.write(b"\x89PNG\r\n\x1a\n" + block(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)) + block(b"sRGB", b"\0")
                   + block(b"tEXt", b"lil-light\0" + stamp.encode("ascii")) + block(b"IDAT", zlib.compress(rows, 9)) + block(b"IEND", b""))


def make(glb_path, job_path, picture_path):
    """Makes the picture."""
    with open(job_path, encoding="utf-8") as file:
        job = json.load(file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    faces = triangles()
    axes = directions(job["width"], job["height"])
    picture = numpy.ones(axes[0].shape[:2] + (4,))
    for degrees in sorted({slot["blur"] for slot in job["slots"]}):
        slots = [slot for slot in job["slots"] if slot["blur"] == degrees]
        picture *= blur(trace(slots, faces, Vector(job["light"]), axes[0]), degrees, axes)
    # Only the ratios count: the editor keeps the total light of the lamp. So the brightest color may use the whole range.
    light, direct = picture[..., :3], picture[..., 3]
    brightest = light.max()
    if brightest <= 0:
        print("assetgen: No light gets out of the lamp.")
        sys.exit(1)
    # Light in no color at all has nothing that could be dimmed.
    share = numpy.where(light @ LUMINANCE > 0, direct / numpy.maximum(light @ LUMINANCE, 1e-9), 1)
    write(picture_path, numpy.dstack([light / brightest, share]), job["stamp"])


if __name__ == "__main__":
    make(*sys.argv[sys.argv.index("--") + 1:])
