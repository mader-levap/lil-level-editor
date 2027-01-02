# Lost in Limbo level editor

This is a level generator front-end, editor and viewer for a future game codenamed Lost in Limbo.

## Stack

- **Language**: C#
- **Game engine**: Stride 4.4.4, Direct3D 12
- **Other**:
  - **UI library**: Gum 2026.12.2.1

### How to update engine

First download new version in Stride Launcher.

In `LostInLimbo.LevelEditor.Game.csproj` and `LostInLimbo.LevelEditor.AssetGen.csproj` update all `<PackageReference>` that have `Include="Stride.*"` to new version. Then rebuild from scratch, run tests, run application.

"From scratch" means: delete the `obj/` folders of all projects and `Bin/Windows/<Configuration>/`, then build. Do the same after changing the graphics API.

### Graphics API

Stride runs on **Direct3D 12**, set by `StrideGraphicsApi` in the root `Directory.Build.props` (shared by all projects). Direct3D 11 is not used: there Gum's Skia drawing has to go through ANGLE (OpenGL ES translated to D3D11), which crashes.

Direct3D 12 needs a **Gum.Stride preview**, because the newest stable Gum.Stride (2026.11.2.1) supports only Direct3D 11. When updating Gum.Stride, move to a stable release once one supports Direct3D 12, and check that the editor still runs on Direct3D 12.

## Commands

All commands must be issued from the root directory.

Build application:

```bash
dotnet build LostInLimbo.LevelEditor.slnx
```

Building the Game project also runs the **Stride asset compiler**; asset errors surface here, not only at runtime.

Run tests:

```bash
dotnet test LostInLimbo.LevelEditor.slnx
```

Make and check models and other assets (see `LostInLimbo.LevelEditor.AssetGen/README.md`):

```bash
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- help
```

Start application:

```bash
dotnet run --project LostInLimbo.LevelEditor.Windows
```

Open **Stride Game Studio** (the asset/scene editor):

```bash
stride studio
```

## Maps

