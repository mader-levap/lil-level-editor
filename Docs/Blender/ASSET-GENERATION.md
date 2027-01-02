# Asset generation

How to get from an entry of the theme catalog to a finished 3D model with textures.

**The catalog is the contract.** Size, pivot, front and material slots come from it. Where a model differs, the model is wrong. Finished example for everything below: the theme `AdvPlaceholder`.

Read before the first asset:

- `Docs/Blender/BLENDER-PIPELINE.md` - way of working, textures and their values, what each kind of asset demands, checks.
- `Docs/Blender/BLENDER-NOTES.md` - Blender from scripts, normal maps, glow, known traps.
- `Docs/Stride/STRIDE-BLENDER.md` - axes, units, export format.
- `LostInLimbo.LevelEditor.AssetGen/README.md` - all commands of the asset tool.

## Where things are

`<theme>` is the folder of the catalog. The id of a model is a path such as `props/debug/chair`; its last part, `<name>`, also names the files.

| What | Where |
|---|---|
| Catalog | `LostInLimbo.LevelEditor.Game/Resources/Game/<theme>/Catalog/_assets.json`, and `_assets-<name>.json` beside it when it is split |
| Blender file, the source of the model | `Art/<theme>/Models/<model id>/<name>.blend` |
| Exported model and its own images | `LostInLimbo.LevelEditor.Game/Resources/Game/<theme>/Models/<model id>/` |
| Images of shared materials | `LostInLimbo.LevelEditor.Game/Resources/Game/<theme>/Materials/<material id>/` |
| Stride assets of both | the same paths, with `Assets/` instead of `Resources/` |

- **The catalog of `Home` is a copy.** Change it in `../lil-level-gen/Catalog/Home/`, then copy it as described in "Theme catalog" of `README.md`. Tell the user, since that is another repository. The catalog of `AdvPlaceholder` is edited in place.
- **Which file of a split catalog:** in `Home`, materials and assets that many themes can use go into `_assets-common.json` with a key that begins with `shared.`, those only for homes into `_assets-home.json`. Search all files for a key before adding it: one that is in two files is an error.
- **Only sources in `Art/` are in Git:** `.blend`, `.py`, `.js` and `.svg`. Everything else there is ignored, such as the pictures of `look` and the `.blend1` backups, so nothing that can't be made again may be only there. Another kind of source needs a line in `.gitignore`.

## Reading an entry

`brief <asset key>` shows all of it that matters for the model, also the materials of variants and which other models use the same ones. It leaves out what only places things in a level. Exact definitions are in the comments of `ThmAsset` and its neighbours, in `../lil-level-gen/LostInLimbo.LevelGen/Data/Theme/Assets/`.

| Field | What it means for the model |
|---|---|
| `description` of the catalog | Style of the whole theme. |
| `meta` of the catalog | `triangleBudget`: most triangles a model should have, by tag; tags match exactly, and the highest number counts. It is a limit, not a target (see "Rules"). `textureRes`: pixels per meter of all textures, along each side; the size of an image follows from that of the model. |
| `meta` of an asset | Metadata for this asset, overriding `meta` of the catalog. `triangles`: comes before the budget of the tags. `textureSize`: size of its color images in pixels, for all slots and looks, except those of a texture set, which has an `image` of its own: `[1024, 512]`, or just `1024` for 1024 × 1024. `textureRes` of the catalog doesn't count then. An asset with a shared material that has a `repeat` needs it. When assets share a model, the highest number counts, and the size with the most pixels. `brief` has worked it all out and says where it comes from. |
| `description` of asset and material | What it looks like. If catalog description contradicts asset description, asset wins. When it contradicts a number, the number is right; report it. |
| `kind` | Which rules apply: "What each kind of asset demands" in `BLENDER-PIPELINE.md`. |
| `model` | Id of the model. Assets with the same id share one model, which has to suit all of them. |
| `box` | Outer size, in meters around the pivot, which is at 0, 0, 0. Everything stays inside, also handles and knobs. |
| `clear`, `frame`, `depth`, `frameProtrusion` | Give the size of openings, and of their parts without a `box`. `brief` has worked it out. |
| `topDown` | The outline seen from above, simplified for drawn plans. A strong hint for the shape, but nothing checks it; box and description count more. |
| `surfaces` | Where other things stand on it. Real, flat faces have to be exactly there, with free space above. `allowPoi: false` on one keeps points of interest off it; it says nothing about the model. |
| `holds` | Where another object hangs on it, such as a roll on the bar of a paper holder: the place of that object's pivot. It is an asset of its own. See "Objects that hold others". |
| `restFaces` | Sides on which it may lie. These have to look right and be flat enough. |
| `stretch` | Axes along which the model is scaled. Nothing on them may look wrong when stretched. |
| `materialSlots` | Names and order of the slots. Every face belongs to one of them. |
| `variants` | Other looks: they only replace materials, by slot. So there is one shape for all looks. Worn and broken looks are no variants, see "Wear and degeneration". |
| `components`, `parts`, `mirror` | Back, lining, leaf and handle of a door, joined openings and mirrored twins are assets of their own. Don't model them into this one. |
| `movingParts` | The same for what the game may move on an entity, such as the sliding door of a shower: an asset of the kind `EntityPart`, its place while closed, and how it opens. Leave its place free, also on the way it takes. |
| `light` | Position, color and direction of the light. It isn't part of the model and may be outside of it. What glows, such as a shade, should look as if the light came from it. |
| `innerBox` | The part of the box that stays out of walls. What lies between it and `box` may disappear in a wall. |
| `versionOf`, `needsWalls` | The asset is a version of another one, for places with walls at these sides of its box: `YMinus` is the back, `YPlus` the front. See "With and without walls". Neither is set on an asset that needs no wall. |
| `mapCollisions`, `clearance`, `occupancy`, `mount` | Only for placing things in a level. They aren't the size of the model, and `mount` alone doesn't mean that a side is never seen, see "With and without walls". |
| `tags` | Hints for the look, such as `c.soviet` (style). |

## What gets a model

Only an entry that names a `model`. When it is missing, look at the description first: walls, floors, fillers, strips between floors, stairs and ladders are drawn in code and get none. Thresholds are models. For anything else, propose an id.

### With and without walls

**There has to be a version of every entity that looks right in the middle of a room, seen from all sides**, also of what normally stands against a wall or in a corner, such as a toilet, a wardrobe or a built-in tub. Degeneration can and will put things anywhere.

Often one model does for all places. Where a wall changes the shape, there are several versions, each an asset of its own: one without any wall, and one for each combination of walls that matters. The showers are the example: `home.bath.shower.screen` stands free, `home.bath.shower.screen.back` needs a wall behind it, `home.bath.shower.screen.back.left` another one at its -X side. The shower cabin has the same versions: it stays closed there, but its panes are opaque instead of clear. The old toilet with a high cistern has two: `home.bath.toilet.highcistern` carries its cistern on posts, `.back` on brackets on the wall. So have two sinks: the drains of `home.bath.sink.cabinet` and `home.bath.sink.iron` go into the floor, those of `.back` into the wall, which is seen inside the cabinet, as it has no back there. The built-in tub has versions in the catalog, too, but no models yet.

Two fields of the catalog make an asset a version, for every kind of furniture:

```json
"home.bath.shower.screen.back.left": {
  "versionOf": "home.bath.shower.screen",
  "needsWalls": "YMinus, XMinus",
```

