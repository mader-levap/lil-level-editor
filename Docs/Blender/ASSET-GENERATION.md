# Asset generation

How to get from an entry of `_assets.json` to a finished 3D model with textures.

**The catalog is the contract.** Size, pivot, front and material slots come from it. Where a model differs, the model is wrong. Finished example for everything below: the theme `AdvPlaceholder`.

Read before the first asset:

- `Docs/Blender/BLENDER-PIPELINE.md` - way of working, textures and their values, what each kind of asset demands, checks.
- `Docs/Blender/BLENDER-NOTES.md` - Blender from scripts, normal maps, glow, known traps.
- `Docs/Stride/STRIDE-BLENDER.md` - axes, units, export format.
- `LostInLimbo.LevelEditor.AssetGen/README.md` - all commands of the asset tool.

## Where things are

`<theme>` is the folder of the catalog. The id of a model is a path such as `props/debug/chair`; its last part, `<name>`, also names the files.

| What | Where |
|---|---|
| Catalog | `LostInLimbo.LevelEditor.Game/Resources/Game/<theme>/Catalog/_assets.json` |
| Blender file, the source of the model | `Art/<theme>/Models/<model id>/<name>.blend` |
| Exported model and its own images | `LostInLimbo.LevelEditor.Game/Resources/Game/<theme>/Models/<model id>/` |
| Images of shared materials | `LostInLimbo.LevelEditor.Game/Resources/Game/<theme>/Materials/<material id>/` |
| Stride assets of both | the same paths, with `Assets/` instead of `Resources/` |

- **The catalog of `Home` is a copy.** Change it in `../lil-level-gen/Catalog/Home/`, then copy it as described in "Theme catalog" of `README.md`. Tell the user, since that is another repository. The catalog of `AdvPlaceholder` is edited in place.
- `Art/` is gitignored. Nothing that others need may be only there, and in a clone the examples in it are missing.

## Reading an entry

`brief <asset key>` shows all of it that matters for the model, also the materials of variants and which other models use the same ones. It leaves out what only places things in a level. Exact definitions are in the comments of `ThmAsset` and its neighbours, in `../lil-level-gen/LostInLimbo.LevelGen/Data/Theme/Assets/`.

| Field | What it means for the model |
|---|---|
| `description` of the catalog | Style of the whole theme. |
| `meta` of the catalog | `triangleBudget`: most triangles a model should have, by tag; tags match exactly, and the highest number counts. It is a limit, not a target (see "Rules"). `textureRes`: pixels per meter of all textures, along each side; the size of an image follows from that of the model. |
| `meta` of an asset | Exceptions for this asset. `triangles`: comes before the budget of the tags. `textureSize`: longest side of its color images in pixels, for all slots and looks; `textureRes` of the catalog doesn't count then. When assets share a model, the highest number counts. `brief` has worked it all out and says where it comes from. |
| `description` of asset and material | What it looks like. When it contradicts a number, the number is right; report it. |
| `kind` | Which rules apply: "What each kind of asset demands" in `BLENDER-PIPELINE.md`. |
| `model` | Id of the model. Assets with the same id share one model, which has to suit all of them. |
| `box` | Outer size, in meters around the pivot, which is at 0, 0, 0. Everything stays inside, also handles and knobs. |
| `clear`, `frame`, `depth`, `frameProtrusion` | Give the size of openings, and of their parts without a `box`. `brief` has worked it out. |
| `topDown` | The outline seen from above, simplified for drawn plans. A strong hint for the shape, but nothing checks it; box and description count more. |
| `surfaces` | Where other things stand on it. Real, flat faces have to be exactly there, with free space above. |
| `restFaces` | Sides on which it may lie. These have to look right and be flat enough. |
| `stretch` | Axes along which the model is scaled. Nothing on them may look wrong when stretched. |
| `materialSlots` | Names and order of the slots. Every face belongs to one of them. |
| `variants` | Other looks: they only replace materials, by slot. So there is one shape for all looks, also for worn and broken ones. |
| `components`, `parts`, `mirror` | Back, lining, leaf and handle of a door, joined openings and mirrored twins are assets of their own. Don't model them into this one. |
| `light` | Position, color and direction of the light. It isn't part of the model and may be outside of it. What glows, such as a shade, should look as if the light came from it. |
| `innerBox` | The part of the box that stays out of walls. What lies between it and `box` may disappear in a wall. |
| `mapCollisions`, `clearance`, `occupancy`, `mount` | Only for placing things in a level. They aren't the size of the model, but `mount` tells which side nobody sees. |
| `tags` | Hints for the look, such as `c.soviet` (style) or `w.worn` (wear). |

## What gets a model

Only an entry that names a `model`. When it is missing, look at the description first: walls, floors, fillers, seams, stairs and ladders are drawn in code and get none. For anything else, propose an id.

**Windows** consist of several models, one for each size in the catalog:

- **Glass is never modelled.** The editor draws a flat pane for the slot `glass` of an opening or its part, and `brief` leaves that slot out. Leave a hole, and let the bars around it hide the edges of the pane.
- **What opens is a part of its own** (casement, tag `t.window.leaf`), with its pivot at the hinge, and so is its handle. A casement stays in the outer half of the frame, and its edges narrow a little toward the front. So it doesn't cut into the frame when it opens inwards.
- **An inner sill** is stretched along Y to the thickness of the wall (`Through`, `stretch: "Y"`). Give it its real proportions for a wall of 0.3 m.
- All of them are made by one script, `Art/Common/window_parts.py`, from the sizes in the catalog. A new size needs an entry there, `new`, a run of the script and `export`.

