# Stride rendering notes (UNDERTAKING_03, phase E0)

Research for the room realization (`lil-level-gen/.../undertakings/03/UNDERTAKING_03.md`): materials, sized meshes, lights, lines and wireframes, and text in 3D. It applies to this project's setup: Stride 4.4.3, Direct3D 12, graphics profile Level_11_1, **linear colour space**, and the default Level10 graphics compositor.

Every technique below was checked live with the spike `LostInLimbo.LevelEditor.Game/Spike/RenderingSpike.cs`. It was removed in E1; its full code is in git (commit `453e0ad`). "Spike `Name`" below refers to methods in that file. Materials and meshes now live in `Services/LevelReal/Shell/` (`LevelMaterials`, `LevelMeshes`, `LevelEntities`), shared by all realizers (`Services/LevelReal/Realizers/`).

API names were checked by reflection against the 4.4.3 assemblies.

## 1. Materials

### Findings

- **No custom shader is needed** for flat colours (textures by world position do need one, see section 8). Stride's built-in material features cover all three debug materials:
  - standard: `MaterialDiffuseMapFeature(ComputeColor)` + `MaterialDiffuseLambertModelFeature`, plus `MaterialGlossinessMapFeature` / `MaterialMetalnessMapFeature` / `MaterialSpecularMicrofacetModelFeature`;
  - emissive: the above plus `MaterialEmissiveMapFeature(ComputeColor) { Intensity = new ComputeFloat(i) }`;
  - glass: the above plus `MaterialTransparencyBlendFeature { Alpha = ComputeFloat, Tint = ComputeColor }`. A blend-transparent material goes into the compositor's existing **Transparent** stage (back-to-front sorted) on its own. No compositor change is needed.
- **Constants are parameters, not baked into the shader.** A compiled material is a shader plus a `ParameterCollection` per pass. A constant `ComputeColor` / `ComputeFloat` registers under its slot's key in `MaterialKeys`:

  | Slot | Key |
  |---|---|
  | Diffuse colour | `MaterialKeys.DiffuseValue` (`Color4`) |
  | Emissive colour | `MaterialKeys.EmissiveValue` (`Color4`) |
  | Emissive intensity | `MaterialKeys.EmissiveIntensity` (`float`) |
  | Glossiness / metalness | `MaterialKeys.GlossinessValue` / `MetalnessValue` |

  Changing one with `pass.Parameters.Set(key, value)` takes effect without a recompile. The spike's "Cycle cube colour" option checks this.
- **Parameters belong to the material, not the entity.** Recolouring a shared material recolours every entity that uses it. For per-entity colours, use one `Material` per colour, and **clone** an asset first (`SerializerExtensions.Clone(material)`) before changing it. The catalog then caches one material per key (a few dozen at most).
- **Colour space:** the project renders in linear space. Values written straight into `Parameters` are raw shader values, so convert sRGB colours first: `((Color4)color).ToColorSpace(GraphicsDevice.ColorSpace)`. A `ComputeColor` inside a descriptor passed to `Material.New` is treated as sRGB and converted automatically (confirmed in the spike: a descriptor-built colour and the same colour set through `Parameters` look identical).
- **"Unlit" for overlay lines:** Stride has no unlit flag in the standard features. Use a black diffuse plus an emissive colour: lights then add nothing visible, and the line keeps its colour in a dark room. A dielectric black still shows a faint specular highlight. Set metalness 0 and low glossiness to keep it negligible.
- **Per-entity override:** `modelComponent.Materials[0] = material` replaces material slot 0 for that component only. The shared `Model` stays untouched.

### Two routes, both supported by the spike

**A. Build in code (recommended for E1–E5).** No assets needed:

```csharp
var descriptor = new MaterialDescriptor
{
    Attributes = new MaterialAttributes
    {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(color)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(0.3f)),
        Specular = new MaterialMetalnessMapFeature(new ComputeFloat(0.0f)),
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
        // Emissive = new MaterialEmissiveMapFeature(new ComputeColor(c)) { Intensity = new ComputeFloat(2f) },
        // Transparency = new MaterialTransparencyBlendFeature { Alpha = new ComputeFloat(0.3f), Tint = new ComputeColor(Color.White) },
    },
};
Material material = Material.New(GraphicsDevice, descriptor, Content);
```

Each distinct descriptor shape (standard, emissive, glass) compiles one effect permutation, on first use at runtime. Different colours reuse it, because colours are only parameters.

**B. Clone a Game Studio asset.** It fits if you want to tune looks (glossiness, glass feel) in Game Studio:

```csharp
Material template = Content.Load<Material>("Debug/DebugStandard"); // or an inspector property
Material clone = SerializerExtensions.Clone(template);
foreach (MaterialPass pass in clone.Passes)
    pass.Parameters.Set(MaterialKeys.DiffuseValue, ((Color4)color).ToColorSpace(GraphicsDevice.ColorSpace));
```

`Content.Load` by URL works only for assets the build includes, which means assets referenced from a scene or marked **Root asset** in Game Studio. An inspector property (`public Material? StandardTemplate`) avoids that.

### Material asset recipe (Game Studio, if route B is chosen)

Create them under `Assets/Debug/`. Copy the existing `Ground Material.sdmat` as the base: diffuse `ComputeColor`, Lambert diffuse model, glossiness, metalness, microfacet specular.

| Asset | Features | Values | Parameters set from code |
|---|---|---|---|
| `DebugStandard` | as base | diffuse white, glossiness 0.3, metalness 0 | `DiffuseValue` |
| `DebugEmissive` | base + **Emissive: Emissive map** (Color), Intensity = Float | diffuse white, emissive white, intensity 1 | `DiffuseValue`, `EmissiveValue`, `EmissiveIntensity` |
| `DebugGlass` | base + **Transparency: Blend**, Alpha = Float 0.3, Tint = white | diffuse light blue, glossiness 0.9 | `DiffuseValue` (tint) |

Rules for the asset route:
- Keep the colour slots as **Color** constants (not textures, not "binary operator" trees). Only a plain constant registers under the slot's `…Value` key.
- If a slot has no constant when the material compiles, its key is not in the shader. Example: a material with no emissive feature has no emissive key, and setting `EmissiveValue` later does nothing.

