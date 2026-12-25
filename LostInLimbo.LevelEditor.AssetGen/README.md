# AssetGen

Command line tool that makes assets of the level editor: from the theme catalog to a Blender file with guides, and from there to a `.glb` with its Stride assets, with checks. The way of working around it is in `Docs/Blender/BLENDER-PIPELINE.md`.

Run it anywhere in the repository:

```bash
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- <command>
```

| Command | What it does |
|---|---|
| `brief <asset key> [--json <file>]` | Shows all the catalog says about the model of an asset: box, pivot, slots, surfaces, clear area, descriptions. `--json` writes it for the Blender scripts. |
| `new <asset key>` | Creates the `.blend` in `Art/`, with guides and one material for each slot. The asset has to name its `model` in the catalog. An existing file is never overwritten. |
| `export <model id>` or `export --all` | Exports the saved `.blend` to a `.glb`, then runs `assets` and `check` for it. A model with errors isn't exported, and the old `.glb` stays. |
| `material <material id>` | Creates the first version of a shared material, with the texture `<name>_color.png` if that is in its folder in `Resources/`. From then on it belongs to Game Studio. |
| `assets [--dry-run]` | Creates missing Stride assets, adjusts the slots of models and adds lines to `RootAssets` of the `.sdpkg`. `--dry-run` only lists the changes. |
| `check` | Checks whether catalog, exported models and Stride assets fit together. Changes nothing. A test runs it too. |

All commands have the options `--root <root of the repository>` and `--catalog <folder>`, for example `AdvPlaceholder`. The second is needed once there are several catalogs, except for `assets` and `check`, which then take all.

The exit code is 0 without errors, 1 with errors and 2 for a wrong call.

## A new model

1. Set `model` of the asset in `_assets.json`, for example `"model": "props/debug/chair"`.
2. `new debug.ent.chair`
3. Model it in the collection `Model`, inside the box of the guides, and save.
4. `export props/debug/chair`

## Blender

- Blender is the newest version in `C:\Program Files\Blender Foundation`, or what the environment variable `LIL_BLENDER` names (the path of `blender.exe`). It runs without a window; an open Blender isn't touched.
- **Only what is saved is exported.** Changes that aren't saved yet in an open Blender are not.
- Everything in the collection `Model` is exported, as one object with modifiers and transforms applied. Objects disabled for rendering are left out; use that for helpers such as cutters.
- `Blender/guides.py` also works in an open Blender, for example after a box changed in the catalog. How is written at its beginning.

## Rules

- Ids of assets never change, and neither does anything set in Game Studio, except the slots of a model.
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

The project has no reference to the Game project, so it also works while that has wrong assets.
