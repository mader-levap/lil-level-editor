using System;
using System.Collections.Generic;
using System.Linq;
using Stride.Core.Mathematics;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Lights;
using Stride.Rendering.Shadows;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// What can be set for the lamps of a compositor.
/// </summary>
/// <param name="ShadowMaps">Shares out the room for their shadow maps.</param>
/// <param name="Profiles">Their light profiles.</param>
public sealed record LampLighting(LampShadowMaps ShadowMaps, LampProfiles Profiles);

/// <summary>
/// Hands the level's lamps to the shaders, in a way that needs no new shaders when their number changes and with their light profiles
/// (<see cref="LampProfiles"/>). One renderer takes lamps that cast shadows, another one lamps without a shadow that have a profile.
/// </summary>
/// <remarks>
/// It works before Stride's own renderers for the same kinds of light, which do the rest: lights with other shadow
/// settings than <see cref="LampShadows"/>, and those without a profile that cast no shadows or got no room for their shadow map
/// (<see cref="LampShadowMaps"/>).
/// See section 12 of <c>Docs/Stride/STRIDE-RENDERING.md</c>.
/// </remarks>
public sealed class LampLightRenderer : LightGroupRendererBase
{
  /// <summary>
  /// Number of point lights that can light one object. An object is as large as one surface of a chunk's storey, or a piece of
  /// furniture. Each place costs every object about 0.8 KB of data in every frame, for the six sides of its shadow map.
  /// </summary>
  public const int PointPlaces = 16;

  /// <summary>Number of spot lights that can light one object: more, as there are many in a ceiling, and they need less data.</summary>
  public const int SpotPlaces = 32;

  /// <summary>Kind of light it handles.</summary>
  private readonly Type _lightType;

  /// <summary>Light profiles of the lamps.</summary>
  private readonly LampProfiles _profiles;

  /// <summary>Stride's renderer of the shadow maps; null when it handles lamps without a shadow that have a profile.</summary>
  private readonly ILightShadowMapRenderer? _shadows;

  /// <summary>Kind of shadow it handles, if any.</summary>
  private readonly LightShadowType _shadowType;

  /// <summary>Makes the group.</summary>
  private readonly Func<RenderContext, ILightShadowMapShaderGroupData?, LampLights> _createGroup;

  /// <summary>Lamps of the view that is prepared; kept to avoid garbage.</summary>
  private readonly List<LightDynamicEntry> _lamps = [];

  /// <summary>The lamps in the shader; null before the renderer is initialized.</summary>
  private LampLights? _group;

  /// <summary>Whether there is any view this frame.</summary>
  private bool _hasViews;

  /// <summary>
  /// Creates a renderer.
  /// </summary>
  /// <param name="lightType">Kind of light.</param>
  /// <param name="profiles">Light profiles of the lamps.</param>
  /// <param name="shadows">Stride's renderer of its shadow maps; null for lamps without a shadow that have a profile.</param>
  /// <param name="shadow">Shadow that all lamps of this kind have; null for none.</param>
  /// <param name="createGroup">Makes the group.</param>
  private LampLightRenderer(
    Type lightType, LampProfiles profiles, ILightShadowMapRenderer? shadows, LightShadowMap? shadow,
    Func<RenderContext, ILightShadowMapShaderGroupData?, LampLights> createGroup)
  {
    _lightType = lightType;
    _profiles = profiles;
    _shadows = shadows;
    _shadowType = shadows?.GetShadowType(shadow) ?? default;
    _createGroup = createGroup;
  }

  /// <summary>Whether it handles lamps that cast shadows. Otherwise it takes those without a shadow that have a profile.</summary>
  public bool HasShadows => _shadows != null;

  /// <inheritdoc />
  public override Type[] LightTypes => [_lightType];

  /// <summary>
  /// Adds renderers for the level's lamps to a compositor, right in front of Stride's for the same kinds of light.
  /// </summary>
  /// <param name="compositor">The compositor.</param>
  /// <returns>What can be set for the lamps; null when it draws no such lights with shadows, and nothing is changed then.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="compositor"/> is null.</exception>
  public static LampLighting? AddTo(GraphicsCompositor compositor)
  {
    ArgumentNullException.ThrowIfNull(compositor);
    if (compositor.RenderFeatures.OfType<MeshRenderFeature>().SelectMany(meshes => meshes.RenderFeatures).OfType<ForwardLightingRenderFeature>()
      .FirstOrDefault() is not { ShadowMapRenderer: ShadowMapRenderer shadowMaps } lighting) return null;

    LightPointShadowMap pointShadow = LampShadows.OfPoint();
    LightStandardShadowMap spotShadow = LampShadows.OfSpot();
    if (shadowMaps.FindRenderer(new LightPoint { Shadow = pointShadow }) is not { } points
      || shadowMaps.FindRenderer(new LightSpot { Shadow = spotShadow }) is not { } spots) return null;

    // After the sun, as Stride has it: with lamps before it in the shader, walls lose its light.
    int first = lighting.LightRenderers.ToList().FindIndex(renderer => renderer.LightTypes.Any(type => type == typeof(LightPoint) || type == typeof(LightSpot)));
    if (first < 0) return null;

    // Those with shadows first: they pass on the lamps that got no room for their shadow map.
    var profiles = new LampProfiles();
    LampLightRenderer[] added =
    [
      new(typeof(LightPoint), profiles, points, pointShadow, NewPoints), new(typeof(LightSpot), profiles, spots, spotShadow, NewSpots),
      new(typeof(LightPoint), profiles, null, null, NewPoints), new(typeof(LightSpot), profiles, null, null, NewSpots),
    ];
    for (int i = 0; i < added.Length; i++) lighting.LightRenderers.Insert(first + i, added[i]);
    var room = new LampShadowMaps(shadowMaps);
    lighting.ShadowMapRenderer = room;
    return new LampLighting(room, profiles);

    LampLights NewPoints(RenderContext context, ILightShadowMapShaderGroupData? data) => new PointLampLights(context, data, profiles, PointPlaces);
    LampLights NewSpots(RenderContext context, ILightShadowMapShaderGroupData? data) => new SpotLampLights(context, data, profiles, SpotPlaces);
  }

