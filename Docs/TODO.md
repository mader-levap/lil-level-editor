# Current

Asset generation:
1. **Chair** (`debug.ent.chair`): proves the whole path. One slot, and nothing stands on it.
2. **Bookcase** (`debug.ent.bookcase`): shelves have to match the catalog's surfaces.
3. **Door leaf** (`debug.geo.door.leaf`): pivot at the hinge, fitting into an opening.
4. **The home theme:** once the first three went smoothly.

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
