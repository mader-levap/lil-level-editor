using System;
using System.Collections.Generic;
using Stride.Core.Collections;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Lights;
using Stride.Rendering.Shadows;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// Lamps of one kind that all cast shadows, or all cast none, as one part of every material's shader. The part has a fixed number of places for
/// lamps, however many are in view.
/// </summary>
/// <remarks>
/// Stride's own groups have exactly as many places as there are such lights in view, so each new number needs new shaders. Apart
/// from that, from <see cref="LampShadowShader"/> and from the light profiles (<see cref="LampProfiles"/>), this does the same as they do. See section 12 of <c>Docs/Stride/STRIDE-RENDERING.md</c>.
/// </remarks>
/// <param name="context">Render context.</param>
/// <param name="shadows">What the shader needs to know about the shadows; null for lamps that cast none.</param>
/// <param name="profiles">Light profiles of the lamps.</param>
/// <param name="places">Number of lamps that can light one object; at least 1.</param>
/// <param name="shader">Name of our shader for this kind of light, which takes the number of places.</param>
public abstract class LampLights(RenderContext context, ILightShadowMapShaderGroupData? shadows, LampProfiles profiles, int places, string shader)
  : LightShaderGroupDynamic(context, shadows)
{
  /// <summary>Stride works on many objects at once, but there is only one list of lights for all of them.</summary>
  private readonly object _lock = new();

  /// <summary>What the shader needs to know about the profile of each lamp of this frame that has one.</summary>
  private readonly Dictionary<RenderLight, Vector4> _profileOfLamp = new(ReferenceEqualityComparer.Instance);

  /// <summary>The same for the lamps of one object, in their order.</summary>
  private readonly Vector4[] _profileData = new Vector4[places];

  /// <summary>Where the shader wants the texture with the profiles.</summary>
  private ObjectParameterKey<Texture>? _profileRowsKey;

  /// <summary>Tells the shader how many places are used.</summary>
  private ValueParameterKey<int>? _countKey;

  /// <summary>Where the shader wants <see cref="_profileData"/>, before the name of the group is added.</summary>
  protected abstract ValueParameterKey<Vector4> ProfileKey { get; }

  /// <summary>Where the shader wants <see cref="_profileData"/>.</summary>
  private ValueParameterKey<Vector4>? _profileKey;

  /// <inheritdoc />
  public override void Reset()
  {
    base.Reset();
    _profileOfLamp.Clear();
  }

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
    foreach (LightDynamicEntry lamp in lamps)
    {
      AddLight(lamp.Light, lamp.ShadowMapTexture);
      int row = profiles.RowOf(lamp.Light.Type, out LampProfile? profile);
      if (profile != null) _profileOfLamp[lamp.Light] = DescribeProfile(lamp.Light, profile, row);
    }
  }

  /// <inheritdoc />
  public override void UpdateLayout(string compositionName)
  {
    base.UpdateLayout(compositionName);
    _countKey = DirectLightGroupPerDrawKeys.LightCount.ComposeWith(compositionName);
    _profileKey = ProfileKey.ComposeWith(compositionName);
    _profileRowsKey = LampProfileReaderKeys.ProfileRows.ComposeWith(compositionName);
  }

  /// <inheritdoc />
  public override void ApplyViewParameters(RenderDrawContext context, int viewIndex, ParameterCollection parameters)
  {
    base.ApplyViewParameters(context, viewIndex, parameters);
    if (profiles.Texture != null) parameters.Set(_profileRowsKey, profiles.Texture); // always there: made before anything is drawn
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
      if (currentLights.Count == 0) return;

      SetLamps(parameters, currentLights);
      for (int i = 0; i < currentLights.Count; i++) _profileData[i] = _profileOfLamp.GetValueOrDefault(currentLights[i].Light);
      parameters.Set(_profileKey, currentLights.Count, ref _profileData[0]);
    }
  }

  /// <summary>
  /// Tells whether a lamp shines as its profile says.
  /// </summary>
  /// <param name="light">A lamp of this frame.</param>
  /// <returns>False also while profiles are switched off.</returns>
  protected bool HasProfile(RenderLight light) => _profileOfLamp.ContainsKey(light);

  /// <summary>
  /// Describes the profile of a lamp in the way the shader wants it.
  /// </summary>
  /// <param name="light">The lamp.</param>
  /// <param name="profile">Its profile.</param>
  /// <param name="row">Row of the profile in the texture.</param>
  /// <returns>Data for the shader. All zeros stand for no profile.</returns>
  protected abstract Vector4 DescribeProfile(RenderLight light, LampProfile profile, int row);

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
    ShadowGroup?.ApplyShader(mixin);
    ShaderSource = mixin;
  }
}

/// <summary>
/// Lamps that shine in all directions.
/// </summary>
/// <param name="context">Render context.</param>
/// <param name="shadows">What the shader needs to know about the shadows; null for lamps that cast none.</param>
/// <param name="profiles">Light profiles of the lamps.</param>
/// <param name="places">Number of lamps that can light one object; at least 1.</param>
public sealed class PointLampLights(RenderContext context, ILightShadowMapShaderGroupData? shadows, LampProfiles profiles, int places)
  : LampLights(context, shadows, profiles, places, "LampPointGroup")
{
  /// <summary>Lamps of the object, as the shader wants them.</summary>
  private readonly PointLightData[] _data = new PointLightData[places];

  /// <summary>Where the shader wants them.</summary>
  private ValueParameterKey<PointLightData>? _lampsKey;

  /// <inheritdoc />
  protected override ValueParameterKey<Vector4> ProfileKey => LampPointGroupKeys.LampProfile;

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
    if (ShadowGroup != null) LampShadowShader.UseIn((ShaderMixinSource)ShaderSource);
  }

  /// <inheritdoc />
  protected override Vector4 DescribeProfile(RenderLight light, LampProfile profile, int row) => new(light.Direction, row);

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
/// <param name="shadows">What the shader needs to know about the shadows; null for lamps that cast none.</param>
/// <param name="profiles">Light profiles of the lamps.</param>
/// <param name="places">Number of lamps that can light one object; at least 1.</param>
public sealed class SpotLampLights(RenderContext context, ILightShadowMapShaderGroupData? shadows, LampProfiles profiles, int places)
  : LampLights(context, shadows, profiles, places, "LampSpotGroup")
{
  /// <summary>Lamps of the object, as the shader wants them.</summary>
  private readonly SpotLightData[] _data = new SpotLightData[places];

  /// <summary>Where the shader wants them.</summary>
  private ValueParameterKey<SpotLightData>? _lampsKey;

  /// <inheritdoc />
  protected override ValueParameterKey<Vector4> ProfileKey => LampSpotGroupKeys.LampProfile;

  /// <inheritdoc />
  public override void UpdateLayout(string compositionName)
  {
    base.UpdateLayout(compositionName);
    _lampsKey = LightSpotGroupKeys.Lights.ComposeWith(compositionName);
  }

  /// <inheritdoc />
  protected override Vector4 DescribeProfile(RenderLight light, LampProfile profile, int row) => new(row, 1.0f / profile.EndAngle, 0.0f, 0.0f);

  /// <inheritdoc />
  protected override void SetLamps(ParameterCollection parameters, FastListStruct<LightDynamicEntry> lamps)
  {
    for (int i = 0; i < lamps.Count; i++) _data[i] = LampData.OfSpot(lamps[i].Light, (LightSpot)lamps[i].Light.Type, !HasProfile(lamps[i].Light));
    parameters.Set(_lampsKey, lamps.Count, ref _data[0]);
  }
}
