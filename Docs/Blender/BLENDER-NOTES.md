# NOTES

Here we have all notes and lessons learned while working with Blender.
Axes, units and export format are in `Docs/Stride/STRIDE-BLENDER.md`, the pipeline is in `BLENDER-PIPELINE.md`.

## Blender in the background

Blender runs scripts without a window. This doesn't touch a Blender that is open:

```bash
"C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --factory-startup --python script.py -- arguments
```

`--factory-startup` ignores the user's settings and add-ons, so the result is the same on every computer.

## Export from a script

```python
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_apply=True, export_materials='EXPORT')
```

This is done by `export.py` of the asset tool (`LostInLimbo.LevelEditor.AssetGen`). `export_image_format='NONE'` leaves images out and keeps
the names of the materials.

`export_apply` applies modifiers in the file only. `use_selection` leaves out everything that isn't selected.

## From `.glb` to a Stride model asset

Tried 2026-12-25 with Blender 5.3.1 and Stride 4.4.4, in a throwaway project: a chair with two materials, and assets
(`.sdm3d`, `.sdmat`, `.sdtex`) written by a script, without Game Studio. Not tried: rigs, animation, normal maps, and opening
these assets in Game Studio.

- **Generated assets compile and load.** Size and axes are right, and Stride makes the tangents itself.
- **A slot is the name of a Blender material.** Stride matches slots by name, not by order.
- **The order of `Materials` in the `.sdm3d` is the order in the loaded model.** The file's own order doesn't matter.
- **Each material of an object becomes a mesh of its own.**
- **A changed `.glb` needs no change of the asset:** the next build takes it over.
- **A model that nothing refers to isn't compiled.** It has to be in `RootAssets` of the `.sdpkg` (or used by a scene, for
  example). Its materials and textures come along by themselves.

- **A slot may have no material** (`Material: null`). It compiles, and the model still has the slot.
- **Changing assets during a build is a trap.** Stride may note the new files as already compiled, and all later builds skip them:
  "could not be found" at runtime, although file and `RootAssets` are right. Saving one of the assets again helps.
- **Stride's serializer reads leniently.** What it can't read it leaves out with only a warning, an unreadable `Id` becomes an empty
  one, and unknown lines vanish without a word. Whoever saves such a file loses something, so the asset tool refuses the first two.
- **Stride generates C# constants from asset URLs** (`StrideGenerateAssetConstants`). A folder and an asset with the same name, as all
  our models have, give the warning `STRDIAG012`. It is switched off in the Game project, because nothing uses the constants.

What happens with mistakes:

| Mistake | Build |
|---------|-------|
| Missing `.glb` | error with the path |
| Reference to a material that doesn't exist | error with its name |
| Slot name that differs between `.glb` and `.sdm3d` | **only a warning**, and the wrong material is drawn |
| Model missing in `RootAssets` | **nothing**; loading it fails |
| Two assets with the same name in one folder, such as `chair.sdm3d` and `chair.sdtex` | **nothing**; one gets another URL, `chair (2)`. In the trial it was the model |

## One material in several colors

Tried 2026-12-25 with Stride 4.4.4: three chairs with one model and one wood material, each in another color.

- In the `.sdmat`, `DiffuseMap` is a `!ComputeBinaryColor` with `Operator: Multiply`, the texture (`!ComputeTextureColor`) on the
  left and a white `!ComputeColor` on the right.
- At runtime, copy the material: a new `Material` with a new `MaterialPass` for each pass, and in it a copy of the pass's
  parameters with another `MaterialKeys.DiffuseValue`. Changing the loaded material itself would change it everywhere. Copy the
  pass's other settings too (`HasTransparency`, `CullMode`, `BlendState`, `IsLightDependent`).
- `ModelComponent.Materials[slot]` replaces the material of one slot for one entity. The model stays shared.
- **The color set this way has to be linear.** Convert the catalog's `#RRGGBB` first (`Color4.ToLinear`), otherwise it is too light.
- The result is texture times color, so it is never lighter than the texture.

## Trying things out

Don't copy a Stride project together with its `obj/` folder to try something: the copy went on building the original's assets.
