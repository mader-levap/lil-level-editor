# Current

We have new version of level gen library. Implement new feature: links (windows that can be part of larger window).
Plan for it.

Implement new feature: corner filler data (`debug.geo.filler` and `debug.geo.filler3`) provided by level generator. Will require custom cube mesh with three materials for `debug.geo.filler3`.
Plan for it.


- UI can be get visually cut by geometry if very close. Investigate why.

- For some reason, stepping does not show bare wall/floor/ceiling first. Wait with this to after E6.

- We will also likely need to reshuffle some files.
  - CameraFraming does not have much to do with level realization itself, move it to utils
  - Some classes probably will stay, other are part of placeholder realization and should go to separate namespace

- First video for LiL on this, post in discord on my server.

# Later
- Fill outside-corner notches (cuts) from LevelGen map data once the library provides that information.
- Profiling tests to make sure there are no memory leaks, especially with continuous generation.

# Do it some eon
- When/if layered graphs are implemented, consider how to draw them.

- Test other gen buttons, only start and step is done. Rest is untested because right now generation is practically instant and so it is over before we can use pause/stop buttons.
- Resizabe window. Works, but janky. Seems to be engine issue.
- Check how to package the game in Stride so you can run it standalone.

- Loading standalone configs/props from JSON file.
