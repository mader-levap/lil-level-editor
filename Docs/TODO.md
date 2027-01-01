# Current

- Finish creating assets for bathroom.
  - Add all versions of bathtub.
  - Place mats at bidets. Same chances and colorset as for toilets.
  - Things to stand on sinks. For now soap, cup.
  - There are very visible seam (when corruption hits) in front for certain sinks. Investigate. I have camera so it shows it off. Is it possible to do something about it?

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
