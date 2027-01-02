# LostInLimbo.LevelEditor.Mcp

MCP server (stdio) that lets AI assistants such as Claude Code inspect the generated world (`LilWorld`) of a running level editor and operate the editor as its user does.

It forwards each tool call to the editor's local HTTP endpoint (`LostInLimbo.LevelEditor.Game/Extra/Inspect/WorldInspectServer.cs`) and returns the editor's JSON unchanged. It references neither Stride nor LevelGen. Many tools only read; the others change what the editor shows or its settings, write and delete files, or quit the editor.

## Requirements

- The editor must be running as a **Debug** build. Release builds have no inspection endpoint.

  ```bash
  dotnet run --project LostInLimbo.LevelEditor.Windows
  ```

- Tools about the graph and the map need a generated world (`generation_start`, or F5 or Start in the editor). Without one they fail with a "No generated world" error.

## Setup

The repository root `.mcp.json` registers the server as `lil-editor`, so Claude Code picks it up when started in the repository (restart the session after changing `.mcp.json`):

```json
{
  "mcpServers": {
    "lil-editor": {
      "type": "stdio",
      "command": "powershell",
      "args": ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "LostInLimbo.LevelEditor.Mcp/Start-McpServer.ps1"]
    }
  }
}
```

| Environment variable | Default                   | Meaning                         |
|----------------------|---------------------------|---------------------------------|
| `LIL_INSPECT_URL`    | `http://localhost:47811/` | Address of the editor endpoint. |

`Start-McpServer.ps1` builds the server into `Bin/McpServer/`, copies it to a folder of its own in `Bin/McpServer/run/` and runs that copy. Windows locks the files of a running program, so this way no running server keeps `dotnet build` or another session from building a changed one. Copies that no longer run are deleted at the next start.

If Claude Code can't connect (`CONNECTION_CLOSED`), the reason is in its log, for example a build error: `%LOCALAPPDATA%\claude-cli-nodejs\Cache\<project>\mcp-logs-lil-editor\`. The very first build can take longer than Claude Code waits; `/mcp` then tries again.

Logs go to stderr; stdout carries only the protocol.

## Tools

Each tool describes itself to the client, so there is no list here. In Claude Code, `/mcp` shows them. The editor lists its routes at `http://localhost:47811/help`; a tool is named like its route, with `_` for `/` and `-` (`map/cells` is `map_cells`).

General hints for the client are in `Inspect/ServerGuide.cs`; the server sends them when a client connects.

### Map object kinds

| Kind            | Id                | Notes                                                                                                      |
|-----------------|-------------------|------------------------------------------------------------------------------------------------------------|
| `spaces`        | Space id          | Bounds and chunk count.                                                                                    |
| `areas`         | Area id           | Theme, subtheme, zone, builder and tag strings resolved. `effectiveDegeneration`: its own or the inherited. `poiIds`: the graph node's points of interest it realizes. `facades`: outer walls designed as one. |
| `openings`      | Opening id        | Keys of the asset and dressings resolved; no `assetName` = the theme's default. `passableFrom` `None`: a door that never opens. `frame`, `dressingFrontDepth`, `dressingBackDepth`: how far its frame and dressings reach. |
| `features`      | Feature id        |                                                                                                            |
| `passages`      | Passage id        |                                                                                                            |
| `portals`       | Portal id         |                                                                                                            |
| `entities`      | Entity id         | Key of the entity type resolved, which is also the asset's (a reservation has none).                       |
| `objectLinks`   | Link id           |                                                                                                            |
| `pieces`        | List index + 1    | Asset key and materials 0 to 2 resolved. `colors` and `textures`: what it got from color and texture sets of the catalog, by slot. |
| `strings`       | String id (index) | The map's string table.                                                                                    |
| `boundaryTypes` | Table index       | Key resolved.                                                                                              |
| `finishes`      | Table index       | Key resolved, which is the material's.                                                                     |
| `entityTypes`   | Table index       | Key resolved. `box` is what is drawn, `mapCollisions` what counts when things are placed (empty: the box). |

Kinds may also be written with hyphens or underscores, case ignored (`boundary-types`).

### Theme catalog

`catalog_entries` lists the catalog of the world shown, `catalog_entry` gives one entry. An imported map brings its own catalog, which may differ from the editor's. The editor's catalogs for new levels are told by `forms` (`catalogs`) and picked with `catalog` in `set_forms`, `generation_start`, `generation_step` or `generation_loop`. When the picked one can't be used, `status` lists why (`catalogProblems`) and no level is shown (`problem` in `view`). Entries are named by paths, the same ones as in validation issues:

| Path                                                        | Entry                                       |
|-------------------------------------------------------------|---------------------------------------------|
| `assets/<key>`, `materials/<key>`, `boundaryTypes/<key>`, `colorSets/<key>`, `textureSets/<key>`, `wearSets/<key>` | Entry of a shared table.    |
| `<theme>`                                                   | Whole theme.                                |
| `<theme>/zones/<key>`, `<theme>/subthemes/<key>`            | Part of a theme.                            |
| `<theme>/knobs/<knob>/<value>`                              | Value of a knob.                            |
| `<theme>/assets/<number>`, `<theme>/materials/<number>`     | Include of a theme, counted from 0.         |
| `degeneration`, `degeneration/assets/<number>`              | What degeneration does, or one include.     |
| `description`                                               | Style of all assets and materials, a text.  |

Paths may go further into an entry (`assets/<key>/light/color`). Entries come in the library's catalog format, where unset fields and empty lists are left out.

### Config override