**Recommendation:** route A for everything. It needs no assets, no Root-asset bookkeeping, and the colours stay data (`Conversion/MaterialColors` takes them from the materials of the drawn world's catalog, the shell builds and caches the `Material`). Make assets only if a look needs tuning in Game Studio. The spike's three "template" inspector slots try route B with no code change.

## 2. Spawning a sized box

- `new CubeProceduralModel { Size = Vector3.One }.Generate(Services)` returns a ready `Model` (one mesh, one material slot). `CapsuleProceduralModel`, `ConeProceduralModel` and `CylinderProceduralModel` work the same way. Stride has no arrow primitive, so the spawn arrow (E4) is a cylinder plus a cone.
- **Generate one unit cube (1 × 1 × 1, centred) once and share it.** Each entity gets `new ModelComponent(unitCube)`, a material override in `Materials[0]`, and its size through `Transform.Scale`. Scaling a box is safe for lighting: its normals are axis-aligned, and non-uniform scale on a box keeps them correct.
- Placement in the panel frame (see UNDERTAKING_03 "Reading pieces"): the pivot is the minimum corner, so a child entity with local position `(0.5, 0, 0.5)` under the pivot entity, scaled `(w, thickness, h)`, places a centred unit cube. Alternatively, fold the offset into one matrix.

```csharp
Model unitCube = new CubeProceduralModel { Size = Vector3.One }.Generate(Services);
var entity = new Entity("Wall") { new ModelComponent(unitCube) };
entity.Get<ModelComponent>().Materials[0] = material;
entity.Transform.Position = position;          // Stride Y-up
entity.Transform.Rotation = rotation;
entity.Transform.Scale = new Vector3(1f, thickness, 1f);
parent.AddChild(entity);                       // or scene.Entities.Add(entity)
```

- **Cleanup:** removing an entity from the scene (`entity.Scene = null`, or removing its parent) removes its children too. GPU buffers of models generated at runtime are ours: keep a list and `Dispose()` them when the service shuts down (the spike does this). The shared unit cube lives as long as the service.
- Glass, overlay geometry and the bodies of lamps: set `ModelComponent.IsShadowCaster = false`. For one slot of a model, such as the glass of a casement, it is `MaterialInstance.IsShadowCaster` in the model asset; the asset tool sets it.
- Notch fillers whose finishes differ use `LevelMeshes.UnitCubeByAxis`: Stride's cube data regrouped into three meshes (`MaterialIndex` 0–2) sharing one vertex and index buffer; each entity overrides `Materials[0..2]`. Slots follow **library** axes: 0 = X (Stride X), 1 = Y (Stride Z), 2 = Z (Stride Y).
- Window glass of simple shapes is a flat two-sided pane (`PlaneProceduralModel { Normal = UpZ, GenerateBackFace = true }`), not a cube: a cube's end faces add a translucent layer where the panes of a wide window (joined openings) meet, which shows as a seam.

## 3. Lights

```csharp
new LightComponent { Type = new LightPoint { Radius = 4f, Color = new ColorRgbProvider(color) }, Intensity = 3f };
new LightComponent { Type = new LightSpot { Range = 5f, AngleInner = 20f, AngleOuter = 35f, Color = new ColorRgbProvider(color) }, Intensity = 6f };
new LightComponent { Type = new LightAmbient { Color = new ColorRgbProvider(Color.White) }, Intensity = 0.1f };
```

- A spot light shines along its entity's **local −Z**. For "along local +Y" (wall lamp in library frame → Stride frame), rotate the light child so that −Z maps onto the lamp's forward axis. Pointing down is `Quaternion.RotationX(-MathUtil.PiOverTwo)`.
- Angles are in degrees. `Radius` / `Range` limit the light, which matters for the clustered renderer.
- **Lamps cast shadows** (`PlaceholderRealizer.CreateLight`; both placeholder realizers use it). In Stride they are off by default. What was found out:
  - Point lights need `LightPointShadowMapType.CubeMap`. The other type, `DualParaboloid`, bends straight edges, which shows on large walls with few vertices.
  - **Shadows begin where they should** (2026-12-29; `LampShadowPlane`, used by `LampShadowReceiver` and `LampSpotShadowReceiver`, which `ShadowShaders` puts in the place of Stride's by name; Stride still fills in the values).
    - **The problem:** a pixel of a shadow map covers about 12 mm of a wall at 3 m, more when the light falls flat on it. The map has one distance for all of it, so a wall shadows itself in stripes. Stride moves surfaces toward the lamp and off themselves until that is gone. That took 3 cm and 2 cm, so the shadow of a shelf began 3 cm above its lower edge, and door handles and vent slits had none.
    - **The way out:** on a flat surface, 1 / distance changes evenly across the map. So the shader knows how far the surface is at the middle of each of the 4 × 4 pixels it looks at, which is exactly what the map has. 3 mm are enough then (`LampShadows.Offset`), for point and spot lights.
    - A pixel is never expected farther away than the place itself. Otherwise corners of rooms get dark, as the next wall is there instead.
    - The normal comes from the model, also on round things, whose triangles lie a little differently. Until 2027-01-01 those got the normal of the triangle. Then the edge of a shadow jumped from triangle to triangle: under the seats of toilets, where light falls flat on large triangles in the shadow of the seat, they looked like light and dark blocks. More triangles or a larger offset don't help against that. Lamps, taps, hoses and lids show no stripes with the normal of the model.
    - **Hollow things are moved toward the lamp by 12 mm instead of 3** (2027-01-01; `GetHollowness` in `ShadowSurface`, `HollowOffset` in `LampShadowPlane`). Around each place, the inside of a basin is nearer to the lamp than a plane would be. Where light falls flat on it, by more than 3 mm, so sinks, bidets and bowls of toilets had grey smudges on their walls. Whether one sees them depends on where the lamp is, not on the model. The normal of the triangle only makes thin lines of them.
      - Only what curves inward gets more, fully from a radius of 25 cm down. With 10 mm for everything, all shadows would begin later, and with 12 mm for everything that is round, a bright strip appeared below the seats of toilets.
      - The sun's shadow doesn't do this: basins put into a patch of sunlight had no smudges, and looked the same with the larger offset. Ragged edges there are the shadow of the tap.
    - Surfaces the lamp doesn't reach, or that face away from it, are skipped. Without that the route through `Home_tests` took 11.2 instead of 10.0 ms per frame, with it 10.1.
    - `streams.thicknessWS` is 0 for lamps. Only materials with subsurface scattering read it, and we have none.
    - **The sun does the same** (`SunLightRenderer`, `SunShadowReceiver`). Its rays are parallel, so the depth itself changes evenly across the map, not 1 / distance. Stride moved surfaces the more, the farther from the camera they were: window frames in the shade of the wall around them became sunny from a few meters away. The bias settings and the filter of the light in `MapScene` are no longer used: the shader has 3 mm, and always the softness of Stride's 5 × 5 filter.
  - **`DepthBias` of Stride's own shaders has another unit for each kind of light.** For a cube map it is in meters. For a spot light it is subtracted from the projected depth, whose near plane is fixed at 1 cm: a bias `b` makes a surface at distance `d` lit unless something is closer to the light than `d · 0.01 / (0.01 + b)`. The default of 0.01 thus loses all shadows of things past half the way. In our shaders it is in meters for both.
  - **Stride chooses the side of a cube map before it moves the point.** Next to a wall lamp, 2 cm lead past the edge of the side (8 pixels are spare), into the shadow map that happens to lie next to it in the shared texture. That made dark marks on walls that came and went with the sun's shadow. Ours don't move the point.
  - **All shadow maps share one texture of 4096².** At `Medium`, a side has at most 512², less when the light covers little of the screen. Besides the sun's cascades, about 8 point lights in view fit at full size. Lights that find no room shine without shadows, so through walls. Lights out of view take none.
  - **The nearest lamps get room first** (`Services/Lighting/Lamps/`: `LampShadowMaps`, `ShadowRoom`). Stride goes by the order of the lights in the scene, so the lamp in front of the camera could be without a shadow. Now lamps are sorted by distance; when the room runs out, shadow maps are halved from the farthest lamp on, at most to 128², while the nearest lamps keep full size in half of the room. At most 64 maps are drawn for lamps (6 for a ceiling lamp, 1 for a halogen); lamps past that have no shadows. It is always on after a start and has no checkbox. The world inspection can switch it off while the editor runs (`nearLampShadowsFirst` of `set-view`), and then all is as Stride does it.
  - A lamp's body casts no shadows, as its bulb often lies inside it. Parts whose material has `castsShadow` = `true` in the catalog do (2026-12-30, `MaterialShadow`): the cable of the pendant and the wires that carry its shade, which draw three lines on the ceiling. Stride keeps that in `MaterialInstance.IsShadowCaster` of the model, not in the component, so such a lamp gets a copy of the model with the same meshes (`ModelShadows`). It works on every model, also to give glass a shadow or to take that of something else away. Pieces that aren't entities keep casting them; a light inside the box of such an asset casts none (`LightReader`).
  - Cost, measured at 1920 × 1080 in one room: 0.4 to 0.8 ms per frame for each lamp. Size, filter and bias make no difference. Measured again on 2026-12-29 with 32 ceiling lamps and 20 halogens: the usual frame takes 4.8 ms with 1 shadow map, 9.5 with 48, 14.6 with 96 and 28 with all 212, so about 0.1 ms for each map. That is why their number is limited.
  - In `Home_tests` (about 29 lamps in view), the usual frame takes 11.8 instead of 9.9 ms in daylight, as more lamps have shadows, and 11.2 instead of 10.8 ms in the dark void. At most 3 of the farthest lamps have none.
- **Shadows of see-through things** (2026-12-30; shader `SeeThroughShadow`, class `SeeThroughShadowFeature`). They cast one only where the catalog says so (`castsShadow`): the shower curtain, frosted glass and shower glass.
  - A pixel of a shadow map is either there or not. With `DitheredShadows` in the transparency of a material, which all of ours have, Stride leaves some out (`ShadowMapCasterAlphaDithered`), and the softness of shadows makes that even. This works for the sun, spot lights and cube maps alike.
  - **Stride's pattern of 4 × 4 pixels shows as dots.** Our filters give the same weight to even and odd pixels, so 2 × 2 vanishes completely, but has only quarters. `WearGlass` makes the opacity 0 or 1 by such a pattern, and Stride's then changes nothing. Lampshades glow and so don't have that shader; they would show the dots.
  - **Material shaders also run for shadow maps, and can't tell.** `FrostedGlass` makes its pixel opaque, so frosted glass cast a full shadow. `SeeThroughShadowFeature` writes into the values of each view whether it is a `ShadowMapRenderView`. It has to write it for all views: nothing else fills that place.
  - Stride has no colored light through glass. It would take a second map with the color next to each shadow map.
  - **Lampshades must not cast one** (tried 2026-12-30). They show the dots, the opaque edges of the cloth become a wide dark band, the edge of the light is hard and jagged, and there are bright triangles where the cube map ignores what is closer than 10 cm. See the pictures of light below.
- **Light profiles** (`Services/Lighting/Lamps/`: `LampProfile`, `LampProfiles`; shaders `LampPointGroup`, `LampSpotGroup`, `LampProfileReader`). Stride has nothing like Unreal's IES profiles; its projected textures for spot lights are the nearest thing, and point lights have none.
  - A profile is a list of brightnesses at equal steps of angle from an axis, the same all around it. It comes from the theme catalog (`ThmLight.Profile` of the library).
  - **The total light of the lamp stays the same.** `LampProfile` draws a smooth curve through the values and scales it: for a point light so that the light over the whole sphere is that of an even one, for a spot light so that it is that of Stride's fading cone. The profile then takes the place of that fading.
  - All profiles are rows of one texture (64 angles × 64 profiles, `R16_Float`). Row 0 stands for none. Equal profiles share a row.
  - **The hook:** our shaders are derived from Stride's `LightPointGroup` and `LightSpotGroup` and multiply `streams.lightAttenuation` after `PrepareDirectLightCore`. No code of Stride is copied. `LampShadowReceiver` still finds the lights, as they stay a variable of Stride's shader.
  - Stride's lights have no field for a profile, so `LampProfiles.Attach` keeps it in a `ConditionalWeakTable`. The axis is the direction of the light's entity: Stride computes `RenderLight.Direction` for point lights too, and turning a point light doesn't change its shadow map.
  - **Lamps without a shadow map need profiles as well**, or their light would change its shape when they get one. Stride's clustered renderer knows none, so a second pair of `LampLightRenderer`s takes lamps with a profile and without a shadow. All other lamps without a shadow go to the clustered renderer as before.
  - **Cones wider than 150°** (`PlaceholderRealizer.CreateLight`). Stride computes the light of a spot light right also above 180°, but its one shadow map can't see that far: at 290° half of the room is black, and at 170° nearly all of it. It also takes the lit box for too small then. So a wide cone becomes a point light, with the six shadow maps of its cube, and `LampProfile.ForWideSpot` cuts the cone out. It stays also with `lightProfiles` off.
  - **The shadow of a lamp's own holder.** A lamp's body casts none but for thin parts, and turning that on for single materials (`MaterialInstance.IsShadowCaster`) has two limits. The cube map ignores what is closer than 10 cm to the light (fixed in `LightPointShadowMapRendererCubeMap.GetLightClippingPlanes`), such as the holder of the wall lamp. And with the light moved farther away from it, the shadow is a hard black cone, as Stride has no area lights. That of the pendant's holder was a dark disc with corners around the cap at the ceiling, so it casts none either; it is in the picture of the light instead. So the wall lamp is a spot light of 290° that shines up. The real shadow of a glowing glass ball, calculated from the model, is so soft that it can't be seen.
  - Always on after a start, without a checkbox. The world inspection can switch it (`lightProfiles` of `set-view`). Off needs no other shaders either.
  - Cost on 2026-12-29 on a route through `Home_tests` at 1920 × 1080 with 24 such lamps: not measurable (11.4 ms per frame with and without profiles, and 11.4 ms without the second pair of renderers).
- **Pictures of a lamp's light** (2026-12-30; `LampPicture`, `LampShades`; shaders `LampPointGroup`, `LampProfileReader`). A lamp with a shade shines through a picture of what the shade lets through in each direction, like a slide projector in all directions. So the flowers of the cloth appear on the walls. The asset tool makes it (`light`), and it takes the place of the profile.
  - The picture is a map of all directions: once around the lamp by its angle, from straight down to straight up. All pictures are layers of one texture array (512 × 256, `R16G16B16A16_Float`, 1 MB each, at most 64), so another lamp needs no other shaders. Stride makes a plain texture of an array with one layer, so there are always at least two.
  - The total light stays the same, as with profiles. That needs the average of the picture over the sphere, so the editor reads the pixels itself. `ContentManager` can't load a texture as an `Image` outside of Stride's own tools: its reader for that is internal. `TexturePixels` is our own.
  - The shader needs two directions of the lamp, not only its axis, so that a turned lamp turns its picture. `LampShade` has them; the entity of the light only follows the axis.
  - **A damaged shade** dims and tints only the light that gets through it (`LampShade.Tint`, `ShadeTint` in the shader). For that, the alpha of a picture says which share of the light in a direction comes out of the open ends. `ShadeLight` calculates the tint on the CPU with the same noise and thresholds as `WearSurface.sdsl`, averaged over the shade: after a change there, change it too. Lamps without a picture get their whole light tinted.
  - The texture must not have premultiplied alpha, or the colors would be multiplied by that share. The asset compiler then stores blue first (`B8G8R8A8_UNorm_SRgb` instead of `R8G8B8A8_UNorm_SRgb`), so code that reads the pixels itself has to know both.
  - **Checked** by a tilted lamp whose shade also cast a real shadow: both have the same outline.
  - Thin parts such as wires need a real shadow: at 0.7° per pixel they come out uneven. A cable is never seen in the light of its own lamp, as the holder is in front of it. That also makes the soft dark spot around the cap.
  - `lightProfiles` of `set-view` switches it off too. Only point lights have it.
  - Cost at 1920 × 1080 in `Home_tests`, with the camera at such a lamp: 11.6 instead of 11.5 ms per frame, which is less than the difference between two measurements.
- The compositor already has `LightClusteredPointSpotGroupRenderer` and the point, spot and ambient renderers. A room-sized number of lamps needs no change.
- **Scene lighting:** the scene's sky light and sun are on in daylight and off in the dark void (Darkbox) and under the bloody red sky (Bloodbox). In the void only the level's lamps and its weak ambient light are left; the red sky has a weak sky light of its own. `SceneLightingService` (`Services/Lighting/`) switches them, together with the background and the exposure.
- **Sky light indoors** (`Services/Lighting/Sky/`, shader `IndoorSkyLight`). Nothing blocks Stride's sky light: a room without windows gets as much of it as the street.
  - The library tells how much of it reaches each cell (`SkyLight.Calculate`), as 2 × 2 × 2 values per cell. They go into a 3D texture (`R8_UNorm`), and a shader looks up the place.
  - **The hook:** Stride multiplies the sky's light and its reflections by `streams.matAmbientOcclusion`. Environment lights are run in the order of `LightRenderers`, so one that lowers this value right before `LightSkyboxRenderer` dims the sky, while the ambient light before it stays as it is. No code of Stride is copied. A renderer without `LightTypes` takes no lights away from others.
  - **Never blend the values of neighboring cells in the shader:** the light of the street would come through the wall into the corners of rooms. That is why each cell has its own corner values, made only from cells that are joined to it, and why the lookup stays within them.
  - The place is moved 5 cm along the normal of the mesh, so each side of a wall gets the light of its own side. The normal map isn't used, as it could point into the next cell.
  - It is always in the shaders. Without a level or switched off, its strength is 0, so neither needs new shaders.
  - Cost on 2026-12-29, at 1920 × 1080 in a level with 52 lamps: not measurable (12.2 ms per frame with and without it). The calculation takes 10 ms for the test house, on another thread.
- **Switching a background:** Stride draws the first enabled `BackgroundComponent` it finds, so of several in a scene only one may be enabled.

### Exposure

- **Automatic exposure (`ToneMap.AutoExposure`) uses the average brightness of the whole screen**, as a logarithmic mean. The more dark void is in view, the brighter the level gets: a room that looks right from inside is far too bright from outside.
- **It has no lower or upper limit.** `TemporalAdaptation` and `AdaptationRate` only set how fast it follows, and `Exposure` is ignored while it is on. For a dark scene, switch it off and set `Exposure` (the image is multiplied by 2 to this power).
- **Replace the `ToneMap` to change this at runtime:** put a new object into `PostProcessingEffects.ColorTransforms.Transforms`. Changing `AutoExposure` of the one in use has no effect.
- **A class derived from `ToneMap` doesn't work,** for example to add limits: the post effects look for exactly this type and wouldn't measure the brightness for it.
- UI and world labels are drawn after the post effects, so the exposure doesn't touch them. The lines of the debug overlay are drawn before; they stay readable in the dark void, except for the black grid.

## 4. Lines and wireframes

| Option | Thickness | Cost | Verdict |
|---|---|---|---|
| a) Custom `Mesh` with `PrimitiveType.LineList` | always 1 px (Direct3D has no line width) | 1 draw per box | **thin chunk wires** |
| b) 12 thin boxes per box (unit cube scaled) | any, in metres; scales with distance | 12 draws per box (instancing possible later) | **thick area-bound wires** |
| c) Toolkit `AddDebugShapes()` / immediate drawing | 1 px | per frame | needs Stride Community Toolkit NuGet (permission); immediate mode, so redrawn every frame. Not needed. |