- **Sides are those of its box**, in the asset's own axes, whichever way it is turned in the level. In the name they are `.back` (`YMinus`), `.left` (`XMinus`) and `.right` (`XPlus`); to somebody looking at the front, +X is on the left.
- **A version takes exactly the same space as the one without walls** (`box`, `innerBox`, `clearance`, `occupancy`, `mount`, `restFaces`) and has the same `tags`; `check` reports anything else. Only `mapCollisions` may leave more of it free, such as the rim of a shower tray at a wall, but never less. Description, model, slots, surfaces and moving parts may differ.
- **The generator picks it.** It draws the asset without walls, finds a place, and takes the version for the walls that the asset touches there. When there is none for exactly these walls, it takes one that needs fewer of them, in the end the one without walls. A wall counts only if it touches the whole side, with no door or window there.
- So a further version is only a further entry with its model. `brief` names the walls and the other versions, and the guides in the `.blend` show each needed wall as a crossed-out side of the box.

**A version for walls may rely on them, but only on those it names.** At these sides it may be open, be fixed to the wall and have its seams, and its description may say "against the wall".

**A version without walls, and an asset that has only one version, may not rely on any:**

- **All sides are modelled and finished**, the back too, with the right material and texture coordinates. A back may be plain, as on real furniture, but never open, missing or see-through. What hangs on a wall or ceiling has a closed back or top as well.
- **It carries itself.** What stands on the floor doesn't rely on a wall to hold its parts: a high cistern or a shower head needs a post, a frame or a column. This belongs to the model.
- **Nothing ends in the air where the wall would be.** Pipes and cables end in the thing itself or go into the floor.

**When a description relies on a wall** ("the cistern hangs on the wall"), it is right for a version for that wall. If the asset has no `needsWalls`, tell the user before modelling, and propose to make it a version and to add one without walls.

