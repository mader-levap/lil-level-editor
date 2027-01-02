# Current

- Rooms tests are slow, why?

- Fixing existing assets for bathroom.
  - Every asset that has label should have labels on its own separate texture (no mixing different assets in singe texture!). If space taken by labels is small, use smaller texture like 1024x512.
  - Shampoo, shower gel, liquid soap, detergent need labels on back with unreadable text, barcode, etc. Make separate generic set of these back labels for all of them, no point in making separate sets for each asset. Ensure all of back labels look good on any of these assets.
  - Main label of detergent should follow shape of detergent more. If needed, put them on separate texture.

- Finish creating assets for bathroom.
  - Make toilet brush. It is actually set of two assets - container for toilet brush and toilet brush itself. Two versions of container: freestanding (plain plastic) and attached to wall (fancier). Same for brush, two versions in style fitting container. Add to generation and to test file.
  - Make all versions of bathtub (modern and old/soviet, also depending on where wall is). Ensure there is some space in corners for surfaces to place stuff on. Add to generation and to test file (one freestanding in old style and other modern under wall).
  - Make two versions of washing machine, one loaded from side and other loaded from top. Both should be openable. Add to generation and to test file.

- Make separate building for small assets. Each storey for theme, each room for assets of zone. For now only bathroom.

- Corruption and wear options
  - Discuss wear. How it is done? I noticed there are three different things appearing at different levels.
  - At 1.0, at least some level of wear should be everywhere.

# Later

- We need to think on how to preload needed data (mainly textures) during/after generation, as it will only get worse.
  - Panel with progress of asset loading? Or maybe implement stream texture loading, unless Stride has that feature. We do not want entire editor hang up when we load textures.
- In general we want to use models for as many assets as possible. Stairs and ladders are still drawn in code.

- Apparently, it is possible to show Gum text in 3D while it being still hidden by geometry via render target.
Investigate and plan it. Write up results to STRIDE-RENDERING.md in section 5.

- UI can be get visually obscured by geometry if very close. Bug in Gum, reported. Should be fixed in some vague near future. Recheck Gum version in few days.

# Do it some eon

- When/if layered graphs are implemented, consider how to draw them.

- Test other gen buttons, only start and step is done. Rest is untested because right now generation is practically instant and so it is over before we can use pause/stop buttons.
- Resizabe window. Works, but janky. Seems to be Stride engine issue.
- Check how to package the game in Stride so you can run it standalone.

- Loading standalone configs/props from JSON file.
