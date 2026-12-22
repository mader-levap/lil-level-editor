# LostInLimbo.LevelEditor.Mcp

MCP server (stdio) that lets AI assistants such as Claude Code inspect the generated world (`LilWorld`) of a running level editor and operate its level generation.

It forwards each tool call to the editor's local HTTP endpoint (`LostInLimbo.LevelEditor.Game/Extra/Inspect/WorldInspectServer.cs`) and returns the editor's JSON unchanged. It references neither Stride nor LevelGen. Most tools only read. `export_world` writes a file, and the [generation tools](#generation-tools) change what the editor shows.

## Requirements

- The editor must be running as a **Debug** build. Release builds have no inspection endpoint.

  ```bash
  dotnet run --project LostInLimbo.LevelEditor.Windows
  ```

- Most tools need a generated world (`generation_start`, or F5 or Start in the editor). Without one they fail with a "No generated world" error.

## Setup

The repository root `.mcp.json` registers the server as `lil-editor`, so Claude Code picks it up when started in the repository (restart the session after changing `.mcp.json`):

```json
{
  "mcpServers": {
    "lil-editor": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "LostInLimbo.LevelEditor.Mcp", "--verbosity", "quiet"]
    }
  }
}
```

| Environment variable | Default                   | Meaning                         |
|----------------------|---------------------------|---------------------------------|
| `LIL_INSPECT_URL`    | `http://localhost:47811/` | Address of the editor endpoint. |

Logs go to stderr; stdout carries only the protocol.

## Tools

Lists are paged: `offset` (default 0) and `limit` (default 100, max 1000). Each page reports `total`, `offset`, `count` and `items`.

| Tool          | Editor route  | Arguments                                                | Answer                                                                                                                                  |
|---------------|---------------|----------------------------------------------------------|-----------------------------------------------------------------------------------------------------------------------------------------|
| `status`      | `status`      | none                                                     | Generation result, seed, seed text, completion, elapsed time, error (of a failed run, or why a paused run could not be resumed; check the result to detect a failure), validation issue counts, command version, whether a world exists, run id, phase. Start here. |
| `camera`      | `camera`      | none                                                     | Main camera pose. Stride frame (what machinima waypoints use): `position`, `rotation`, `yawPitchRollDegrees`, `forward`. LevelGen frame (comparable with map data): `levelPosition`, `levelForward`. Plus `waypointCode`, a ready-to-paste JSON waypoint line for machinima files. Needs no world. |
| `summary`     | `summary`     | none                                                     | Phase, steps, run id, revisions, object counts per list, live spaces with bounds and chunk counts.                                       |
| `issues`      | `issues`      | `severity` (`error`/`warning`), `offset`, `limit`        | Validation issues with code, message and subjects (graph ids, map ids, cell boxes, face rects).                                         |
| `run_inputs`  | `run-inputs`  | none                                                     | Seed text, properties (`PropMain`) and generated configuration (`CnfLevelGeneration`) in the canonical LevelGen JSON format.            |
| `graph_nodes` | `graph/nodes` | `offset`, `limit`                                        | Graph nodes, short form: id, build order, relative size, max edges, degree, secret, group, POI count.                                   |
| `graph_node`  | `graph/node`  | `id` (GUID)                                              | One node in full, the edges that touch it, and the ids of the map areas that realize it.                                               |
| `graph_edges` | `graph/edges` | `offset`, `limit`                                        | Graph edges: id, from, to, direction, chokepoint, secret, conditions.                                                                   |
| `graph_edge`  | `graph/edge`  | `id` (GUID)                                              | One edge and the ids of the map passages that realize it.                                                                               |
| `map_objects` | `map/objects` | `kind`, `space`, `includeRemoved`, `offset`, `limit`     | Objects of one map list. Removed objects are skipped unless `includeRemoved` is set. `space` filters kinds that have one (areas, openings, features, entities, pieces). |
| `map_object`  | `map/object`  | `kind`, `id`                                             | One map object by id, removed ones included.                                                                                            |
| `map_cells`   | `map/cells`   | `space`, `box`, `includeEmpty`, `faces`, `limit`         | Cells of a box in z, y, x order: fill, shape, material, feature, owning area; with `faces`, each cell's own non-empty −X/−Y/−Z faces. Empty cells are skipped unless asked. At most 262 144 cells scanned and 5 000 returned (default 500). |
| `map_cell`    | `map/cell`    | `space`, `cell`                                          | One cell with all six non-empty faces around it, its owning area and its feature.                                                       |
| `map_chunks`  | `map/chunks`  | `space`, `offset`, `limit`                               | Chunks of a space in key order, with their cell box and the revision of their last change.                                              |
| `export_world`| `export`      | `path` (absolute)                                        | Writes the whole world as a binary LevelGen world file (`LevelGenWorldSerializer`), overwriting it; answers path and size.              |

### Generation tools

These replace or discard the level the user sees. The editor's buttons, forms, camera and status log follow, as if the user had clicked.

| Tool               | Editor route       | Arguments                              | Effect                                                                                     |
|--------------------|--------------------|----------------------------------------|--------------------------------------------------------------------------------------------|
| `generation_start` | `generation/start` | form values, `then`, `afterMs`, `wait` | Generates a level, or continues a paused run to its end.                                   |
| `generation_step`  | `generation/step`  | form values, `wait`                    | Makes one step; starts a new run when none is paused.                                      |
| `generation_pause` | `generation/pause` | `wait`                                 | Pauses the running run after its current step.                                             |
| `generation_stop`  | `generation/stop`  | `wait`                                 | Stops the running run, or discards a paused one.                                           |
| `generation_clear` | `generation/clear` | none                                   | Clears the map.                                                                            |
| `generation_loop`  | `generation/loop`  | `on` (required), form values           | Switches the loop on or off. The loop ends by itself at the first failure.                 |
| `import_world`     | `import`           | `path` (absolute)                      | Shows a map file. A map that is not complete becomes a paused run that can be continued.   |

- **Form values** are `seed`, `difficulty` (0, 5, 10, 15 or 20), `manyThemes` and `graphBuilder` (`OneNode`, `Simple`, `Linear`, or `auto` for no override). They are written into the editor's forms and stay there; what is left out keeps its value. A paused run keeps its own values, so giving some is refused then.
- **`then`** (`pause` or `stop`) is carried out by the editor itself, `afterMs` milliseconds (0 to 5000) after the start. A run usually ends before a second call arrives, so this is the way to pause or stop one. With 0 it follows in the same frame.
- **`wait`** (default true): answer when the run has ended and the level is drawn, but after 10 s at the latest. Switching the loop on never waits.
- A command is accepted exactly when its button in the editor is enabled. So during a loop only `generation_loop` with `on` = false works. Nothing is accepted while a machinima plays.

Answer:

| Field      | Meaning                                                                                                                          |
|------------|----------------------------------------------------------------------------------------------------------------------------------|
| `status`   | Same as the answer of `status`.                                                                                                  |
| `settled`  | Whether nothing is going on anymore and the level on screen follows the status.                                                  |
| `followUp` | Only with `then`: `command`, `done`, and the `reason` when it was not done, for example because the run had already ended.       |
| `log`      | Lines added to the editor's status log since the command, with `severity` and `text`.                                            |

### Map object kinds

| Kind            | Id                | Notes                                                    |
|-----------------|-------------------|----------------------------------------------------------|
| `spaces`        | Space id          | Bounds and chunk count.                                  |
| `areas`         | Area id           | Theme, subtheme, zone, builder and tag strings resolved. |
| `openings`      | Opening id        |                                                          |
| `features`      | Feature id        |                                                          |
| `passages`      | Passage id        |                                                          |
| `portals`       | Portal id         |                                                          |
| `entities`      | Entity id         |                                                          |
| `objectLinks`   | Link id           |                                                          |
| `pieces`        | List index + 1    | Asset key resolved.                                      |
| `strings`       | String id (index) | The map's string table.                                  |
| `boundaryTypes` | Table index       | Key resolved.                                            |
| `finishes`      | Table index       | Key resolved.                                            |
| `entityTypes`   | Table index       | Key resolved.                                            |

Kinds may also be written with hyphens or underscores, case ignored (`boundary-types`).

### Formats

- Points: `[x, y, z]`; boxes: `{ "min": [x, y, z], "size": [x, y, z] }`, in cells.
- `box` argument: `"x,y,z,sizeX,sizeY,sizeZ"`; `cell` argument: `"x,y,z"`.
- A cell owns its −X, −Y and −Z faces: face `(cell, axis)` lies between `cell − 1` and `cell` on that axis.
- Enums are member names (`"Solid"`, `"Finished"`).
- Map data is in the **LevelGen frame** (Z up). The camera and machinima use the **Stride frame** (Y up, −Z forward):
  level `(x, y, z)` is Stride `(x, z, −y)`. The `camera` tool reports both.

## Errors

Failures come back as MCP tool errors:

- Editor not running (or a Release build): "The level editor is not reachable at ...".
- Editor error answers, with the editor's message:
  - 400: bad argument, or a map file that cannot be read.
  - 403: refused. The request came from a web page, or a request that writes or changes something came without the header `X-Lil-Inspect: 1`.
  - 404: unknown route or object.
  - 405: wrong HTTP method. If a tool fails with it, this server is older than the editor: restart it (`/mcp`).
  - 409: no generated world, no run started, or a command that is not possible now (the message says why).
  - 503: the editor is still loading, or did not answer in time. A command that was not answered in time because the editor hangs is not carried out later.

## Without MCP

The same answers are available directly from the editor, for example `curl http://localhost:47811/summary` or `curl http://localhost:47811/help`.

`export`, `import` and the `generation/...` routes write or change something, so they need a POST with a header that web pages cannot send:

```bash
curl -d "" -H "X-Lil-Inspect: 1" "http://localhost:47811/export?path=C%3A%5Ctemp%5Cworld.lilmap"
curl -d "" -H "X-Lil-Inspect: 1" "http://localhost:47811/generation/start?seed=mordor&then=pause"
```

Use `-d ""`, not `-X POST`: Windows refuses a POST without a length.

## Development

- Add a route that reads or exports in `WorldInspector` (Game project; POST if it writes something), then the matching tool in `Inspect/WorldInspectTools.cs`.
- Add a route that operates the editor in `InspectCommands` and in the route list of `WorldInspector`, then the matching tool in `Inspect/GenerationTools.cs`.
- Tests: `LostInLimbo.LevelEditor.Mcp.Tests` (fake HTTP handler, no editor needed).