  /// <inheritdoc />
  public override void Initialize(RenderContext context)
  {
    base.Initialize(context);
    _group = _createGroup(context, _shadows?.CreateShaderGroupData(_shadowType));
  }

  /// <inheritdoc />
  public override void Unload()
  {
    _profiles.Dispose(); // the others do so too, or make it again
    base.Unload();
  }

  /// <inheritdoc />
  public override void PrepareResources(RenderDrawContext drawContext) => _profiles.UpdateTexture(drawContext.GraphicsDevice);

  /// <inheritdoc />
  public override void Reset()
  {
    base.Reset();
    _group?.Reset();
  }

  /// <inheritdoc />
  public override void SetViews(List<RenderView> views)
  {
    base.SetViews(views);
    _group?.SetViews(views);
    _hasViews = views.Count > 0;
  }

  /// <inheritdoc />
  public override void ProcessLights(ProcessLightsParameters parameters)
  {
    if (_group == null || HasShadows && parameters.ShadowMapRenderer == null) return;

    // Take the lamps for this renderer; those after it get the rest.
    List<int> waiting = parameters.LightIndices;
    int kept = 0;
    _lamps.Clear();
    for (int i = 0; i < waiting.Count; i++)
    {
      int index = waiting[i];
      RenderLight light = parameters.LightCollection[index];
      if (!HasShadows)
      {
        // Without a map in this view. One that is still listed has a kind of shadow that Stride's renderers handle.
        if (_profiles.RowOf(light.Type, out _) != LampProfileRows.Even && !HasShadowMap(parameters, light))
        {
          _lamps.Add(new LightDynamicEntry(light, null));
          continue;
        }
      }
      else if (parameters.ShadowMapTexturesPerLight.TryGetValue(light, out LightShadowMapTexture? shadow))
      {
        if (IsMine(shadow))
        {
          _lamps.Add(new LightDynamicEntry(light, shadow));
          continue;
        }

        // No room for its shadow map. As a light without shadow it goes to our second renderer if it has a profile, otherwise to
        // the clustered one, which any number of lights suits.
        if (shadow.Atlas == null) parameters.ShadowMapTexturesPerLight.Remove(light);
      }

      waiting[kept++] = index;
    }

    waiting.RemoveRange(kept, waiting.Count - kept);
    if (_lamps.Count == 0) return;

    // If an object is lit by more lamps than there are places, those farthest from the camera are left out.
    Matrix.Invert(ref parameters.View.View, out Matrix camera);
    Vector3 eye = camera.TranslationVector;
    _lamps.Sort((a, b) => Vector3.DistanceSquared(a.Light.Position, eye).CompareTo(Vector3.DistanceSquared(b.Light.Position, eye)));
    _group.Add(parameters.ViewIndex, parameters.View, _lamps);
  }

  /// <inheritdoc />
  public override void UpdateShaderPermutationEntry(ForwardLightingRenderFeature.LightShaderPermutationEntry shaderEntry)
  {
    // Also without any lamp in view: leaving the group out would need other shaders.
    if (_group != null && _hasViews) shaderEntry.DirectLightGroups.Add(_group);
  }

  /// <summary>
  /// Tells whether a light has a shadow map in a view.
  /// </summary>
  /// <param name="parameters">Lights of the view.</param>
  /// <param name="light">The light.</param>
  /// <returns>True when it has one, of whatever kind.</returns>
  private static bool HasShadowMap(ProcessLightsParameters parameters, RenderLight light) =>
    parameters.ShadowMapRenderer != null && parameters.ShadowMapTexturesPerLight.ContainsKey(light);

  /// <summary>
  /// Tells whether a light has the kind of shadow that this renderer handles.
  /// </summary>
  /// <param name="shadow">Shadow map of the light.</param>
  /// <returns>False also when there was no room for its shadow map.</returns>
  private bool IsMine(LightShadowMapTexture shadow) => shadow.Atlas != null && shadow.Renderer == _shadows && shadow.ShadowType == _shadowType;
}
