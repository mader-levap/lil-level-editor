using System;
using System.Linq;
using Stride.Core.Collections;
using Stride.Core.Mathematics;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Lights;
using Stride.Rendering.Shadows;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.Lighting.Sun;

/// <summary>
/// Lights the level with the sun. The same as Stride's renderer, but shadows begin where they should (<see cref="ShadowShaders"/>).
/// </summary>
public sealed class SunLightRenderer : LightDirectionalGroupRenderer
{
  /// <summary>
  /// Puts this renderer in the place of Stride's.
  /// </summary>
  /// <param name="compositor">The compositor.</param>
  /// <returns>Whether there was one to replace; otherwise nothing is changed.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="compositor"/> is null.</exception>
  public static bool AddTo(GraphicsCompositor compositor)
  {
    ArgumentNullException.ThrowIfNull(compositor);
    ForwardLightingRenderFeature? lighting = compositor.RenderFeatures.OfType<MeshRenderFeature>().SelectMany(meshes => meshes.RenderFeatures)
      .OfType<ForwardLightingRenderFeature>().FirstOrDefault();
    int sun = lighting?.LightRenderers.ToList().FindIndex(renderer => renderer.GetType() == typeof(LightDirectionalGroupRenderer)) ?? -1;
    if (lighting == null || sun < 0) return false;

    // At the same place: the order of the renderers matters.
    lighting.LightRenderers.RemoveAt(sun);
    lighting.LightRenderers.Insert(sun, new SunLightRenderer());
    return true;
  }

  /// <inheritdoc />
  public override LightShaderGroupDynamic CreateLightShaderGroup(RenderDrawContext context, ILightShadowMapShaderGroupData? shadowShaderGroupData) =>
    base.CreateLightShaderGroup(context, shadowShaderGroupData == null ? null : new SunShadows(shadowShaderGroupData));

  /// <summary>
  /// What the shader needs to know about the sun's shadow: all as Stride does it, but for the shader itself.
  /// </summary>
  /// <param name="stride">Stride's own.</param>
  private sealed class SunShadows(ILightShadowMapShaderGroupData stride) : ILightShadowMapShaderGroupData
  {
    /// <inheritdoc />
    public void ApplyShader(ShaderMixinSource mixin)
    {
      stride.ApplyShader(mixin);
      ShadowShaders.UseIn(mixin);
    }

    /// <inheritdoc />
    public void UpdateLayout(string compositionName) => stride.UpdateLayout(compositionName);

    /// <inheritdoc />
    public void UpdateLightCount(int lightLastCount, int lightCurrentCount) => stride.UpdateLightCount(lightLastCount, lightCurrentCount);

    /// <inheritdoc />
    public void ApplyViewParameters(RenderDrawContext context, ParameterCollection parameters, FastListStruct<LightDynamicEntry> currentLights) =>
      stride.ApplyViewParameters(context, parameters, currentLights);

    /// <inheritdoc />
    public void ApplyDrawParameters(
      RenderDrawContext context, ParameterCollection parameters, FastListStruct<LightDynamicEntry> currentLights, ref BoundingBoxExt boundingBox) =>
      stride.ApplyDrawParameters(context, parameters, currentLights, ref boundingBox);
  }
}
