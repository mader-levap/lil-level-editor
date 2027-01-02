# AssetGen

Command line tool that makes assets of the level editor: from the theme catalog to a Blender file with guides, and from there to a `.glb` with its Stride assets, with checks. The way of working around it is in `Docs/Blender/BLENDER-PIPELINE.md`.

Run it anywhere in the repository:

```bash
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- <command>
```

| Command | What it does |
|---|---|
| `brief <asset key> [--json <file>]` | Shows all the catalog says about the model of an asset: box, pivot, triangle budget, size or resolution of textures, surfaces, clear area, outline from above, light, descriptions, related assets, and for each slot its materials in all looks, other models that use them, and whether they have to be shared. It lists the colors of a color set and the pictures of a texture set. `--json` writes it for the Blender scripts. |
| `new <asset key>` | Creates the `.blend` in `Art/`, with one material for each slot and with guides: lines that show box, pivot, front, surfaces, clear area, needed walls, outline from above and light. The asset has to name its `model` in the catalog. An existing file is never overwritten. |
| `export <model id>` or `export --all` | Exports the saved `.blend` to a `.glb`, then runs `light` if it is a lamp with a shade, and `assets` and `check` for it. A model with errors isn't exported, and the old `.glb` stays. |
| `look <model id> [--out <file.png>]` | Renders the exported `.glb` from four sides into one picture, with its textures, or the colors of the catalog where it has none. Of a color or texture set it shows the first one: `<name>_look.png` next to the `.blend`, or where `--out` says. Flipped faces show as holes, as in Stride. Only the color images are shown, no relief, reflection or occlusion. |
| `material <material id>` | Creates the first version of a shared material, with the images that are in its folder in `Resources/`: `<name>_color.png` and those of the table below. With an `opacity` in the catalog it is transparent, with `frost` it also blurs what is behind it, and `roughness` and `metal` there stand in for missing images. With `glow` it glows in its own color, and with `repeat` its images cover that many meters instead of 1. From then on it belongs to Game Studio. |
| `light <model id>` or `light --all` | Makes the pictures of the light that gets out of a lamp with a shade (see below), unless they are up to date, with their textures. `export` does it too. |
| `assets [--dry-run]` | Creates missing Stride assets, adjusts the slots of models, gives empty slots their material, and adds lines to `RootAssets` of the `.sdpkg`. Always also creates the missing textures of patterns and damage (see below). `--dry-run` only lists the changes. |
| `check` | Checks whether catalog, exported models and Stride assets fit together, and lists the color images with their size and pixels per meter, and the images that materials lack. Also checks the textures of patterns and damage. Warns about too many triangles, a missing triangle budget, and textures that have the wrong size or are much too fine or coarse. For a texture set, the image must have the size the catalog says, its pictures must not overlap, and the model must not show anything beside them. Changes nothing. A test runs it too. |

All commands have the options `--root <root of the repository>` and `--catalog <folder>`, for example `AdvPlaceholder`. The second is needed once there are several catalogs, except for `assets` and `check`, which then take all.

The exit code is 0 without errors, 1 with errors and 2 for a wrong call.

## A new model

1. Set `model` of the asset in the catalog (`_assets.json`, or the file `_assets-<name>.json` that has the asset), for example `"model": "props/debug/chair"`.
2. `new debug.ent.chair`
3. Model it in the collection `Model`, inside the box of the guides, and save.
4. `export props/debug/chair`
5. `look props/debug/chair`, and open the picture.

## A texture for one model

A material that only one model uses belongs to the model and is made from an image:

1. Save the image as `<model>_<slot>_color.png` next to the `.glb`, for example `chair_body_color.png`.
2. Lay the model out on it in Blender, and let the material there show the image. The export leaves the image out.
3. `export` (or `assets`) creates `chair_body_color.sdtex` and `chair_body.sdmat`, and puts the material into the slot `body`.

The catalog may not name a shared material (`material`) for that slot. The image has the real colors: the editor won't tint it.

The other images have the same name with another ending. Which ones are expected is in "Textures" in `BLENDER-PIPELINE.md`.

| Ending | Image | Without it |
|---|---|---|
| `_normal` | Normal map, with green up as Blender makes it | flat |
| `_specular` | Reflection of what isn't metal, 0 to 1 for 0 to 8 % | 2 % |
| `_metal` | Metalness, 0 to 1; not together with `_specular`, since Stride takes only one of them | the number 0, not metal, or `metal` of the catalog |
| `_roughness` | Roughness, 0 (mirror) to 1 (matt) | the number 0.7, in Game Studio a gloss of 0.3 |
| `_ao` | Ambient occlusion, 1 for no shadow | none |
| `_emissive` | The color it glows in, black where it doesn't. Only for what glows, such as lamps | no glow, or `glow` of the catalog |

They get into the material too, also when that exists already without them; what was set there in Game Studio stays. Shared materials take `<name>_normal.png` and so on in the same way.