Stride core has no immediate line API. The compositor's `DebugRenderer` node only runs render stages; it has no drawing calls.

Line mesh (spike `CreateLineBoxModel`): 24 `VertexPositionNormalTexture` vertices in an immutable vertex buffer, `MeshDraw { PrimitiveType = LineList, DrawCount = 24, VertexBuffers = [...] }`. The mesh needs a `BoundingBox`, otherwise it gets culled. Use one unit line box, scaled per instance like the cube. Material: the "unlit" emissive one from section 1.

Thick bars (spike `SpawnThickWireBox`): for each axis and each of the 4 sign combinations of the other two axes, one bar of length `size + thickness` (corners close) and section `thickness × thickness`. The material is the same.

## 5. Text in 3D (E5 area tags)

| Option | Packages / assets | Faces camera | Hidden by walls | Notes |
|---|---|---|---|---|
| **Gum label projected from 3D** | none new (Gum is already used) | yes (2D) | no: always on top | Same font and theme as the editor UI. Per-frame projection; hide when behind the camera. **Recommended for debug labels** (always readable). |
| **Stride UI `UIComponent` in world space** (`IsFullScreen = false`, `IsBillboard = true`) with `TextBlock` | `Stride.UI` package (**added**, approved 2026-12-04) + the compositor's UI render feature and `UiStage` pass (in place; use `RenderGroup.Group31`); a font (built-in, or a SpriteFont asset) | optional billboard | yes | **Recommended for real 3D labels.** In the spike as "inside (3D)". |
| Toolkit `WorldTextComponent` | **Stride Community Toolkit** NuGet | yes | yes (depth-tested by default) | Simplest true 3D text; needs permission for the package. |
| `DebugText.Print(text, Int2)` | none | yes (2D) | no | Debug font, fixed style, re-printed every frame. Fine for quick checks, not for labels. |
| Text rendered to a texture (SkiaSharp, already present through Gum) on an emissive quad | none new | optional | yes | Most work: texture per label, disposal. Only if occlusion turns out to matter. |

### World-space Stride UI label (spike `SpawnLabel3D`)

