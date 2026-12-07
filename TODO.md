# Current

- UI can be get visually obscured by geometry if very close. Bug in Gum, reported.

- Do E5.


- Apparently, it is possible to show Gum text in 3D while it being still hidden by geometry via render target.
Investigate and plan it. Write up results to STRIDE-RENDERING.md in section 5.

- For some reason, stepping does not show bare wall/floor/ceiling first. Wait with this to after E6.

- We will also likely need to reshuffle some files.
  - CameraFraming does not have much to do with level realization itself, move it to utils
  - Some classes probably will stay, other are part of placeholder realization and should go to separate namespace

- First video for LiL on this, post in discord on my server.

# Later
- Profiling tests to make sure there are no memory leaks, especially with continuous generation.

# Do it some eon
- When/if layered graphs are implemented, consider how to draw them.

- Test other gen buttons, only start and step is done. Rest is untested because right now generation is practically instant and so it is over before we can use pause/stop buttons.
- Resizabe window. Works, but janky. Seems to be engine issue.
- Check how to package the game in Stride so you can run it standalone.

- Loading standalone configs/props from JSON file.
