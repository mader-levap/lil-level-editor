# Current

- Possible bug: if I use height slider to remove roof, code still thinks sun is blocked. Blue tint shows only when you go one cell lower.
- For level generation, Wear param should have changing range with difficulty, where minimum moves up slowly, but maximum grows fast until we hit 0.5 difference. Intention is that on low degeneration we do not want too much wear.
- Finish creating assets for bathroom.

- We need to think on how to preload needed data (mainly textures) during/after generation, as it will only get worse.
  - Panel with progress of asset loading? Or maybe implement stream texture loading, unless Stride has that feature. We do not want entire editor hang up when we load textures.
- In general we want to use models for as many assets as possible. Stairs and ladders are still drawn in code.

# Later

- Apparently, it is possible to show Gum text in 3D while it being still hidden by geometry via render target.
Investigate and plan it. Write up results to STRIDE-RENDERING.md in section 5.

- UI can be get visually obscured by geometry if very close. Bug in Gum, reported. Should be fixed in some vague near future. Recheck Gum version in few days.

# Do it some eon

- When/if layered graphs are implemented, consider how to draw them.

- Test other gen buttons, only start and step is done. Rest is untested because right now generation is practically instant and so it is over before we can use pause/stop buttons.
- Resizabe window. Works, but janky. Seems to be Stride engine issue.
- Check how to package the game in Stride so you can run it standalone.

- Loading standalone configs/props from JSON file.
