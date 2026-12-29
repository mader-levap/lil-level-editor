using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Lights;
using Stride.Rendering.Shadows;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Lamps;

/// <summary>
/// Headless tests for <see cref="LampShadowMaps"/>, with a stand-in for Stride's renderer that only notes what it gets.
/// </summary>
public sealed class LampShadowMapsTests
{
  /// <summary>Stand-in for Stride's renderer.</summary>
  private readonly FakeRenderer _stride = new();

  /// <summary>Lights of the view. The camera is at the origin and looks along -Z.</summary>
  private readonly ForwardLightingRenderFeature.RenderViewLightData _data = new();

  /// <summary>
  /// Stride gets the sun first, although it comes last in the scene, and the nearest lamps at full size. The others are smaller.
  /// Afterwards every lamp has its own size again.
  /// </summary>
  [Fact]
  public void Collect_ManyLamps_NearestKeepFullSize()
  {
    // Arrange: As many lamps as may be drawn, the farthest first, and the sun. In daylight there is room for 8 at full size.
    RenderLight[] lamps = [.. Enumerable.Range(1, LampShadowMaps.MaxMaps / 6).Select(distance => Lamp(-distance))];
    var sun = new RenderLight { Type = new LightDirectional { Shadow = { Enabled = true, Size = LightShadowMapSize.Large } }, Direction = -Vector3.UnitY };
    _data.VisibleLightsWithShadows.AddRange(lamps.Reverse().Append(sun));

    // Act
    Collect(isOn: true);

    // Assert: While Stride collected.
    Assert.Same(sun, _stride.Seen[0].Light);
    Assert.Equal(lamps.Length + 1, _stride.Seen.Count);
    Dictionary<RenderLight, LightShadowMapSize> sizes = _stride.Seen.ToDictionary(seen => seen.Light, seen => seen.Size);
    LightShadowMapSize[] byDistance = [.. lamps.Select(lamp => sizes[lamp])];
    Assert.Equal(LightShadowMapSize.Medium, byDistance[0]);
    Assert.Equal(LightShadowMapSize.Small, byDistance[^1]);
    Assert.Equal(byDistance.OrderDescending(), byDistance);
    Assert.Equal(LightShadowMapSize.Large, sizes[sun]);

    // Assert: Afterwards.
    Assert.All(lamps, lamp => Assert.Equal(LightShadowMapSize.Medium, ((LightPoint)lamp.Type).Shadow.Size));
  }

  /// <summary>
  /// Lamps past the limit are not given to Stride at all.
  /// </summary>
  [Fact]
  public void Collect_PastTheLimit_FarthestAreLeftOut()
  {
    // Arrange: Twice as many as may be drawn.
    int allowed = LampShadowMaps.MaxMaps / 6;
    RenderLight[] lamps = [.. Enumerable.Range(1, allowed * 2).Select(distance => Lamp(-distance))];
    _data.VisibleLightsWithShadows.AddRange(lamps.Reverse());

    // Act
    Collect(isOn: true);

    // Assert
    Assert.Equal(lamps[..allowed].ToHashSet(), _stride.Seen.Select(seen => seen.Light).ToHashSet());
  }

  /// <summary>
  /// Switched off, Stride gets everything as it is in the scene.
  /// </summary>
  [Fact]
  public void Collect_Off_ChangesNothing()
  {
    // Arrange
    RenderLight[] lamps = [.. Enumerable.Range(1, 30).Select(distance => Lamp(-distance))];
    _data.VisibleLightsWithShadows.AddRange(lamps.Reverse());

    // Act
    Collect(isOn: false);

    // Assert
    Assert.Equal(lamps.Reverse().Select(lamp => (lamp, LightShadowMapSize.Medium)), _stride.Seen);
  }

  /// <summary>
  /// Runs a frame.
  /// </summary>
  /// <param name="isOn">Whether near lamps come first.</param>
  private void Collect(bool isOn)
  {
    var view = new RenderView { View = Matrix.Identity, Projection = Matrix.PerspectiveFovRH(1.0f, 16.0f / 9, 0.1f, 100), ViewSize = new Vector2(1920, 1080) };
    Matrix.Multiply(ref view.View, ref view.Projection, out view.ViewProjection);
    _stride.RenderViewsWithShadows.Add(view);
    new LampShadowMaps(_stride) { IsOn = isOn }.Collect(null!, new() { [view] = _data }); // The stand-in needs no context.
  }

  /// <summary>
  /// Makes a ceiling lamp in front of the camera.
  /// </summary>
  /// <param name="z">Where, meters.</param>
  /// <returns>The lamp.</returns>
  private static RenderLight Lamp(float z) =>
    new() { Type = new LightPoint { Radius = 20, Shadow = LampShadows.OfPoint() }, Position = new Vector3(0, 0, z), Direction = -Vector3.UnitZ };

  /// <summary>
  /// Notes lights and sizes at the moment in which Stride would read them.
  /// </summary>
  private sealed class FakeRenderer : IShadowMapRenderer
  {
    /// <summary>What it got, in order.</summary>
    public List<(RenderLight Light, LightShadowMapSize Size)> Seen { get; } = [];

    /// <inheritdoc />
    public RenderSystem RenderSystem { get; set; } = null!; // Never used.

    /// <inheritdoc />
    public HashSet<RenderView> RenderViewsWithShadows { get; } = [];

    /// <inheritdoc />
    public List<ILightShadowMapRenderer> Renderers { get; } = [];

    /// <inheritdoc />
    public void Collect(RenderContext context, Dictionary<RenderView, ForwardLightingRenderFeature.RenderViewLightData> renderViewLightDatas) =>
      Seen.AddRange(renderViewLightDatas.Values.SelectMany(data => data.VisibleLightsWithShadows).Select(light => (light, ((IDirectLight)light.Type).Shadow.Size)));

    /// <inheritdoc />
    public LightShadowMapTexture FindShadowMap(RenderView renderView, RenderLight light) => throw new NotSupportedException();

    /// <inheritdoc />
    public void Draw(RenderDrawContext drawContext) => throw new NotSupportedException();

    /// <inheritdoc />
    public void PrepareAtlasAsRenderTargets(CommandList commandList) => throw new NotSupportedException();

    /// <inheritdoc />
    public void PrepareAtlasAsShaderResourceViews(CommandList commandList) => throw new NotSupportedException();

    /// <inheritdoc />
    public void Flush(RenderDrawContext context) => throw new NotSupportedException();
  }
}
