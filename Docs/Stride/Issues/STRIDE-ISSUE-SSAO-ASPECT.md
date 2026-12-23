# Draft: Stride issue for screen-space ambient occlusion on wide images

Ready to paste into https://github.com/stride3d/stride/issues/new?template=bug_report.yml. The headings below are the fields of that
form. Drag [ssao-aspect-ratio.png](img/ssao-aspect-ratio.png) into the last field, where the text says so.

Before posting, search the issues once more (searched 2026-12-23 for "ambient occlusion", "SSAO" and "AmbientOcclusionRawAOShader" in
stride3d/stride: no such report). Pull request #1526 (Ground Truth Ambient Occlusion) is open, but is a separate effect.

---

## Title

Ambient occlusion is stronger around vertical edges than horizontal ones on non-square render targets

## Stride version

4.4.4 (the shader is unchanged on master, 717f9e0645)

## Platforms

Windows

## Graphics API

Direct3D 12

## What happens

On a 16:9 render target, `AmbientOcclusion` darkens corners that are vertical on screen (between two walls) more than corners that are horizontal on screen (between a wall and the floor or ceiling): 77 % against 48 % next to the edge, and over an area 1.6 times wider.

It depends only on the direction on screen: if the camera is rolled by 90°, the same corner in the same light gets the other result.

**Expected:** the same corner gets the same occlusion, whatever the camera's roll and the shape of the render target.

**Cause:** `AmbientOcclusionRawAOShader.sampleAO` applies the sample offset in texture coordinates:

https://github.com/stride3d/stride/blob/717f9e0645afe9620037b74ee8d6d072ea63596b/sources/engine/Stride.Rendering/Rendering/Images/AmbientOcclusion/AmbientOcclusionRawAOShader.sdsl#L56

```hlsl
float2 samplePos = streams.TexCoord + offset * ssRadius;
```

`ssRadius` is the same for both axes, but one unit of `TexCoord` is the full width in x and the full height in y. The sampling disc is therefore an ellipse in pixels, wider than high by the aspect ratio (1.78 for 16:9).

**Suggested fix:** divide the x offset by the aspect ratio, which the shader already gets in `ScreenInfo.z`:

```hlsl
float2 samplePos = streams.TexCoord + offset * float2(1.0f / ScreenInfo.z, 1.0f) * ssRadius;
```

I tested this line with a shader derived from `AmbientOcclusionRawAOShader`, and the difference is gone (numbers below). It keeps the vertical size of the disc, so existing scenes will look a little different: narrower dark areas along vertical edges, darker ones along horizontal edges. I only tested a perspective camera. The orthographic path uses the same line.

## Steps to reproduce

1. Make a closed room with plain, evenly coloured walls, floor and ceiling.
2. In the graphics compositor, enable Ambient Occlusion in the post effects of the forward renderer. Keep the default values.
3. Use a 16:9 window and look straight at the corner between two walls from about 2 m.
4. Roll the camera by 90° around its viewing direction. The dark area along the corner becomes narrower and weaker, although nothing in the scene changed.

Without rolling, compare a corner between two walls with one between a wall and the floor, both from the same distance and angle.

## Log and callstack

(leave empty)

## Screenshots and other details

The same corner between two walls, camera upright on the left and rolled by 90° on the right (rotated back for comparison). Top: Stride 4.4.4. Bottom: with the suggested fix.

(drag `ssao-aspect-ratio.png` here)

Measured in a closed grey room lit only by the skybox: 1920 × 1080, default AO values, camera 2 m from the edge and at 45° to both surfaces. "Darkening" is how much the final image's pixel brightness drops 5 pixels from the edge when AO is switched on. "Reach" is the distance at which that drops below 1 %.

| Edge | Camera | Darkening, 4.4.4 | Reach, 4.4.4 | Darkening, fixed | Reach, fixed |
|---|---|---|---|---|---|
| wall–wall | upright | 77 % | 213 px | 82 % | 132 px |
| wall–wall | rolled 90° | 46 % | 128 px | 82 % | 132 px |
| wall–floor | upright | 48 % | 134 px | 84 % | 137 px |
| wall–floor | rolled 90° | 80 % | 224 px | 84 % | 136 px |

GPU: NVIDIA GeForce RTX 2060 SUPER, driver 32.0.16.1742, Windows 10.
