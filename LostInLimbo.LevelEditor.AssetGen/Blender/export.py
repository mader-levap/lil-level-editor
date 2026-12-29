"""Exports the collection "Model" of the open file as one .glb. The file itself is never saved.

As "AssetGen export" does it:
  blender --background --factory-startup model.blend --python export.py -- model.glb

- Modifiers, transforms and parents are applied, and all objects are joined, so the .glb has one object at the pivot.
- Objects that are disabled for rendering are left out. That is the way to keep helpers, such as cutters of boolean modifiers.
- Images are left out: a model brings only its shape and the names of its slots.
- The active color attribute goes along as vertex colors: where wear begins. Black, or no attribute at all, means nowhere special.
"""

import os
import sys

import bpy

MODEL = "Model"
SHAPES = {"MESH", "CURVE", "SURFACE", "FONT", "META"}  # Whatever can be made a mesh.


def fail(message):
    """Ends Blender with a message for the user."""
    print("assetgen: " + message, flush=True)
    sys.stdout.flush()
    os._exit(1)


def bake(item, depsgraph):
    """Copies an object as a plain mesh, with modifiers, transform and materials applied."""
    evaluated = item.evaluated_get(depsgraph)
    mesh = bpy.data.meshes.new_from_object(evaluated, preserve_all_data_layers=True, depsgraph=depsgraph)
    if mesh is None or len(mesh.polygons) == 0:
        return None
    # A slot may belong to the object instead of its mesh.
    for index, slot in enumerate(evaluated.material_slots):
        if index < len(mesh.materials) and slot.material is not None:
            mesh.materials[index] = slot.material.original
    mesh.transform(evaluated.matrix_world)
    if evaluated.matrix_world.is_negative:
        mesh.flip_normals()
    return bpy.data.objects.new(item.name, mesh)


def export(path):
    """Exports the model."""
    collection = bpy.data.collections.get(MODEL)
    if collection is None:
        fail(f'The file has no collection "{MODEL}". Only what is in it is exported.')
    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    items = [item for item in collection.all_objects if item.type in SHAPES and not item.hide_render]
    # Hidden objects aren't evaluated, and hiding them only for the view shouldn't change the export.
    for item in items:
        item.hide_viewport = False
        item.hide_set(False)
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    parts = [part for part in (bake(item, depsgraph) for item in items) if part is not None]
    if not parts:
        fail(f'The collection "{MODEL}" has nothing to export.')

    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        bpy.context.scene.collection.objects.link(part)
        part.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    model = bpy.context.view_layer.objects.active
    model.name = model.data.name = os.path.splitext(os.path.basename(bpy.data.filepath))[0]

    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format="GLB",
        use_selection=True,
        export_apply=False,  # Already done.
        export_yup=True,
        export_materials="EXPORT",
        export_image_format="NONE",
        export_vertex_color="ACTIVE",
        export_all_vertex_colors=False,
        export_animations=False,
        export_skins=False,
        export_morph=False,
        export_cameras=False,
        export_lights=False,
        export_extras=False,
    )


if __name__ == "__main__":
    export(*sys.argv[sys.argv.index("--") + 1:])
