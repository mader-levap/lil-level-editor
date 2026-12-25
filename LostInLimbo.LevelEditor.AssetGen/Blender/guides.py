"""Draws what the catalog says about an asset into Blender: box, pivot, front, surfaces and clear area.

The numbers come from the JSON file that "AssetGen brief <asset key> --json <file>" writes. Catalog and Blender have the same axes
(X to the right, +Y the front, Z up, meters), so they are used as they are.

New file, as "AssetGen new" does it:
  blender --background --factory-startup --python guides.py -- brief.json new_file.blend

In an open Blender, for example after a box changed in the catalog (through the Blender MCP server or its text editor):
  import runpy; runpy.run_path(r"<path of this file>")["update"](r"<path of brief.json>")
This replaces the collection "Guides" and adds missing materials. Everything else stays as it is, and nothing is saved.
"""

import json
import sys

import bpy

GUIDES = "Guides"  # Never exported; replaced as a whole.
MODEL = "Model"  # Everything in it is exported (see export.py).

ARROW_LENGTH = 0.3  # Meters in front of the box.
PIVOT_SIZE = 0.1  # Meters.
DEFAULT_COLOR = (0.8, 0.8, 0.8, 1.0)

# The corners of a box are counted like binary numbers: X is 1, Y is 2, Z is 4.
EDGES = [(0, 1), (2, 3), (4, 5), (6, 7), (0, 2), (1, 3), (4, 6), (5, 7), (0, 4), (1, 5), (2, 6), (3, 7)]


def read_brief(path):
    """Reads the file with the numbers."""
    with open(path, encoding="utf-8") as file:
        return json.load(file)


def update(brief_path):
    """Draws the guides of an asset into the open file, instead of those that are there."""
    brief = read_brief(brief_path)
    remove_guides()
    guides = child_collection(GUIDES)
    child_collection(MODEL)
    draw_guides(brief, guides)
    add_materials(brief)


def child_collection(name):
    """Finds or creates a collection of the scene."""
    collection = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(collection)
    return collection


def remove_guides():
    """Removes the old guides and nothing else."""
    collection = bpy.data.collections.get(GUIDES)
    if collection is None:
        return
    for item in list(collection.objects):
        mesh = item.data
        bpy.data.objects.remove(item)
        if mesh is not None and mesh.users == 0:
            bpy.data.meshes.remove(mesh)


def draw_guides(brief, collection):
    """Draws all guides of an asset."""
    box = brief["box"]
    top = 0.0
    front = 0.0
    if box is not None:
        add_box("guide box", box["min"], box["max"], collection)
        front = box["max"][1]
        top = (box["min"][2] + box["max"][2]) / 2
    for item in brief["boxes"]:
        add_box("guide " + item["name"], item["min"], item["max"], collection)

    pivot = bpy.data.objects.new("guide pivot", None)
    pivot.empty_display_type = "PLAIN_AXES"
    pivot.empty_display_size = PIVOT_SIZE
    add_guide(pivot, collection)

    # From the middle of the front: only lines, so it needs no rotation.
    tip = front + ARROW_LENGTH
    side = ARROW_LENGTH / 6
    middle = 0.0 if box is None else (box["min"][0] + box["max"][0]) / 2
    points = [(middle, front, top), (middle, tip, top), (middle - side, tip - side, top), (middle + side, tip - side, top)]
    add_lines("guide front (+Y)", points, [(0, 1), (1, 2), (1, 3)], collection)


def add_box(name, low, high, collection):
    """Draws the edges of a box."""
    points = [((low, high)[i & 1][0], (low, high)[i >> 1 & 1][1], (low, high)[i >> 2 & 1][2]) for i in range(8)]
    add_lines(name, points, EDGES, collection)


def add_lines(name, points, edges, collection):
    """Draws lines."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, edges, [])
    lines = bpy.data.objects.new(name, mesh)
    lines.show_in_front = True
    add_guide(lines, collection)


def add_guide(item, collection):
    """Adds a guide that can't be selected or rendered by mistake."""
    item.hide_select = True
    item.hide_render = True
    collection.objects.link(item)


def add_materials(brief):
    """Creates the materials of the slots that are missing. Their names are what connects the model with the catalog."""
    for slot in brief["slots"]:
        if slot["name"] in bpy.data.materials:
            continue
        material = bpy.data.materials.new(slot["name"])
        material.use_fake_user = True  # Blender doesn't save what nothing uses.
        color = parse_color(slot["color"])
        material.diffuse_color = color
        shader = material.node_tree.nodes.get("Principled BSDF") if material.node_tree else None
        if shader is not None:
            shader.inputs["Base Color"].default_value = color


def parse_color(text):
    """Converts #RRGGBB to the linear color that Blender uses."""
    if text is None or len(text) != 7:
        return DEFAULT_COLOR
    channels = [int(text[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels) + (1.0,)


def create(brief_path, blend_path):
    """Creates a new file with guides and materials."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    units = bpy.context.scene.unit_settings
    units.system = "METRIC"
    units.scale_length = 1.0  # See Docs/Stride/STRIDE-BLENDER.md.
    update(brief_path)
    bpy.ops.wm.save_as_mainfile(filepath=blend_path, check_existing=False)


if __name__ == "__main__":
    create(*sys.argv[sys.argv.index("--") + 1:])