```csharp
var text = new TextBlock { Text = "inside", Font = font, TextSize = 48f, TextColor = Color.White,
                           HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
var backing = new Border { Content = text, BackgroundColor = new Color(0, 0, 0, 160), Padding = new Thickness(8, 8, 8, 8) };
Vector2 pixels = font.MeasureString("inside", 48f);
var resolution = new Vector3(pixels.X + 16, pixels.Y + 16, 1000);   // UI virtual pixels
float metresPerPixel = 0.3f / resolution.Y;                          // 0.3 m tall in the world
entity.Add(new UIComponent
{
    Page = new UIPage { RootElement = backing },
    IsFullScreen = false, IsBillboard = true,
    Resolution = resolution,
    Size = new Vector3(resolution.X * metresPerPixel, 0.3f, 1f),     // world size, same aspect
    RenderGroup = RenderGroup.Group31,                               // UiStage pass: no post effects
});
```

- **No post-processing: set `RenderGroup = RenderGroup.Group31`.** By default, world UI is drawn in the Transparent stage of the `ForwardRenderer`, so its post effects (tone mapping, FXAA) shift the text colours and blur the edges. This is a known Stride issue. Our `GraphicsCompositor.sdgfxcomp` handles it the same way as the old full-screen UI fix (commits `ce23396`, `c72f5ba`):
  - render stage `UiStage`;
  - `UIRenderFeature` with two selectors: groups 0–30 → Transparent (post-processed), **group 31 → `UiStage`**;
  - in the `Game` camera's renderer collection, a `SingleStageRenderer(UiStage)` right after the `ForwardRenderer`, so post effects have already run when it draws.
- **Walls still hide group-31 labels.** With MSAA off (our setting), the `ForwardRenderer` renders into the depth buffer the parent has bound (`viewDepthStencil = drawContext.CommandList.DepthStencilBuffer`); only colour goes to a temporary HDR target for the post effects. It restores the bindings afterwards, and `SingleStageRenderer` draws into whatever is bound, so the `UiStage` pass depth-tests against the scene. If MSAA is ever turned on, the forward renderer uses a private depth buffer, and this would have to be checked again.
- The `Editor` renderer (Game Studio viewport) was left as is, so group-31 UI does not show there. Runtime labels never appear in Game Studio anyway.
- **Font:** the built-in `/Stride.Engine/StrideDefaultFont` (assets from other packages need the rooted URL) is a runtime-rasterized **system** font (Arial-like, bold). It works without assets, but it depends on the machine's fonts. For E5, create a **signed distance field** SpriteFont asset from `Resources/Fonts/Inter/Inter-Regular.ttf` in Game Studio (sharp at any distance, matches the editor UI font) and use it for the labels.
- `Resolution` is the label's UI canvas in virtual pixels; `TextSize` sets glyph sharpness. `Size` is the size in metres. Keep both with the same aspect, or the text stretches.
- Unload what you `Content.Load` when done (`Content.Unload(font)`).

### Projected Gum label (spike `UpdateLabel`)

Projection:

```csharp
Vector4 clip = Vector3.Transform(worldPoint, camera.ViewProjectionMatrix);
if (clip.W <= 0) { label.IsVisible = false; return; }      // behind the camera
float x = (clip.X / clip.W * 0.5f + 0.5f) * GraphicalUiElement.CanvasWidth;
float y = (0.5f - clip.Y / clip.W * 0.5f) * GraphicalUiElement.CanvasHeight;
label.X = x - label.Width / 2; label.Y = y - label.Height / 2;
```

The camera is `SceneSystem.GraphicsCompositor.Cameras[0].Camera`.

**Avoid a one-frame lag:** `camera.ViewProjectionMatrix` is recomputed only at render time, so during script `Update` it still describes the previous frame, and labels trail the camera. Two fixes are needed:
- build the view from the camera's current transform: `cameraTransform.UpdateWorldMatrix(); var viewProjection = Matrix.Invert(cameraTransform.WorldMatrix) * camera.ProjectionMatrix;` (the projection changes only on resize);
- run the label script **after** the camera controller: give it a higher `Priority` than the controller's default 0 (lower values run first).

Used in E5c: `Ui/Main/WorldLabelsScript` is added to the `UiMain` entity **in code** with `Priority = 1`, so the scene needs no change (and no stale compiled scene), and builds the view-projection from the camera transform as above.

**Stale compiled scenes:** the asset compiler does not recompile a scene when only the C# type of a script in it changes. A changed `Priority` default, or added, removed or reordered public properties, can keep stale values or crash the scene load (`Index was out of range` in `<Script>Serializer`). Fix: delete `LostInLimbo.LevelEditor.Game/obj/stride/assetbuild` and `Bin/Windows/<Configuration>/data`, then rebuild. For E5, overlapping labels and labels of areas behind the camera need a rule (hide, or clamp to the screen edge). Occlusion by walls can be added later with a physics raycast or a depth read, if it matters.

**Shaders reload while the editor runs:** a debug build compiles a `.sdsl` file again as soon as it is saved, without a build. One with an error ends the editor, so save only finished changes, or close it first.

## 6. Consequences for E1–E5

- E1: `LevelRealService` owns one root entity, the shared unit cube and a `Material` cache; it disposes generated buffers on `Clear`/shutdown.
- E2/E3: unit cube + panel-frame offset; per-side finishes are two half-thickness boxes with their own materials; glass uses the blend material and `IsShadowCaster = false`.
- E4: emissive material for lamps; `LightPoint` / `LightSpot` children; `LightAmbient` with low intensity; spawn marker = capsule + cylinder + cone.
- E5: area bounds as thick bars (option b), chunk boxes as line boxes (option a), reservations as translucent pink boxes (glass material route), tags as projected Gum labels (debug, always on top) and/or world-space Stride UI labels (hidden by walls, `RenderGroup.Group31`); add an SDF font asset first.

## 7. Open points

- Colour space of `ComputeColor` in a runtime descriptor: settled, both paths match.
- 3D labels: settled. Both label kinds are available (`Stride.UI` added).

## 8. World-tiled textures, PNG loading and instancing

Research for UNDERTAKING_03b, phase P1 (2026-12-22), on Stride **4.4.4**. Everything here ran in the app unless marked otherwise. The spike was removed in P3; its code is in git, in `LostInLimbo.LevelEditor.Game/Spike/` and `Assets/Spike/` (shader) of commit `a5da215`. To run it there, set the environment variable `LIL_SPIKE` to an output folder and start the editor: it writes images and `report.txt` there and closes itself. `LIL_SPIKE_ONLY=3,5` runs only those checks.

The rectangle and the instanced groups are now real code: `LevelRectangle` and `UnitRectangle` (`Services/LevelReal/Conversion/`), `LevelMeshes.UnitRectangle`, `RectangleInstances` and `LevelEntities.SpawnRectangles` (`Services/LevelReal/Shell/`). `AdvPlaceholderRealizer` draws walls, slabs and fillers with them since P4. Since P5 the rest is real code as well: the shader (`Assets/Shaders/ComputeColorWorldTiled.sdsl`, since P7 on top of `WorldTiling.sdsl`), its material (`LevelMaterials.GetTextured`), and its textures (`PatternTextures` in `Services/LevelReal/Shell/`).

### Custom shader in a material built in code

- A `.sdsl` file under `Assets/` is compiled without being an asset itself. No Game Studio step is needed. The build also generates a class with its parameter keys (`WorldTilingKeys.TextureSize`).
- The shader inherits `ComputeColor` and overrides `Compute()`. `PositionStream4` gives `streams.PositionWS`, `NormalStream` gives `streams.meshNormalWS`; both are correct for instances too. `DynamicTexture<TTexture, PerMaterial>` and `DynamicSampler<TSampler, PerMaterial>` bind texture and sampler.
- In the material it is a `ComputeShaderClassColor`; `ComputeBinaryColor` multiplies it by the tint:

  ```csharp
  var texture = new ComputeColorParameterTexture();
  texture.Texture.Texture = pattern;
  var shader = new ComputeShaderClassColor { MixinReference = "ComputeColorWorldTiled" };
  shader.Generics.Add("TTexture", texture);                            // order = order in the shader
  shader.Generics.Add("TSampler", new ComputeColorParameterSampler()); // linear, wrapping
  var diffuse = new ComputeBinaryColor(shader, new ComputeColor(tint), BinaryOperator.Multiply);
  ```

- **Pass the `ContentManager` to `Material.New`.** Without it the first draw crashes with a `NullReferenceException` in `DescriptorSet.Record`: the specular feature's own lookup texture then stays an unloaded stand-in.
- **A value declared in `cbuffer PerMaterial` can change at run time**, per material and without a new shader: `material.Passes[0].Parameters.Set(WorldTilingKeys.TextureSize, 2.0f)`. It shows in the next frame.
- The first draw waits until the shader is compiled. With an empty cache the app started about 3 s later; there were no frames with a stand-in effect.
- The generated key class has no XML comments, so the build shows two CS1591 warnings per shader parameter file. A rule for that file in `.editorconfig` has no effect.

### Textures from PNG files

The editor no longer loads them this way: they are Stride assets (see "Textures as Stride assets" below).

- `Image.Load(stream, loadAsSRGB: true)`, then `Texture.New2D` with one `DataBox` per mipmap level and `R8G8B8A8_UNorm_SRgb`. The colours are right: white × tint equals the flat material exactly (difference 0).
- Mipmaps averaged in linear colour, on a wall seen at a flat angle, 15 to 60 m away:

  | | Brightness | Change per 13 mm camera step |
  |---|---|---|
  | average colour of the image (target) | 62.0 | 0 |
  | without mipmaps | 54.4 | 7.3 |
  | mipmaps | 60.4 | 0.3 |
  | mipmaps, anisotropic filter | 59.3 | 0.5 |

