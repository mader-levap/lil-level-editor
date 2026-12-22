# LostInLimbo.LevelEditor.Mcp

MCP server (stdio) that lets AI assistants such as Claude Code inspect the generated world (`LilWorld`) of a running level editor.

It forwards each tool call to the editor's local HTTP endpoint (`LostInLimbo.LevelEditor.Game/Extra/Inspect/WorldInspectServer.cs`) and returns the editor's JSON unchanged. It references neither Stride nor LevelGen. Every tool only reads, except `export_world`, which writes a file.

## Requirements

- The editor must be running as a **Debug** build. Release builds have no inspection endpoint.

  ```bash
  dotnet run --project LostInLimbo.LevelEditor.Windows
  ```

- Most tools need a generated world (press F5 or Start in the editor). Without one they fail with a "No generated world" error.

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
  - 400: bad argument.
  - 403: refused. The request came from a web page, or an export came without the header `X-Lil-Inspect: 1`.
  - 404: unknown route or object.
  - 405: wrong HTTP method. If `export_world` fails with it, this server is older than the editor: restart it (`/mcp`).
  - 409: no generated world, or no run started.
  - 503: the editor did not answer in time.

## Without MCP

The same answers are available directly from the editor, for example `curl http://localhost:47811/summary` or `curl http://localhost:47811/help`.

`export` writes a file, so it needs a POST with a header that web pages cannot send:

```bash
curl -d "" -H "X-Lil-Inspect: 1" "http://localhost:47811/export?path=C%3A%5Ctemp%5Cworld.lilmap"
```

Use `-d ""`, not `-X POST`: Windows refuses a POST without a length.

## Development

- Add a route in `WorldInspector` (Game project; POST if it writes something), then the matching tool in `Inspect/WorldInspectTools.cs`.
- Tests: `LostInLimbo.LevelEditor.Mcp.Tests` (fake HTTP handler, no editor needed).
