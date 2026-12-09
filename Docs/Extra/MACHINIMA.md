# Machinima

Scripted camera (and object) motion for devlog clips, trailers and sneak-peeks. Code lives in
`LostInLimbo.LevelEditor.Game/Extra/Machinima/`, tests in `LostInLimbo.LevelEditor.Tests/Extra/Machinima/`.

## Status

| Phase | Content | State |
|---|---|---|
| 1 | Data model, engine-free sampler, player script, hardcoded animation, F12 start/stop, Ctrl+F12 pose logging | **in progress** |
| 2 | Save/load animations as JSON; select an animation without recompiling | planned |
| 3 | In-editor authoring: record/edit waypoints, path preview gizmos, scrubbing | planned |
| 4 | More channels (FOV, entity visibility, timed events); fixed-timestep capture mode and frame export | planned |
| 5 | Anchors: positions relative to level bounds or rooms, so clips survive a seed change | planned |

## Decisions (phase 1)

- **Coordinates:** world space (Stride coordinates). An animation is authored for one known seed; generate that
  seed, then play.
- **During playback:** the Gum UI is hidden and `BasicCameraController` ignores input. F5 is ignored.
  On stop, every animated object gets back the pose it had before playback.
- **Rotation:** stored as a `Quaternion`; factory helpers build it from a look-at point or from yaw/pitch/roll in degrees.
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
├ Playback/     - MchPlaybackState (service) and MchPlayerScript (Stride script).
└ Animations/   - Hardcoded animations and MchAnimationCatalog (which animation is selected).
```

## Data model

All types are immutable `sealed record`s. Constructors validate their input and throw on bad data.

| Type | Contents |
|---|---|
| `MchAnimation` | `Name`, `Tracks` (≥ 1), `PreRollSeconds` (hold first poses, so recording can start cleanly), `PostRollSeconds` (hold last poses). `DurationSeconds` = pre-roll + longest track + post-roll. |
| `MchTrack` | `Name`, `Target`, `Waypoints` (≥ 1, strictly rising times, first ≥ 0), `Interpolation` (default `Smooth`). One track animates one object. |
| `MchTarget` | `Kind` (`MainCamera`, `EntityByName`) and `EntityName`. Factories `MchTarget.MainCamera`, `MchTarget.Entity(name)`. |
| `MchWaypoint` | `TimeSeconds` (relative to the end of pre-roll), `Position`, `Rotation` (normalized), `Easing` — applies to the segment that **leaves** this waypoint. Factories `FromLookAt(...)` and `FromYawPitchRoll(...)`. |
| `MchPose` | `Position` + `Rotation`: what the sampler returns for one track at one time. |
| `EnMchEasing` | `Linear`, `EaseIn`, `EaseOut`, `EaseInOut` (cubic). |
| `EnMchInterpolation` | `Linear` (lerp + slerp) or `Smooth` (time-knotted cubic Hermite / Catmull-Rom position + squad rotation). |

Planned extensions (later phases): field of view and other camera channels on `MchWaypoint`, visibility and
timed events on `MchTrack`, anchors on `MchTarget`/`MchWaypoint`.

## Evaluation

- `MchEasingFunctions.Apply(easing, t)` maps local segment time `t ∈ [0, 1]` to `[0, 1]`.
- `MchTrackSampler.Sample(track, time)`:
  - Before the first waypoint: first pose. After the last: last pose.
  - Otherwise finds the segment, applies the leaving waypoint's easing to the local `t`, then interpolates.
  - **Position, Smooth:** cubic Hermite with tangents `(p[i+1] − p[i−1]) / (t[i+1] − t[i−1])`, time used as the knots,
    so speed stays continuous across segments of different lengths. End tangents are one-sided.
    Easing other than `Linear` breaks that continuity on purpose (for example `EaseInOut` stops at the waypoint).
  - **Rotation, Smooth:** squad with control points computed in `MchTrackSampler` (Stride's `Quaternion.SquadSetup`
    is buggy: it uses `Exponential(q)` where the inverse belongs; see `Docs/Stride/STRIDE-MATH.md`). All quaternions of a
    track are sign-aligned to their predecessor first, so interpolation takes the short way.
- `MchPlayback`: plain state machine (start, advance by delta time, finished, sample a track). Handles pre/post-roll,
  so the script has no timing logic.

## Playback

- `MchPlaybackState` — service registered in `LostInLimboEditor.PrepareContext`. `IsPlaying`, `IsPlayingChanged`,
  `RequestStop()`. Lets the camera controller and the UI react to playback without knowing the player.
- `MchPlayerScript` — Stride script on the `Machinima` entity of `MapScene` (added in Game Studio).
  - **F12** starts the selected animation, or stops the one playing. Ignored while the main menu is open.
  - **Esc** during playback stops it (routed through `EscapeKeyRouter`; the main menu does not open).
  - **Ctrl+F12** logs the main camera's pose as a ready-to-paste C# line:
    `MchWaypoint.FromYawPitchRoll(0f, new Vector3(...), yaw, pitch, roll),`.
  - Resolves targets on start (`MainCamera` = compositor camera slot 0; `EntityByName` = search of the root scene).
    A missing target logs a warning and its track is skipped.
  - Saves each target's pose on start and restores it on stop.

## Authoring a clip (phase 1 workflow)

1. Generate the level with the seed you want to show.
2. Fly the editor camera to each spot of the planned path and press **Ctrl+F12**; copy the logged lines.
3. Paste them into an animation class in `Extra/Machinima/Animations/`, fix up the times (first argument) and
   easing, and select the animation in `MchAnimationCatalog`.
4. Rebuild, generate the same seed, turn off the debug overlay, start recording, press **F12**.

## Hooking up (Game Studio)

Add an entity named `Machinima` (folder `World`) to `Assets/Scenes/MainScene/MapScene` and add the
`MchPlayerScript` component to it. Without it, F12 does nothing.
