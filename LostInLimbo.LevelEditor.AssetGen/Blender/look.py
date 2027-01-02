"""Renders an exported model from four sides into one picture, to see what was really exported.

As "AssetGen look" does it:
  blender --background --factory-startup --python look.py -- model.glb brief.json picture.png

- Each slot has its texture, otherwise the color of the catalog. Backs of faces aren't drawn, as in Stride, so flipped faces show as holes.
- There are no shadows: they could be mistaken for a fault of the model.
"""

import json
import os
import runpy
import sys
import tempfile

import bpy
import numpy
from mathutils import Vector

SIZE = 600  # Pixels of each view.
MARGIN = 1.08  # Empty space around the model.
EXPOSURE = 0.8  # The light of Workbench is dim.
BACKGROUND = (0.35, 0.37, 0.4)

# Where the camera is, seen from the model; +Y is its front. In the picture: top left, top right, bottom left, bottom right.
VIEWS = [(1.0, 1.6, 0.9), (-1.2, -1.5, 0.8), (1.0, 0.0, 0.0), (1.1, 1.4, -0.9)]


def prepare(brief):
    """Sets light and colors."""
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new("look")
    scene.world.color = BACKGROUND
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = scene.render.resolution_y = SIZE
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = EXPOSURE
    shading = scene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "TEXTURE"  # The color of the material where there is no texture.
    shading.show_backface_culling = True
    shading.show_shadows = False
    shading.show_object_outline = True

    guides = runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), "guides.py"))
    colors = {slot["name"]: guides["slot_color"](slot) for slot in brief["slots"]}
    for material in bpy.data.materials:
        material.diffuse_color = colors.get(material.name, guides["parse_color"](None))
    tints = {slot["name"]: slot["color"] for slot in brief["slots"]}
    places = {slot["name"]: place_in_image(slot) for slot in brief["slots"]}
    printed = {slot["name"] for slot in brief["slots"] if slot["numbers"].get("isPrinted")}
    for entry in brief["images"]:
        material = bpy.data.materials.get(entry["slot"])
        if material is not None:
            show_image(material, entry["file"], tints[entry["slot"]] if entry["isTinted"] else None, places[entry["slot"]], entry["slot"] in printed)


def place_in_image(slot):
    """Scale and offset from texture coordinates, in meters, to those in the image of a slot. Of a texture set, the first picture is shown."""
    pictures = slot.get("textureSet")
    if not pictures or not pictures["textures"]:
        return (1 / (slot["numbers"].get("repeat") or 1),) * 2, (0, 0)
    first, wide, high = pictures["textures"][0], pictures["imageWidth"], pictures["imageHeight"]
    scale = first["width"] / wide / pictures["width"], first["height"] / high / pictures["height"]
    return scale, (first["left"] / wide, 1 - (first["top"] + first["height"]) / high)  # The image is counted from above, Blender from below.


def show_image(material, path, tint, place, is_printed=False):
    """Gives a material a texture, multiplied with a color "#RRGGBB" if there is one, or, if it is printed, laid over that color. place = scale and offset from texture coordinates
    to those in the image. Workbench ignores nodes that do that, so the texture coordinates are changed instead: the model is only shown, never saved."""
    image = bpy.data.images.load(path)
    if tint is not None:
        pixels = numpy.empty(len(image.pixels), dtype=numpy.float32)
        image.pixels.foreach_get(pixels)
        pixels = pixels.reshape(-1, 4)
        # Multiplied as stored, not as light. The difference is too small to matter for a look.
        color = [int(tint[i:i + 2], 16) / 255 for i in (1, 3, 5)]
        if is_printed:
            pixels[:, :3] = pixels[:, :3] * pixels[:, 3:] + (1 - pixels[:, 3:]) * color
            pixels[:, 3] = 1
        else:
            pixels[:, :3] *= color
        image.pixels.foreach_set(pixels.ravel())
        image.update()
    material.use_nodes = True
    node = material.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = image
    material.node_tree.nodes.active = node  # Workbench draws the texture of the active node.
    scale, offset = place
    if place != ((1, 1), (0, 0)):
        for mesh in bpy.data.meshes:
            for polygon in mesh.polygons if mesh.uv_layers.active else ():
                if mesh.materials[polygon.material_index] == material:
                    for corner in polygon.loop_indices:
                        uv = mesh.uv_layers.active.data[corner].uv
                        uv[0], uv[1] = uv[0] * scale[0] + offset[0], uv[1] * scale[1] + offset[1]


def corners():
    """Collects the corners of the whole model."""
    return [item.matrix_world @ vertex.co for item in bpy.context.scene.objects if item.type == "MESH" for vertex in item.data.vertices]


def render(points, folder):
    """Renders all views and returns them as arrays, rows from bottom to top."""
    scene = bpy.context.scene
    camera = bpy.data.objects.new("look", bpy.data.cameras.new("look"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    middle = Vector([(min(p[i] for p in points) + max(p[i] for p in points)) / 2 for i in range(3)])
    radius = max((p - middle).length for p in points)
    # Without perspective, so that proportions can be compared; the same scale in all views.
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 2 * radius * MARGIN
    camera.data.clip_end = 10 * radius
    camera.data.clip_start = radius / 100

    pictures = []
    for index, view in enumerate(VIEWS):
        camera.location = middle + Vector(view).normalized() * 3 * radius
        camera.rotation_euler = (middle - camera.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(folder, f"{index}.png")
        bpy.ops.render.render(write_still=True)
        image = bpy.data.images.load(scene.render.filepath)
        pixels = numpy.empty(SIZE * SIZE * 4, dtype=numpy.float32)
        image.pixels.foreach_get(pixels)
        pictures.append(pixels.reshape(SIZE, SIZE, 4))
    return pictures


def look(glb_path, brief_path, picture_path):
    """Makes the picture."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    with open(brief_path, encoding="utf-8") as file:
        prepare(json.load(file))
    with tempfile.TemporaryDirectory() as folder:
        views = render(corners(), folder)
    sheet = numpy.vstack([numpy.hstack(views[2:]), numpy.hstack(views[:2])])
    image = bpy.data.images.new("look sheet", 2 * SIZE, 2 * SIZE)
    image.pixels.foreach_set(sheet.ravel())
    image.filepath_raw = picture_path
    image.file_format = "PNG"
    image.save()


if __name__ == "__main__":
    look(*sys.argv[sys.argv.index("--") + 1:])
