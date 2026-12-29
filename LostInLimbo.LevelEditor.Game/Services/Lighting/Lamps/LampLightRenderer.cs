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
/// Hands the level's lamps that cast shadows to the shaders, in a way that needs no new shaders when their number changes.
/// </summary>
/// <remarks>
/// It works before Stride's own renderers for the same kinds of light, which do the rest: lights without shadows, those with other
/// shadow settings than <see cref="LampShadows"/>, and those that got no room for their shadow map (<see cref="LampShadowMaps"/>).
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

  /// <summary>Stride's renderer of the shadow maps.</summary>
  private readonly ILightShadowMapRenderer _shadows;

  /// <summary>Kind of shadow it handles.</summary>
  private readonly LightShadowType _shadowType;

  /// <summary>Makes the group.</summary>
  private readonly Func<RenderContext, ILightShadowMapShaderGroupData, LampLights> _createGroup;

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
  /// <param name="shadows">Stride's renderer of its shadow maps.</param>
  /// <param name="shadow">Shadow that all lamps of this kind have.</param>
  /// <param name="createGroup">Makes the group.</param>
  private LampLightRenderer(
    Type lightType, ILightShadowMapRenderer shadows, LightShadowMap shadow, Func<RenderContext, ILightShadowMapShaderGroupData, LampLights> createGroup)
  {
    _lightType = lightType;
    _shadows = shadows;
    _shadowType = shadows.GetShadowType(shadow);
    _createGroup = createGroup;
  }

  /// <inheritdoc />
  public override Type[] LightTypes => [_lightType];

  /// <summary>
  /// Adds renderers for the level's lamps to a compositor, right in front of Stride's for the same kinds of light.
  /// </summary>
  /// <param name="compositor">The compositor.</param>
  /// <returns>What shares out the room for their shadow maps; null when it draws no such lights with shadows, and nothing is changed then.</returns>
  public static LampShadowMaps? AddTo(GraphicsCompositor compositor)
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
    lighting.LightRenderers.Insert(first, new LampLightRenderer(typeof(LightPoint), points, pointShadow, (context, data) => new PointLampLights(context, data, PointPlaces)));
    lighting.LightRenderers.Insert(first + 1, new LampLightRenderer(typeof(LightSpot), spots, spotShadow, (context, data) => new SpotLampLights(context, data, SpotPlaces)));
    var room = new LampShadowMaps(shadowMaps);
    lighting.ShadowMapRenderer = room;
    return room;
  }

  /// <inheritdoc />
  public override void Initialize(RenderContext context)
  {
    base.Initialize(context);
    _group = _createGroup(context, _shadows.CreateShaderGroupData(_shadowType));
  }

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
    if (_group == null || parameters.ShadowMapRenderer == null) return;

    // Take the lamps with a shadow; the renderers after this one get the rest.
    List<int> waiting = parameters.LightIndices;
    int kept = 0;
    _lamps.Clear();
    for (int i = 0; i < waiting.Count; i++)
    {
      int index = waiting[i];
      RenderLight light = parameters.LightCollection[index];
      if (parameters.ShadowMapTexturesPerLight.TryGetValue(light, out LightShadowMapTexture? shadow))
      {
        if (IsMine(shadow))
        {
          _lamps.Add(new LightDynamicEntry(light, shadow));
          continue;
        }

        // No room for its shadow map. As a light without shadow it goes to the clustered renderer, which any number of lights suits.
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
  /// Tells whether a light has the kind of shadow that this renderer handles.
  /// </summary>
  /// <param name="shadow">Shadow map of the light.</param>
  /// <returns>False also when there was no room for its shadow map.</returns>
  private bool IsMine(LightShadowMapTexture shadow) => shadow.Atlas != null && shadow.Renderer == _shadows && shadow.ShadowType == _shadowType;
}
