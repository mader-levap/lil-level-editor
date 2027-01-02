# Pipeline: Blender + Claude -> Stride

General instruction on how to bring assets from Blender to Stride project.

Axes, units and the export format are settled and described in `Docs/Stride/STRIDE-BLENDER.md`.


## Main idea

**The theme catalog is the contract; Blender is where something is built to fit it.**

Levels are generated from the catalog, so it already says what a model has to be: its box, material slots, shelves, clear opening and so on. Nobody has to guess sizes. When model and catalog differ, the catalog is right and the model is wrong. To change a size, change the catalog first.

The editor can have several catalogs (see "Theme catalog" in `README.md`).

We will make two kinds of assets:
- **Placeholders** for testing and debugging (catalog `placeholder`). So a model is good enough when it is recognizable, fits the catalog and is cheap to make; polish isn't worth the time.
- **Actual assets**. The final game gets a catalog and a realizer of its own.

The theme catalog (`_assets.json` and the files `_assets-<name>.json` beside it) contains `description` fields that describe both general style and details about particular assets.

## Descriptions

The catalog says in words what numbers can't, in the field `description`: once for everything (style, level of detail, texture
sizes), and for each asset and material. References are links or paths from the root of the repository.

- A description may be missing or empty. Then Claude works out the look from the key, box, slots and general description.
- When that is impossible or too vague, or a description contradicts the numbers, Claude doesn't guess but reports it, so the
  description can be filled in. Nothing is modelled for that asset until then.
- Claude tells what it made up, so that it can be added to the description.

## Textures

**Textures are expected**: every material gets them, unless its description in the catalog says "no texture"
or similar. Then all of these are expected, unless the description says otherwise:

| Image | Ending | What it says |
|---|---|---|
| Color | `_color` | The color alone, without baked light or shadow. Light grays for shared materials, real colors for those of one model |
| Normal map | `_normal` | The relief, with green up as Blender makes it |
| Specular map | `_specular` | How strongly the surface reflects: black 0 %, white 8 %. For everything that isn't metal; most of it is at 0.2 to 0.5, wood at 0.2 to 0.25 |
| Metal map | `_metal` | Where the surface is metal: black no, white yes. Instead of the specular map, for surfaces with metal |
| Roughness map | `_roughness` | How blurred the reflection is: black a mirror, white completely matt. Wood is at 0.6 to 0.7, its joints at 0.9 |
| Ambient occlusion (AO) | `_ao` | How much ambient light gets there: white all, darker in grooves and where parts meet |

What glows, such as the shade of a lamp, gets one more image: `_emissive`, with the color it glows in and black everywhere else. It
isn't tinted, and it lights nothing: that is what `light` of the asset is for. The tool sets its intensity to 5; the flat
glowing colors of the editor have 2, which looks gray beside a lamp's own light. It can be changed in Game Studio. In the `.blend` it goes into "Emission Color" (strength 1).