- `Dispose` gives the memory back, once nothing drawn uses the texture any more.
- `Image.Load` needs no graphics device, so tests can read PNGs. For a damaged one it throws.

### Instancing

One entity with a `ModelComponent` and an `InstancingComponent` draws all its instances in one call:

```csharp
var instances = new InstancingUserBuffer
{
  ModelTransformUsage = ModelTransformUsage.Ignore,
  InstanceCount = matrices.Length,
  BoundingBox = boxAroundThePositions,
  InstanceWorldBuffer = Buffer.Structured.New(graphicsDevice, matrices),
  InstanceWorldInverseBuffer = Buffer.Structured.New(graphicsDevice, inverseMatrices),
};
entity.Add(new InstancingComponent { Type = instances });
```

- **Don't use `InstancingUserArray` for instances that rarely change.** It is simpler (it takes only the matrices), but on Direct3D 12 it creates both buffers anew in every frame, even if nothing changed. 32 groups took 17 ms per frame, with buffers of our own 0.2 ms (P4). The number of instances hardly matters.
- **`InstancingUserBuffer` leaves the rest to us:** the inverse matrices, the bounding box, and disposing the buffers once the entity is out of the scene (`LevelEntities.ReleaseInstances`). Creating a group's two buffers takes about 0.6 ms.
- **Lighting** equals that of `UnitCube` on all six sides, with the sun and with point lights (difference at most 2/255).
- **The mesh needs the bounding box of a cube (±0.5 on every axis), also if it is flat.** Stride adds the mesh's *unrotated* size to the instances' positions. With its real, flat bounds the rectangle was missing in 28 of 84 views at the screen edge, with cube bounds in none.
- **Shadows:** shadow maps are drawn without back-face culling, so one-sided rectangles block light from both sides. A room with both sides of its walls drawn matches one made of cubes, except for a few pixels on edges. **A room made of inner sides only lets light in along its corners**, as a thin bright line: a shell without thickness is too thin for the shadow bias.
- **Dividing a rectangle** into parts of at most 1 m opens no gaps. It moves the rounding, so single pixels differ where a shadow has fine stripes (387 of 2 million in the worst view, next to a strong point light; cubes show the same stripes).
- **Joints:** walls whose rectangles meet edge to edge show no gaps (0 pixels in 30 views), also strips and far from the origin. Seen from very close they can (33 pixels along one joint, from 11 cm away; the same with cubes). Where one long edge meets several short ones, single pixels show through, about one per 1920 × 1080 view.
- **Overlap rectangles of one surface where many joints meet,** as on the flank of stairs (03b, P8). Each rectangle's corners come from its own centre and size, so "equal" edges differ by rounding, also where they meet one to one: 16 pixels showed through in 90 views, with 1 cm of overlap 2. The overlap can't be seen, since textures follow the world position. Two *different* surfaces in one plane would flicker.
- **Where an overlap is impossible, put something 1 mm behind the joint** (03b, P9): boards whose grain runs in different directions, or a thin layer that meets a wall's surface. At windows 53 to 90 single pixels showed through in 200 views, with a strip behind the joint 2. Giving both rectangles exactly the same edges didn't help.
- **Counting such pixels:** switch off the skybox, bloom and FXAA, clear with a glaring colour (`ForwardRenderer.Clear`), and count tiny spots of it. With bloom on, the glare colours everything around it.
- **Draw calls:** 1000 cubes need 5000 calls, 1000 instances need 5 (five passes each, presumably the image and four shadow cascades).
- **Memory:** flat over 300 rebuilds with changing instance counts (239.6 MB of GPU memory throughout, as reported by Windows).

### Measuring

- `GraphicsDevice.BuffersMemory` falls with every rebuilt instanced group and becomes negative with `InstancingUserArray`; with buffers of our own it is right. Reading textures back does the same to `TextureMemory`. Use Windows' counter `\GPU Process Memory(pid_*)\Dedicated Usage` instead.
- `FrameTriangleCount` counts indices, so divide it by 3.
- The tone mapping adapts its exposure. To compare images of different scenes, replace the `ToneMap` in the post effects by a new one with `AutoExposure = false` (section 3, "Exposure").
- **Sun shadows aren't repeatable:** the same scene from the same place gave soft shadow edges that differed in up to 4,580 pixels between two passes over the same views. To compare geometry, switch off the light's shadow.
- Measure frame time as well as draw calls: `GraphicsDevice.Presenter.PresentInterval = PresentInterval.Immediate` and `IsFixedTimeStep = false`, then the median over some hundred frames.
- FXAA turns tiny numeric differences into visible ones on single pixels (up to 39/255). Switch it off (`PostProcessingEffects.Antialiasing = null`) before comparing pixels.
- The back buffer's alpha holds leftovers of the post effects. Set it to 255 before saving an image.

## 9. Surface detail: normals, roughness, specular, ambient occlusion

Checked in 03b, P7.1 (Stride 4.4.4) with a temporary spike, on the instanced rectangles of section 8. The results as a table are in `UNDERTAKING_03b.md`, "Checked in P7.1". The spike was removed in P7.2; its code is in git, in `LostInLimbo.LevelEditor.Game/Spike/` and `Assets/Spike/` of commit `f3f340b`, and runs like the one of section 8.

All of it is real code since P7: `LevelMaterials.GetTextured` builds the material, `PatternMaps` names the images, and the shaders are `WorldTiling`, `ComputeColorWorldTiled`, `ComputeNormalWorldTiled` and `SurfaceSpecularMetalness` in `Assets/Shaders/`. `RenderingEffectsService` (`Services/Effects/`) switches screen-space ambient occlusion.

### Normal map

- `MaterialNormalMapFeature` goes into `MaterialAttributes.Surface`. Set `ScaleAndBias` and `IsXYNormal` to false if the shader decodes the normal itself.
- **The mesh needs a tangent** (`float4`, w = handedness; the bitangent is w × cross(normal, tangent)). With (1, 0, 0, +1) our rectangle takes maps whose **green points up** (OpenGL, Blender). **All normal map files in this project have green up.** We load them ourselves. As Stride assets on imported models they need `InvertY` off, against the default ("Normal maps" in `Docs/Blender/BLENDER-NOTES.md`). Maps marked DirectX or DX, and those made for Unreal, have green down: invert their green channel first (255 − green).
- **Scaled instances distort the relief.** Stride builds the tangent frame of an instance from its inverse matrix and doesn't normalize it, so the relief is multiplied by 1/width and 1/height. Divide that out in the shader that samples the map:

  ```hlsl
  float3 normal = Texture.Sample(Sampler, TiledCoordinates()).xyz * 2.0f - 1.0f;
  normal.x /= length(streams.tangentToWorld[0]);
  normal.y /= length(streams.tangentToWorld[1]);
  ```

- The same lengths give a shader the size of each instance, without data of its own: `1 / length(streams.tangentToWorld[0])` is the width. `WorldTiling` finds the middle of strips with it, to move their pattern to the nearest line.
- An image can also be fitted to each instance instead of following the world position: `streams.TexCoord` runs from 0 to 1 over the rectangle. `WorldTiling` did so for the panels of doors when a parameter of the material was 0, which needed no second shader. Door leaves are models now, so that option is gone.
- **Don't inherit `Texturing` to get `TexCoord` next to `DynamicSampler`.** Its own `Sampler` replaces the wrapping one, and every tiled texture is stretched beyond its first repeat, without an error. `DynamicTextureStream<TEXCOORD0>` gives only the coordinates.
- Averaged normals in mipmaps needn't be normalized again: the images are equal, since the shader normalizes the result.

### Roughness and specular

- `MaterialGlossinessMapFeature { Invert = true }` takes a roughness map. A glossiness of 0.3 is a roughness of 0.7.
- With `MaterialMetalnessMapFeature` at 0, a surface reflects 2 %. `MaterialSpecularMapFeature` takes strength and colour from a map; a map of 2 % gives the same picture.
- **A material takes only one of the two:** both features go into `MaterialAttributes.Specular`. Both only set `matSpecular` (metalness also darkens `matDiffuse`), so a feature of our own can read both maps (`SpecularMetalnessFeature`):
  - a class derived from `MaterialFeature` that implements `IMaterialSpecularFeature` and adds a shader derived from `IMaterialSurfacePixel` with two `ComputeColor` compositions. It needs a constructor without parameters, or the build warns (STRDIAG010);
  - in the shader, `matSpecular = lerp(0.08 * strength, matDiffuse, metalness)` and `matDiffuse = lerp(matDiffuse, 0, metalness)`;
  - it equals Stride's metalness feature at a strength of 0.25 (2 %), at most 1/255 apart. A constant `ComputeFloat` works in place of either map;
  - **metal takes its reflection from the colour image times the tint,** so it can't be brighter than the tint. For bare metal in darker paint, the tint must be that of the metal and the image must darken the paint (`PaintedSteel.png` and `PaintedRung.png`, the ladder).