**What hangs on a wall** (`mount: "Wall"`, such as radiators, mirrors and cabinets) needs no versions for now: it is only ever put on a wall *(user's decision)*.

This doesn't apply to what exists only in or on an opening: windows, doors, their parts, dressings and thresholds. Parts of an entity (`EntityPart`) are finished on all sides too.

### Windows-specific rules

**Windows** consist of several models, one for each size in the catalog:

- **Glass is part of the model**, on whatever has the slot `glass`: the casement, or the frame where the pane is fixed. It is a flat pane of two faces, 4 mm apart, without faces at its edges. It lies in the middle of the depth, and its edges end 1 cm inside the bars around it.
- **Windows that are joined to a row** (`parts`) have no board at the joint. Pane and boards end there exactly at the edge of the box, or a seam shows. The grain of the boards starts at the joint, so that it runs on into the next part.
- **What opens is a part of its own** (casement, tag `t.window.leaf`), with its pivot at the hinge, and so is its handle. `hinge` in the catalog says where that is, about which axis it turns and how far; `brief` shows it.
  - A casement is 1.5 cm larger than the clear area on every side. Its inner 2 cm are a **lip** that lies on the inner face of the frame and hides the joint. The rest stands in the opening, with a gap of 3 mm around it.
  - The hinge is at the lip's inner edge, on the side of the room. That and the gap are why it doesn't cut into the frame when it opens inwards. Don't make the gap smaller or the body deeper.
  - Frames have no step for the lip. Bars look 5 cm wide from outside and 6.5 cm from inside; the handle is in the middle of the 6.5 cm.
- **An inner sill** is stretched along Y to the thickness of the wall (`Through`, `stretch: "Y"`). Give it its real proportions for a wall of 0.3 m.
- **Corruption has second coordinates** (see "Second coordinates for corruption" below), which lie over all four boards and go on around their edges into the opening *(2027-01-01)*:
  - One image lies flat on the room side, one on the outside, so both go on around the corners of the frame. **On the sides of the opening and on bevels they run straight, and break in the corners**, where two boards really meet. To go on there, the image would have to get shorter toward the pane, and its lines would zig-zag along the whole board: each side is drawn as two long triangles. We tried that first.
  - **With a pane, both images end at the pane**, where one never sees both sides at once (`unrolled`, `around` of `ring`). On a casement they also break in the corner behind the lip, which lies on the frame. The bars need corners at the height of the pane for that.
  - **A frame around casements** has no pane. There they meet at the bevel on the side of the room, behind the lip of the closed casement, also on the post.
  - **Joined windows and their sills** add 30 m to the first coordinate (`ROW_ACROSS`), or 60 m where the second one runs along the row, as on sills (`ROW_ALONG`). The editor then lays corruption along the row by the place in the level, so that it goes on across the joints. Coordinates along the row must be exactly those of the model (X) at open ends. Wear goes on there because the grain does, and all windows of a row get the same shift. That holds only while the images of wear repeat a whole number of times per meter, so not with every size of the patterns in "Wear and corruption".
  - **Sills** have a seam of 3 cm at the corners in front. Without it, the front edge would have to get longer than the top, and its lines would bend.
- All of them are made by one script, `Art/Common/window_parts.py`, from the sizes in the catalog. A new size needs an entry there, `new`, a run of the script and `export`.

### Door-specific rules

**Doors** consist of several pieces. All of them are models: frame, leaf, handle, lining and threshold. Only the wall around the frame is drawn in code.

- **The frame** is a flat board on each side and one across the top, lying on the wall. Y = 0 is the wall's surface. There is no board at the bottom.
  - Its sides go down to Z = -0.02, below the box. The box starts 1.5 cm above the floor, so the frame would hang in the air otherwise. Only frame and lining may leave their box, and only there.
  - Its outer edge is closed and straight, or a gap to the wall shows.
  - One model serves both sides of the wall, mirrored twins, and all doors of the same size. So make it symmetric, with nothing for hinges or a lock.
  - Each board of a frame, a lining and a leaf has an image of its own that runs along it, also on white doors: the same models are used for varnished ones, whose grain shows. Look at a model with **all** materials of its door set before you change its coordinates, not only with the first.
- **The leaf** fills the clear area exactly and is seen from both sides. Its pivot is at the hinges, on the lower edge and level with the front of the frame (`hinge` in the catalog), so that it opens without cutting into the frame. It is modelled closed, and its front lies 1.5 cm behind that of the frame, so Y = 0 is in front of the leaf. Let its back edge at the lock narrow by 3 mm: a square one passes 2 mm through the lining in the first degrees of turning. Hinges aren't modelled, and the handle isn't part of it.
  - **Corruption has second coordinates** (see "Second coordinates for corruption" below), and they take no notice of boards. On the leaf they run around it, over rails, moldings and panels, and begin and end at the hinges, at the back edge. The way around is 1.5 m (4 % less than it should be), so it meets itself even there. The edges above and below have seams. On the frame they lie over all three boards from the front, on the lining they run up one side, along the top and down the other *(2027-01-01)*.
- **The handle** is one model for both sides of the leaf: a bar through the leaf, with a lever at each end that points to the hinges. It has the same pivot as the leaf, so that both swing together. Its box is therefore far from the pivot: don't center the model.
- **The plates behind the handle** (backplates, or escutcheons) belong to the handle, one on each face of the leaf, and so does what is on them: keyhole, lock knob, slotted disc. A plate lies flat on the leaf, without a gap, so the leaf has to be flat there. A keyhole is a shallow hole in the plate with a dark bottom, which has a slot of its own. If the description mentions no plate, don't add one.
- **Mirrored twins** need a leaf and a handle of their own, with the box on the other side of the pivot (-X). Seen from the front (+Y), the hinges are on the right, and on the left for the twin. Mirror the shape, but not the texture coordinates.
- **Bathroom doors** have the lock knob on the front (+Y) and the slotted disc on the back: a door's front faces the room with the higher zone rank, which is the bathroom.
- **The lining** covers the inside of the doorway: three boards, one on each side and one across the top. It is stretched along Y to the thickness of the wall (`Through`, `stretch: "Y"`).
  - Its boards are as wide as those of the frame (5 cm), so that their inner faces are flush with it and no gap to the wall can show.
  - Its sides go down to Z = -0.02 like those of the frame, because a door may have no threshold. On a threshold, their ends are hidden in it.
  - Lay its texture coordinates out for a wall of 0.15 m. Inner walls are 0.12 or 0.2 m thick, so the grain is at most a third too wide or narrow.
- **The threshold** is a board that fills its box exactly. It is a seam (`Seam`), stretched along all three axes, so it is modelled as a cube of 1 m: X and Z from 0 to 1, Y from -0.5 to 0.5. Lay its texture coordinates out for its real size: 0.84 m along the gap, 0.15 m deep, 1.5 cm high. Bevels would be stretched too, so it has none.
- All of them are made by one script, `Art/Common/door_parts.py`, from the sizes in the catalog. Another door of the same kind needs `new`, a run of the script and `export`.
- **A door with two leaves** has two leaves as parts, each with its own pivot.
- **Glass** in a leaf follows the rule for windows: a flat pane that is part of the model, with the slot `glass`. It is in the middle of the leaf's depth, 1 cm inside the wood on every side. The molding around it is the same on both faces, and both end in the middle of the leaf, inside the pane, so there is no gap. Keep the flat strip beside it wide enough for the plate of the handle (`leaf_glass`, `leaf_bathroom_glass`).
- **Another leaf for the same door** is an alternative, not another door: a new part in the catalog, named in `alternatives` of the door's component with a `weight`. It needs the same box, hinge and number of variants as the first one, and one more for the mirrored twin, in the same place of its list. `brief` of the door names the alternatives, and `brief` of the part says what it stands for. The same works for every part of an opening, for example handles; with `"alternativeScope": "Unit"` a whole flat gets the same one.
- Frame, lining and leaf usually have the same material and the same variants. So it has to be a shared one, or they won't match.

## What becomes a component

Most objects are only looked at, and their model is all there is. **An object that does something in the game, or changes while it is played, needs a component**: an entity of its own in the level that holds its models, and a Stride component with its state (`Services/LevelReal/Objects/`). This has nothing to do with `components` in the catalog, which are the parts of a door or window.

Ask of each new asset: does it open, move, switch, give light, or can the player use it? If so, it belongs here:

| Object | Component | What it does | What the asset needs |
|---|---|---|---|
| Doors | `LeafComponent`, one for each leaf | Turns the leaf with its handle | Leaf and handle as assets of their own, with the pivot at the hinge. In the catalog both have `moves` and the same `hinge`, `place` and `anchor`; what differs in one of these turns on its own |
| Windows that open | `LeafComponent`, one for each casement | Turns the casement with its handle | The same |
| Moving parts of entities; so far the sliding doors of glass showers and the shower cabin, the lids of toilets, and the doors of the cabinet below a sink | `LeafComponent`, one for each part | Slides the part, turns it, or both at once | The part as an asset of the kind `EntityPart`, and an entry in `movingParts` of its entity, see below |
| Lamps | `LampComponent` | Holds model and light together. The light gets darker with the damage of the shade | `light` in the catalog, and a `lightThrough` in the material of the shade or glass (see "Lampshades") |

- **The editor makes them from the catalog.** Another door, window or lamp with these entries needs no code.
- **Not a component:** what never changes, such as frames, linings, thresholds, sills, windows that don't open, and furniture without moving parts. Wear and corruption are no reason either: the material shows them.
- **Moving parts work for everything that slides or turns**: sliding doors, drawers, doors of cabinets, lids. Only the catalog and the models are needed, no code:
  - `position` is the pivot of the closed part in the frame of its entity. A part that turns has it on its axis.
  - `slide` is the way to fully open, a vector in meters: `[0, 0.35, 0]` pulls a drawer to the front. `axis` and `openAngle` turn it, right-handed.
  - Closed, it has to lie within the box of its entity. Open, it may stick out; nothing checks what is in its way.
  - Parts of one entity know nothing of each other. So a part that can only move after another one, such as the seat of a toilet under its lid, stays fixed: opened alone, it would pass through the other.
  - Several entities may share a part. It takes the look (variant) of its entity, so it needs as many variants.
  - Check the whole way, not only its ends: what is on the back of a sliding door has to pass the edge of the pane behind it.
- **What moves is a model of its own**, with its pivot where it turns or slides from, and modelled closed or at rest. A part that is baked into the model can't be moved later without making the model anew.
- **Model what gets visible**, such as the edges of a leaf and the inside of a cabinet that opens.

### Objects that hold others

One object may depend on another in two ways. Neither needs a component or code:

| | Stands on a surface | Is held |
|---|---|---|
| Example | A spare roll on the box of a toilet | A roll on the bar of a paper holder |
| Catalog | `surfaces` of the one below, `restFaces` of the one above | `holds` of the holder: `position`, and in `takes` the tag of what may be there |
| Where | Anywhere on the surface | Exactly at that place, turned like the holder |
| Who can carry it | Only what has a body | Also what hangs flat on a wall |

- **Make two assets when one can be there without the other**, or when the player may take it or use it up: a roll and its holder, a towel and its rail, a coat and its hook. One model for both would need a second one without it, and both would share one budget of triangles.
- **Make one asset** when they always belong together, such as a shower head and its pipe. What only slides or turns is a moving part.
- **The pivot of what is held is where it is held**: the middle of a roll's tube, the loop of a coat.
- **Both models have to touch where the weight rests.** A roll hangs with the upper inside of its tube on the bar, so the middle of the tube is below the middle of the bar. Our scripts work out the place once for both models and stop when the catalog says something else (`Art/Common/toilet_parts.py`).
- **The holder has to look right when it is empty**, also where the other one usually hides it.
- **The box of the holder is without what it holds.** `brief` names the partner of each, and the guides in Blender show the place.

**There will be more kinds.** Doors of washing machines, and drawers only need `movingParts`, as lids of toilets and doors of cabinets have them. Let a door open by less than 90 degrees where a wall may be right beside it, as at the sink with a cabinet. Taps, light switches, and curtains and blinds need more than that: the finished shower curtains are one piece and don't move. When an asset looks like one of all these, ask the user before modelling whether it should move. A new kind needs a component in the editor, often a new field in the catalog, which is a change of the library, and a line in the table above.

## Choosing materials

Decide this for each slot before modelling, because texture coordinates depend on it. `brief` says for each slot which kind it needs and why.

| Slot | Material | Images and texture coordinates |
|---|---|---|
| Its material is used by several models, a variant replaces it, its color comes from a color set, or its picture from a texture set | **Shared**: the material in the catalog names it, `"params": { "color": "#966437", "material": "wood/plain" }` | Seamless, in light grays, tinted by `color`. Coordinates in meters. |
| It takes the finish of the wall the thing stands at: `"from": "Wall"` | **Shared**: the one it names, for places without a wall | As above, and like a wall: upright, going on around the edges. Any tiles or wallpaper may come on it. |
| Only this model uses it, in one color, and no variant replaces it | **The model's own**: files are named `<name>_<slot>_color.png` and so on | Real colors, not tinted. Laid out from 0 to 1. |
| The description says that it is plain or has no texture | None | The flat `color` of the catalog. |

- **An own material is not used for a variant that replaces that slot:** it gets a flat color instead. So slots with variants need shared materials, in the base look and in every variant. In `Home` that is nearly every slot.
- **Different colors at random: a color set** (`colorSets` in the catalog, such as `bathmat`), instead of more materials and variants. It is a list of colors with weights; the `color` of a material is then the name of the set, without `#`. The level picks the color: one per room, or one per thing if the asset has `"variantScope": "Piece"`.
  - Such a slot needs a shared material with images in light grays that suits every color of the set, also when only one model uses it. A model's own material would hide the color. `brief` lists the colors.
  - Not for walls, floors, fillers and seams, and not for what a lamp shines through (`lightThrough`), because the picture of its light has one color. `check` reports these.
  - Use variants if more than the color differs, such as a pattern.
- **Different pictures at random: a texture set** (`textureSets` in the catalog, such as `label.detergent`). It lists the pictures in one image, with weights; the parameter `textureSet` of a material names it, next to `material`, which is the shared material with the image. `color` tints it as always, so it is white for a picture with its own colors. The level picks a picture as it picks a color, and independently of it.
  - Examples: labels, books, cans or paintings. For labels use `Art/Home/Materials/build-labels.py`.
  - In the set, `image` is the size of the image in pixels, `size` that of a picture on the thing in meters, and `rect` the place of a picture: left, top, width, height in pixels, counted from the upper left corner. Give all pictures of a set the proportions of `size`.
  - If images in set are small (like labels), you will usually have smaller texture, like 1024x512 or even 512x512.
  - Each asset gets separate texture. Do NOT mix multiple assets in single texture!
  - **The picture is a slot of its own, and begins at 0, 0 of the texture coordinates with its lower left corner.** Coordinates are in meters as always and end at `size`, where the next picture of the image would begin. `check` reports corners outside.
  - Let the coordinates of the surface around it go on from there, so that wear and corruption run over the edge. Wear does so only if both materials have the same `wear`; a paper label on plastic has its own. Cut the picture into the surface: two faces at the same place flicker. If its corners lie on a round surface, let the edges at their height go all the way around, or the light changes beside it.
  - Leave space between pictures, here 16 pixels, and fill it with the colors of the nearest picture. Otherwise they run into each other from afar.
  - Not for walls, floors, fillers and seams. No `repeat` with it.
- **Things that are printed themselves, without a label: `printed`**. With `"printed": "true"` the image of a material lies over its `color` instead of being tinted by it: opaque ink hides the color, half-transparent ink mixes with it, and where the image is transparent the color is seen. So white lettering on a dark can is possible. It works with a color set and a texture set in one slot, as in `home.mat.shavingfoam` (`print/cans`).
  - Examples: spray cans, tins and cardboard boxes.
  - It is right for what covers a whole surface. A label with its own edge stays a slot of its own, as above.
  - What has to be read needs opaque ink below it or an outline, as it has to suit every color of the set. Look at all pairs of prints and colors.
  - Below transparent places, the image needs the color of the nearest ink, or edges get dark from afar. `Art/Home/Materials/build-prints.py` draws such an image, all around a can. Its print begins and ends at the back with a strip without ink, so that no join is seen.
  - The command `material` makes the right Stride material and texture (with `PremultiplyAlpha` off), and `check` reports others. To change an existing material, delete it and its color texture first. Not together with `opacity` or `glow`.
- Materials that differ only in color share one. One that also differs in relief or pattern needs images of its own, and so its own shared material. Wear is no such reason: see "Wear and degeneration".
- `pattern` works only on walls and floors. In the material of a model it does nothing. A model that should look like the wall behind it has a slot with `"from": "Wall"`; the box of the modern toilet is the example. It then has the tiles, paint or wallpaper of the wall it touches all along: the one behind it, otherwise one beside it or in front. Only entities can have such a slot. For the material without a wall, copy the images of the pattern into a shared material, as `tile/mosaic` does for the box of the modern toilet (`tiled_box` in `toilet_parts.py`). A material of an image with its own colors is white in the catalog. Make the sides whole numbers of tiles long, and let the edges lie on joints.

Making a shared material: put the images into its folder in `Resources/`, run `material <material id>`, set `material` in the catalog, and `wear` if one fits (see "How a material wears out"), then run `assets`. In this order, because `check` reports a catalog that names a missing material as an error.

**Numbers instead of images:** what is even all over needs no image, only a number in the `params` of the catalog. Glass, metal and what glows are made this way. `material` and these numbers have to be in the catalog before you run the command `material`, because it reads them from there. All go from 0 to 1:

- `opacity` says how little shows through, from 0 to 1: 0.3 for clear glass, 0.5 for frosted glass. A material that has it is transparent, casts no shadow, and can wear out but not be corrupted, unless it glows as well. Bright things show through strongly: 0.95 is right for the cloth around a lamp, 0.85 for a shower curtain.
- `frost` blurs what is behind the glass, from 0 to 1: 0.25 for frosted glass, 0.2 for glass with a pressed pattern. It needs `opacity`. How it works: section 11 of `Docs/Stride/STRIDE-RENDERING.md`.
- **The normal map of frosted glass also bends what is behind it.** `glass/frosted` has a fine grain (slopes of about 3°), `glass/rippled` has dimples of 1 cm (about 6°, 18° at most). Both are made by `Art/Home/Materials/build-glass-materials.py`. No window uses `glass/rippled` yet.
- `roughness` is one number from 0 (mirror) to 1, for an even surface without a roughness image. It works for opaque materials too.
- `metal` is 1 for metal without an image of its metalness, such as `metal/chrome`. Values between look like plastic.
- `repeat` is how many meters the images of a shared material cover, 1 without it. Use less for fine things: at 1 m, a pixel is 1 mm, too coarse for the ribs of a hose. Texture coordinates stay meters all the same, because wear follows them; the material scales its images. `textureRes` says nothing about such images, so every asset that uses one needs a `textureSize` in its `meta`: that of the image, mostly 1024; 512 for what only small things have, like soap. Otherwise `check` warns.
- `glow` lets a material glow in its own color, that is its color image times `color`: 1 for milk glass with a lamp in it, 0.05 for cloth that light shines through. Such a material can wear out and be corrupted, and glows less where it is damaged. It works together with `opacity`, as on lampshades, where damage doesn't change how much shows through, but not with `frost`. For something that glows only in places, use an `_emissive` image instead; that can't be damaged. Never give a material both.
- `castsShadow` is `true` or `false` instead of a number. It changes whether parts with this material cast shadows; only the editor reads it. Without it all do, except for transparent ones and parts of lamps. Something transparent lets light through its shadow by its `opacity`, rounded to quarters: 0.25 takes a quarter of the light, 0.85 three quarters. Dirt on it counts. The light doesn't take on its color. This doesn't work together with `glow`: such a shadow shows a pattern of dots. All other shadows are black, so on lamps only thin parts look right, such as wires. A lamp's light ignores what is closer than 10 cm to it.
- `corruptionFollowsImage` is `true` or `false` as well, needs `wear`, and only the editor reads it. It says whether corruption of models follows the texture coordinates, instead of what is usual for its `wear` (see "Rules for materials and models"). `home.mat.furniture.white` has `true`: its boards have their image laid around them (`board` in `sink_parts.py`), so a patch goes on around their edges *(2027-01-01)*. Doors do without it, because their models have second coordinates for corruption.
- Materials that share one Stride material can only differ in `color`. Glass with another opacity needs a shared material of its own, such as `glass/clear` and `glass/frosted`.
- **Where only part of a surface is transparent,** such as a lampshade without its edges, the rest needs a slot and an opaque material of its own. For the same cloth, its folder gets the same images again: Git stores equal files only once. The model stays one closed surface, so image and shading run on (`pendant` in `Art/Common/lamp_parts.py`).
- **Transparent faces of a model are drawn in the order in which they are stored**, and hide each other in that order. So where a model has several behind each other, such as a shower, store those that look inward first, the farthest ones before the nearest, and then those that look outward, the nearest first. `Lamp.in_order` in `Art/Common/lamp_parts.py` does that.
- `check` reports wrong numbers, a material that is transparent or frosted although the catalog doesn't say so, or the other way round, and an `opacity`, `frost`, `glow` or `metal` that differs between material and catalog. Change such a number in both places: the tool sets it only when it creates the material.

### Small details

What is too small for triangles, such as holes, ribs, grooves, and marks of paint, belongs on images: color, normal, roughness, and `_metal` where paint or rubber is on metal. Put the details of related things together on one image, as on `metal/fittings` (hose, face of a shower head, marks on taps), so that they cost one slot, one material and one set of textures for all models. Another related image is `metal/drain`: covers over drains, a large one for shower trays and a small one for sinks and bidets, with room for more.

- It is a shared material like others, so it can be tinted and damaged. `repeat` makes it fine enough.
- The places of the parts are in a file of their own (`Art/Common/fittings.py`), which both the script that draws the image and the scripts for models read. `places` of `lathe` and `start` of `tube` put faces there.
- Leave some space between parts, or they blur into each other from afar. What repeats, such as ribs, goes across the whole image in one direction.
- Everything else of the thing keeps its plain material.

### Lampshades

The light of a lamp ignores the lamp's own model, except for parts with `castsShadow`. What a shade does to it comes from a picture that the asset tool traces from the exported model: `export` makes it, and `light <model id>` makes it again. It needs these `params` in the materials of the lamp:

| Parameter | Meaning | Pendant |
|---|---|---|
| `lightThrough` | Share of the light that gets through, 0 to 1. The color and the color image of the material color it, but don't change the share. 1 for the glass of the bulb. Without it, the material is opaque. | cloth 0.25, its edges 0.03, bulb 1 |
| `lightBlur` | How soft the material is in the light, as an angle in degrees, 4 without it. A real bulb of 6 cm blurs by about 10, but then a pattern is gone, and so is the shadow of a narrow edge: at 5, wires with real, sharp shadows ended in nothing. Below 2, the weave of plain cloth draws streaks. | 2 for both cloths and their edges |

- Only a lamp that shines in all directions, with a material whose `lightThrough` is between 0 and 1, gets a picture, one for each look.
- The light of a lamp gets darker with the damage of its first slot whose material has a `lightThrough` above 0, so the shade or glass has to come before the bulb. That material needs a shared one and `wear`. The glass of any lamp needs `lightThrough` for this, also if it gets no picture.
- Give a material and its edge the same `lightBlur`: parts with different ones are traced on their own, and both darken the light where they overlap.
- Very thin parts, such as wires, come out uneven in a picture. Give them `castsShadow` instead; the picture leaves them out.
- Never let a shade cast a real shadow. It shows dots, corners and a hard edge (`Docs/Stride/STRIDE-RENDERING.md`).
- The `profile` in the light of such a lamp is still needed: simple shapes have no picture. Keep it close to what the picture shows.

## Texture coordinates and seams

A seam here is a line on the surface where the image doesn't fit together: where it begins and ends around a part, or where two pieces of the layout meet. (The catalog calls thresholds `Seam` too; that is something else.)

**Seams show mostly with wear.** Clean chrome or plain paint has no pattern that could break, so the model looks right in Blender and in `look`. Rust and chips then stop at a straight line. So plan seams for every material, also for one without images.

### Where seams go

- **Avoid a seam where you can.** Let the image run on around edges and corners of whatever is one piece: metal profiles, pipes, ceramic, plastic, cloth. Don't lay each face of a square post out on its own, or the pattern breaks at every corner.
- **A closed shape needs one seam around it, so make it one, and put it where it is least visible.** Take the first of these that the part has:
  1. Where something covers it: the floor, another part, or a wall that this version of the asset needs (see "With and without walls").
  2. The side that faces away from the viewer: the back of a handle (toward the door), the back of furniture (-Y), the inside of a shower or cabinet.
  3. For horizontal parts: below, or on top if the part is above eye level (about 1.7 m).
- **Decide it for each part, not for the whole model.** The back of a handle is not the back of the thing it is fixed to. Never keep the side that a helper or Blender happens to start with: on the shower doors, that put the seam on the side of the handle, in plain view.
- **Think of all sides from which it is seen.** A thing in the middle of a room has no back, and a door handle has a front on both sides of the leaf.
- **On parts with edges, put the seam on an edge**, never in the middle of a flat face.
- **Flat parts need no seam in view:** lay the image on the face that is seen and let it go on over the edges, down to the side that lies on something. This suits handle plates, discs on a wall or ceiling, lids, basins and globes. It stretches the image where the part is deep, so it doesn't suit long necks and high walls.
- **Where two images have to meet in view, make them fit at the place that is seen most.** On the front of a sink, one image comes down over the rim and another one goes around below. Turned and moved so that both are at the same place in the middle of the front, they run on there without a line, and drift apart only toward the sides. Also let them meet low, where the part faces down. `fits=True` of `bowl` does the first, `brim` says where they meet *(2027-01-01)*.
- **Where there is no good place to meet, let one image cover everything.** The sides of a bidet are steep and seen from everywhere, so a line between two images shows at any height. There the image on the rim runs on down to the floor. Straight on, it would fan out and be squeezed hard at the round front and the corners; `ease` of `bowl` spreads that over the whole side, and never lets the image fold over. A narrow foot then shows it about half as wide as it should be, which looks like slight streaks on veins, but not like a seam. A shower tray does the same with `ease` of `basin`: its upper edge is in plain view, and its sides are low. Long straight sides need some corners in between for this, or nothing of what happens at their ends can spread over them *(2027-01-01)*.
- **Seams that are real may show:** where two boards, tiles or pieces of cloth meet, the pattern should even change.
- **Where a seam can't be hidden, make the image meet itself:** let a whole number of its repeats go around. A shared image is 1 m wide, so this changes its scale. It suits lampshades, not thin pipes. For corruption, whose images are 1.5 m wide, the way around must be a multiple of 3 m, so that wear and corruption both meet themselves. With any other whole number of meters, wear shows no seam, but corruption does, so the seam still belongs at the back: `bowl` and `basin` begin there, whatever corner their rings begin with *(2027-01-01)*. That suits hollow furniture: on the cabinet of the sink, one image runs outside around sides and back, over the front edges, and back along the inside. That way is 2.78 m long and stretched to 3 m, so it has no seam at all.
- **Second coordinates for corruption: where it needs another image than the material.** Boards of varnished wood need an image each, or the grain runs the wrong way, but then corruption breaks at every joint. So a model may have a second UV layer, `Corruption`, in meters, that only corruption uses, on every material and whatever `corruptionFollowsImage` says. In a script, give `add` the places of a face's corners as `corruption`, or fill `corruption` of the part (`window_parts.py`); doors do so *(2027-01-01)*:
  - Faces without places of their own get those of the first layer. A model in which no face has any gets no second layer.
  - 0 means "this model has none", because that is what the editor reads where the layer is missing. So `store` adds `CORRUPTION_START` (3 m, a whole number of repeats) to all of them. Keep them above -2.4 m before that; it refuses others.
  - The first layer stays the active one, and the normal map and its tangents belong to it. The editor works out by itself which way the second one runs.
  - **Wear stays with the first coordinates.** The wood it lays bare has a grain of its own, and with the second ones that runs across every crosswise board. We tried it. So wear breaks where boards meet, as it does on real ones.

### Laying it out

- **Shared materials: in meters, in real size, along the grain.** For parts that are stretched, use the size they have in the level. Every face has the same scale, or rust is coarse on one part and fine on the next.
- **V points up on upright faces**, because dirt runs down along it.
- **Don't let the image shrink to a point or smear.** Lay it on flat ends and flat discs from above, not around the axis.
- **Follow the path on bent parts**, so that the image runs along a pipe and isn't projected through it. The seam turns with the path: `seam` of `tube` is the side where the path begins. On a pipe that goes to the back and then down, a seam below ends up in front; it has to begin on top. Choose it for the longest part that is seen.
- **Keep the image as wide as the face, or make faces short.** Each four-sided face is drawn as two triangles. Where the image has another scale at one of its long sides than at the other, its lines bend at the diagonal, by more the longer the face is, and a row of such faces shows a zig-zag *(2027-01-01)*:
  - On straight sides, as of a shower tray, move the image outward for a slope instead of scaling it. Only the round corners are squeezed then. `basin` does this, and it costs no triangles.
  - Where the part itself gets narrower, as a bowl toward its foot, only shorter faces help: `longest` of `bowl` adds corners around it, and `between` adds rings on a flat top that is deep in some places. The shape stays the same. Spend what the budget has left on faces that are seen.
  - On a flat top around a basin, don't move each corner of a ring straight outward only: then all of the bend is squeezed into the narrow corners outside. `bowl` spreads it over the whole top (`spread`). When `export` finds mirrored triangles there, the image folds over on a narrow rim: use less of it.
  - Lay the image on an underside from below (`from_below` of `bowl`) where it ends at a pipe or comes to a point. One that runs around it is squeezed there without limit.
- **Begin at different places of the image** on equal parts that stand side by side, or all of them show the same spots. Take the place from the position of the part, not from chance.
- **Never mirror coordinates** where there is a normal map: its relief would be turned inside out. Shared materials get relief from wear as well.
- **Let a part go on from its details on a shared image.** Marks on a knob or the face of a shower head have fixed places on `metal/fittings`. If the rest of the part lies anywhere else, wear and corruption break around the detail. That image repeats every 0.25 m, so shift the detail by whole repeats and let everything around it go on from there: `repeat=REPEAT` of `lathe`. Between two details, the image may be stretched a little, or break where nobody sees it (`cut`) *(2027-01-01)*.
- **Images of the model's own (0 to 1):** the same rules for seams. Leave a gap of some pixels between the pieces and continue the color into it, or lines show at a distance.

### In our scripts

Use these helpers of `Art/Common/` instead of laying out faces one by one. `seam` is the side, as a direction, where the image begins and ends: `seam=-Y` for the back.

| For | Helper |
|---|---|
| Pipes, bars, posts, levers | `tube` and `lathe` in `lamp_parts.py`, `rod` in `door_parts.py`, `beam` in `bath_parts.py`, `loft` in `window_parts.py` |
| Flat round parts | `lathe` with `flat=True`: the image lies on the visible end. `seam` points to the hidden end, `cut` says where the images of both ends meet when both are seen. |
| Plates with any outline | `unfolded` in `window_parts.py` |
| Globes, basins | `globe` in `lamp_parts.py`, `basin` in `bath_parts.py`; `bowl` in `toilet_parts.py` for deep ones of any outline, or with a foot, with `fits=True` where its two images meet in view |
| Boards and doors of furniture | `board` in `sink_parts.py`. With `lay`, the image goes on from board to board; `around_cabinet` gives the places for sides and back of a cabinet. |
| Rings of a rectangle with rounded corners, for `bowl` | `slab` in `sink_parts.py` |
| Flat things with rounded edges and any outline, also with a hole: lids, seats, mats | `drape` in `toilet_parts.py` |
| Thin, bent sheets | `sheet` in `toilet_parts.py` |
| An image that meets itself | `turn` of `lathe`, see `FULL_TURN` in `lamp_parts.py` |
| Any face on which the image of its neighbor goes on | `laid` of `Mesh.add` in `window_parts.py`: the same face, unfolded into the plane of the neighbor |
| Plain boxes in a script of their own, or without any | `box_layout.py` |

### Checking it

Look at the model in the editor with strong wear: `set_view` with `wear` 0.9, or "Wear and corruption" in the view toolbar. Look once more with `corruption` 0.5 and `wear` 0: its patches are larger, and on metal, ceramic, plastic and cloth they follow the texture coordinates too. Go close to round parts, handles, posts and rails, and look from the front, from both sides and from inside. A straight line at which rust or a patch ends is a seam, unless two parts really meet there.

The quickest way to find seams is **Debug UV** in the same panel (`debugUv` of `set_view`): a grid with numbers that covers everything evenly, in place of wear and corruption. Where its lines break, there is a seam. Look at both, because doors and windows have coordinates of their own for corruption:

- `Wear UV`: the grid lies as the wear of each material does, in the size of that wear (0.5 m to 2 m). It follows the texture coordinates on all materials, wood too, so it also shows how the base textures of a model lie. Boards of doors and windows break where they meet; that is right, because the grain turns there. On glass the grid is see-through. Materials that don't wear out stay as they are.
- `Corruption UV`: the grid lies as corruption does, 1.5 m large. Glass shows nothing, because it can't be corrupted.

No seams are:

- Places where the picture repeats: its colors jump, but the lines go on.
- Lines that zig-zag without breaking, see "Keep the image as wide as the face" above.
- With `Wear UV`, soft changes on the glass of joined windows: every 0.9 m along the wall, wherever the windows meet, the image fades into another part of itself, so that the row doesn't repeat.

On small parts, set the size of the patterns on models to 0.5, so that more lines fall on them. Set `Debug UV` back to `None` afterwards.

On wood, corruption breaks at edges and at 45 degrees on round parts; that is the shader, not the model. Afterwards set the wear back to that of the level (`wearFromLevel`).

## Wear and degeneration

Every level has numbers for it, and the editor shows it that way; the button "Wear and corruption" in the view toolbar can show other numbers. Walls and all shared materials can show it. How it works: section 10 of `Docs/Stride/STRIDE-RENDERING.md`. Nearly everything in the game can be degraded, so a worn look is not a material or a model of its own. The shader adds it to the clean material, as strongly as a number says.

### Rules for materials and models

- **Make every material clean.** Its images show the thing as new: no chips, cracks, stains, dust, rust, yellowing or scratches. Whatever is baked in shows without any wear too, and twice with it. What belongs to the material itself stays: grain, pores, weave, brush marks.
- **Make no worn materials and no worn variants.** The shader does that.
- **Make a separate model only for damage that changes the shape:** a cup with a piece missing, a broken chair leg. Variants can't name a model yet, so propose it instead of making it.
- **Lay texture coordinates in meters and along the grain** where the material is shared: wear follows them, and on metal, ceramic, plastic and cloth corruption does so too. Neither works on coordinates laid out from 0 to 1. Only corruption of wood, and of materials without a `wear`, works with any coordinates, but it breaks at every edge. Where all models with a wooden material have their image laid around each board, give it `corruptionFollowsImage`.
- **Marking edges is optional** (see "Vertex colors" below).
- **Say in the catalog how each material wears out** (next section), and describe there how it looks clean.

### How a material wears out

The catalog names it in the material's `params`: `"wear": "wood_paint"`. It is about what the surface is made of, not its color or pattern. The names are those of the catalog's `wearSets`. All catalogs share the images, so a name means the same in each:

| `wear` | For | Shows |
|---|---|---|
| `wood_paint` | Painted or varnished wood: doors, window frames, furniture | Chips and cracks along the grain down to grey wood, grime |
| `wood_floor` | Wooden floors: boards, parquet, laminate | Trodden off down to grey wood, black water stains. The grain runs to the right, as in the images of floors |
| `plaster` | Plaster, painted or with wallpaper, inside and outside | Hairline cracks, patches that came off, stains |
| `brick` | Bricks, also whitewashed | Faces that burst off, damp |
| `concrete` | Walls of concrete or stone | Cracks, pieces that broke off down to the pebbles, rust from inside, damp that ran down |
| `concrete_flat` | The same for floors, ceilings and steps | As above, but with stains that don't run |
| `ceramic` | Tiles on walls, sanitary ware, vases, milk glass of lamps | A net of fine cracks, glaze that chipped off, limescale that ran down |
| `ceramic_flat` | Tiles on floors | As above, but with dirt that doesn't run |
| `metal_paint` | Painted or enamelled metal: radiators, railings, ladders, enamel | Blisters, rust, brown water that ran down |
| `metal` | Bare metal: handles, locks, strips on floors | Tarnish that takes the shine, pits of rust |
| `chrome` | Chromed metal: taps, rails, profiles of showers, lamp arms. Chrome itself never rusts | Rims of dried drops and limescale, small dark pits, flakes that come off down to dull metal |
| `plastic` | White plastic, laminate, shower curtains | Scratches, rubbed patches, yellowed, greasy |
| `plastic_colored` | Small things of plastic that is colored all the way through: bottles, cups | Dull, pale scratches and scuffs in a lighter tone of its own color, dust, dried drips |
| `soap` | Bars of soap. They don't crack | Round, shallow hollows washed out by water, in a duller tone of its own color, with opened bubbles; yellowed, a film of dried suds and dirt |
| `lino` | Linoleum | Cracks, pieces gone down to the felt, scuffs |
| `cloth` | Cloth and carpet | Worn thin down to the threads, stains with dark rims |
| `paper` | Paper: toilet rolls, towels, napkins, labels. Wallpaper is `plaster` | Yellowed early, brown rims of damp, rusty specks, torn patches that show the next, yellowed layer |
| `cardboard` | Cardboard: tubes, boxes | Dark patches of damp with mould, the top layer peels off in strips down to rough, fuzzy pulp |
| `mirror` | Mirrors | Black spots where the silver is gone, dust |
| `glass` | Transparent glass: clear, frosted, patterned | Dust, smears, finger marks, dried drops, dirt that ran down, fine scratches |
| `roof` | Roofs | Moss, lichen |

- **If none fits, leave it out and report it.** The material then has no natural wear, and only corruption can damage it. That is the case for wicker and earth.
- **A material whose images already show damage names none**, or it would show twice.
- **Each set is an entry in `wearSets`** of the catalog (`_assets-helpers.json` of Home). It says what the images show (`description`), their size in pixels (`textureSize`) and on a surface (`repeat`, in meters), and the numbers for the three kinds of change, `loss`, `deposit` and `age` (see "How it works"; `ThmWearSet` in the library explains each of them). The same set in another catalog has the same entry.
- **To add a wear,** write a function for it in `Art/Common/build-wear-sets.py` and the entry in the catalog, run the script, which takes the size from there and prints the average color for `loss`, and then `assets`. No C# is needed. Add it to the table above.
- The catalog is refused when a material names a wear that isn't in `wearSets`, or when a number there is out of range; a set that no material names is a warning. `check` reports the unknown name too, images that are missing or don't have the size from the catalog, and a shared material that lacks the setting to be damaged; `assets` adds that setting. `brief` shows the `wear` of each slot.
- It has no effect on a material that belongs to one model.

### How it works

- **Two numbers, 0 to 1**, both fixed when the level is generated. They never change during play.

  | Number | Shows | Comes from |
  |---|---|---|
  | Wear | Natural ageing: the same for a kind of material wherever it is | `Wear` of the level, which grows with difficulty: 0–0.1 at 0, 0.13–0.63 at 10, 0.5–1 at 20 |
  | Corruption | What should not be there, such as meat under the paint | `Degeneration` of the level: 0 up to `startCorruption` (60), 1 from `fullCorruption` (300) in `_degeneration.json` |

- **Each number has its own set of images**, and the set is a parameter of the material. So corruption can be meat in one place and something else in another, or only an unnatural pattern of wear. A set has:
  - a mask, which says for each pixel at which strength it changes;
  - color, normal and roughness of what appears there.
- **Damage grows, it doesn't fade in.** A pixel changes once the number passes its value in the mask, so chips appear, get larger and merge. The values of a mask are spread evenly: at 0.3, about 30 % of its pixels have changed.
- **Three kinds of change**, each with its own range of the number: the surface itself (yellowed, faded, dull), what lies on it (dust, grime, limescale, mould, rust), and what is lost (scratches, cracks, chips that show what is beneath).
- **Wear profiles:** the sets for natural wear are made once per kind of material (painted wood, varnished wood, painted metal, bare metal, chrome, plaster, ceramic, white plastic, colored plastic, soap, cloth, paper, cardboard and so on). A material only names its profile. All images of a set are seamless and shared. They have 1024 × 1024 pixels; 512 × 512 are enough for a set that only small things have, such as `soap`. The catalog says which (`textureSize`). The sets for corruption are in the code instead (`WearSets.cs`) and have 1024 × 1024.
- **The pattern sticks to the object**, also when a door opens, and starts at another place on each one.
- **Damage is uneven**: some places of a wall, and some objects, are worse than others. On walls the pattern is also laid anew from place to place, so that it doesn't show as rows.
- **The numbers apply to the whole level for now.** The library already allows areas to have their own, but no builder sets any, and the editor doesn't show them. The shader reads them in one place, so that a gradient, such as a corridor that gets worse along its way, can be added later.
- **Single marks at a certain place** (a leak below a window, grease around a handle) can't come from a repeating mask. They need decals, which don't exist yet either.

### Vertex colors

They tell the shader where wear begins: **red = edge** (chips first), **green = corner** (dirt first), **black = neither**. `export` writes the active color attribute of the mesh; its name doesn't matter.

- **A model without them works too.** It reads as black and wears out evenly.
- **They need vertices close to the edge**, because a color runs evenly across a whole face. A face between two edges would count as an edge everywhere, so cut it about 12 mm from each. That took the window frame from 48 to 192 triangles.
- **The gain is small on something as narrow as a window**: somewhat more chips on the edges, darker corners. Mark large, plain things with prominent edges first.
- **On glass, red means something else:** the pane goes on in the next window. Its dirt then follows the level instead of the object, so that it runs on across the joint. Mark the whole pane, and only of windows that can't be opened.
- **Mark glass with green along its bars**, about 7 cm wide. Dirt gathers there.
- **The same goes for everything transparent**, such as a shower curtain: never red, and green where dirt gathers.
- **On what glows, blue says how much weaker a place glows:** black glows fully, full blue not at all. It counts only with `glow` in the catalog. A lampshade is brightest near its bulb; without blue it is one flat patch.
- Examples: `Art/Common/window_parts.py`, and with blue `Art/Common/lamp_parts.py`.

### Still open

- **Transparent glass can't be corrupted.** Cracks and broken panes would be models of their own.
- **Glass that the editor draws itself**, where a model is missing, stays clean.
- **Joined windows of the placeholder theme** have no marks, so their dirt changes at the joints.
- **No wear for wicker**, which has no set yet.
- **Natural wear on models with their own images** laid out from 0 to 1.
- **A material that glows by an `_emissive` image can't be damaged.** Only one with `glow` in the catalog can (see section 10 of `Docs/Stride/STRIDE-RENDERING.md`).
- **Stains of a damaged lampshade don't show in its light.** The light only gets darker and changes its color as a whole, by the average damage of the shade.
- **What it costs on a large level.** None can be generated yet; so far it was measured where damaged surfaces fill the screen.


## Steps for one asset

With several catalogs, all commands but `assets` and `check` need `--catalog <theme>`. The example is a chair:

```bash
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- brief debug.ent.chair --catalog AdvPlaceholder
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- new debug.ent.chair --catalog AdvPlaceholder
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- export props/debug/chair --catalog AdvPlaceholder
dotnet run --project LostInLimbo.LevelEditor.AssetGen -- look props/debug/chair --catalog AdvPlaceholder
```

1. **Read** the entry, its materials and the description of the catalog. A missing description is fine when key, box and slots make the look clear. When it is too vague or contradicts itself, stop and report it; don't guess.
2. **Materials:** decide them, and make the shared ones that are missing.
3. **`new`** creates the `.blend` with the slots and with guides: lines for box, pivot, front, surfaces, clear area, needed walls, outline from above and light. Guides are never exported. It takes the asset key; `export` and `look` take the model id.
4. **Model** in the collection `Model`, inside the box of the guides. Lay out its texture coordinates by "Texture coordinates and seams". Put own images next to where the `.glb` goes, then save the `.blend`.
5. **`export`** writes the `.glb` and its Stride assets and checks them. Repeat until there are no errors.
6. **`look`** renders the model from four sides. Open the picture and compare it with the description. Look at the back as critically as at the front.
7. **In the editor:** build, start, and take a screenshot in a level, from a place that `camera_views` gives, with both realizers. "Advanced placeholder" shows the model, "Placeholder" its box. Then look for seams with strong wear (see "Checking it").

For many assets: shared materials first, then one asset as a sample of the style for the user to judge, then the others in groups that belong together.

## Examples

In `Art/AdvPlaceholder/`, below `Models/` unless said otherwise. Most folders also hold the script that built the model.

| For | Look at |
|---|---|
| Furniture with a shared, tinted material | `props/debug/table`, `props/debug/wardrobe` (two slots) |
| Furniture with images of its own | `props/debug/chair` |
| Compartments that match `surfaces` | `props/debug/bookcase` |
| Similar things made by one script | `props/debug/books` |
| Round parts | `props/debug/vase` |
| Glowing parts, with an image | `props/debug/lamps` |
| Lamps that can be damaged, made of round parts by one script | `props/home/lamp_*` in `Art/Home/Models/`, with `Art/Common/lamp_parts.py` |
| Cloth that is stretched | `props/debug/curtain` |
| Parts of a door, with the pivot at the hinge | `doors/debug/leaf`, `doors/debug/handle` |
| All parts of a door, made by one script | `doors/home` in `Art/Home/Models/`, with `Art/Common/door_parts.py` |
| Sanitary ware with sliding doors as moving parts, and one thing built for every combination of walls around it | `props/home/shower_*` in `Art/Home/Models/`, with `Art/Common/bath_parts.py` |
| Toilets with a lid that opens, what is under it, still water, mats | `props/home/toilet*` in `Art/Home/Models/`, with `Art/Common/toilet_parts.py` |
| Sinks and bidets: basins with an overflow and a drain, taps, doors of a cabinet | `props/home/sink*`, `handbasin` and `bidet*` in `Art/Home/Models/`, with `Art/Common/sink_parts.py` |
| Small things of closed rings with any outline, four with labels of a texture set and one printed all around | `props/home/soap*`, `cup`, `detergent`, `showergel`, `shampoo` and `shavingfoam` in `Art/Home/Models/`, with `Art/Common/sink_things.py` |
| Windows | `windows/debug`; with casement, handle and sill in `Art/Home/Models/windows/home` |
| Small details of several things on one image: ribs, holes, marks | `Art/Home/Materials/build-fittings-material.py` and `build-drain-material.py`, with `Art/Common/fittings.py` |
| Drawing the images of a shared material by script | `Materials/wood/plain`, `Materials/metal/plain`; cloth with and without a pattern: `Art/Home/Materials/build-lamp-materials.py` |

`props/debug/parts.py` has helpers for such scripts: turned parts, bars, finishing and storing.

Take the way of working from these examples, not their style. The style is in the description of each catalog.

## Rules

- **The triangle budget is a limit, not a target.** Use as many triangles as the shape needs and no more: a tag covers simple and complex things alike, so a plain board stays far below the number that a towel rail with the same tag may need. Never add triangles only because the budget has room for them.
- **Thin round parts need few sides, but smooth shading.** A hose with 7 sides looks round when the edges along it are smooth, and like a bar with flat faces when they are not. A limit by angle makes them sharp below 9 sides, so set them smooth yourself (`lathe` and `tube` do). Spend the triangles on the bends instead, and put the points closer together where the part bends more (`evenly` in `bath_parts.py`).
- **Rounded edges need smooth shading set by hand too.** A rim, seat or lid is rounded in two or three steps, which often turn by more than the limit of 40° (`SHARP`). Such an edge gets a crease, and where the turn is close to 40° only parts of it do, which looks like a dent. `Toilet.rounded` in `toilet_parts.py` makes them smooth; real corners stay hard. Where a large flat face ends in a smooth edge, put another ring about 1 cm inside it, or its shading bends across the whole face.
- Never write or edit `.sdm3d`, `.sdmat` and `.sdtex` files by hand; see "Assets and Game Studio" in `AGENTS.md`.
- Never change a size in the catalog to make a model fit. If the size itself is wrong, ask.
- **The `.blend` is the source.** Scripts that build a model are kept next to it, but once the `.blend` was changed by hand, don't run its script again: the changes would be lost.
- Ask before changing a `.blend` that the user has worked on.
- Don't run the asset tool while the editor is being built.
- Don't use downloaded models or images without asking. Use only fictional brands.

## When it is done

- Add asset to appropriate test file in `%LOCALAPPDATA%\LostInLimbo\LevelEditor\Maps\`. For example, testing of Home theme is in `Home_tests.lilmap`. Find correct rooms in building. If there is no space for asset, add new rooms or expand existing rooms.
- Description is in line with created asset. Sometimes description is vague and AI will make up missing details. If these details are accepted, description should be updated, so in case of re-generation AI won't create asset that is too different.
- `export` and `check` report no errors.
- They don't warn about triangles or textures either. If a model really needs more, propose an exception in the `meta` of its asset instead of leaving the warning. When there is no budget, propose a tag that has one. With a `textureSize`, look at the pixels per meter that both print too: a number far from what the size of the model suggests means that it is badly laid out on its image.
- The picture of `look` and the screenshot from a level were really looked at.
- No seam shows from where a player looks, also with wear at 0.9.
- An entity was looked at from all sides, and would look right in the middle of a room. For a version for walls, that goes for all sides without one.
- What has a component was tried in a level: doors, windows and moving parts closed, half open and open (`set_leaves`), without cutting into frame, wall or the rest of the entity, and lamps with and without wear.
- An object that could move or be used, but has no component, was mentioned to the user.
- `dotnet test LostInLimbo.LevelEditor.AssetGen.Tests` passes.
- The user was told what was made up because no description said it, which images were left out and why, and which warnings remain.
