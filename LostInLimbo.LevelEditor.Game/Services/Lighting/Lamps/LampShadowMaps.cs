using System;
using System.Collections.Generic;
using System.Linq;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Lights;
using Stride.Rendering.Shadows;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// Gives the lamps nearest to the camera room for their shadow maps first. Those farther away get smaller ones, and the farthest none
/// when there are too many. Everything else is done by Stride's own renderer of shadow maps.
/// </summary>
/// <remarks>
/// Stride hands out the room in the order of the lights in the scene. Lights without room shine without shadows, so through walls. See
/// section 3 of <c>Docs/Stride/STRIDE-RENDERING.md</c>. A light seen by several cameras would get the sizes for the last one; the
/// editor has only one. Game thread only.
/// </remarks>
/// <param name="stride">Stride's renderer.</param>
public sealed class LampShadowMaps(IShadowMapRenderer stride) : IShadowMapRenderer
{
  /// <summary>
  /// Largest number of shadow maps drawn for lamps in a frame, enough for about 10 ceiling lamps. Each costs about 0.1 ms, however
  /// small it is.
  /// </summary>
  public const int MaxMaps = 64;

  /// <summary>Width and height of the texture that holds all shadow maps, pixels. Fixed in Stride's <see cref="ShadowMapRenderer"/>.</summary>
  private const int TextureSize = 4096;

  /// <summary>Size of a shadow map in Stride at a size factor of 1, pixels.</summary>
  private const int ReferenceSize = 1024;

  /// <summary>Number of shadow maps of a lamp that shines in all directions.</summary>
  private const int SidesOfCube = 6;

  /// <summary>Stride's renderer.</summary>
  private readonly IShadowMapRenderer _stride = stride ?? throw new ArgumentNullException(nameof(stride));

  /// <summary>Lights whose size was changed for this frame, with the size they had.</summary>
  private readonly List<(LightShadowMap Shadow, LightShadowMapSize Size)> _changed = [];

  /// <summary>Whether the nearest lamps come first. When false, everything is as Stride does it. Changes the next frame.</summary>
  public bool IsOn { get; set; } = true;

  /// <inheritdoc />
  public RenderSystem RenderSystem { get => _stride.RenderSystem; set => _stride.RenderSystem = value; }

  /// <inheritdoc />
  public HashSet<RenderView> RenderViewsWithShadows => _stride.RenderViewsWithShadows;

  /// <inheritdoc />
  public List<ILightShadowMapRenderer> Renderers => _stride.Renderers;

  /// <inheritdoc />
  public LightShadowMapTexture FindShadowMap(RenderView renderView, RenderLight light) => _stride.FindShadowMap(renderView, light);

  /// <inheritdoc />
  public void Collect(RenderContext context, Dictionary<RenderView, ForwardLightingRenderFeature.RenderViewLightData> renderViewLightDatas)
  {
    if (!IsOn)
    {
      _stride.Collect(context, renderViewLightDatas);
      return;
    }

    try
    {
      foreach ((RenderView view, ForwardLightingRenderFeature.RenderViewLightData data) in renderViewLightDatas)
      {
        if (RenderViewsWithShadows.Contains(view)) Share(view, data.VisibleLightsWithShadows);
      }

      _stride.Collect(context, renderViewLightDatas);
    }
    finally
    {
      // Stride reads the sizes only while it collects. So nothing is left behind when this is switched off.
      // The other way round, as a light seen by two cameras is changed twice.
      for (int i = _changed.Count - 1; i >= 0; i--) _changed[i].Shadow.Size = _changed[i].Size;
      _changed.Clear();
    }
  }

  /// <inheritdoc />
  public void Draw(RenderDrawContext drawContext) => _stride.Draw(drawContext);

  /// <inheritdoc />
  public void PrepareAtlasAsRenderTargets(CommandList commandList) => _stride.PrepareAtlasAsRenderTargets(commandList);