A new material with a `_metal` image or a `metal` above 0 in the catalog also gets `TintedEnvironment`, so that round metal has no pale outline from the sky. One that exists already keeps what it has.

Every shared material also gets `WearFeature`, which lets the editor damage it, also when it exists already. Transparent ones get `GlassWearFeature` instead, because dirt also has to change how much shows through. One with `glow` in the catalog gets `GlowingWearFeature`, which does both, also when it is transparent. One that glows by an `_emissive` image gets none of them: that glow and `WearFeature` need the same place in the material. If such an image is added later, the glow takes that place.

An opaque shared material without a normal map gets a flat relief instead, also when it exists already: the shader of the damage needs one, and the editor would end without it.

Transparent materials with `frost` in the catalog get `FrostFeature` in the same place, also when they exist already.

No surface with a normal map may be mirrored on the image, because Stride would turn its relief around; `check` finds such surfaces.

## Patterns of walls and floors, and images of damage

The images in `Resources/Game/<theme>/Geometry/` and `Resources/Game/Wear/<set>/` belong to no model. The editor loads their textures by name, so each needs an asset and a line in `RootAssets`. After adding an image, run `assets`; after changing one, only build. Patterns may be grouped in subfolders of `Geometry/`, as those of Home are by material; the paths are in `SurfacePatterns.cs`.

| Image | Type of the texture |
|---|---|
| `Geometry/X.png`, `Wear/<set>/<set>_color.png` | color |
| `Geometry/X_N.png`, `Wear/<set>/<set>_normal.png` | normal map with green up |
| `Geometry/X_R.png`, `X_AO.png`, `X_S.png`, `X_M.png` | grayscale |
| `Wear/<set>/<set>_mask.png` | color without sRGB, not compressed, because its channels are independent numbers |

`check` finds images without an asset, assets without an image, and textures of the wrong type. `assets` never changes a texture that exists.

## Pictures of a lamp's light

The editor lets a lamp shine through a picture, so that the pattern of its shade appears on the walls. A lamp needs one if its light shines in all directions (`Point`) and one of its materials has a `lightThrough` between 0 and 1 in the catalog. Which numbers there are is in "Lampshades" in `Docs/Blender/ASSET-GENERATION.md`.

- The files are next to the `.glb`: `<model>_light.png` for the asset itself, `<model>_light_1.png` for its first variant, and so on.
- A picture goes once around the lamp from left to right, beginning at +X toward +Y, and from straight down (top row) to straight up. It is always 512 × 256 pixels. Only the ratios of its values count. Its opacity says which share of the light in a direction comes out of the open ends of the shade; the editor dims only the rest when the shade is damaged.
- `Blender/light.py` sends a ray from the light through each pixel. Slots with `castsShadow` are left out, because the editor draws their real shadow.
- **A picture gets old** when the model, the light, the numbers or an image of the materials change. The PNG has a text with a checksum of all that (`LightPictureJob`), and `check` compares it. When `light.py` changes, raise `Version` there.
- The texture isn't compressed, streamed, made smaller or multiplied by its opacity, since the editor reads its pixels itself. `check` wants that too.

## Blender

- Blender is the newest version in `C:\Program Files\Blender Foundation`, or what the environment variable `LIL_BLENDER` names (the path of `blender.exe`). It runs without a window; an open Blender isn't touched.
- **Only what is saved is exported.** Changes that aren't saved yet in an open Blender are not.
- Everything in the collection `Model` is exported, as one object with modifiers and transforms applied. Objects disabled for rendering are left out; use that for helpers such as cutters.
- `Blender/guides.py` also works in an open Blender, for example after a box changed in the catalog. How is written at its beginning.

## Rules

- Ids of assets never change, and neither does anything set in Game Studio, except the slots of a model, `WearFeature` where glow takes its place, and a flat relief where a material that can be damaged has none. A slot that has a material keeps it; only an empty one is filled. New and empty slots with a transparent material cast no shadow.
- Files that Stride can't read completely are refused, because saving them would lose something.
- Don't run it while the editor is being built: Stride may take the new files for already compiled ones (`BLENDER-NOTES.md`).

## Code

| Folder | Content |
|---|---|
| `Commands/` | One class for each command |
| `Repo/` | Ids, paths and URLs |
| `Catalog/` | What the catalog says about a model |
| `Glb/` | Reader for `.glb` files |
| `StrideAssets/` | Reads and writes Stride's files with Stride's own serializer; the only place with its types |
| `Checks/` | Checks of a model file and of the whole repository |
| `Blender/` | The scripts, and how Blender is started |

The project has no reference to the Game project, so it also works while that has wrong assets. Materials can hold settings that are classes of the editor, so far `TintedEnvironment`, `WearFeature`, `GlowingWearFeature`, `GlassWearFeature` and `FrostFeature`. The tool has to know them to read such a material: their files are linked in the `.csproj`. Without that, `check` says "Could not deserialize object of type …".
