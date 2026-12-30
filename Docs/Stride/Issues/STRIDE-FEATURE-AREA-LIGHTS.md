# Draft: Stride feature request for lights with a size (area lights)

Drag [area-lights-hard-shadows.png](img/area-lights-hard-shadows.png) into "Additional context", where the text says so.

**A request for this already exists** (searched 2026-12-30 in stride3d/stride for "area light", "tube light", "sphere light", "LTC",
"light source radius", "soft shadows" and "PCSS"):

- [#800](https://github.com/stride3d/stride/issues/800) "Polygonal lights, tube lights and lights enhancements." is open since 2020.
  It only names techniques: no use cases, settings or shadows. Its last comment (2022) links a prototype.
- [#1269](https://github.com/stride3d/stride/issues/1269) asked for the same and was closed as a duplicate of #800.
- No pull request for it was found.

So the better place is **a comment on #800**: paste everything below "Title". A new issue
(https://github.com/stride3d/stride/issues/new?template=feature_request.md) would probably be closed like #1269. If you open one anyway, the text
already refers to #800.

---

## Title

Lights with a size: source radius for point and spot lights, then sphere, tube, disc and rectangle lights

**Is your feature request related to a problem? Please describe.**

All of Stride's direct lights (directional, point, spot) shine from a single point or direction. Real lamps have a size: a bulb, a glass ball, a fluorescent tube, a ceiling panel, a window. Indoors, where lamps are close to walls and furniture, this is easy to see:

- **Shadows are equally sharp everywhere.** With a glowing ball of 10 cm diameter, an edge 0.5 m from the lamp should cast a 20 cm wide soft border onto a surface 1.5 m from the lamp, and almost none right behind the edge. In Stride, the softness comes only from the PCF filter (3x3, 5x5 or 7x7 texels). It depends on the resolution of the shadow map, not on the lamp or the distances.
- **A lamp's own holder casts a hard, black shadow.** A small part next to a point light blocks a large cone completely. A real glass shade shines around it.
- **Highlights have the wrong shape.** On polished materials the highlight of a lamp is a tiny dot, or almost disappears. It should look like the lamp: a disc, a line, a rectangle.
- **Tubes, panels and windows can't be lit properly at all.**

**Describe the solution you'd like**

In steps, each useful without the next:

1. **`SourceRadius` for `LightPoint` and `LightSpot`** (default 0 = exactly as today). It gives highlights a size.
2. **Shadows that get softer with distance** (contact hardening, for example PCSS) as another shadow filter besides PCF, using the size of the light.
3. **New light types**: tube, disc and rectangle.

For highlights, the "representative point" method would do for spheres and tubes, and [linearly transformed cosines (LTC)](https://eheitzresearch.wordpress.com/415-2/) for discs and rectangles. #800 has more references.

If only the first two steps are ever done, most lamps in a room would already look right.

**Describe alternatives you've considered**

Tried in Stride 4.4.4:

- **Point light plus emissive material on the lamp's model.** The lamp looks bright, but shadows and highlights stay those of a point.
- **Own shaders that change a light's brightness by angle** (like IES profiles) or cut out a cone. This helps with the shape of the light and hides the holder's shadow, but shadow edges are still sharp.
- **Light probes.** Good for soft indirect light, but they don't give the direct light and shadows of one lamp.

Considered, but not tried:

- **A larger PCF filter or a smaller shadow map.** Would blur edges also where an object touches the wall.
- **A spot light with a projected texture.** Stride already uses the reflected ray for its highlight, so it can imitate the highlight of a panel. But the light and its shadows still come from one point.
- **Several point lights per lamp.** Every one needs its own shadow maps (six for a point light), and the shadow becomes several overlapping sharp ones.
- **Voxel cone tracing GI with emissive materials.** Much more expensive, and not a replacement for a few lamps with clear shadows.

**Additional context**

(drag `area-lights-hard-shadows.png` here)

Wall lamp with a glass shade, made with a point light. The shadows of the shelf above and of the cabinets have sharp edges, close to the object and far from it. The dark area below the lamp is not a shadow: it is a cone cut out in my own shader, because the real shadow of the lamp's holder was a hard black cone. The shadows also use my own shader, with a smaller offset than Stride's but the same softness (PCF 3x3).

**What are the use cases?**

- Interiors: bulbs, glass shades, fluorescent tubes, ceiling panels, screens, windows as light sources.
- Product and architecture visualization, where highlights on polished surfaces matter.
- Importing scenes from tools like Blender, which have area lights and a radius for point lights.

**What kind of options or settings are expected or wanted?**

| Light | Setting | Default |
|---|---|---|
| Point, spot | Source radius | 0 (as today) |
| Tube | Length, radius | |
| Disc | Radius, two-sided | one-sided |
| Rectangle | Width, height, two-sided | one-sided |
| Shadow filter "contact hardening" | Number of samples, largest softness | |

- `LightPoint.Radius` already means the range of the light, so the new property needs a clearly different name.
- Intensity should mean the same when the size changes: a larger lamp should not become brighter by itself. This is related to physical light units in #3675, whose table already lists area lights.
- Light types without shadows would already be useful. Shadows for tubes and rectangles could come later.

**What would the (pseudo) code look like?**

```csharp
// Step 1 and 2: existing light with a size.
var bulb = new LightPoint
{
    Radius = 5.0f,         // range, as today
    SourceRadius = 0.05f,  // new: a ball of 10 cm diameter
};
bulb.Shadow.Enabled = true;
bulb.Shadow.Filter = new LightShadowMapFilterTypeContactHardening { SampleCount = 16 };

// Step 3: new light type.
var panel = new LightRectangle { Width = 1.2f, Height = 0.6f, Range = 6.0f, TwoSided = false };

entity.Add(new LightComponent { Type = panel, Intensity = 5.0f });
```

Idea for the highlight of a sphere, in the shader:

```hlsl
// Point of the sphere that is closest to the reflected ray.
float3 toCenter = light.PositionWS - streams.PositionWS.xyz;
float3 reflected = reflect(-streams.viewWS, streams.normalWS);
float3 centerToRay = dot(toCenter, reflected) * reflected - toCenter;
float3 closest = toCenter + centerToRay * saturate(light.SourceRadius / length(centerToRay));
float3 specularDirection = normalize(closest);  // only for specular; diffuse keeps the center
// The highlight must also be normalized, or it gets too bright.
```

**Does the feature affect behavior in the editor? If so, how should this look in the editor?**

Yes:

- The new types appear in the `Light` list of the light component, the new properties in the property grid.
- The selected light shows its shape as a wireframe (ball, tube, disc, rectangle) in addition to its range. One-sided lights also show their direction.
- Optional: handles to change the size in the scene view.

**Is there a component or data structure involved?**

No new component is needed: `LightComponent.Type` can hold the new types. From reading the source, these parts are involved (I have not tried to implement it):

- New classes that implement [`IDirectLight`](https://github.com/stride3d/stride/blob/717f9e0645afe9620037b74ee8d6d072ea63596b/sources/engine/Stride.Rendering/Rendering/Lights/IDirectLight.cs), each with a light group renderer and shader.
- [`LightPoint.sdsl`](https://github.com/stride3d/stride/blob/717f9e0645afe9620037b74ee8d6d072ea63596b/sources/engine/Stride.Rendering/Rendering/Lights/LightPoint.sdsl) and its spot counterpart for the source radius, and also [`LightClusteredPointSpotGroupRenderer`](https://github.com/stride3d/stride/blob/717f9e0645afe9620037b74ee8d6d072ea63596b/sources/engine/Stride.Rendering/Rendering/Lights/LightClusteredPointSpotGroupRenderer.cs), or lights without shadows would look different.
- The material shading. This is probably the hardest part: [`MaterialSurfaceLightingAndShading`](https://github.com/stride3d/stride/blob/717f9e0645afe9620037b74ee8d6d072ea63596b/sources/engine/Stride.Rendering/Rendering/Materials/Shaders/MaterialSurfaceLightingAndShading.sdsl) prepares one light direction per light, which diffuse and specular share. Lights with a size need a separate one for specular, and LTC needs its own evaluation.
- Shadow filters: [`LightShadowMapFilterTypePcf`](https://github.com/stride3d/stride/blob/717f9e0645afe9620037b74ee8d6d072ea63596b/sources/engine/Stride.Rendering/Rendering/Lights/LightShadowMapFilterTypePCF.cs) is the only one at the moment.
- The cube shadow map of point lights ignores everything closer than 10 cm ([fixed near plane](https://github.com/stride3d/stride/blob/717f9e0645afe9620037b74ee8d6d072ea63596b/sources/engine/Stride.Rendering/Rendering/Shadows/LightPointShadowMapRendererCubeMap.cs#L71)). With a source radius, this distance could depend on it.

The prototype linked in #800, [ykafia/AreaPrototype](https://github.com/ykafia/AreaPrototype/), has sphere, disc and quad lights as a project outside the engine (last change in 2022). I have not run it, but it may be a good start.

**What kind of documentation is needed or needs to be updated?**

- Manual, "Lights and shadows": new pages for the new types, and updates of the pages about point lights, spot lights, adding a light, and shadows (new filter).
- A note on cost: which light and filter to use when.

**Should there be an example project?**

A small sample scene would help: one room with a bulb, a tube and a panel, objects at different distances from a wall, and a row of balls from rough to polished. It could also serve as an image comparison test.
