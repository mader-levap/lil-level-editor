using System;
using System.Collections.Generic;
using Stride.Core.Collections;
using Stride.Core.Mathematics;
using Stride.Rendering;
using Stride.Rendering.Lights;
using Stride.Rendering.Shadows;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// The lamps of one kind that cast shadows, as one part of every material's shader. The part has a fixed number of places for
/// lamps, however many are in view.
/// </summary>
/// <remarks>
/// Stride's own groups have exactly as many places as there are such lights in view, so each new number needs new shaders. Apart
/// from that, and from <see cref="LampShadowShader"/>, this does the same as they do. See section 12 of <c>Docs/Stride/STRIDE-RENDERING.md</c>.
/// </remarks>
/// <param name="context">Render context.</param>
/// <param name="shadows">What the shader needs to know about the shadows.</param>
/// <param name="places">Number of lamps that can light one object; at least 1.</param>
/// <param name="shader">Name of Stride's shader for this kind of light, which takes the number of places.</param>
public abstract class LampLights(RenderContext context, ILightShadowMapShaderGroupData shadows, int places, string shader)
  : LightShaderGroupDynamic(context, shadows)
{
  /// <summary>Stride works on many objects at once, but there is only one list of lights for all of them.</summary>
  private readonly object _lock = new();

  /// <summary>Tells the shader how many places are used.</summary>
  private ValueParameterKey<int>? _countKey;

  /// <inheritdoc />
  public override void SetViews(List<RenderView> views)
  {
    base.SetViews(views);

    // Without lamps in view the group must have its places too, or "none" would need shaders of its own.
    for (int i = 0; i < views.Count; i++) base.AddView(i, views[i], 0);
  }

  /// <summary>
  /// Adds the lamps in a view.
  /// </summary>
  /// <param name="viewIndex">Index of the view.</param>
  /// <param name="view">The view.</param>
  /// <param name="lamps">The lamps. When too many reach an object, the first ones in this list light it.</param>
  public void Add(int viewIndex, RenderView view, IReadOnlyList<LightDynamicEntry> lamps)
  {
    AddView(viewIndex, view, lamps.Count);
    foreach (LightDynamicEntry lamp in lamps) AddLight(lamp.Light, lamp.ShadowMapTexture);
  }

  /// <inheritdoc />
  public override void UpdateLayout(string compositionName)
  {
    base.UpdateLayout(compositionName);
    _countKey = DirectLightGroupPerDrawKeys.LightCount.ComposeWith(compositionName);
  }

  /// <inheritdoc />
  public override void ApplyDrawParameters(RenderDrawContext context, int viewIndex, ParameterCollection parameters, ref BoundingBoxExt boundingBox)
  {
    lock (_lock)
    {
      // The shadows have as many places as the lamps, so both get the same list.
      var box = (BoundingBox)boundingBox;
      LightRange range = lightRanges[viewIndex];
      currentLights.Clear();
      for (int i = range.Start; i < range.End && currentLights.Count < places; i++)
      {
        if (lights[i].Light.BoundingBox.Intersects(ref box)) currentLights.Add(lights[i]);
      }

      base.ApplyDrawParameters(context, viewIndex, parameters, ref boundingBox);
      parameters.Set(_countKey, currentLights.Count);
      if (currentLights.Count > 0) SetLamps(parameters, currentLights);
    }
  }


  /// <summary>
  /// Hands the lamps that light an object to the shader.
  /// </summary>
  /// <param name="parameters">Parameters of the object.</param>
  /// <param name="lamps">The lamps: at least one, at most as many as there are places.</param>
  protected abstract void SetLamps(ParameterCollection parameters, FastListStruct<LightDynamicEntry> lamps);

  /// <inheritdoc />
  protected override int ComputeLightCount(int lightCount) => places;

  /// <inheritdoc />
  protected override void UpdateLightCount()
  {
    base.UpdateLightCount();
    var mixin = new ShaderMixinSource();
    mixin.Mixins.Add(new ShaderClassSource(shader, places));
    ShadowGroup.ApplyShader(mixin);
    ShaderSource = mixin;
  }
}

/// <summary>
/// Lamps that shine in all directions.
/// </summary>
/// <param name="context">Render context.</param>
/// <param name="shadows">What the shader needs to know about the shadows.</param>
/// <param name="places">Number of lamps that can light one object; at least 1.</param>
public sealed class PointLampLights(RenderContext context, ILightShadowMapShaderGroupData shadows, int places)
  : LampLights(context, shadows, places, "LightPointGroup")
{
  /// <summary>Lamps of the object, as the shader wants them.</summary>
  private readonly PointLightData[] _data = new PointLightData[places];

  /// <summary>Where the shader wants them.</summary>
  private ValueParameterKey<PointLightData>? _lampsKey;

  /// <inheritdoc />
  public override void UpdateLayout(string compositionName)
  {
    base.UpdateLayout(compositionName);
    _lampsKey = LightPointGroupKeys.Lights.ComposeWith(compositionName);
  }

  /// <inheritdoc />
  protected override void UpdateLightCount()
  {
    base.UpdateLightCount();
    LampShadowShader.UseIn((ShaderMixinSource)ShaderSource);
  }

  /// <inheritdoc />
  protected override void SetLamps(ParameterCollection parameters, FastListStruct<LightDynamicEntry> lamps)
  {
    for (int i = 0; i < lamps.Count; i++) _data[i] = LampData.OfPoint(lamps[i].Light, (LightPoint)lamps[i].Light.Type);
    parameters.Set(_lampsKey, lamps.Count, ref _data[0]);
  }
}

/// <summary>
/// Lamps that shine in a cone.
/// </summary>
/// <param name="context">Render context.</param>
/// <param name="shadows">What the shader needs to know about the shadows.</param>
/// <param name="places">Number of lamps that can light one object; at least 1.</param>
public sealed class SpotLampLights(RenderContext context, ILightShadowMapShaderGroupData shadows, int places)
  : LampLights(context, shadows, places, "LightSpotGroup")
{
  /// <summary>Lamps of the object, as the shader wants them.</summary>
  private readonly SpotLightData[] _data = new SpotLightData[places];

  /// <summary>Where the shader wants them.</summary>
  private ValueParameterKey<SpotLightData>? _lampsKey;

  /// <inheritdoc />
  public override void UpdateLayout(string compositionName)
  {
    base.UpdateLayout(compositionName);
    _lampsKey = LightSpotGroupKeys.Lights.ComposeWith(compositionName);
  }

  /// <inheritdoc />
  protected override void SetLamps(ParameterCollection parameters, FastListStruct<LightDynamicEntry> lamps)
  {
    for (int i = 0; i < lamps.Count; i++) _data[i] = LampData.OfSpot(lamps[i].Light, (LightSpot)lamps[i].Light.Type);
    parameters.Set(_lampsKey, lamps.Count, ref _data[0]);
  }
}
