# Machinima

Scripted camera (and object) motion for devlog clips, trailers and sneak-peeks. Code lives in
`LostInLimbo.LevelEditor.Game/Extra/Machinima/`, tests in `LostInLimbo.LevelEditor.Tests/Extra/Machinima/`.

## Status

| Phase | Content | State |
|---|---|---|
| 1 | Data model, engine-free sampler, player script, hardcoded animation, F12 start/stop, Ctrl+F12 pose logging | **done** |
| 2 | Save/load animations as JSON files; Machinima panel (browse, select, play, delete); selection saved | **done** |
| 3 | In-editor authoring: record/edit waypoints, path preview gizmos, scrubbing | planned |
| 4 | More channels (FOV, entity visibility, timed events); fixed-timestep capture mode and frame export | planned |
| 5 | Anchors: positions relative to level bounds or rooms, so clips survive a seed change | planned |

## Decisions (phase 1)

- **Coordinates:** world space (Stride coordinates). An animation is authored for one known seed; generate that
  seed, then play.
- **During playback:** the Gum UI is hidden and `BasicCameraController` ignores input. F5 is ignored. The debug
  overlay stays as it is, area tags included, so it can be recorded; Ctrl+D toggles it (`PlaybackUiHider` hides the
  Gum root's children except the world labels, and shows exactly those again afterwards).
  On stop, every animated object gets back the pose it had before playback.
- **Rotation:** stored as a `Quaternion`; factory helpers build it from a look-at point or from yaw/pitch/roll in degrees.
  Files may use any of the three forms (see "Animation files").
- **Time source:** `Game.UpdateTime.Elapsed` (real time). Frame drops do not slow the motion down. A fixed-timestep
  capture mode is phase 4.

## Naming

- All machinima data types carry the `Mch` prefix (`MchAnimation`, `MchTrack`, `MchWaypoint`).
- Enums keep the project's `En` prefix followed by `Mch` (`EnMchEasing`, `EnMchInterpolation`, `EnMchTargetKind`).

## Folder layout

```text
Extra/Machinima/
├ Data/         - Immutable data model (Mch* records and enums). Engine-free; Stride.Core.Mathematics only.
├ Evaluation/   - Easing, track sampling, playback clock. Engine-free and unit tested.
├ Storage/      - JSON file format (DatMch* records) and MchAnimationSerializer. Engine-free and unit tested.
├ Library/      - MchLibrary (service): the animation files of the folder, the selected one, save and delete.
└ Playback/     - MchPlaybackState (service), MchPlayerScript (Stride script), MchPoseWriter (world poses to transforms),
                  MchWaypointJsonFormatter.

UI: Ui/Gum/App/Machinima/ (GumMachinimaPanel, MchLibraryPanelModel) and Ui/Gum/Components/ConfirmDialog/.
```

## Data model

All types are immutable `sealed record`s. Constructors validate their input and throw on bad data.

| Type | Contents |
|---|---|
| `MchAnimation` | `Name`, optional `Description` (free text, may span lines with `\n`; empty when none; no effect on playback), `Tracks` (≥ 1), `PreRollSeconds` (hold first poses, so recording can start cleanly), `PostRollSeconds` (hold last poses), `Loop` (repeat the motion until stopped; default false). `DurationSeconds` = pre-roll + longest track + post-roll (one playthrough). |
| `MchTrack` | `Name`, `Target`, `Waypoints` (≥ 1, strictly rising times, first ≥ 0), `Interpolation` (default `Smooth`). One track animates one object. Look-at and plain waypoints can be mixed: `LookAtWaypoints` lists the look-at ones, `UsesLookAt` is true when there is at least one. |
| `MchTarget` | `Kind` (`MainCamera`, `EntityByName`) and `EntityName`. Factories `MchTarget.MainCamera`, `MchTarget.Entity(name)`. |
| `MchWaypoint` | Optional `Name` (label only, no effect), `TimeSeconds` (relative to the end of pre-roll), `Position`, `Rotation` (normalized), `Easing` — applies to the segment that **leaves** this waypoint. Optional `LookAtPoint` (set by `FromLookAt`). Factories `FromLookAt(...)` and `FromYawPitchRoll(...)`. |
| `MchPose` | `Position` + `Rotation`: what the sampler returns for one track at one time. |
| `EnMchEasing` | `Linear`, `EaseIn`, `EaseOut`, `EaseInOut` (cubic). |
| `EnMchInterpolation` | `Linear` (lerp + slerp) or `Smooth` (time-knotted cubic Hermite / Catmull-Rom position + squad rotation). |

Planned extensions (later phases): field of view and other camera channels on `MchWaypoint`, visibility and
timed events on `MchTrack`, anchors on `MchTarget`/`MchWaypoint`, a per-waypoint aim weight (for example 0.5 for
"half aiming"; today it is 1 for look-at waypoints and 0 for plain ones).

## Evaluation

- `MchEasingFunctions.Apply(easing, t)` maps local segment time `t ∈ [0, 1]` to `[0, 1]`.
- `MchTrackSampler.Sample(track, time)`:
  - Before the first waypoint: first pose. After the last: last pose.
  - Otherwise finds the segment, applies the leaving waypoint's easing to the local `t`, then interpolates.
  - **Position, Smooth:** cubic Hermite with tangents `(p[i+1] − p[i−1]) / (t[i+1] − t[i−1])`, time used as the knots,
    so speed stays continuous across segments of different lengths. End tangents are one-sided.
    Easing other than `Linear` breaks that continuity on purpose (for example `EaseInOut` stops at the waypoint).
  - **Holds, Smooth:** a waypoint equal to a neighbour (same position, look-at point or key rotation; a hold such as a repeated waypoint) gets zero velocity in that channel. The camera eases into the hold, stays still during it and eases out, instead of overshooting and drifting during the hold.
  - **Rotation, Smooth:** squad with control points and blends computed in `MchTrackSampler`. Stride's
    `Quaternion.SquadSetup` uses `Exponential(q)` where the inverse belongs, and `Quaternion.Squad` blends with the
    shortest-path `Slerp`, which sends turns over about 120° between neighbouring keys the wrong way; see
    `Docs/Stride/STRIDE-MATH.md`. All key quaternions of a track are sign-aligned to their predecessor first, so the
    turn from key to key takes the short way.
  - **Look-at** (tracks with `UsesLookAt`): see "Look-at and mixing" below.
- `MchPlayback`: plain state machine (start, advance by delta time, finished, sample a track). Handles pre/post-roll
  and looping, so the script has no timing logic.
  - **Looping** (`MchAnimation.Loop`): pre-roll plays once, then the motion repeats until F12/Esc. At `MotionSeconds`
    track time jumps back to 0 instantly (no blending); post-roll is not used and the animation never finishes.
    Tracks shorter than the longest hold their last pose until the jump. A looping animation needs motion
    (`MotionSeconds > 0`).

### Look-at and mixing

A track can mix look-at waypoints (`FromLookAt`) and plain ones (`FromYawPitchRoll`, constructor). Three channels are
sampled and blended:

1. **Key rotation:** the interpolated `Rotation` of all waypoints (squad or slerp, as above). `FromLookAt` stores the
   aimed rotation, so look-at waypoints take part too.
2. **Look-at point:** interpolated over the look-at waypoints only (`LookAtWaypoints`), with the track's interpolation
   and the easing of the look-at sub-segment's start waypoint. Held before the first and after the last of them.
3. **Aim weight:** 1 at look-at waypoints, 0 at plain ones. Inside a segment it is blended with smoothstep
   (3t² − 2t³ of the eased segment time), so the handover starts and ends with no jump in turning speed.

Rotation = key rotation slerped towards the rotation aimed at the point (`MchWaypoint.TryLookRotation`, no roll) by
the aim weight. If the aim is undefined (point on the object, or straight above or below it), the key rotation is
used. At each waypoint time the result is that waypoint's own pose. A track of only look-at or only plain waypoints has
a constant weight and behaves as before mixing existed.

Examples:

- `plain → look-at → plain`: starts on a fixed framing, eases into tracking the subject, eases out to the last framing.
- `look-at → plain`: keeps aiming at the first point while easing towards the plain framing.
- `look-at A → plain → look-at B`: the point glides from A's point to B's while the aim fades out and back in.

### Why look-at needs its own channel

Interpolating two key rotations turns the object at the interpolation's own pace; keeping a point in view needs a
different pace. On a fast pass the turn must be slow far from the point and fast at the closest approach. Example: a
straight 2 s pass that comes 11 units from the point with a 140° turn: interpolated key rotations lead the point by
up to about 16°, then lag it by about 11°, so the point swings across the frame. Re-aiming every sample keeps it centred.

## Playback

- `MchPlaybackState` — service registered in `LostInLimboEditor.PrepareContext`. `IsPlaying`, `IsPlayingChanged`,
  `RequestStop()`, `RequestPlay(animation)`. Lets the camera controller and the UI react to playback, and the
  Machinima panel start it, without knowing the player.
- `MchPlayerScript` — Stride script on the `Machinima` entity of `MapScene` (added in Game Studio).
  - **F12** starts the animation selected in the library, or stops the one playing. With nothing (or an invalid file)
    selected it logs a warning. Ignored while the main menu or a dialog is open.
  - **Play** in the Machinima panel starts the selected animation (through `RequestPlay`).
  - **Esc** during playback stops it (routed through `EscapeKeyRouter`; the main menu does not open).
  - **Ctrl+F12** logs the main camera's pose as a ready-to-paste JSON waypoint line:
    `{"time":0,"position":[x,y,z],"yawPitchRoll":[yaw,pitch,roll]},`. The `camera` tool of the `lil-editor` MCP
    server returns the same line (`waypointCode`).
  - Resolves targets on start (`MainCamera` = compositor camera slot 0; `EntityByName` = search of the root scene).
    A missing target logs a warning and its track is skipped.
  - Saves each target's (local) pose on start and restores it on stop.
- `MchPoseWriter` — puts an animated entity at its world pose, also below parents that are moved, turned or scaled, and in
  a scene with an offset. When parent and child are both animated, each follows its own world path; the parent is written
  first. An entity without a track of its own rides along with its parents. Limits:
  - Below a parent that is turned and unevenly scaled, the position is right but the shape is skewed.
  - A script that moves the parent must run before `MchPlayerScript` (script `Priority`), or the entity lags one frame.
  - Entities attached to a model's bone (`ModelNodeLinkComponent`) are not supported.
  - The main camera must have no parent: Ctrl+F12, the camera controller, the camera framing and the `camera` tool use
    its local pose as its world pose.

## Animation files

Animations are JSON files in the `Machinima` folder next to the editor settings
(`%LOCALAPPDATA%\LostInLimbo\LevelEditor\Machinima\*.json`); the file name is the animation's id. The folder path is
resolved in `LostInLimboEditor` (the only place that knows machine paths). `MchAnimationSerializer` reads and writes
them; `MchLibrary` lists them (invalid files too, with the reason), keeps the selection, saves and deletes.

```json
{
  "formatVersion": 1,
  "name": "Room sneak-peek",
  "description": "Low pass across the scene at eye height (1.33 m), looking at the room,\nthen a fast fly-off into the distance.",
  "preRollSeconds": 2,
  "postRollSeconds": 2,
  "loop": false,
  "tracks": [
    {
      "name": "Camera",
      "target": {"kind":"MainCamera"},
      "interpolation": "Smooth",
      "waypoints": [
        {"name":"start","time":0,"position":[-15,1.33,27],"lookAt":[0,1,0]},
        {"time":2,"position":[27,1.33,-15],"yawPitchRoll":[45,-10,0],"easing":"EaseOut"},
        {"time":8,"position":[217,1.33,-205],"rotation":[0,0.38268343,0,0.9238795]}
      ]
    }
  ]
}
```

- Positions are Stride world coordinates (Y up), vectors are number arrays.
- Rotation of a waypoint: `lookAt` (aim at a point), or `yawPitchRoll` in degrees, or `rotation` as a quaternion
  `[x, y, z, w]`. `lookAt` may come with one of the other two as its key rotation; without `lookAt`, give exactly one.
- Waypoint `name` is optional and only a label (to refer to a waypoint, for example in error messages or when asking
  for changes); missing or empty means no name. It has no effect on playback.
- `description` is optional free text (empty when missing); `\n` starts a new line. The panel shows it.
- Optional, with defaults: `name` (file name), `preRollSeconds`/`postRollSeconds` (1.5), `loop` (false), track
  `name` ("Track N"), `target` (main camera; `{"kind":"EntityByName","entityName":"..."}` for an entity),
  `interpolation` (`Smooth`), `easing` (`Linear`). Unknown members are ignored.
- Errors name the track and waypoint (for example `Track 1 ('Camera'), waypoint 3: The position is missing.`); the
  panel shows them for invalid files.
- Writing puts each waypoint on one line, writes `lookAt` alone when the key rotation is just the aim, otherwise
  `yawPitchRoll` (the quaternion only when rounded angles would not rebuild the rotation).

## Machinima panel

The **Machinima** button of the editor toolbar (under Level information) opens a card that lists the files (name,
length, loop; invalid files in red and listed first, then the rest alphabetically). Choosing a row selects it (choosing it again deselects it), and the card shows its file, description (when set), length with holds,
track and waypoint counts, or the problem of an invalid file. Buttons above the details: **Play**, **Delete…** (asks in a
confirmation dialog; Enter confirms, Esc cancels), **Refresh** (rescan; opening the card rescans too). The selection
is saved with the editor settings (`machinima.selectedAnimation`) and restored at startup, so F12 works without
opening the card.

AI can do the same through the `lil-editor` MCP server (Debug builds): `machinima` lists the files, `machinima_select`,
`machinima_play`, `machinima_stop`, `machinima_refresh` and `machinima_delete` do what the panel does. The latter deletes
without asking; the status log of the level generation panel names the deleted file.

## Authoring a clip

1. Generate the level with the seed you want to show.
2. Fly the editor camera to each spot of the planned path and press **Ctrl+F12**; copy the logged lines.
3. Paste them into the `waypoints` of a file in the Machinima folder and fix up the times and easing. To keep the
   camera on a subject, give `lookAt` instead of `yawPitchRoll`. Look-at and plain waypoints can be mixed to ease onto
   and off the subject (see "Look-at and mixing").
4. Open the Machinima panel (or press Refresh), select the file, turn off the debug overlay, start recording,
   press **F12**.

### Seamless loops

The loop jump is instant, so a seamless loop is the author's job:

- The last waypoint must equal the first (same position and rotation or look-at point), placed at the end time.
- The motion must also match across the seam. `Smooth` uses one-sided tangents at the track's ends, so its direction
  of travel kinks at the seam. Prefer `Linear` with dense, evenly spaced waypoints (every waypoint is then the same
  small bend, the seam included), or place `Smooth` waypoints so the end tangents match.
- Example: `room-circle-loop.json`: 120 generated look-at waypoints on a 20 m circle, 1.5 m up, plus a closing
  waypoint equal to the first; `Linear`, 20 s per revolution, default 1.5 s pre-roll before the first lap. It was
  generated in code (angle `±2π·i/120`; the sign picks clockwise or counter-clockwise seen from above); generate such
  files with a small script rather than by hand.

## Hooking up (Game Studio)

Add an entity named `Machinima` (folder `World`) to `Assets/Scenes/MainScene/MapScene` and add the
`MchPlayerScript` component to it. Without it, F12 does nothing.