The parameters `startBuilder`, `startSize`, `startTheme`, `startSubtheme`, `startZone`, `startTags` and `startGraph` of `set_forms`, `generation_start`, `generation_step` and `generation_loop` say what a map starts with, `graphBuilder` how its level graph is made. They fill the form "Config override" of the editor. `auto` sets a value back, what isn't given stays. `forms` lists the choices, which depend on the picked catalog, theme and subtheme. A value that isn't among them, or a size or tag that isn't allowed, is refused, and nothing changes.

They count only while the override is on (`overrideActive`). Without that parameter, any value other than `auto` for one of them switches it on, and then the values already in the form count too: see `forms`, which tells them also while it is off. `overrideActive` `false` switches it off and keeps them.

For example, a bathroom of 4 × 7 m with start and exit: `catalog` `home`, `startBuilder` `room.bathroom`, `startSize` `4 x 7 x 3`, `startGraph` `yes`, `graphBuilder` `OneNode`.

### Looking at an object

`camera_views` tells from where a piece of furniture, a door, a window or stairs can be seen. Give `position`, `yaw` and `pitch` of a view to `set_camera`, then take a `screenshot`:

```json
{
  "target": { "kind": "entities", "id": 10, "key": "debug.ent.bookcase" },
  "views": [
    { "position": [2.1, 3.4, 2.05], "yaw": 180, "pitch": -20, "side": "Front", "visible": 0.96, "pictureHeight": 0.9,
      "hiddenBy": [{ "kind": "entities", "id": 9, "key": "debug.ent.chair", "share": 0.04 }] }
  ]
}
```

- Views come best first and are at least 45° apart. `visible` counts most, then the front, a natural pitch, and the size in the picture.
- `visible` is the share of the sides toward the camera that is in the picture and not hidden. `hiddenBy` names what hides the rest, not what lies outside the picture.
- What is in the way are the boxes of "Placeholder" (`PieceBoxes`), with any realizer. Models may fill them less: what stands under a table counts as hidden. Glass hides nothing.
- When nothing can be seen, `views` is empty and `hiddenBy` stands beside it.
- The result depends on the shape of the editor window, but not on where the camera is.
- Doors and windows count as closed, also while they are open.

### Doors, windows and moving parts

`leaves` lists what can be opened: `opening` is the id of the door or window (`openings` in `map_objects`), `leaf` counts what turns in it, such as both casements of a window. Moving parts of furniture, such as the sliding door of a shower, have `entity` instead (`entities` in `map_objects`). `openAngle` says how far a leaf turns, `slide` how many meters it slides. `set_leaves` with `open` from 0 (closed) to 1 opens all of them, those of one `opening` or `entity`, or one `leaf` of it. They need `seconds` to get there, so wait before a `screenshot`. Only the picture changes, not the level.

### Formats

- Points: `[x, y, z]`; boxes: `{ "min": [x, y, z], "size": [x, y, z] }`, in cells.
- `box` argument: `"x,y,z,sizeX,sizeY,sizeZ"`; `cell` argument: `"x,y,z"`.
- A cell owns its −X, −Y and −Z faces: face `(cell, axis)` lies between `cell − 1` and `cell` on that axis.
- Enums are member names (`"Solid"`, `"Finished"`).
- Map data is in the **LevelGen frame** (Z up). The camera and machinima use the **Stride frame** (Y up, −Z forward):
  level `(x, y, z)` is Stride `(x, z, −y)`. The `camera` tool reports both.

## Errors

Failures come back as MCP tool errors:

- Bad arguments: "'map_cell' was not called: argument 'cell' is required." Unknown, missing and wrongly typed arguments are found by this server (`Inspect/ToolArgumentCheck.cs`); the editor checks the values.
- Editor not running (or a Release build): "The level editor is not reachable at ...".
- Editor too slow: "The level editor did not answer '...' within 45 s." It may still carry out the request, so ask `status` before repeating it.
- Editor error answers, with the editor's message:
  - 400: bad argument, a map file that cannot be read or written, or a folder that cannot be listed.
  - 403: refused. The request came from a web page, or a request that writes or changes something came without the header `X-Lil-Inspect: 1`.
  - 404: unknown route, object or catalog entry.
  - 405: wrong HTTP method. If a tool fails with it, this server is older than the editor: restart it (`/mcp`).
  - 409: no generated world, a world without a theme catalog, no run started, an export file that already exists, or a command that is not possible now (the message says why).
  - 500: unexpected error in the editor; the message holds the exception with its stack trace.
  - 503: the editor is still loading, is closing, or did not answer in time. A command that was not answered in time because the editor hangs is not carried out later, unless the message says that it was accepted.

## Without MCP

The same answers are available directly from the editor, for example `curl http://localhost:47811/summary` or `curl http://localhost:47811/help`.

Routes that write or change something (`/help` tells the method of each) need a POST with a header that web pages cannot send:

```bash
curl -d "" -H "X-Lil-Inspect: 1" "http://localhost:47811/export?path=C%3A%5Ctemp%5Cworld.lilmap"
curl -d "" -H "X-Lil-Inspect: 1" "http://localhost:47811/generation/start?seed=mordor&then=pause"
```

Use `-d ""`, not `-X POST`: Windows refuses a POST without a length.

Do not send `Connection: close`: on some computers such a request never gets its answer. Something below the editor, in Windows or a network filter, loses the end of an answer when the server closes the connection. It was seen on a computer with Avast; the cause is not confirmed. `curl` keeps the connection open by default. In Python use `http.client`, because `urllib` always asks for the close.

## Development

- How to add a route and its tool: "Developing endpoints" in the root `AGENTS.md`.
- Tests: `LostInLimbo.LevelEditor.Mcp.Tests` (fake HTTP handler, no editor needed). `InspectActionsTests` in `LostInLimbo.LevelEditor.Tests` checks that every route has its tool and that both take the same parameters.
- The running server is the old one until it is restarted (`/mcp`). Other sessions keep theirs.