Generated maps can be saved and loaded through **Esc → Maps**: the Export tab writes the current map, the Import tab replaces it with a saved one. Map files have the `.lilmap` extension and go to `%LOCALAPPDATA%\LostInLimbo\LevelEditor\Maps\` by default. The panel opens in the directory shown last, with the map imported last already chosen in the Import tab if it is still there (both are kept in the editor settings, section `maps`). That map is also loaded when the editor starts, while the camera and the generation forms stay as the last session left them; if it can't be loaded, a notice tells why and it is forgotten. Files also keep the seed, the generation settings and the theme catalog. Importing fills the generation forms with the settings, picks the map's catalog there if the editor has it, and draws the level with the catalog in the map. A map saved while its generation was paused is imported as paused: **Start** or **Step** continues it. A file written by an older version of the library may not import after an update.

## Theme catalog

What new levels are made of (boundary types, materials, assets and themes) is said by a theme catalog. The editor can have several; the one for new levels is picked in the level generation panel ("Theme catalog") and saved with the other values of the form. There are two:

| Name | Id | Folder | Builders | What it is |
|---|---|---|---|---|
| Placeholder | `placeholder` | `AdvPlaceholder` | `placeholder` | For testing and debugging. The default. |
| Home | `home` | `Home` | `room.bathroom`, `room.toilet` | The library's real theme, as far as it is built. |

Each catalog is a folder of JSON files, `LostInLimbo.LevelEditor.Game/Resources/Game/<folder>/Catalog/`:

- `_assets.json`: the catalog's `id`, boundary types, materials and assets. Every catalog has this file.
- `_assets-<name>.json`, any number of them: more of the same, so that no file gets too long (see below).
- `_degeneration.json`: what degeneration does to every theme.
- One file per theme, named after its key, such as `debug.json` or `home.json`.

Only files that themes share begin with `_`, so every other file is a theme. Any other name with `_` is an error, because it is probably misspelled.

**Splitting `_assets.json`** only makes editing easier: all its files have the same format, every field in them may be left out, and the result is as if they were one file. Entries may refer to entries of other files, and may be moved between them freely. Nothing is ever overwritten: a key that is in two files is an error, and so are two files with `id`, `description` or `meta`. A new file needs no code. "Home" has these:

| File | What is in it |
|---|---|
| `_assets.json` | `catalogVersion`, `id` and `description` |
| `_assets-helpers.json` | `meta`, `boundaryTypes`, `colorSets`, `textureSets` and `wearSets` |
| `_assets-common.json` | Materials and assets for many themes: markers and basic materials, such as glass, chrome and ceramic. Their keys begin with `shared.`, those of graph markers with `debug.` |
| `_assets-home.json` | Materials and assets of the theme `home` |

The catalog also describes how things look, for whoever makes the models and textures (see `Docs/Blender/BLENDER-PIPELINE.md`). The texts are in the field `description`:

- below `id`: what holds for everything, such as style, level of detail and texture sizes;
- in every material and asset: what it looks like. It may name references, as a link or as a path from the root of this repository.

Every description may be missing or empty. Levels don't depend on them. Sizes, pivots and slots are said by the other fields, which count when a description contradicts them.

The id is saved in every level made from the catalog. It says which realizers can draw the level (see [Notes](#notes)), so it must never change.

**"Home" is a copy.** Its source is `Catalog/Home/` in the library's repository, so change it there and copy it by hand. From the root of this repository, with both side by side:

```bash
cp ../lil-level-gen/Catalog/Home/*.json LostInLimbo.LevelEditor.Game/Resources/Game/Home/Catalog/
```

After renaming or removing a file there, delete the old one here too: the command doesn't, and its entries would then be in two files.

The copy must fit the version of the library that the editor uses: a newer catalog may hold fields which that version doesn't know.

**Builders** are the parts of the library that make rooms, and each needs certain entries in the catalog. The library doesn't tell which builders it has, so the editor keeps a list for each catalog, `Builders` in `ThemeCatalogs.All`. A new builder of the library needs its entry there; the first one is the default.

All files are in the library's catalog format. The build copies them to `LevelContent/<folder>/Catalog/` next to the `.exe`. The editor reads a catalog there once, when it is first picked (`Services/LevelGen/CatalogLibrary.cs` and `CatalogFiles.cs`); the one picked last is read at startup. So to change the catalog, edit the files in the project, then build and restart. The build doesn't delete copies: after renaming or deleting the file of a theme, delete its copy under `Bin/` too, or the theme stays.

When files of the picked catalog are missing or wrong, a panel in the middle of the 3D view says so, and the status log lists the problems, with file and line where possible. No new level can be generated then, and no level is shown, imported ones neither. Everything else works: maps can be imported and exported, and a paused map can be continued, because maps bring their own catalog. The level appears as soon as a catalog without problems is picked. Corrected files are read after a restart.

To add a catalog: create its folder with the files, give it an id of its own, and add it to `ThemeCatalogs.All` (`Services/LevelGen/ThemeCatalogs.cs`) with the builders that can use it. The build copies the files of every folder by itself. When the catalog lacks something a builder needs, the start is refused, and the status log names the missing entry.

A new version of the library may ask for more entries. A test (`CatalogFilesTests`) generates levels from every catalog of the editor with each of its builders and fails when an entry is missing. Most other tests that need a catalog use the one of "Placeholder" (`TestCatalogs.Placeholder`).

## Config override

"Config override" in the level generation panel replaces parts of the configuration that the library makes from the properties. It counts only while "Active" is ticked. Without it the library picks the graph builder, and the map starts with the first builder of the picked catalog: "Placeholder" gives a small room, "Home" a bathroom.

**Graph** is about the level graph, the plan of the level. Its builder is left to the library with "automatic".

**Map** says what the map, the level itself, starts with. Everything may be left open:

| Field | Values | Left open |
|---|---|---|
| Builder | Builders of the picked catalog. | The first one. |
| Size | Cells along X, Y and Z (up), like `4 x 7 x 3`. A cell is 1 m. | The builder decides. |
| Theme | Themes of the catalog. | The library draws one. |
| Subtheme, Zone | Those of the picked theme; off without one. A subtheme limits the zones. | The library draws the subtheme; the zone is the one named like the room's function, such as `bathroom`. |
| Tags | Tags of the first area, separated by commas, like `m.washing, m.grand`. | None. |
| Graph | Whether the map uses the level graph. | The builder decides: a single room ignores it. |

- Picking another catalog or theme sets back what it doesn't have. Size and tags stay.
- While the override is active, a size or tag that isn't allowed stops every new run, with the reason in the status log. A paused run doesn't ask the form, so it can always be continued.
- The builder `placeholder` checks size, theme and tags, but doesn't use them.
- A single room holds only one node of the graph. So "Graph: yes" with a room needs the graph builder `OneNode`; otherwise the run fails and says so. The room then has the markers of start and exit.
- The values are kept and saved also while the override is off.
- An imported map fills them in. The override is switched on if its graph builder was forced, or if it starts with something else than usual. With a random seed nobody can tell whether the builder was forced; it is shown only if the map uses the graph ("Graph: yes"), which wouldn't work with another one.

`StartForm` (`Services/LevelGen/`) holds the rules for the values under "Map", `DatLevelGenSettings.EffectiveStart` whether they count: for the form, the tools and the import.

## Debugging

For development we use Visual Studio Code with the C# Dev Kit extension.

- Always build the application first to make sure the PDBs match. Make sure it is debug build.
- Start the game (from terminal or Game Studio).
- Attach in VS Code: `Ctrl+Shift+D` → select "Attach to running game" → press `F5` → in the process picker find `LostInLimbo.LevelEditor.Windows`.

### Crash

To record crashes, you need to set these environment variables:
```powershell
[Environment]::SetEnvironmentVariable('DOTNET_DbgEnableMiniDump', '1', 'User')
[Environment]::SetEnvironmentVariable('DOTNET_DbgMiniDumpType', '4', 'User')   # 4 = full dump
[Environment]::SetEnvironmentVariable('DOTNET_DbgMiniDumpName', '<your_path>\dumps\lil-%p.dmp', 'User')
```

## Resources

### Our libraries

The editor uses the **LevelGen** library. See `README.md` in that project for information on how to release it.
To update library on this side, after release change its version in `Directory.Build.props`, for example:
```<LilLevelGenVersion>0.0.47</LilLevelGenVersion>```
Build and run.

### Other libraries

For user interface we use **Gum**. It is open-source (MIT) game UI: WYSIWYG tool + layout engine + Forms controls, WPF-like API.

## Notes

- UI is code-only Gum (`LostInLimbo.LevelEditor.Game/Ui/Gum/`). Gum draws after the 3D pass, so post-processing does not affect it.
- Stride's built-in UI (`Stride.UI`) is used only for text labels placed in the 3D world. Such `UIComponent`s need `RenderGroup` set to `Group31`: the graphics compositor draws that group in its `UiStage` pass after post-processing, so the text is not tone-mapped or blurred, but walls still hide it.
- UI theme is code-only: `Ui/Gum/Theme/` (`EditorPalette` holds all colors; `EditorTheme.Apply` runs right after Gum init). UI font is **Inter** (SIL Open Font License, `Resources/Fonts/Inter/OFL.txt`).
- The level is drawn by a realizer; the brick wall button in the view toolbar goes to the next one, the arrow next to it opens the list of them. "Advanced placeholder" draws flat, textured rectangles, "Placeholder" resized cubes in flat colours.
  - "Advanced placeholder" draws furniture, other entities, and doors and windows with their parts and thresholds as models, if their asset names one (`model`) in the theme catalog. The others are cubes, as in "Placeholder". A model that can't be used is replaced by the cube, with a warning in the log. Models that don't exist yet, as most of "Home", give one warning together. Glass is part of a model; on a cube it is a flat pane. A changed model needs a build and a restart. How models are made: `Docs/Blender/BLENDER-PIPELINE.md`.
  - Which realizers can draw a level follows from the id of its theme catalog, also for an imported one. "Advanced placeholder" draws levels of the editor's own catalogs (`ThemeCatalogs.All`), "Placeholder" draws every level. Models of a level are looked for in the folder of its catalog, so those of "Home" belong under `Game/Home/`. Button and list offer only those that fit the level shown; without a level, the catalog picked in the form counts.
  - The choice is remembered for each catalog and saved. Without one, the first realizer in the list that fits is used.
  - A piece is drawn by the kind, sizes and materials that its asset has in the theme catalog of the world shown, not by its key. So a level with other assets needs no change in the editor. An imported map brings its own catalog. Straight stairs are drawn as steps and ladders with rungs, by what the feature is in the map; U-turn and spiral stairs are boxes so far.
  - A magenta box is a piece whose asset is not in the catalog. Pieces that make no sense are not drawn. The log names both.
  - To add a realizer: write a class implementing `ILevelRealizer` in its own folder under `Services/LevelReal/Realizers/`, and add it to `LevelRealizers.CreateAll`. The list, the tooltip, the log and the settings use its `Name`; its `Draws` says for which catalogs it is. For each catalog the first one in `CreateAll` that fits is the default, so keep "Placeholder" last.
  - The choice is saved by name, so renaming a realizer brings its users back to the default once.
- The patterns of the advanced realizer are PNGs in `LostInLimbo.LevelEditor.Game/Resources/Game/AdvPlaceholder/Geometry/` and, those made for Home, `Resources/Game/Home/Geometry/`, there grouped by material (`Tile/`, `Lino/`, `Plaster/`). Each has a Stride texture asset in the same folder of `Assets/Game/`, which the asset tool creates and the editor loads (see "Textures as Stride assets" in `Docs/Stride/STRIDE-RENDERING.md`). Grey ones are tinted in code.
  - To change one, replace its PNG (square, side a power of two, seamless), build and restart. The command `check` of the asset tool finds missing ones. A pattern without an asset gets the flat colour and a warning in the log.
  - Each pattern `X.png` has further images of the same size for its surface: `X_N.png` (normal map), `X_R.png` (roughness), `X_AO.png` (ambient occlusion) and `X_S.png` (strength of reflection, 0 to 1 for 0 to 8 %). `X_M.png` (metalness) is optional; only the ladder's patterns have one. If one has no asset, only its effect is missing.
  - **Normal maps have green pointing up**, as Blender exports them (also called OpenGL). Maps for DirectX or Unreal need their green channel inverted first.
  - Which pattern a material has is said by the material itself, in its `Params` in the theme catalog: `pattern` is the name of the pattern, `patternSize` (optional) the length of one repeat in metres, 0.05 to 16. `color` is its colour, or the name of a colour set of the catalog (`colorSets`), from which the level picks one for each room or thing; not for walls and floors. `textureSet` names a texture set of the catalog (`textureSets`) in the same way: pictures in one image, such as labels, of which the level shows one; only for models. For example `"params": { "color": "#966941", "pattern": "wood.floor" }`.
    - The names are `plain`, `wallpaper`, `ceiling`, `roof`, `facade`, `fundament`, `concrete`, `steel.painted` (worn paint), `metal.smooth` (even paint), `wood.floor`, `wood` and `wood.painted`. The last two are for boards, like the parts of doors and windows: their grain follows the longer side of each rectangle, so they don't suit walls and floors.
    - Made for Home, with at least 1024 pixels per meter: `tile.small` (10 cm), `tile.large` (60 × 30 cm), `tile.mosaic` (2.5 cm, blue), `tile.soviet` (15 cm, beige), `tile.floor` (30 cm), `tile.checker` (20 cm, black and white), `lino.marbled`, `lino.speckled`, `lino.parquet` (printed squares), `plaster.textured` and `paint`.
    - `tile.mosaic`, `tile.soviet`, `tile.checker` and `lino.parquet` have colours of their own (`HasOwnColors`): no single tint can give light joints between blue tiles. They aren't tinted, and `color` of the material should be their average, because the simple realizer shows only that.
    - `SurfacePatterns.cs` holds which image a name stands for, its usual size and brightness. To add a pattern: its PNGs, an entry in `ByName`, and the command `assets` of the asset tool, which makes the texture assets.
    - A material without `pattern` gets the plain one. Keys may hold capitals for readability; upper and lower case make no difference in them, but they do in names of patterns. An unknown name gives the plain pattern, a wrong size the usual one; both give a warning in the log.
    - `shape` = `sphere` (optional) draws an entity or dressing as a sphere, if this is its first material: in the middle of its box, as wide as the box's smallest side. The markers of the graph have it, such as start and exit. An unknown shape gives the box and a warning in the log.
    - `opacity` (optional), 0 to 1, makes the material transparent. Such a material can wear out, but not be corrupted, unless it has `glow`. The asset tool makes the shared material from it, and the editor uses it for glass that it draws itself; a wrong number counts as 0.3 there and gives a warning in the log.
    - `frost` (optional), 0 to 1, blurs what is behind a transparent material. Only the asset tool reads it, so it works on models, not on glass that the editor draws itself.
    - `roughness` (optional), 0 to 1, is only read by the asset tool: the roughness of a shared material without an image for it.
    - `metal` (optional), 0 to 1, is the same for metalness.
    - `repeat` (optional), above 0 and up to 1, is also only read by the asset tool: how many meters the images of a shared material cover, 1 without it.
    - `glow` (optional), 0 to 1, lets a material glow in its own color, such as the glass of lamps. Not together with `frost`. Only the asset tool reads it. A piece that gives light but has no model glows without it, all over and always equally strongly.
    - `castsShadow` (optional), `true` or `false`, says whether parts of models with this material cast shadows. Without it all do, except for transparent ones and parts of lamps, whose light is inside or close to them. A transparent one lets light through its shadow by its `opacity`, in steps of a quarter. Pieces without a model ignore it. A wrong value counts as none and gives a warning in the log.
    - `lightThrough` and `lightBlur` (optional) say how the light of a lamp gets through the material, such as cloth of a lampshade. The asset tool makes a picture of the light from them, through which the lamp shines. The editor only looks which part has a `lightThrough` above 0: the light of the lamp gets darker with that part's damage. See "Lampshades" in `Docs/Blender/ASSET-GENERATION.md`.
    - `wear` (optional) names how the material wears out, for example `wood_paint`, `ceramic` or `metal`. Transparent ones use `glass`. Without it, it can only be corrupted; with an unknown name too, and that gives a warning in the log. Step edges and rungs wear out like their material. See "Wear and degeneration" in `Docs/Blender/ASSET-GENERATION.md`.
    - Step edges and rungs have patterns of their own, whatever their material says.
  - A door's leaf is a model with a shared material of its own, `wood/door_panel`, in `Materials/`. Its images are made by a script of their own, next to the model's Blender file: `node Art/AdvPlaceholder/Models/doors/debug/leaf/render-door-panel.js`. Its wood is that of `DoorWood`, so change both or neither.
  - The handle of a door is an asset of its own (`debug.geo.door.handle`), one for both sides of the leaf. The tag `t.handle` makes a part of an opening a handle (`HandleLayout.cs`), its box says where it is and its model how it looks; without the model it is a bar with two levers. Its pivot is at the hinges like that of the leaf, so both swing together. A door without such a component has no handle.
  - The patterns are generated by `render-patterns.js` in the library repository (`LostInLimbo.LevelGen/Docs/Map/undertakings/03b/pages/src/`), which overwrites them: `node LostInLimbo.LevelGen/Docs/Map/undertakings/03b/pages/src/render-patterns.js` from that repository's root. Only `SmoothMetal` isn't: it is made by `Art/AdvPlaceholder/Geometry/build-smooth-metal.py`. Those of Home are made by `Art/Home/Geometry/build-bathroom-patterns.py`.
- The eye button in the view toolbar (Ctrl+D) shows the debug overlay, and the arrow next to it opens the list of its parts; both choices are saved.
  - "Collisions" shows the boxes that count when things are placed in the level (`CollisionBoxes.cs`), each where its entity is drawn: a red outline around what is solid, a blue translucent box for space kept clear, such as in front of a toilet. A type without boxes of its own counts with its whole box. The library also cuts the boxes at walls, the overlay doesn't. The game must not use them as collision of the models. Off at first, because every piece of furniture has one.
    - It also shows yellow rectangles where other things can be put (`PlacementSpots.cs`), used or not. A surface, such as a table top, has one where things stand; how high a compartment is isn't shown. Only surfaces that can be used the way the entity rests now are there. A holder, such as that for a paper roll, is only a point, so it gets a square of 16 cm around it, whatever it holds.
  - "POIs" marks points of interest, so far the player spawn point (`PoiMarkers.cs`). No realizer draws it, so the spawn point is seen only in the overlay.
- The slider at the right edge hides the level above a height, to look into rooms and basements from above. It is there only while no overlay, menu, dialog or machinima lies over the level; what is hidden stays hidden meanwhile.
- After generating or importing a level the camera moves to a view of it (`GenerationView`). It stands outside, at an angle to a door that leads outside; with several, the one closest to the origin. Without such a door, or when it can't be seen, it gets the usual view. While the slider hides the top of the level, the camera looks in steeply from above instead. It never goes farther than 50 m from the origin (0, 0, 0) by itself, and avoids places inside walls, furniture and closed rooms. A loop moves it only when that zooms out, and moving the slider doesn't move it.
  - Its numbers are heights in cells, as in the map, so basements are negative. At 3, everything that starts at height 3 or above is gone, with its shadows and light; what starts below is shown whole, such as a door. "All" at the top hides nothing. A room 3 cells high from the ground loses its ceiling at 3 and keeps whole walls.
  - Drag the triangle, click on the scale, or use the keys: Page Up and Page Down for one step, Home for "All", End for the lowest height. Tools use `set_view` with `height`.
  - The number is saved and kept for the next level. One that ends below it is shown whole, one that starts above it at its lowest height.
- **F** opens the door, window or moving part of furniture, such as the sliding door of a shower, under the mouse pointer, or in the middle of the picture while looking around with the mouse, and closes it again (`LeafKey`). Walls and floors hide one, furniture doesn't. Tools use `leaves` and `set_leaves`.
  - A leaf (`Leaf`, `Services/LevelReal/Objects/`) is everything that opens as one. For doors and windows that is what has the same `hinge` in the theme catalog, such as a door with its handles, or one casement of a window. For entities it is each of their `movingParts`. Its entity has a `LeafComponent`, which moves it: `LeafMotion` says how far it slides, about which axis it turns, or both.
  - Moving parts are drawn by the advanced placeholder with the model of their entity. When the entity has no usable model, its box stands for the parts too.
  - This only changes what is seen. The level doesn't change, nothing is saved, locks don't count, and a leaf that is drawn anew is closed again. The skylight probe and `camera_views` treat every door as closed.
  - The start of each thing is told by `PieceBase`. `LevelRealService` puts the pieces of a chunk into one `Layer` entity per start and only attaches or detaches these, so nothing is drawn again. A realizer has to put all it draws for a piece, also its light, under `RealizerContext.LayerEntity`.
  - Walls are hollow, so `CutSurfaces` closes them with dark rectangles just inside their edges. Solid cells (rock) aren't closed yet.
- The ball button in the view toolbar opens a list of effects of the 3D view; the choice is saved. They work with every realizer.
  - **Screen-space AO:** ambient occlusion, independent of the AO images of patterns.
  - **Lens flare:** bright things such as lamps leave faint, blurry reflections across the image, as in the lens of a real camera. They can look like light on walls and furniture, so switch it off to judge light and shadows.
  - **Skylight probe:** the light of the sky, and what is reflected of it, comes into rooms only through windows, arches and doors (`SkyLightRenderer`, `Services/Lighting/Sky/`). It gets weaker with the distance, and a closed door lets a tenth through. The library calculates it for each cell (`SkyLight`) when a level is shown; the map file doesn't have it. Off, the sky shines through walls and roofs. Levels of more than 4 million cells, or longer than 1024, are always shown like that, with a warning in the log.
  - Without a checkbox, and always on after a start: **the shadows of near lamps come first.** There is only room for the shadows of some lamps, and lamps without shadows shine through walls. So the lamps nearest to the camera get room first, and those farther away coarser shadows (`LampShadowMaps`). To compare, switch it off with `nearLampShadowsFirst` of the world inspection (`set-view`), or for good with the default of `RenderingEffects.NearLampShadowsFirst`; the room then goes by the order of the lamps in the level.
  - The same goes for **light profiles**: a lamp whose `light` in the theme catalog has a `profile` is not equally bright in all directions (`LampProfiles`). So far these are the pendant, which shines mostly through the open ends of its shade, and the halogen, which is brightest in the middle. The profile moves light around but doesn't change how much there is in total. A lamp whose model has a **picture of its light** shines through that instead (`LampShades`), so the flowers of the pendant's shade appear on walls and ceiling. To compare, switch both off with `lightProfiles` of `set-view`.
  - To add an effect: a property in `RenderingEffects`, its switch in `RenderingEffectsService.Apply` (`Services/Effects/`), an entry in `GumViewToolbar.CreateEffectEntries`, and a field in `DatUiSettings` that `UiStateSettings` captures and restores.
- The cracked tile button in the view toolbar opens a panel for how damaged the level is shown: **Wear** (natural ageing) and **Corruption** (what shouldn't be there), how unevenly both are spread (at 0 the patterns simply repeat), the size of their patterns on walls and on models, and the choice of what corruption looks like. **Debug UV** shows a test picture, a grid with numbers, instead of both: `Wear UV` as the wear of each material lies, `Corruption UV` as corruption lies. It covers everything evenly, whatever the sliders for both and for unevenness say: where its lines break, there is a seam. With **From level** (on at first) wear and corruption are the level's own: its `Wear`, and corruption made from its `Degeneration` (`LevelDamage`). Moving one of these two sliders turns it off; the numbers then stay for all levels until it is turned on again. All of this is saved and restored at the next start. The level itself never changes. Walls and all shared materials of models show it. A material wears out only if its `wear` in the theme catalog says how; all of them can be corrupted, except glass. Values of single areas are not shown yet.
  - The light of a lamp gets darker and changes its color with its shade or glass (`LampComponent`, `ShadeLight`), but never below 30 % of its brightness. The numbers are the average over the shade; single stains don't show on the walls. The light from the open ends of a lampshade stays, and so does a lamp drawn without a model.
  - The images are in `LostInLimbo.LevelEditor.Game/Resources/Game/Wear/<set>/`, with texture assets made by the asset tool like those of patterns. `Art/Common/build-wear-sets.py` draws them. The numbers that go with them are in the theme catalogs (`wearSets`), those of corruption in `WearSets` (`Services/LevelReal/Conversion/`). A level is drawn with the numbers of its own catalog, so a saved map keeps those it was made with.
- The lightbulb button in the view toolbar goes to the next scene lighting, and the arrow next to it opens the list of them; the choice is saved by name. `SceneLightingService` (`Services/Lighting/`) does it. The level's own lamps, which cast shadows, its weak ambient light and the effects are the same in all of them.
  - **Daylight** (default) has the sky, its light, the sun and an exposure that adapts. The sun shines from the -Y side of the level, 30° above the horizon and 40° toward +X, so that it comes in through the windows of `Home_tests`. Change it in Game Studio: the entities `Skybox` and `Directional light` in `MapScene`, and the tone mapping in `GraphicsCompositor`.
  - **Darkbox** is a dark void: the background of the entity `Darkbox` and a fixed exposure, `SceneLightingService.DarkExposure`. One step more is twice as bright.
  - **Bloodbox** is like Darkbox, but with a bloody red sky above, whose weak light tints the level red: the entity `Bloodbox` and `SceneLightingService.BloodExposure`. The `Intensity` of the light on that entity says how strong the tint is; the light is made from the sky's texture (`Bloodbox.sdsky`), so what faces up gets more of it than ceilings. Like the light of the daylight sky, it comes into rooms only through windows and doors ("Sky light through windows"). Its texture is not compressed (`IsCompressed: false`), because compression would give the dark gradients visible bands.
  - `Darkbox` and `Bloodbox` are switched off in the scene, since the scene is saved as daylight. The entities are found by name; a test fails when one is renamed.
  - To add one: a member of `EnSceneLighting`, its entity with a background (switched off) in `MapScene`, and its entry in `SceneLightingService.Parts`. The toolbar, the settings and the world inspection use the member's name; `set_view` of the MCP server lists the names in its description.
- UI icons are plain PNGs in `Resources/Graphics/Icons/` (subfolders allowed), copied to `GumContent/Icons/` on build. Do not create Stride texture assets for them.