  /// <inheritdoc />
  public void PrepareAtlasAsShaderResourceViews(CommandList commandList) => _stride.PrepareAtlasAsShaderResourceViews(commandList);

  /// <inheritdoc />
  public void Flush(RenderDrawContext context) => _stride.Flush(context);

  /// <summary>
  /// Shares out the room among the lights in a view: removes lamps that get none, and changes the size of others.
  /// </summary>
  /// <param name="view">The view.</param>
  /// <param name="lights">Lights in it that cast shadows; afterwards those that get room, the largest shadow maps first.</param>
  private void Share(RenderView view, List<RenderLight> lights)
  {
    Matrix.Invert(ref view.View, out Matrix camera);
    Vector3 eye = camera.TranslationVector;

    // The sun and the like light everything, so they come before any lamp.
    ILookup<bool, RenderLight> byKind = lights.ToLookup(light => light.Type is LightPoint or LightSpot);
    List<(RenderLight Light, int Size)> placed = [.. byKind[false].Select(light => (light, SizeOf(view, light)))];
    long room = (long)TextureSize * TextureSize - placed.Sum(other => RequestOf(other.Light, other.Size).Room);

    // Lamps at the same distance always come in the same order, or their shadows would flicker.
    RenderLight[] lamps =
    [
      .. byKind[true].OrderBy(lamp => Vector3.DistanceSquared(lamp.Position, eye))
        .ThenBy(lamp => lamp.Position.X).ThenBy(lamp => lamp.Position.Y).ThenBy(lamp => lamp.Position.Z),
    ];
    ShadowRequest[] requests = [.. lamps.Select(lamp => RequestOf(lamp, SizeOf(view, lamp)))];
    int[] halvings = ShadowRoom.Share(requests, room, MaxMaps);
    for (int i = 0; i < lamps.Length; i++)
    {
      if (halvings[i] == ShadowRoom.None) continue;
      if (halvings[i] > 0) Shrink(((IDirectLight)lamps[i].Type).Shadow, halvings[i]);
      placed.Add((lamps[i], requests[i].Size >> halvings[i]));
    }

    // Squares of these sizes leave no gaps when the largest are placed first.
    lights.Clear();
    lights.AddRange(placed.OrderByDescending(light => light.Size).Select(light => light.Light));
  }

  /// <summary>
  /// Halves the shadow maps of a light until <see cref="Collect"/> is over.
  /// </summary>
  /// <param name="shadow">Shadow settings of the light.</param>
  /// <param name="halvings">How often. Each size of Stride is twice the one before.</param>
  private void Shrink(LightShadowMap shadow, int halvings)
  {
    _changed.Add((shadow, shadow.Size));
    shadow.Size = (LightShadowMapSize)Math.Max((int)LightShadowMapSize.XSmall, (int)shadow.Size - halvings);
  }

  /// <summary>
  /// Describes the shadow maps of a light.
  /// </summary>
  /// <param name="light">The light.</param>
  /// <param name="size">Size of each, pixels.</param>
  /// <returns>Request.</returns>
  private static ShadowRequest RequestOf(RenderLight light, int size) =>
    new(size, light.Type is LightPoint ? SidesOfCube : ((IDirectLight)light.Type).Shadow.GetCascadeCount());

  /// <summary>
  /// Computes the size that Stride gives the shadow maps of a light: smaller when the light covers little of the screen.
  /// </summary>
  /// <param name="view">The view.</param>
  /// <param name="light">The light.</param>
  /// <returns>Size, pixels.</returns>
  private static int SizeOf(RenderView view, RenderLight light)
  {
    var source = (IDirectLight)light.Type;
    float factor = MathF.Pow(2.0f, (int)source.Shadow.Size - (int)LightShadowMapSize.Large);
    float coverage = source.ComputeScreenCoverage(view, light.Position, light.Direction);
    return (int)Math.Min(ReferenceSize * factor, MathUtil.NextPowerOfTwo(coverage * factor));
  }
}