- **Metalness can be a single number** when nothing is metal. The tool sets it to 0, so a wooden chair has a specular map and no metal map.
- **Specular or metal, never both:** a material of Stride takes only one of them. On a metal map, whatever isn't metal reflects 2 %.
- **Round metal needs `TintedEnvironment`,** or it gets a pale outline from the sky. In Game Studio it is "Environment (DFG)" in the specular model of the material. The tool sets it when it creates a material with a metal map; one that exists already keeps what it has. Where most of the surface isn't metal, set it back to Stride's default (`MaterialSpecularMicrofacetEnvironmentGGXLUT`), because the rest loses its reflection at flat angles.
- **Roughness can be a single number** for an even surface, such as glass or a smooth lacquer *(user's decision, 2026-12-25)*. Without an
  image the tool takes `roughness` from the `params` of the catalog, otherwise 0.7, to be changed in Game Studio. There it is called gloss and is the opposite, so 0.3.
- `brief` reminds of the images, and `check` and `export` list those that are missing. That is no error, because only a reader
  understands the description. Claude compares the two, and tells which images it left out and why.
- What lies on the same place of an image also shares its shadows. In the chair, top and bottom of the seat do.

## What is there already

- **The same axes.** Catalog and Blender both use meters, Z up and the front at +Y. Numbers can be copied 1:1: the box of
  `debug.ent.chair`, `[-0.25, -0.25, 0]` to `[0.25, 0.25, 0.9]`, is the box in Blender.
- **A field for the model.** `model` of an asset is a logical id, for example `props/home/tv_crt`, not a path.
- **Named material slots.** `materialSlots` of an asset says which material each slot of the model gets.
- **The asset tool** `LostInLimbo.LevelEditor.AssetGen`, for everything between catalog and Stride except modelling itself.
- **Claude's tools.** The Blender MCP server runs Python and takes pictures in Blender. The `lil-editor` MCP server reads
  the catalog, generates levels, moves the camera and takes screenshots.

## Steps

| # | Step | Who | What happens |
|---|------|-----|--------------|
| 1 | Brief | Claude | `brief <asset key>` shows numbers and descriptions (see [Descriptions](#descriptions)). Claude asks when they aren't enough, and sets `model` in the catalog. |
| 2 | Guides | tool | `new <asset key>` creates the `.blend` with box, pivot, front arrow, shelves, openings, needed walls, outline from above and light as lines, and the materials of the slots. Guides are never exported. |
| 3 | Model | Claude, user | Claude builds the model and checks pictures from several angles. The user corrects by hand. |
| 4 | Export | tool | `export <model id>` writes one `.glb` per model into its folder (see [Files](#files)), if it has no errors. |
| 5 | Assets | tool | Part of `export`: creates the Stride assets of a new model (see choice 1). Nothing to do for a changed one. |
| 6 | Check | tool | Part of `export`, and a command of its own: compares the model with the catalog (see [Checks](#checks)). |
| 7 | Look | Claude, user | `look <model id>` makes a picture of the exported model. Then build and start the editor, and take a screenshot in a level, from a place that `camera_views` gives, with both realizers: "Placeholder" shows the box. Back to step 3 if needed. |

## Files

`<theme>` is the folder of the catalog, such as `AdvPlaceholder` or `Home`.

| What | Where |
|------|-------|
| Blender files, the source | `Art/<theme>/Models/<model id>/` |
| Exported models and their textures | `LostInLimbo.LevelEditor.Game/Resources/Game/<theme>/Models/<model id>/` |
| Their Stride assets | `LostInLimbo.LevelEditor.Game/Assets/Game/<theme>/Models/<model id>/` |

**Assets mirror resources** *(user's decision, 2026-12-25)*: a file in `Resources/<path>/` has its Stride asset in `Assets/<path>/`.
Each model has a folder of its own, because it may consist of several files.

**`Art/` mirrors `Resources/Game/`** *(user's decision, 2026-12-25)*: what is exported to `Resources/Game/<path>/` has its Blender file
in `Art/<path>/`, at the root of the repository. So each model has its own `.blend`.

- **Only sources in `Art/` are in Git** *(user's decision, 2026-12-30)*: `.blend`, `.py`, `.js` and `.svg`. Pictures, also those of
  `look`, and the `.blend1` backups are ignored, so nothing that can't be made again may be only there.
- Building the editor doesn't need `Art/`: the exported files and the Stride assets are enough. The scripts for guides and export are in
  the asset tool.
- An export replaces only the files of its own model, and nothing in `Resources/` is deleted because its `.blend` is missing.

A model id is the path of that folder, and the files are named after its last part. For `props/home/tv_crt` in the theme `Home`:

| `Art/Home/Models/props/home/tv_crt/` | `Resources/Game/Home/Models/props/home/tv_crt/` | `Assets/Game/Home/Models/props/home/tv_crt/` |
|---|---|---|
| `tv_crt.blend` | `tv_crt.glb` | `tv_crt.sdm3d` |
| | `tv_crt_screen_color.png` | `tv_crt_screen_color.sdtex` |
| | | `tv_crt_screen.sdmat`, only for a material that no other model uses |

**A model's own material** is named after model and slot, like `tv_crt_screen` above. The asset tool makes it from the image and puts it into
the slot. Its texture has the real colors, so it isn't tinted; the `color` in the catalog is then only for the box that is drawn
without the model.

**The other images** of a material are named like the color image, with another ending instead of `_color`, for shared materials too:
see [Textures](#textures).

- The URL of the model follows from its id, so no table is needed: `Game/Home/Models/props/home/tv_crt/tv_crt`.
- **No two assets of a folder may have the same name,** also when their kinds differ: URLs have no extension. Stride then renames
  one of them without a word (`BLENDER-NOTES.md`). So only the model has the plain name, and everything else gets an ending.

**Shared materials**: identical materials are never duplicated. What more than one model uses is in
`Game/<theme>/Materials/<material id>/`, mirrored and named in the same way: `wood/door` is `Materials/wood/door/door.sdmat`
with textures such as `door_color.sdtex`.

- A material of the catalog names its Stride material in the parameter `material`, for example `"material": "wood/door"`. Several
  may name the same one. Without the parameter, a material keeps `color` and `pattern` as today.
- The `.sdm3d` of a model refers to the shared materials too, so it looks right in Game Studio.
- **Near-duplicates are avoided too**: `color` tints the Stride material, so materials that differ
  only in color, such as door and threshold, share one.
- The tint multiplies the texture. So shared textures are drawn in light grays, and `color` gives the hue. A brown texture tinted
  blue isn't blue but dark brown.

## Design choices

### 1. Models, materials and textures are Stride assets

The concern: Claude may have difficulties to create and update them. A trial showed that it works, but not every mistake is
reported (`BLENDER-NOTES.md`). So Claude doesn't write these files by hand; the asset tool does it:

- **It creates** the `.sdm3d` of a new model, with the slots in the order of the catalog, and its line in `RootAssets` of the
  `.sdpkg`. Without that line a model isn't compiled, and nobody says so. Shared materials get one too, because the editor will load
  them by their URL.
- **It updates as little as possible:** a changed shape needs no change of the asset. Only added, removed or renamed slots do.
  Ids never change, and settings made in Game Studio stay.
- **It writes with Stride's own serializer** (package `Stride.Assets.Models`), so files look as if Game Studio had saved them.
- **It can check only,** for tests: missing assets, assets without a source, slots that differ, models missing in `RootAssets`.

Materials are few and need an eye. The tool makes a first version (`material <material id>`), the user refines it in Game Studio, and from then
on the tool leaves it alone.

Price: each correction needs a build, and the editor must be closed for it. In the trial, a build took about 6 seconds.

### 2. The `.blend` file is the source, not Claude's script

If scripts were the source, corrections made by hand would be lost at the next run. The scripts that Claude uses for modelling are
kept next to the `.blend`, as an example and for families of similar things. But once a `.blend` was changed by hand, its script
isn't run again.

### 3. A model brings only its shape and slots

- Which material a slot gets comes from the catalog, so variants and themes keep working without new models. Shared materials in
  the `.sdm3d` are only what Game Studio shows.
- Texture coordinates are in meters (1 unit = 1 m), so repeated textures have the right scale.
- An exception are textures made for one model, such as a TV screen or the wood of a chair: those surfaces are laid out on the
  whole image, from 0 to 1. The materials are in the `.sdm3d`, and the editor takes them from there.

### 4. Checks live in one place

In the asset tool: as the command `check`, before each export, and as a test of its test project. Blender scripts don't repeat them, so
Claude and `dotnet test` can't disagree.

### 5. A model that is missing or wrong is replaced by today's drawing

With a warning in the log, once each time the level is drawn. Levels work with 1 finished model out of 40, and models can be made in any order.

### 6. Walls, floors and ceilings stay drawn in code

This works well. Models are for entities, openings and their parts, thresholds, dressings and features.

## What each kind of asset demands

All in the asset's own frame: Z up, front at +Y. The details are in `UNDERTAKING_04.md` of the library.

| Kind | Size | Pivot | Notes |
|------|------|-------|-------|
| `Entity` | `box`, from `min` to `max` | origin of the box's numbers | Things stand on `surfaces`: a shelf must be where the catalog says, or books float. Finished on all sides, except where a version for walls needs one: see "With and without walls" in `ASSET-GENERATION.md`. |
| `Opening` | `clear` plus `frame`, `depth` deep | lower −X corner of the frame's outline | Never scaled. In front of the wall, a door's sides reach down to the floor. Solid along the outer edge. A fixed pane (slot `glass`) is part of the model: flat, in the middle of the depth. |
| `EntityPart` (moving part, such as a sliding door or a drawer) | its box | where `movingParts` of its entity puts it; on the axis if it turns | Modelled closed. Its entity leaves the place free. |
| `OpeningPart`, moving (leaf) | its box | the hinge: `anchor`, and from there `hinge.offset`; for a door level with the front of the frame | A piece of its own, so the game can swing it. `hinge` also says about which axis and how far. |
| `OpeningPart`, casement of a window (tag `t.window.leaf`) | its box | the hinge, at the inner edge of its lip | Larger than the clear area: its lip lies on the inner face of the frame, the rest stands in the opening with a gap around it. With its glass: a flat pane in the middle of its depth, whose edges end 1 cm inside the bars. Its handle is a part of its own, only on the inside and without the tag `t.handle`. |
| `OpeningPart`, handle (tag `t.handle`) | its box | the hinge, like the leaf | One model for both sides of the leaf. Its box is far from the pivot, so that it swings with the leaf. |
| `OpeningPart`, `Through` (lining) | 1 m deep, scaled to the wall | middle of the wall | Three boards as wide as those of the frame. Its real proportions are those in a wall of 0.15 m. |
| `Seam` (threshold) | a cube of 1 m, scaled to the gap | lower corner of the gap at its −X end, middle of the wall: X and Z from 0 to 1, Y from −0.5 to 0.5 | A flat board without bevels. Its texture coordinates fit the real size. Strips between floors are seams too, but drawn in code. |
| `OpeningPart`, `Through` (inner sill) | its box, for a wall 1 m thick | lower −X corner of the frame's outline, middle of the wall | From inside the frame to a little in front of the wall. Its real proportions are those in a wall of 0.3 m. |
| `Dressing` | its box | `anchor` in the clear area, on the wall's surface | Stretched axes run from 0 to 1. |
| `Feature` | its box | origin of the box's numbers | Stairs and ladders. The number of steps follows the height, so a stretched model looks wrong: drawn in code for now. |

## Checks

| Check | Result |
|-------|--------|
| The model has a Stride asset in the mirrored folder, listed in `RootAssets` | error |
| No two assets of a folder have the same name | error |
| The Stride material that a material of the catalog names exists | error |
| Every `wear` of a material is in `wearSets`, and each set there has its three images, square and with its `textureSize` | error |
| It can be tinted: its diffuse color is texture times color, or a plain color | error |
| Slots of catalog, `.sdm3d` and `.glb` are the same (Stride only warns) | error |
| The model's bounds are the catalog's box, within 5 mm. Frames without a lower edge may reach further down | error outside the box, warning when smaller |
| Textured surfaces have texture coordinates | error |
| A material uses all images that are there for it, not both a specular and a metal map; all but the color are imported as plain numbers | error |
| With a normal map, no surface is mirrored on the image, and the texture is imported with `InvertY` off | error |
| Normals are there and of length 1; no triangles without area | error |
| No flipped faces and no pieces that are inside out: Stride doesn't draw backs, so there would be holes | error; warning for a piece with open edges, which may be meant so |
| The model has a triangle budget, from a tag or of its own (`meta` in the catalog). Only for catalogs with a `triangleBudget`, also before the model exists | warning |
| It has no more triangles than that | warning |
| Each color image has the size that the asset wants, width and height (`textureSize`). Also for stretched models. Images of shared materials must also lie on the model in meters | warning |
| Without that, the color image of each slot has the resolution that the catalog wants (`textureRes`), at most 1.5 times finer or coarser, as an average over the slot's surfaces, hidden ones too. Not for stretched models. Where the material has a `repeat`, this says nothing, so the asset needs a `textureSize` | warning |
| The file holds nothing else: guides, cameras, lights, animations | warning |

It also lists size and pixels per meter of each color image, and the images that a material lacks (see [Textures](#textures)), and warns about models and materials that nothing uses, assets that name a model without a file, and files with the wrong name. Assets
that share a model must have the same box and slots.

## What the editor needs

1. **Materials:** *done 2026-12-25.* Each slot gets the first of these that is there:
   1. The shared Stride material that the catalog's material names (parameter `material`): a copy tinted with `color`, one for each color.
   2. The model's own material, as it is. Not when a variant replaces the material of that slot.
   3. A flat `color`. It glows for things that give light.
2. **Drawing:** *done 2026-12-25.* "Advanced placeholder" draws the models of entities, frames of doors and windows, their parts, thresholds, curtains and locks.
   - A model isn't used when it is missing in the compiled assets, has another number of slots than the asset, or sticks out of the
     asset's box by more than 5 mm. A frame or part without a box in the catalog isn't measured in the editor, only by `check`.
   - **Glass of windows** is a slot of the model like any other, with a transparent shared material. Only simple shapes get a pane drawn in code, with the `opacity` of the catalog. Walls, floors, stairs and ladders are drawn in code too.
   - **`pattern` isn't used on models,** because it works only on the rectangles of walls and floors. For wood and the like, a model
     needs a shared material or one of its own.
   - The models of lamps cast no shadow, or they would block their own light.
   - A changed model needs a build and a restart of the editor.
3. **Gallery:** all assets side by side in one scene, each model next to its box. For the user and Claude alike.
4. **MCP tool** for the gallery. The rules for tools in `AGENTS.md` apply.

## Working together in Blender

- One `.blend` per model, in the model's folder in `Art/` (see [Files](#files)).
- Claude looks at the scene first and asks before changing or saving a file with unsaved work in it.
- Claude doesn't delete or replace objects made by the user without asking.
- Modifiers and transforms are applied by the export and stay in the `.blend`.
- What belongs to the model is in the collection `Model`. Helpers in it, such as cutters, are disabled for rendering.
- Only what is saved is exported.
- Lessons learned go to `BLENDER-NOTES.md`.

## Risks

- **Claude's modelling** is good for furniture, frames and other hard shapes, weak for organic ones and in judging style. The general description helps, best with two or three reference pictures.
- **Not tested yet:** rigged models.
- **Normal maps depend on a bug of Stride 4.4.4:** after an update they have to be measured again ("Normal maps" in `BLENDER-NOTES.md`).
- **Game Studio open at the same time:** it may write the same files, above all the `.sdpkg`. To be tried.
- **Lost Blender files:** only what is committed is safe, and Git keeps the whole file for each version. From the `.glb` a model can be
  imported again, but without its modifiers.
