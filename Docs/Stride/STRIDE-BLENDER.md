# Stride and Blender notes

Lessons about getting assets from Blender into Stride (Stride 4.4.3) learned in this project.

## 1. Coordinate systems

|                 | Blender                                                    | Stride                                    |
|-----------------|------------------------------------------------------------|-------------------------------------------|
| Handedness      | Right-handed                                               | Right-handed                              |
| Up              | +Z                                                         | +Y                                        |
| Forward         | −Y by habit: Front view (Numpad 1) looks along +Y, so a model built in that view faces −Y | −Z                                        |
| Right           | +X                                                         | +X                                        |
| Units           | 1 unit = 1 m                                               | 1 unit = 1 m                              |

Stride's forward is −Z everywhere in the engine:

- `Matrix.Forward` returns −Z (`Matrix.Backward` is +Z); `Vector3.ForwardRH` is `(0, 0, -1)`.
- Cameras and lights (directional, spot) point along their local −Z. This project relies on it in
  `Extra/Inspect/WorldInspector.cs` and `Services/LevelReal/Conversion/CameraFraming.cs`
  (`Vector3.Transform(-Vector3.UnitZ, rotation)`).
- In the Game Studio gizmo the blue arrow is **+Z**, so a model facing forward points **away** from the blue arrow.

The engine does not force any facing on imported models: they keep whatever facing the file has. Some Stride sample
assets (such as the third-person template character) face +Z, and their scripts add a 180° yaw to make up for it.
Our own content faces −Z.

Both programs are right-handed, so converting between them takes only a rotation, never a mirror.

### Unit Scale: keep it at 1.0

Set **Scene Properties > Units > Unit Scale** to **1.0** (Blender's default) in every scene we export from.

- **The glTF exporter ignores Unit Scale.** It writes raw Blender units, and glTF defines them as meters.
- With 0.01, Blender only *shows* other sizes: a door entered as 2 m is 200 units long, so it would be 200 m in Stride.
- 0.01 is a habit from FBX, whose exporter does use Unit Scale (FBX counts in centimeters).
- Changing Unit Scale doesn't resize what is already modeled, only the numbers shown. After changing it, check the sizes.

Verified 2026-12-25 with Blender 5.3: a cube of 1 unit exported at Unit Scale 1.0 and 0.01 gave the same glTF, 1.0 in size.

## 2. Export format: glTF (`.glb`)

We use glTF binary (`.glb`) and avoid FBX.

The importer in Stride 4.4.3 (`Stride.Assets.Models.dll`) accepts
`.fbx .gltf .glb .dae .obj .blend .3ds .x .md2 .md3 .dxf .ply .stl .stp`. Most of these go through the Assimp library.

- **glTF / GLB**: works well for static meshes (confirmed, see section 3). Skinned and animated meshes are not tested
  yet; Assimp's glTF importer has had rough edges there, so test before relying on it.
- **FBX**: the most tested path for rigs and animation, but a pain to configure (axis and scale settings, 0.01 unit
  scale). Fallback only.
- **OBJ**: fine for simple static props; no hierarchy, rig or animation, basic materials only.
- **`.blend`**: accepted, but Assimp's reader often breaks on current Blender versions. Do not use.

In any format, materials and textures come across only partly: expect to set up Stride materials in Game Studio.

## 3. Orientation rule: model facing +Y in Blender

Blender's glTF exporter (option "+Y Up", the default) converts Blender `(x, y, z)` to glTF/Stride `(x, z, −y)`:

| Blender | Stride |
|---------|--------|
| +X      | +X     |
| +Y      | −Z     |
| +Z      | +Y     |

So:

- **Model the front of an asset facing Blender +Y.** In Front view (Numpad 1) you see the model's back; in Back view
  (Ctrl+Numpad 1) you see its face.
- Export with the **default glTF settings**. No axis or scale changes are needed, if Unit Scale is 1.0 (see section 1).
- The asset then faces Stride −Z (forward) at zero rotation, with correct scale and right side on +X.

The glTF exporter has no "Forward" option. A model built the usual Blender way (facing −Y, toward the Front view)
ends up facing +Z in Stride, i.e. backwards; fix it in Blender, not with a yaw offset in code.

Verified 2026-12-11: a cube with an arrow on top pointing to Blender +Y, exported as `.glb` with defaults, imported at
correct scale and pointing away from the blue (+Z) gizmo arrow. A marker on the cube's Blender +X side ended up on
Stride +X (red arrow side), so nothing is mirrored.

To check right/left side of model, use top view (Numpad 7): +X right, +Y (forward) up.

### Quick check for a new export setup

1. Make a cube with a marker pointing forward (+Y) and a second marker on its right side (+X).
2. Export as `.glb`, import in Game Studio, drop it into a scene at zero rotation.
3. Forward marker must point away from the blue (+Z) arrow; right marker must be on the red (+X) side.