- **The skybox is reflected indoors too,** as far as its light comes in through windows ("Sky light indoors" in section 3); with that switched off, everywhere. The smoother a floor, the more grey-blue it gets at a flat angle. Our wooden floor needs a roughness of 0.6 or more to stay brown.
- **Round metal gets a pale outline** (2026-12-25, the handle of doors). At a flat angle every surface reflects like a white mirror, and a round, smoothly shaded one has such an angle all along its outline. What it reflects there is the skybox behind the door, now only as much as gets into the room. The line vanishes when the sky light is off; screen-space AO has nothing to do with it.
  - A roughness of 0.6 instead of 0.35 only weakens it, and flat shading makes whole sides pale.
  - `TintedEnvironment` (class and shader) removes it: the reflection keeps the colour of the metal at every angle. It implements `IMaterialSpecularMicrofacetEnvironmentFunction` and is set as `Environment` of the material's specular model. For something that isn't metal it takes away nearly all reflection at flat angles.
  - A class that a material asset names needs `[DataContract]` with an alias, and every program that reads the asset must know it (`StrideFiles` in the asset tool).
- **Steep relief catches light on walls that face away from the lamp or the sun.** Limit slopes to about 45° when making normal maps.

### Ambient occlusion

- **Map:** `MaterialOcclusionMapFeature`, with `CavityMap = null`. It dims the ambient light and the skybox, and lamps and the sun only with `DirectLightingFactor` above 0.
- **Screen space:** we draw it ourselves before the glass, with Stride's effect (`OcclusionFeature`, section 11). Stride's own switch is `PostProcessingEffects.AmbientOcclusion.Enabled`, in the forward renderer's post effects. That comes after the glass, so we leave it off. It can be set from code at run time, without touching the compositor asset. Gum wraps the asset's renderer in a collection of its own, so search for the `ForwardRenderer`.
- Its default values fit rooms (intensity 0.2, radius 1, projection scale 0.5). An intensity of 0.6 gives black bands along edges.
- **It is stronger around vertical edges than around horizontal ones** on wide images, so corners between walls get darker than those at floors and ceilings. This is a bug in Stride: the shader measures its sampling disc as a share of the image's width and height. We wait for a fix ([draft of the issue](Issues/STRIDE-ISSUE-SSAO-ASPECT.md)) and use an intensity of 0.1 meanwhile (`RenderingEffectsService`). None of the effect's settings helps, since they scale both directions alike.
- It costs 0.4 to 1 ms and 20 MB at 1920 × 1080, and 0.1 ms with `TempSize = Size0612`, which is a little softer.

### Textures

- Only the colour image is sRGB. The others are plain numbers, also when their mipmaps are averaged.
- Several maps can use the same tiling shader in one material. Put the coordinates and `TextureSize` into a base shader with a `stage` parameter: one key then sets it for all of them.

### Textures as Stride assets

Since 2026-12-30 all images of patterns and wear sets are Stride textures (`TextureAssets`); before, they were read from PNG files. The command `assets` of the asset tool creates the assets, `check` finds missing and wrong ones. Measured with the pattern `TileSmall` and the wear set `ceramic`, in a bathroom, Debug build:

- **Time on the game thread:** the pattern took 11 to 14 ms instead of 183 to 204 ms, the set 7 ms instead of 184 to 188 ms. Each was loaded on its own; many PNG files read together take less per image.
- `Content.Load` brings a version of 32 x 32 pixels. In the trial with 8 textures, the full one was there about 0.5 s after the level was drawn. With all patterns and wear sets as assets it takes 1.5 to 4 s for the first level after a start (three starts); until then, relief looks blurry close up. While the game thread is busy, streaming waits as well.
- **Below its memory budget (512 MB) Stride streams every loaded texture,** also when nothing draws it, so loading is preloading.
- **Look:** hardly any difference, close up and at a flat angle, with and without wear. At most 0.1 % of the values were more than 24 of 255 off.
- Types: color (BC1), normal map with `InvertY: false` (BC5), grayscale for the rest (BC4). Masks of wear are colors without sRGB and not compressed: their channels are independent, and the shader takes slopes from neighboring pixels.
- **BC5 has no z**, so the shaders calculate it from x and y.
- Nothing refers to these textures, so each has to be in `RootAssets` of the `.sdpkg`.
- Textures aren't all of the wait: the first level took about 1.4 s before the first pattern was loaded.

## 10. Damage in the shader: wear and corruption

Prototype of 2026-12-29, for the idea in "Wear and degeneration" of `Docs/Blender/ASSET-GENERATION.md`. Shaders `WearSurface`, `WearModel` and `WearWorldTiled` (`Assets/Shaders/`), classes `WearFeature`, `WearMaterials` and `WearTextures` (`Services/LevelReal/Shell/`).

### Changing a finished material

- **A feature in the `Emissive` slot runs after color, normal, roughness and specular**, so it can change what they set: `streams.matDiffuse`, `matNormal`, `matGlossiness`, `matSpecular`, `matAmbientOcclusion`. That holds for materials made in code and for `.sdmat` files (`Emissive: !WearFeature {}`). Such a material can't glow in the usual way as well; see "What glows" below.
- `IMaterialEmissiveFeature` counts as a shading model, so the class needs `Equals`. Its shader is added as in `SpecularMetalnessFeature`.
- **Textures and numbers set with `Parameters.Set` show in the next frame**, also on copies of a loaded material, without a new shader. Textures that were never set do no harm while their number is 0.
- With both numbers at 0 the pictures are those from before the change (difference at most 2/255). With the cuts for vertex colors in the models, single pixels differ by up to 9.

- **Wear is part of the key under which materials are cached** (`LevelMaterials`, `LevelModels`). Two materials of the catalog with the same image and color may wear out differently.
- The catalog says how a material wears out (`wear` in its `Params`, which names one of its `wearSets`; `WearSets.Of` makes the `WearSet` for the shader from it). Only the looks of corruption are in the code, because panel and settings need them without a level. Every shared `.sdmat` needs the `WearFeature`; the asset tool adds it. Without it the parameters are set but nothing reads them.

### Writing it

