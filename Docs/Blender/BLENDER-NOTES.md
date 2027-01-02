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

## Pictures from a script

The engine `BLENDER_WORKBENCH` also works without a window and needs no lights. Two traps when judging a model by its picture:

- Its shadows can look like a fault of the model: on the chair's seat, the edge of a shadow ran exactly along the diagonal. The
  `look` command of the asset tool has them switched off.
- It draws the backs of faces unless `shading.show_backface_culling` is set, so flipped faces go unnoticed.

A flipped face takes its normal along. So comparing normals with faces doesn't find it, only comparing it with its neighbours does.

## From `.glb` to a Stride model asset

Tried 2026-12-25 with Blender 5.3.1 and Stride 4.4.4, in a throwaway project: a chair with two materials, and assets
(`.sdm3d`, `.sdmat`, `.sdtex`) written by a script, without Game Studio. Not tried: rigs and animation. Normal maps have a section of their own below.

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

- **"Excluded from build" in Game Studio is about its current project.** Game Studio takes the
  first Windows program by name, whatever the solution says, and Stride's packages make every program with them a Windows program.
  Once that was the asset tool, which doesn't use the assets, so all of them were shown as excluded although `dotnet build`
  compiled them. A project with Stride packages but without the Game project needs `<StridePlatform>Shared</StridePlatform>`; a test
  checks that.
- **A slot without a material is white in Game Studio,** and the `color` of the catalog isn't shown there either: the editor will apply
  it at runtime.

What happens with mistakes:

| Mistake | Build |
|---------|-------|
| Missing `.glb` | error with the path |
| Reference to a material that doesn't exist | error with its name |
| Slot name that differs between `.glb` and `.sdm3d` | **only a warning**, and the wrong material is drawn |
| Model missing in `RootAssets` | **nothing**; loading it fails |
| Two assets with the same name in one folder, such as `chair.sdm3d` and `chair.sdtex` | **nothing**; one gets another URL, `chair (2)`. In the trial it was the model |

## Normal maps

Measured 2026-12-25 with Stride 4.4.4 on the exported chair: maps that tilt every surface by 30 degrees to one side, and the brightness
of all its sides compared with the calculated one.

| Green up, as Blender makes it, imported with | Ordinary surfaces | Surfaces mirrored on the image |
|---|---|---|
| `InvertY: true`, Stride's default | **grooves become ridges** | right |
| `InvertY: false` | right | **grooves become ridges** |

- **Why:** the shader needs the tangent's fourth number, which says whether a surface is mirrored on the image. The model import writes only
  three, so all surfaces count as not mirrored. That is a bug of Stride, also in 4.4.5; its development version has a fix.
- **So for now:** `InvertY: false`, and no mirrored surfaces where there is a normal map. The asset tool sets the first and checks both.
- **After an update of Stride, measure again.** With the fix, `InvertY` probably has to be on, and mirrored surfaces are allowed. The place in the
  code is `NormalMaps` in the asset tool; existing `.sdtex` files have to be changed as well.
- **Not mirrored** means: seen from the front, the surface lies on the image as it is, at most turned. For opposite sides of a box
  U has to run in opposite directions. Several surfaces may share a place on the image if none is mirrored.
- **Slopes of at most 45 degrees**, as in `Docs/Stride/STRIDE-RENDERING.md`. With 128 pixels per meter a pixel is 8 mm wide, so a groove one
  pixel wide shows as about 2 cm.
- **Textures come in gradually** (streaming): in the first frames after loading they are blurred. Wait before taking a picture.
- In the `.blend`, the image goes through a Normal Map node and has the color space Non-Color.

## Specular, metal, roughness and ambient occlusion maps

Measured 2026-12-25 with Stride 4.4.4: the chair in materials made by the asset tool, compared pixel by pixel.

- **Import as `!GrayscaleTextureType`.** That gives plain numbers. As a color, 0.5 would become 0.21.
- **Such a texture has only a red channel.** So the specular map is the `Intensity` of `MaterialSpecularMapFeature`, and its `SpecularMap` is a
  constant gray of 8 % (0.313 in the file, because colors there are sRGB). As the `SpecularMap` itself the reflection would be red.
- **The scale fits:** a map of 0.25 looks the same as metalness 0, which reflects 2 %. The patterns on walls and floors have the same scale,
  and so has "Specular IOR Level" in Blender.
- **Nothing reflects without** `SpecularModel` (microfacet) and `MicroSurface` (glossiness). The tool adds them along with the map.
- **A roughness map** goes into the gloss map with `Invert` on, since Stride wants the opposite. A map of 0.7 looks the same as a gloss of 0.3.
- **A metal map** colors the reflection with the color image, as it should.
- **AO** of 0.5 halves the ambient light and leaves the sun alone (`DirectLightingFactor` 0, as for the patterns). `CavityMap` has to be null,
  otherwise it is an empty texture.
- In the `.blend`, the specular map goes into "Specular IOR Level" and the roughness map into "Roughness". For AO there is no input: its image is only in the file, not connected.

## Glow

Measured 2026-12-25 with Stride 4.4.4: the three lamps, in daylight and in Darkbox.

- An emissive image is a color texture in `MaterialEmissiveMapFeature`, and its `Intensity` a number. The image can only make the glow weaker.
- **The intensity has to be higher than it seems.** Tone mapping presses bright values together: in Darkbox, white glass with an intensity of
  2 looks gray where no lamp shines on it. With 5 it is at 238 of 255. Colors also get paler the stronger they glow.
- The glow lights nothing around it. A model that gives light casts no shadow, or its shade would keep the light inside.

Measured 2026-12-29 with the four lamps of `Home`, which glow by the number `glow` of the catalog instead of an image:

- **An intensity of 5 is too weak for a lamp close to a wall.** The wall beside it is lit so brightly that the glass looks gray. With 10 it still does: in Daylight the globe is at 233 of 255, and the wall beside it at 255. With 20 both are nearly white, but the bulb inside a pendant lamp still looks gray (249, 247, 242), because the cloth around it is lit even more brightly. With 40 it is white, so `glow` 1 stands for that, and milk glass has it. More changes only the streaks and the lens flare around small lamps such as the halogen, which get stronger with it. In Darkbox, and with 40 on one side also in Daylight, a globe seen from the front then merges with the lit wall behind it, as glaring lamps do.
- **Cloth needs far less:** 0.05, an intensity of 2. With more its weave and flowers fade.
- The inside of a shade is bright anyway, because the lamp lights it.
- Chrome needs a metalness of 1. With 0.8 it looks like white plastic beside a lamp.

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
- For a print over the color *(2027-01-02)*: `Operator: Over`, with the `!ComputeColor` on the left and the texture on the right. It uses the opacity of the texture, so that needs `PremultiplyAlpha: false`. The color is still set by `MaterialKeys.DiffuseValue`. The material stays opaque.

## Trying things out

Don't copy a Stride project together with its `obj/` folder to try something: the copy went on building the original's assets.
