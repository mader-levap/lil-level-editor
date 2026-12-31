# Lost in Limbo level editor

## Project overview

`LostInLimbo.LevelEditor` is a **Stride 4.4.4** desktop application that serves as the level editor, level generator front-end and level viewer for the game codenamed *Lost in Limbo*.

It does not generate levels itself. Generation logic lives in the engine-neutral library `LostInLimbo.LevelGen` (sibling repository `../lil-level-gen`). This project's job is to:

- Configure and trigger generation (seed, configuration).
- Turn generated level **data** into Stride entities, components and scenes.
- Let the user inspect, edit and preview the result in 3D.

The solution targets **.NET 10** (`net10.0-windows7.0` for Game/Tests — required by Gum.Stride's Direct3D Skia backends; launcher `net10.0-windows7.0`).

Stride runs on **Direct3D 12** (`StrideGraphicsApi` in the root `Directory.Build.props`, shared by all projects).

## Repository layout

```text
lil-level-editor/
├ LostInLimbo.LevelEditor.slnx            - Solution (all projects; Windows is startup project).
├ AGENTS.md                               - This file.
├ .mcp.json                               - Registers the lil-editor MCP server (world inspection) for Claude Code.
├ README.md, TODO.md                      - Project notes and current tasks.
├ Directory.Build.props                   - Settings shared by all projects (Stride graphics API, version of LevelGen).
├ Bin/                                    - Build output (gitignored).
├ Art/                                    - Blender files and the scripts that make assets, mirroring Resources/Game/ (only these are in Git, no rendered pictures).
├ Docs/                                   - Project documentation and research notes.
│  ├ Stride                               - Stride docs: research, lessons learned, tips and other data related to programming with Stride engine.
│  └ Extra/                               - Extra docs.
├ LostInLimbo.LevelEditor.AssetGen/       - Command line tool: Blender files with guides, export, Stride assets and checks (see its README.md).
│  └ Blender/                             - Python scripts that run in Blender.
├ LostInLimbo.LevelEditor.AssetGen.Tests/ - xUnit tests of the asset tool; one checks the real assets of this repository.
├ LostInLimbo.LevelEditor.Game/           - Stride game package: all code, scripts and assets.
│  ├ LostInLimbo.LevelEditor.Game.sdpkg   - Stride package manifest (asset/resource handling).
│  ├ Assets/                              - Stride assets, YAML-serialized (.sdscene, .sdmat, .sdtex, ...).
│  │  └ Shaders/                          - Our shaders (.sdsl): plain text, compiled by the build; no Game Studio step.
│  ├ Extra/                               - Extra code handling various side things like machinima.
│  │  ├ Inspect/                          - World inspection: local HTTP endpoint (Debug builds only) over the generated world, and to operate the editor.
│  │  ├ Machinima/                        - Scripted camera clips; animations are JSON files (see Docs/Extra/MACHINIMA.md).
│  │  └ Screenshot/                       - Pictures of the editor for the world inspection.
│  ├ Input/                               - Input handling.
│  ├ Main/                                - Main start point.
│  └ Resources/                           - Raw imported files, usually binary (textures, sounds, meshes etc).
│     └ Game/                             - Images and models of the 3D level, from which Stride assets are made, and the theme catalogs (`<folder>/Catalog/`), loaded directly as JSON files. Patterns of walls and floors: `<theme>/Geometry/`; images of damage: `Wear/<set>/`.
│  └ Services/                            - Services.
│     ├ Effects/                          - Effects on the 3D image before glass is drawn (screen-space ambient occlusion, blur for frosted glass), added to the compositor from code.
│     ├ LevelGen/                         - Generation runs, what they start with (StartForm), and the theme catalogs for new levels (ThemeCatalogs lists them with their builders, the first is the default).
│     ├ LevelReal/                        - Level realization: turns the generated world into entities.
│     │  ├ General/                       - The service: syncing, partial redraws, debug overlay, camera framing, choice of realizer.
│     │  ├ Conversion/                    - Level data to Stride coordinates and layouts; no graphics device needed.
│     │  ├ Objects/                       - Pieces that are more than something to look at: leaves of doors and windows and moving parts of entities, which slide or turn, and lamps whose light follows the damage of their shade.
│     │  ├ Realizers/                     - What each piece looks like, one folder per realizer; LevelRealizers lists them (the first that draws the level's catalog is the default).
│     │  └ Shell/                         - Shared meshes, materials, textures and instance buffers, and models that are Stride assets.
│     ├ Lighting/                         - What surrounds and lights the level (scene lighting), and the lamps' shadows and light profiles with a fixed number of places in the shaders (`Lamps/`), the sun's shadows (`Sun/`), and the sky's light that comes in through windows only (`Sky/`); all added to the compositor from code.
│     └ Maps/                             - Map files (`.lilmap`, the library's binary world format): import and export.
│  └ Ui/                                  - All scripts related to user interface.
├ LostInLimbo.LevelEditor.Mcp/            - MCP server (stdio) forwarding tool calls to the editor's inspection endpoint.
├ LostInLimbo.LevelEditor.Mcp.Tests/      - xUnit tests of the MCP server (net10.0, no Stride; folders mirror the Mcp project).
├ LostInLimbo.LevelEditor.Tests/          - xUnit test project (namespace LostInLimbo.LevelEditor.Tests).
│  ├ LostInLimbo.LevelEditor.Tests.csproj - References the Game project; net10.0-windows7.0.
│  └ */                                   - Directories reflect directory structure of main LostInLimbo.LevelEditor.Game folder.
└ LostInLimbo.LevelEditor.Windows/        - Thin WinExe launcher (Program entry point only).
   ├ LostInLimbo.LevelEditorApp.cs        - Creates and runs Stride's Game.
   └ Resources/Icon.ico, app.manifest     - Windows-only packaging files.
```

- **LostInLimbo.LevelEditor.Game** holds everything game-related. New features (scripts, components, scenes, UI) go here.
- **LostInLimbo.LevelEditor.Tests** holds xUnit tests for editor code.
- **LostInLimbo.LevelEditor.Windows** is only the launcher. Do not touch it.
- **LostInLimbo.LevelEditor.AssetGen** makes assets from the theme catalog. It must not reference the Game project: Stride's asset compiler would run for it, and its checks have to work while assets are wrong.
- **LostInLimbo.LevelEditor.Mcp** is a plain `net10.0` console app; it references neither Stride nor LevelGen, only HTTP.
- Game output goes to `Bin/Windows/<Configuration>/`.
- Do not add generated or machine-specific files (`Bin/`, `obj/`, `*.user`, `.vs/`) to the repository.

## Basic commands

All commands must be issued from the root directory.

Build application:

```bash
dotnet build LostInLimbo.LevelEditor.slnx
```

Building the Game project also runs the **Stride asset compiler**; asset errors surface here, not only at runtime.

After changing the graphics API (`StrideGraphicsApi`) or the Stride version, build from scratch: delete the `obj/` folders of all projects and `Bin/Windows/<Configuration>/` first, so output of the old API is not mixed in.

Start application:

```bash
dotnet run --project LostInLimbo.LevelEditor.Windows
```

Open **Stride Game Studio** (the asset/scene editor):

```bash
stride studio
```

Make and check assets (commands are in `LostInLimbo.LevelEditor.AssetGen/README.md`):

```bash
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- check
```

Run tests:

```bash
dotnet test LostInLimbo.LevelEditor.slnx
```

Before considering a task complete:

- Run `dotnet build LostInLimbo.LevelEditor.slnx`.
- Run `dotnet test LostInLimbo.LevelEditor.slnx`.
- Fix all warnings introduced by the change when practical. Ignore warnings that are related to Stride engine; we can't do much about these.
- The app launches and the affected scene/feature works (when practical to verify).

## Architecture rules

- **One-way dependency:** this repository consumes `LostInLimbo.LevelGen`; the library must never reference this project, Stride, or any engine.
- **No generation logic here.** Rooms, corridors, chunk layout, placement rules and randomness live in `LostInLimbo.LevelGen`. This repo only feeds it a seed/context and consumes its output.
- **Determinism stays in the library.** The editor supplies `WorldGenerationContext`-style inputs (seed, map config etc); it must not compensate for or re-order generation results.
- **Isolate the conversion layer.** Keep code that maps level data to Stride objects (`Entity`, `Transform`, models, colliders) in a dedicated, clearly named area (e.g. a scene builder). Level-data types must not spread through UI/input code, and engine types must not leak into generation decisions.
- **Engine-specific code is allowed and expected here** (unlike in `lil-level-gen`): scene manipulation, input, rendering, Game Studio integration and asset work are this project's purpose.
- **Input conventions.** Gameplay scripts read keyboard input through `GameInput` (capture-gated); mouse, gamepad and touch are read from `Input` directly. UI is code-only Gum (`Ui/Gum/`). Use `GumFocus` for keyboard-capture (`IsKeyboardCaptured`: focused text box, open dropdown list, or a hovered element implementing `IClaimsKeyboardWhileHovered`) and pointer-over queries; Gum text boxes blur on outside click by themselves (`LosesFocusWhenClickedOff`); overlays release focus they hold when hidden.

## LevelGen package workflow

The editor consumes `LostInLimbo.LevelGen` as a **local NuGet package**, not as a `ProjectReference`:

- Pack the library from the sibling repo:

  ```bash
  dotnet pack ../lil-level-gen/LostInLimbo.LevelGen/LostInLimbo.LevelGen.csproj -c Release -o artifacts/packages
  ```

- Reference it from `LostInLimbo.LevelEditor.Game.csproj` and `LostInLimbo.LevelEditor.AssetGen.csproj` via `PackageReference` resolving from a local feed configured in `nuget.config`. Both take the version from `LilLevelGenVersion` in the root `Directory.Build.props`, so they always read the catalog in the same way.
- Do **not** add a `ProjectReference` into `../lil-level-gen`; the repositories must stay independently buildable.
- After changing the library, re-pack (and bump its version when appropriate) before building the editor; NuGet caches aggressively.
- **Ask before** bumping the `LostInLimbo.LevelGen` version or changing how it is consumed.

## Code style

### General coding rules

- Use C# file-scoped namespaces (`namespace LostInLimbo.LevelEditor;`).
- Write null-aware code and do not silence nullable warnings with `null!` without a documented reason. Exception: filling class fields that are initialized later (not in constructor), typically in `Start()`.
  Note that Stride 4.4 assemblies are nullable-oblivious (no annotations), so the compiler cannot warn about engine API misuse — only our own code is checked.
- Use `sealed` for classes not intended to be inherited.
- Prefer `record` for immutable data-transfer types.
- Prefer `IReadOnlyList<T>`/arrays in APIs.
- Avoid public mutable collections where practical.
- Observe standard C# conventions about naming of variables, classes etc.
- Use explicit, descriptive names: `BuildChunkScene`, `LevelGenAdapter`.
- Avoid abbreviations except widely understood ones such as `Id`, `X`, `Y`, and `Z`.
- Avoid magic numbers; use named constants, options objects, configuration records or inspector properties.
- Do not use `async void`.
- Do not use `DateTime.Now`, machine-specific paths or environment-dependent behavior in editor logic.
- Validate inputs; do not swallow exceptions; return empty collections rather than `null`.
- Use `#region <very short description>` for longer code files where multiple logically distinct functionalities lives.

### Scripting conventions

Reference implementation: `LostInLimbo.LevelEditor.Game/Input/BasicCameraController.cs`.

- Gameplay/editor behavior lives in components deriving from `SyncScript` (or `AsyncScript` for long-running work), overriding `Start()` and `Update()`.
- Scripts operate on `Entity.Transform`, `Input`, and the scene; keep `Update()` cheap. Do **not** perform blocking file I/O, network calls, or generation inside `Update()` — run them async or trigger them from a menu/action.
- Expose tunable values as public properties with `[Display(name, group)]` (and `[DataMember]` where needed) so they appear in the Game Studio inspector with sensible labels.
- Use `Stride.Core.Mathematics` (`Vector3`, `Quaternion`, `Matrix`, `MathUtil`) — not `System.Numerics` — so values interoperate with transforms.
- Use `Game.UpdateTime.Elapsed` for frame-rate-independent movement, as `BasicCameraController` does.
- Runtime-generated content must be cleaned up when it is replaced or unloaded (no leaked entities/components when regenerating a chunk).

### User interface

- After adding new feature, you need to add it to MCP. Rules:
  - Same rules as for the user: a tool that changes something is refused, with the reason, whenever the user couldn't do it either: while the main menu or a dialog is open, or while a machinima plays. Tools that only read, and the screenshot, always work.
  - Only through what the buttons use. Buttons, forms and settings follow every change.
  - Wrong or unknown parameters are refused, never ignored. What isn't given stays as it is.
  - You can see what AI did: options, export and deletion get a line in the status log, as generation commands already do. View and camera changes don't, because you see them directly.

### Documentation

- Code should be well-commented.
- Add XML documentation comments to all classes, types and members. Exception: overridden methods.

## Stride engine

### General

- A lot of work will have to be done by user by nature of 3D game application.
- When you do not know what to do in Stride, browse official documentation and tutorials and search for similar problems on the Internet. Do deep dives in engine code only as a last resort, when everything else fails.
  - Stride Community Toolkit: https://stride3d.github.io/stride-community-toolkit/index.html
  - Gum UI: https://docs.flatredball.com/gum
- Prefer writing a script and asking the user to hook it up in Game Studio.

### Assets and Game Studio

- `.sd*` files under `Assets/` are **YAML serialized by Stride** (`SerializedVersion`, `Id` GUIDs, `ref!!` references). Prefer editing them through `stride studio` (Game Studio) over hand-editing.
- Never change an asset's `Id` GUID or a `SerializedVersion`. References between assets are GUID+name based; rewriting IDs silently breaks scenes and prefabs.
- Hand-editing is acceptable for small, reviewable changes (names, positions, numbers) when Game Studio is impractical — preserve indentation and the exact serialization style, and re-open the asset in Game Studio afterwards to confirm it loads.
- Asset renames/moves should be done in Game Studio so it rewrites references; if done by hand, search the whole `Assets/` tree for old GUIDs/names first.
- **Models, their textures, shared materials, and the textures of patterns and damage** (`Assets/Game/<theme>/Models/`, `Materials/`, `Geometry/` and `Assets/Game/Wear/`) are written by the asset tool (`LostInLimbo.LevelEditor.AssetGen`), never by hand. It may create `.sdm3d`, `.sdmat` and `.sdtex` files there, change the slots of a model, and add lines to `RootAssets` of the `.sdpkg`, without asking. Existing materials are changed in Game Studio.
- New assets live in `Assets/`; raw source files (textures, models to import) in `Resources/`. Both folders are declared in the `.sdpkg` — do not change `AssetFolders`/`ResourceFolders` without reason.

## Gum

### Directories

```text
Ui/Gum/
├ App/                                   - All panels, screens and overlays specific to application.
├ Common/                                - Common classes.
├ Components/                            - Our custom components.
└ Theme/                                 - Theme data.
```

If our own custom components are needed, place them in `/Ui/Gum/Components/<name>`.

### Component conventions

Reference implementation: `Ui/Gum/Components/GraphVisualizer/`.

- Split a component into plain, engine-free logic (geometry, layout, state machines fed a per-frame input record) with tests, and a thin Gum shell (`Gum*` classes) that only reads Gum/Stride and draws.
- Components know only their own generic model; callers translate app data with an adapter in `Ui/Gum/App/` (e.g. `LevelGraphVisAdapter`).
- Custom drawing: a renderable deriving from `SkiaGum.Renderables.RenderableShapeBase` inside an `InteractiveGue`. The canvas arrives in window space and unclipped: translate and clip yourself. Keep Skia objects (paints, fonts) for the component's lifetime and dispose them in the component's `Dispose`; use `SKPathBuilder` + `Detach()` for paths.
- Poll pointer input from `GumService.Default.Cursor` each frame; `Cursor.VisualOver == element` is the "pointer over" test. An element that uses keys while hovered implements `IClaimsKeyboardWhileHovered`.
- Scroll bars: use `GumScrollBarSizing.ApplyThickness` (15 px, square arrow buttons) for standalone `ScrollBar`s and for a `ScrollViewer`'s `VerticalScrollBar`.

## Tests

Tests reference the Game project directly (`ProjectReference`); Stride packages flow transitively. The asset tool has its own test project, `LostInLimbo.LevelEditor.AssetGen.Tests`, which needs no Blender. The MCP server has its own test project, `LostInLimbo.LevelEditor.Mcp.Tests`, which talks to a fake HTTP handler, never to a real editor. The Stride asset compiler does not run for test builds (it is gated on executable projects), so tests only need the compiled assemblies.

Rules:
- Tests must not initialize the engine, load scenes or require graphics — keep them fast and headless. Engine-independent editor logic (adapters, serializers, conversion helpers) should be written as plain, injectable classes so it *can* be tested.
- If a bug is known, create a test first, run it to make sure the test catches the bug, then fix the bug.
- Comment tests. Use Arrange/Act/Assert convention, for example `// Assert: Value is correct.`
- Tests should not rely on any particular seed.

### Live testing

You can do live testing (opening app on your own and doing app tests), but ask for permission first before hijacking mouse/keyboard. Permission lasts until end of session or revocation.

The generation tools of the `lil-editor` MCP server need no mouse or keyboard. They replace the level on screen and change the forms, so use them on an editor the user has open only when the task calls for it.

Notes and quirks:
- To look at the app, use the `screenshot` tool: it needs no mouse, keyboard or focus.
- To look at a single piece of furniture, door, window or staircase, ask `camera_views` first: it finds places without walls or furniture in between. Don't guess camera positions.
- After starting app wait for 5 seconds. App starts quickly.
- Window resize is janky (and sometimes outright buggy). Wait second or so after resize before taking screenshot.

## Map files

The main menu (Esc) has a **Maps** panel that imports and exports `.lilmap` files. Reading and writing is done by the library's `LevelGenWorldSerializer`; `Services/Maps/` only finds directories, lists files and validates read worlds. The default directory is `%LOCALAPPDATA%\LostInLimbo\LevelEditor\Maps\`. A map brings the properties and configuration it was generated from (`LilWorld.Meta`: `Props` and `Config`), unless a tool made it by hand; the forms are filled from them (`ImportedFormSettings`). It also brings its theme catalog (`Meta.Catalog`): the level is drawn with it, and a paused map continues with it. If the editor has a catalog with the same id (`ThmAssets.Id`), it is picked in the form. New runs always use the editor's own picked one (`ILevelGenService.Catalog`), read from `Resources/Game/<folder>/Catalog/*.json` when it is first needed (`ThemeCatalogs`, `CatalogLibrary`, `CatalogFiles`; see "Theme catalog" in `README.md`). When those files are wrong it is null, new runs are refused with the reason (`CatalogProblems`), and no level is shown until another catalog is picked, imported ones neither; everything else works. The id of the level's catalog, not of the picked one, decides which realizers may draw it (`ILevelRealizer.Draws`). Nobody has checked the catalog in a file, so reading one validates it along with graph and map.

An imported map is held by `LevelGenService` (`Imported()`):
- If it can be continued (`LevelGenSession.CanRestore`, checked when the file is read) and has no validation errors, it is put into the generation session as a paused run. Continuing it makes it an ordinary run, so `Imported()` is null from then on.
- Any other map is shown next to the idle session, as finished or as a validation error.

The map imported last, in the panel or by a tool (`maps.lastImportedFile` in the editor settings, `lastImported` in `map_files`), is loaded at startup by `MapsPanelModel.LoadLastImported`, on a worker. So a freshly started editor may show a level, or a dialog when the file can't be loaded; it is then removed from the settings. `status` tells about such a dialog (`blockedBy`), `dialog_answer` closes it. A run or import started before it was read wins. It goes through `IMapImportTarget.Restore`, which leaves camera and forms as restored from the settings.

## Debugging

### World inspection

Debug builds of the editor serve the generated world on `http://localhost:47811/` (`Extra/Inspect/WorldInspectServer.cs`; local clients only, try `/help`). Reading routes cover status, main camera pose (Stride and LevelGen frames), places from which an object can be seen, summary, validation issues, run inputs, graph nodes/edges, map objects by kind, cells of a box, one cell, chunks and the world's theme catalog. Lists are paged (`offset`, `limit`). Other routes operate the editor as the user does: generation (start, step, pause, stop, clear, next seed, loop), the generation forms, the status log, map import and export, dialogs, opening and closing the main menu, overlays, the picture of the level graph, what the 3D view shows, camera, options, machinima, map folders, restoring the minimized window, quitting.

- With Claude Code, the `lil-editor` MCP server (`.mcp.json` → `LostInLimbo.LevelEditor.Mcp`) exposes the same routes as tools; the editor must be running. Override the address with `LIL_INSPECT_URL`.
- Claude Code starts the server with each session through `LostInLimbo.LevelEditor.Mcp/Start-McpServer.ps1`. That builds it into `Bin/McpServer/`, apart from the normal build output, and runs a copy of its own for each session (`Bin/McpServer/run/`), so a running server never locks files that a build writes. Code changes to the server take effect after it is restarted (`/mcp`).
- Without MCP, `curl http://localhost:47811/summary` gives the same answers.
- Do not send `Connection: close` to the endpoint (Python's `urllib` always does; use `http.client`): on some computers the request hangs. The cause is outside the editor, see "Without MCP" in `LostInLimbo.LevelEditor.Mcp/README.md`.
- Which requests are accepted is decided by `InspectRequestGuard`: requests of foreign web pages are refused, routes that only read need GET, and those that write or change something need POST with the header `X-Lil-Inspect: 1`, so that no web page can use them. Keep it that way for new routes.
- Answers come from one snapshot taken on the game thread (`GameThreadQueue`); queries and serialization run on pool threads and only read the shared world.
- A route that changes something is refused while the user could not do the same: while the main menu or a dialog is open (`ui_state`, `dialog_answer`, `menu_close` are the way out), and while a machinima plays. `InspectGate` checks that; each route says in its `InspectRoute` what blocks it (`EnInspectBlock`).

Developing endpoints (what a tool does for its caller belongs in the tool's description, not here):

- To add a route: put it into the `AllRoutes` of its area (`OwnRoutes` in `WorldInspector`) and add the matching tool in `LostInLimbo.LevelEditor.Mcp/Inspect/`. A tool is named like its route, with `_` for `/` and `-`. `InspectActionsTests` checks every route for its tool, its parameters and for what blocks it.
- Unknown, missing and wrongly typed tool arguments are refused by the MCP server (`ToolArgumentCheck`), because the SDK drops unknown ones silently. The editor checks parameters again (`InspectRoute.CheckParameters`), because `curl` does not go through the server.
- What a client should know before it uses any tool belongs in `ServerGuide`.
- Queries about the world live in `WorldInspector`, those about its theme catalog in `CatalogInspector`, everything else in areas (`IInspectArea`), listed in `InspectActions`. Areas are engine-free and tested; they reach the UI only through control interfaces (`ILevelGenControl`, `IEditorUiControl`, `IGraphViewControl`).
- Generation commands go only through `ILevelGenControl`. Never call the commands of `ILevelGenService` directly: buttons, forms, camera and status log would not follow.
- Read and check all parameters before changing anything, so that a refused request changes nothing.
- UI for something a tool can change must follow the change, for example by reading the service every frame as the view toolbar does.
- A new kind of map object with a place belongs in `MapObjectBounds`, or `camera/frame` cannot show it.
- A new kind of piece belongs in `PieceBoxes`, or `camera/views` looks through it. It takes every door as closed.
- Anything that ends the endpoint, like `editor/quit`, answers with an `InspectLastAnswer`: its work runs only after the answer was sent and the client had time to read it.

### Crashes

Environment is set up for crashes. See `DOTNET_DbgMiniDumpName` to know where full dumps are.

When you run the app yourself and it may crash, start it like this (PowerShell) so the dump gets written completely:

```powershell
$p = Start-Process dotnet -ArgumentList 'run','--project','LostInLimbo.LevelEditor.Windows' -PassThru -RedirectStandardError <scratchpad>\stderr.txt
$p.WaitForExit()
```

- Do **not** pipe the app's output (for example `dotnet run ... | Select-Object -Last 15`). Doing that once produced a truncated dump (about 1 GB instead of about 1.5 GB) that `dotnet-dump` could not open.
- Wait for the process to exit before you touch the dump: the runtime writes it before the process exits.
- `stderr.txt` contains the managed stack trace of an unhandled exception. A native crash has details only in the dump.
- Check the dump with `dotnet-dump analyze <dump> -c "pe" -c "exit"`. If it fails with "did not contain a system info stream", the dump is truncated.
- Analyze a dump before rebuilding, so the `.pdb` files in `Bin/Windows/<Configuration>/` still match it.

## Asset generation

See `Docs/Blender/ASSET-GENERATION.md`. Read only when needed.

## Other

- **Never commit or push.** The user reviews and commits manually. Human has last word.

## Library updates

When updating editor to conform to library changes, ensure MCP and related stuff (inspector, tests) is also up to date.

## When uncertain

Stop and ask before implementing changes that involve:

- A new NuGet package (for this repo or LevelGen).
- A target-framework, Stride-version or graphics-API change.
- A `LostInLimbo.LevelGen` API or version change, or any change to how it is consumed.
- Non-trivial hand-edits of serialized `.sd*` assets, asset GUID changes, or `.sdpkg` structure changes.
- A breaking public-API change in editor code.
- Anything nondeterministic in generation-related behavior.