- **Shader errors show only when the first level is drawn**, not in the build, and end the editor. The message is in its error output.
- **The compiler knows no `?:` for matrices** ("Unsupported ternary operand types"). Use `if`.
- `SampleGrad`, textures as parameters of functions, `out` parameters, `[branch]`, `static const` and a `SamplerState` of the shader's own all work.
- **Take `ddx`/`ddy` before the branch and sample with `SampleGrad`.** For a projection along the main axis of a face, take them from the position: the place on the image jumps where the axis changes, which would give a line of wrong mipmaps.
- **The relief at the edge of a hole** can't be in an image, because the edge moves. Two more samples of the mask, one pixel to the right and one up, give its slope.
- **Damage grows evenly when the mask holds ranks**, not raw noise: each value is the share of pixels that come before it.
- **The color of bare metal is that of its reflection**: aging has to change `matSpecular` too, and what settles on it takes the reflection away (0.04). Otherwise metal stays shiny under dirt.
- **Dirt that runs down needs an image of its own for floors** (`ceramic_flat`, `concrete_flat`): there the runs look like stripes.
- Noise beneath a pattern of lines comes up as round spots. Let the order there follow the distance to the lines.
- **Images of damage have the grain upward**, as models do (only `wood_floor` has it to the right, because the pattern of floors is no strip pattern and isn't turned); the patterns of boards (`LineSpacing` above 0) have it to the right. So `WearWorldTiled` turns the damage by a quarter on boards, or chips would run across the grain.
- **A scratch can show the color of the thing itself** (`WearSet.OwnColor`, `WearOwnColor` in the shader, 2027-01-02). What lies beneath normally has the color of its image. Colored plastic is colored all the way through, so a part of that color comes from the surface, taken before it ages and before dirt settles. 0 for all other sets and always for corruption; glass doesn't have it.
- **Judge a set for small things over the whole range of strength**, up to nearly twice the number in the panel: how much a place is worn changes slowly over the level, so a cup or a bottle gets one strength all over.
- **Corruption of models lies in one of two ways** (`CorruptionFollowsImage`, 2026-12-30). Laid on from six sides like a box, it works with any texture coordinates, but breaks at 45 degrees, which shows on everything round. So it follows the texture coordinates, as wear does, where `WearSet.CorruptionFollowsImage` says so: metal, painted metal, chrome, ceramic, plastic (white and colored), cloth, paper and cardboard. Wood stays with the six sides, because its boards have coordinates in different directions, and so does everything without a wear. A material can say otherwise (`corruptionFollowsImage` in the catalog, `WearSets.Of`): boards of white furniture do, so that patches go on around the edges of a cabinet's door.
- **A model may have second texture coordinates for corruption** (`TEXCOORD1`, `CorruptionAt` in `WearModel`, 2027-01-01). Corruption follows them then, whatever the material says; wear never does, because the wood it lays bare has a grain. Room doors and windows have them: their boards need an image each for the grain, but corruption should run over all of them. Stride gives zeros for vertex data that a mesh doesn't have, as it does for colors, so 0 means none, and the models keep away from it. Tangents belong to the first coordinates, so the shader works out the directions of the second ones from the steps of position and coordinates between pixels.
- **Damage goes on from one joined window to the next** (`IsInRow` in `WearModel`, 2027-01-01). Everything else has images shifted by where it is, and one strength. Joined frames and sills have a second coordinate (the first number of it) of 30 m or more, which says that they are part of a row: the shift is the same for all of them, corruption and the wear of sills also follow their place along their own X axis, and the strength changes along the way as on walls. Glass has done the same with a mark in its vertex colors for longer.

### Glass

Shader `WearGlass`, class `GlassWearFeature` (2026-12-29). Dirt has to hide what is behind the pane, so the shader changes the opacity, too.

- **The `Emissive` slot runs too early for that:** Stride sets the opacity after it. **The `ClearCoat` slot is the last one** and still runs before the lighting, so dirt is lit like any surface. `IMaterialClearCoatFeature` asks for nothing, and frost keeps the `Emissive` slot. A test checks the order (`GlassWearFeatureTests`).
- `matDiffuseSpecularAlphaBlend` is the opacity: x for the color, y for the reflection. Frosted glass reads it after the lighting, so the blurred image fades where dirt lies.
- **Mix colors by how much each layer covers:** `share / (share + (1 - share) * opacity)`. The color of a pixel counts only as much as the pixel is opaque, so a plain mix would darken the glass under thin dust.
- **Dirt has to get thinner where it settles last**, or old glass is an even grey.
- **`tangentToWorld` exists only in materials with a normal map**, which clear glass doesn't have. Reading it ends the editor with "read … before any stage writes it".
- **Panes of joined windows** take their dirt from the position in the level, or it would jump at the joints. Red in the vertex colors marks them. The noise that hides repeats on walls changes too slowly for a window, so the images are laid anew every 0.9 m.
- **Cost**, measured as below, but over two starts, wear 0 and 1 in turn, one pane that fills the image: 0.15 to 0.2 ms, whether clear, joined or frosted. With the lamps of the test level the processor is the limit, and no difference shows.

### What glows

Shader `WearGlow`, class `GlowingWearFeature` (2026-12-29), for lamps.

- **One feature does both,** because glow and damage need the same slot. The class derives from `MaterialEmissiveMapFeature`: it lets that write the glow, then adds its shader, which extends `WearModel`. So `streams.matEmissive` is there to be changed.
- The glow gets darker by as much as the damage darkens the color of the surface, never brighter. Blue in the vertex colors makes it weaker as well.
- **`WearModel` reads `tangentToWorld`, so every material with it needs a normal feature**, even one without a relief. Milk glass had none, and the editor ended with SDSL0194 when the first level was drawn. The asset tool gives such a material a flat one: `MaterialNormalMapFeature` with the color (0, 0, 1) and `ScaleAndBias` off.
- **It works on transparent materials** (2026-12-30, the cloth of lampshades). Stride's transparency comes after this slot, so damage doesn't change how much shows through; on cloth nobody misses that. Such a material must not have `GlassWearFeature` as well, or it would be damaged twice. As it does its damage here, it can be corrupted, too, which glass can't.
- `LevelModels` tints the glow too: it sets `MaterialKeys.EmissiveValue`, where the material has that key. Glow from an image alone has none.

### Vertex colors

- `ColorBase` gives them as `streams.Color`. They get through Blender, `.glb` (`export_vertex_color="ACTIVE"`) and Stride's importer.
- **A mesh without vertex colors reads 0 in red and green**, and nothing fails. So black has to mean "nothing special", not white.

### Cost

Measured at 1920 × 1080 on an RTX 2060 SUPER, camera 1.6 m from a window, damaged surfaces nearly everywhere, no FPS cap, graphics card 95 % busy. Three starts of the editor with and without the feature, in turn; median of each:

| | Frame time |
|---|---|
| without the feature | 3.23 ms |
| wear 0, corruption 0 | 3.24 ms |
| both 1 | 3.47 ms |

- So full damage costs about 0.23 ms, and none costs less than can be measured.
- One start differed from the next by up to 0.3 ms, more than the whole effect. Compare builds only over several starts in turn.
- Not measured: a large level, because none can be generated yet, and several damaged surfaces behind each other.
- Memory: each set has three images, 1024 × 1024 with mipmaps, about 8 MB (calculated); most of it is the mask, which isn't compressed. A set for small things only can have 512 × 512, which takes a quarter (`soap`): the shader asks the mask for its size. A set is loaded when it is first shown, so a level only takes the sets its materials name; all 23 would take about 180 MB.
- Loading: see "Textures as Stride assets" above. `WearMaterials` only collects new materials and gives them their damage together at the end of the draw (`LevelRealService.ShowWear`).

### Against repetition

At first the patterns showed as rows on a wall 5 m away. Three things were tried, on a facade 10 m long and in a room:

- **Larger patterns** (`LevelWear.WallPatternScale`, `ModelPatternScale`): the same images over a larger area, at no cost. 2 is the best for walls. From 3 on, hairline cracks get thick and break into dashes, and chips become smooth blobs. Models stay at 1: they are too small to show repeats, and at 3 or 4 a window frame is either wholly covered or not at all.
- **Uneven strength** (`LevelWear.Unevenness`, 0.7): a soft noise with places of 2.7 m makes some worse and others nearly clean, with the same average. It looks much more natural in a room, but doesn't hide repeats of lines: the same veins are there, only thinner or thicker.
- **Laying the images anew from place to place** is what hides them. A second soft noise is cut into 4 steps, and each step shifts the images differently. Where two steps meet, the *order* of the mask is blended, not the finished color, so lines taper off instead of showing double. With 6 steps veins break into short pieces; with 4 a thin one may still be seen twice within one place.
  - Only on surfaces that follow the world position. A model has one strength and one shift for the whole object, from where it was spawned, so nothing changes when it moves. The shader can't know that by itself: until 2026-12-31 it took the origin of the object, and the rust on a sliding door changed with every centimeter. `RestPlaceFeature` now gives it the remembered place, as a value of each draw (`cbuffer PerDraw`, `CreateDrawCBufferOffsetSlot`), which needs no material of its own for each object.
  - **Every model remembers the place where it was spawned** (`RestPlaceComponent`, added by `LevelEntities`, 2027-01-02), for doors and drawers as well as for loose things that physics or a player may move. So a saved game has to keep that place next to the current one, and a part that breaks off has to take it over, or the damage changes. Only dust on top still follows how the thing lies at the moment: faces that look up get a little more of it.
  - It is on whenever the unevenness is above 0.
- **All noises come from one lookup** with three numbers for each corner. Together, unevenness and laying cost 0.24 ms, about as much again as the damage without them.

### Known weak points

- Wet flesh reflects the sky indoors and gets pale at flat angles, as section 9 says about floors.

## 11. Drawing between opaque and transparent things: frosted glass

Frosted glass shows a blurred image of what is behind it. Shaders `BackdropStart`, `BackdropBlur` and `FrostedGlass` (`Assets/Shaders/`), classes `BeforeGlassFeature`, `OcclusionFeature`, `BackdropBlurFeature`, `BackdropLevels`, `BackdropPlan` and `ScreenArea` (`Services/Effects/`) and `FrostFeature` (`Services/LevelReal/Shell/`).

### The hook

- **`RootRenderFeature.Draw(context, view, viewStage)` is called for every render feature before the objects of a stage are drawn**, whether it has objects or not. So a feature without objects can work on the image right before the transparent stage. It is added from code (`GraphicsCompositor.RenderFeatures.Add`), and the compositor asset stays as it is. Features run in the order in which they were added.
- The depth of everything opaque comes through `BindPerViewShaderResource("Depth", view, texture)`, which Stride calls right before.
- **A texture gets into the mesh shaders the same way:** declare it in the shader as `rgroup PerView.Backdrop { stage Texture2D BackdropImage; }`, and call `BindPerViewShaderResource("Backdrop", view, texture)` on the other render features.
- Afterwards the image has to go back to `BarrierLayout.RenderTarget`, and the depth to `DepthStencilRead`, because Stride binds it read-only for glass.
- **An image can't be read and written at once, not even different levels of it.** So the blur goes back and forth between two textures, as in Stride's `LocalReflections`.

### The glass

- **`context.AddShading(this)` runs a feature after the lighting.** `FrostFeature` sits in the `Emissive` slot like `WearFeature`, but adds the blurred image to the lit color and sets the alpha to 1. The sharp image behind it is then gone.
- The images have the distance from the camera in alpha. The blur grows with `frost` and with the distance between the pane and what is behind it. The distance is blurred too, or outlines of near things would show.
- The normal map bends the view, so relief distorts what is behind the pane. It needs no refraction pass.
- **Where the bent view would hit something in front of the pane, it goes straight on** (`IsInFront`, since 2026-12-31). The image has these things in it, too. With fine relief one pixel hit them and the next one didn't, which looked like noise around the tap and hose of a shower with a pane behind them. Only the first level can tell what is in front: in the others the distances of near and far things are mixed.
- Enlarging a small image with bilinear samples shows its pixels. A cubic B-spline (four samples) doesn't.
- `FrostFeature.IsIn` recognizes such a material by its parameters. `BackdropBlurFeature` does nothing while none is in view.

### Transparent things behind the glass

Since 2026-12-30. The pane covers what was drawn behind it, so a curtain, a lampshade or another frosted pane is only seen through it if it is in the blurred image. `BackdropBlurFeature` therefore makes that image while the transparent things are drawn, not before them:

1. It draws the transparent things up to the first frosted pane into the image itself, the farthest first, and makes the blurred image.
2. It goes on like that up to the next pane that has something new behind it, and makes the blurred image again. `BackdropPlan` finds these panes from the areas on the screen (`ScreenArea`). Panes beside each other share one image, and there are at most four images for each view.
3. It takes what it has drawn out of the stage, and Stride draws the rest.

How that fits into Stride (4.4.4):

- **`RootRenderFeature.Draw(context, view, viewStage, start, end)` draws a part of a stage.** `SortedRenderNodes` is already sorted when the hook runs, the farthest first.
- **What is taken out of `SortedRenderNodes` and `RenderNodes` isn't drawn by Stride.** Both have to change: it takes the things from the one and their number from the other, right after the hook. Both are filled anew for each frame.
- **It has to be the same texture each time.** Stride's Direct3D 12 code copies the descriptors of a set once per command list, and ignores later changes. New content in the same texture is seen.
- Cost of a second image at 1920 × 1080: less than 0.1 ms (measured in turn within one start of the editor).

### Black rectangles in the glass

Found 2026-12-29: black rectangles flashed in frosted panes, most of all in the high window of bathrooms.

- **One pixel that is no valid number (NaN) is enough.** Each blurred image spreads it further, down to a block that covers the pane. Without blur it is one dark pixel that nobody notices.
- **They come from Stride's shadows of spot lights.** `ShadowMapReceiverBase` divides by the depth of a point as seen from the lamp, which is 0 for a point level with it. Halogens shine straight down from 3 cm below the ceiling, so some pixels along the top of the walls are hit, others with every movement of the camera; the high window lies right there. Walls of other rooms get them too, although the lamp doesn't reach them.
- Measured with the view on that window, before the fix: 38 of 40 pictures had black blocks. Without shadows of spot lights, or in a level without halogens: none of 40.
- **`BackdropStart` leaves such pixels out.** Any other effect that blurs or averages the image has to do the same. It tests the bits of the number, because compilers may drop `isnan`.
- The single pixels are still in the image. Getting rid of them would take a changed copy of Stride's shader.

### Ambient occlusion comes before the glass

Stride draws it among the post effects, from the depth of the opaque things. So sharp dark corners of the room showed on top of the frosted pane. `OcclusionFeature` draws the same effect earlier. The blur then contains it, and clear glass shows it only as strongly as the rest of what is behind.

### Cost

Measured at 1920 × 1080, no FPS cap. Three starts of the editor with and without all of the above, in turn; median of each:

| Camera | before | after |
|---|---|---|
| window not in view | 3.47 ms | 3.55 ms |
| 3.4 m from the pane | 3.43 ms | 3.56 ms |
| 0.7 m from the pane | 3.05 ms | 3.24 ms |
| the pane fills the image | 2.51 ms | 2.84 ms |

Starts differ by up to 0.1 ms, and one of them was far off (5.3 ms) without a known reason.

### Limits

- **Panes of the same model don't show through each other when they are frosted**, such as the far side of a shower: all its glass is one mesh, drawn at once.
- Transparent things have no depth, so they get as blurred as the opaque things behind them, and a little too much.
- What is behind a pane is decided by the centers of the bounding boxes, as Stride sorts them.
- Things in front of the pane can leave a soft halo on it, because the blur contains them, too; only the bending leaves them out. That includes the frame or door leaf around the pane: a dark leaf darkens the edges of its pane, and evens out what should show in the middle.
- Too much `opacity` and `frost` together hide everything: with 0.7 and 0.5, a door 4 m behind the pane couldn't be made out at all (measured 2026-12-29), because only 30 % of it got through, blurred about as wide as it was. Frosted glass therefore has 0.5 and 0.25, and the door shows as a soft shape.
- Sunlight still passes unscattered, and glass casts no shadow.
- Panes that the editor draws itself, where a model is missing, are only transparent, not blurred, and stay clean.
- Game Studio opens these materials without problems (checked 2026-12-29), but draws its previews without the blurred image, so frosted glass can't look right there.

## 12. Frozen frames: Stride's threads wait for each other

Draft of an issue for Stride: [STRIDE-ISSUE-THREAD-FREEZE.md](Issues/STRIDE-ISSUE-THREAD-FREEZE.md). Workaround: `Main/FrameThreads.cs`.

- **Symptom:** single frames of about 40 ms while the camera moves, sometimes a freeze of 1 to 7 s. No garbage collection and no new shader in these frames.
- **Cause:** `RootRenderFeature.GetOrCreateObjectNode` waits in an empty loop for another thread. Stride's workers have the highest priority and the main thread, which does the same work, a normal one. When the main thread is interrupted at the wrong moment, the workers use up the processors and it can't go on.
- **Workaround, both at startup:** the main thread gets the priority of the workers, and at most 8 threads, or half of the processors, share the work (`Dispatcher.MaxDegreeOfParallelism`).

Measured 2026-12-29 on 16 logical processors, with a fixed camera route through a bathroom with a frosted window, without a frame rate limit, and with three busy programs beside the editor so that the fault shows more often:

| Setup | Flights of 10 to 12 s | Flights with a freeze over 250 ms | Longest frame |
|---|---|---|---|
| Stride's defaults | 25 | 12 | 7.0 s |
| Main thread with the workers' priority | 4 | 0 | 43 ms |
| At most 8 threads | 5 | 1 | 0.67 s |
| Both | 5 | 0 | 18 ms |

The usual frame took 8 to 9 ms in all of them. Without the busy programs it is much rarer: mostly single frames of 35 to 70 ms, once 4.8 s.

The editor with the workaround built in, also with the busy programs:

| Settings | Flights of 11 to 16 s | Longest frame |
|---|---|---|
| No frame rate limit, shaders loaded | 6 | 18 ms, but one single frame of 100 ms for an unknown reason |
| 60 fps and vertical sync | 3 | 29 ms |

### Has frosted glass to do with it?

The user noticed the hitches only after frosted glass was added. Measured with the frosted panes hidden, so that the blur didn't run either:

- In turn within one start of the editor, last two starts: 4 of 6 flights froze without frosted glass, 3 of 6 with it. So it freezes without it too.
- **How often it freezes differs much between starts of the editor**, for an unknown reason: in two starts there was no freeze at all, in others nearly every second flight had one. So compare only within one start, in turn.
- Not checked: whether lamps make it more likely. The same day, every room of that test level got one. Threads wait for objects that are seen by several views (camera, shadow maps), so more shadow maps could matter.

If hitches return, look first at Stride's profiler (`Profiler.EnableAll()`, `Profiler.Subscribe()`): long `GetOrCreateObjectNode` events on all threads at once are this fault, anything else is a new one.

### Another hitch: new shaders

The first time a material is seen, its shader is compiled: 1.7 s in one case. It is then kept in `Bin/Windows/<Configuration>/cache/`. After each start of the editor, shaders are loaded from there when they are first needed. When several come at once, a frame takes longer.

**Each number of lamps in view had shaders of its own.** Found after the first halogen lamps, the first spot lights at all, were added: freezes of 0.7 to 2.5 s, each in a frame in which about ten new shaders arrived, one for every material in view.

- **Cause:** Stride writes the number of lights with shadows in view into the shader (`LightShaderGroupDynamic.ComputeLightCount`): the exact number, not rounded as for lights without shadows. Point and spot lights are counted apart, so every pair of numbers is another set of shaders for all materials. Walls don't matter, as every lamp in the camera's cone counts.
- **Fix:** `Services/Lighting/Lamps/`. `LampLightRenderer` takes the lamps before Stride's own renderers do and always gives the shader 16 places for point and 32 for spot lights, also when there is no lamp in view. The shader stops at the real number, so empty places cost little. When more lamps reach one object, those farthest from the camera are left out.
- **All lamps of a kind need the same shadow filter** (`LampShadows`), or they fall back to Stride's own groups and their changing numbers.
- **No room for a shadow map:** all shadow maps share one texture of 4096 × 4096, of which the sun takes a quarter in daylight. Lamps that get no room formed one more group with changing numbers. They now go to the clustered renderer, whose shaders don't depend on the number, or to a second pair of `LampLightRenderer`s with the same fixed numbers of places if they have a light profile. Which lamps get room: see section 3.

Two traps:

- **The lamps must come after the sun in the list of light renderers.** With them before it, a wall lost light that doesn't come from the lamps. The reason was not looked for.
- **A group of point lights without shadows must not be the last one in the shader.** Stride then writes 4 bytes past the end of its buffer (the size in C# has padding that the one in the shader lacks) and crashes in `ParameterCollection.UpdateLayout`. Our own point lamps without a shadow map are safe: the spot lamps always follow them.

Measured 2026-12-29, without a frame rate limit, all with the same route through the test level (10 rooms, 20 halogens). Shaders were compiled already in the flights with the fix:

| | Flights of 20 to 25 s | Usual frame | Longest frame | Frozen in all, per flight | New shaders, per flight |
|---|---|---|---|---|---|
| Before, daylight | 4 | 9.9 to 10.4 ms | 1.0 to 2.5 s | 2.0 to 4.7 s | 17 to 157 |
| Before, dark void | 1 | 10.8 ms | 1.3 s | 2.2 s | 20 |
| Fixed, daylight | 1 | 9.8 ms | 25 ms | 0 | 0 |
| Fixed, dark void | 1 | 10.9 ms | 14 ms | 0 | 0 |

Pictures from 7 places in all three scene lightings are the same as before.

What is left: the first sight of a material still loads its shader, and the first start after a change of shaders compiles them all.

## Links

- Stride manual, materials for developers: https://doc.stride3d.net/latest/en/manual/graphics/materials/materials-for-developers.html
- Material attributes: https://doc.stride3d.net/latest/en/manual/graphics/materials/material-attributes.html
- Low-level API, draw vertices: https://doc.stride3d.net/latest/en/manual/graphics/low-level-api/draw-vertices.html
- Community Toolkit, materials (runtime parameters): https://stride3d.github.io/stride-community-toolkit/manual/rendering/materials.html
- Community Toolkit, debug shapes: https://stride3d.github.io/stride-community-toolkit/manual/rendering/debug-shapes.html
- Community Toolkit, world text: https://stride3d.github.io/stride-community-toolkit/manual/rendering/world-text.html