## Choosing materials

Decide this for each slot before modelling, because texture coordinates depend on it. `brief` says for each slot which kind it needs and why.

| Slot | Material | Images and texture coordinates |
|---|---|---|
| Its material is used by several models, or a variant replaces it | **Shared**: the material in the catalog names it, `"params": { "color": "#966437", "material": "wood/plain" }` | Seamless, in light grays, tinted by `color`. Coordinates in meters. |
| Only this model uses it, and no variant replaces it | **The model's own**: files are named `<name>_<slot>_color.png` and so on | Real colors, not tinted. Laid out from 0 to 1. |
| The description says that it is plain or has no texture | None | The flat `color` of the catalog. |

- **An own material is not used for a variant that replaces that slot:** it gets a flat color instead. So slots with variants need shared materials, in the base look and in every variant. In `Home` that is nearly every slot.
- Materials that differ only in color share one. One that also differs in relief or pattern (worn, torn, cracked) needs images of its own, and so its own shared material.
- `pattern` works only on walls and floors. On models it does nothing.

Making a shared material: put the images into its folder in `Resources/`, run `material <material id>`, set `material` in the catalog, then run `assets`. In this order, because `check` reports a catalog that names a missing material as an error.

## Steps for one asset

With several catalogs, all commands but `assets` and `check` need `--catalog <theme>`. The example is a chair:

```bash
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- brief debug.ent.chair --catalog AdvPlaceholder
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- new debug.ent.chair --catalog AdvPlaceholder
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/chair --catalog AdvPlaceholder
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- look props/debug/chair --catalog AdvPlaceholder
```

1. **Read** the entry, its materials and the description of the catalog. A missing description is fine when key, box and slots make the look clear. When it is too vague or contradicts itself, stop and report it; don't guess.
2. **Materials:** decide them, and make the shared ones that are missing.
3. **`new`** creates the `.blend` with the slots and with guides: lines for box, pivot, front, surfaces, clear area, outline from above and light. Guides are never exported. It takes the asset key; `export` and `look` take the model id.
4. **Model** in the collection `Model`, inside the box of the guides. No mirrored texture coordinates where there is a normal map. Put own images next to where the `.glb` goes, then save the `.blend`.
5. **`export`** writes the `.glb` and its Stride assets and checks them. Repeat until there are no errors.
6. **`look`** renders the model from four sides. Open the picture and compare it with the description.
7. **In the editor:** build, start, and take a screenshot in a level, from a place that `camera_views` gives, with both realizers. "Advanced placeholder" shows the model, "Placeholder" its box.

For many assets: shared materials first, then one asset as a sample of the style for the user to judge, then the others in groups that belong together.

## Examples

In `Art/AdvPlaceholder/`, below `Models/` unless said otherwise. Most folders also hold the script that built the model.

| For | Look at |
|---|---|
| Furniture with a shared, tinted material | `props/debug/table`, `props/debug/wardrobe` (two slots) |
| Furniture with images of its own | `props/debug/chair` |
| Compartments that match `surfaces` | `props/debug/bookcase` |
| Similar things made by one script | `props/debug/books` |
| Round parts | `props/debug/vase` |
| Glowing parts | `props/debug/lamps` |
| Cloth that is stretched | `props/debug/curtain` |
| Parts of a door, with the pivot at the hinge | `doors/debug/leaf`, `doors/debug/handle` |
| Windows | `windows/debug`; with casement, handle and sill in `Art/Home/Models/windows/home` |
| Drawing the images of a shared material by script | `Materials/wood/plain`, `Materials/metal/plain` |

`props/debug/parts.py` has helpers for such scripts: turned parts, bars, finishing and storing.

Take the way of working from these examples, not their style. The style is in the description of each catalog.

## Rules

- **The triangle budget is a limit, not a target.** Use as many triangles as the shape needs and no more: a tag covers simple and complex things alike, so a plain board stays far below the number that a towel rail with the same tag may need. Never add triangles only because the budget has room for them.
- Never write or edit `.sdm3d`, `.sdmat` and `.sdtex` files by hand; see "Assets and Game Studio" in `AGENTS.md`.
- Never change a size in the catalog to make a model fit. If the size itself is wrong, ask.
- **The `.blend` is the source.** Scripts that build a model are kept next to it, but once the `.blend` was changed by hand, don't run its script again: the changes would be lost.
- Ask before changing a `.blend` that the user has worked on.
- Don't run the asset tool while the editor is being built.
- Don't use downloaded models or images without asking. No brands.

## When it is done

- `export` and `check` report no errors.
- They don't warn about triangles or textures either. If a model really needs more, propose an exception in the `meta` of its asset instead of leaving the warning. When there is no budget, propose a tag that has one. With a `textureSize`, look at the pixels per meter that both print too: a number far from what the size of the model suggests means that it is badly laid out on its image.
- The picture of `look` and the screenshot from a level were really looked at.
- `dotnet test LostInLimbo.LevelEditor.AssetGen.Tests` passes.
- The user was told what was made up because no description said it, which images were left out and why, and which warnings remain.
