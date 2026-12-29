using System;
using System.Linq;
using System.Runtime.InteropServices;
using LostInLimbo.LevelGen.Data.Result.Map;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Lights;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.Lighting.Sky;

/// <summary>
/// Dims the light of the sky, and what is reflected of it, to what comes in through windows and doors (<see cref="Light"/>). Stride
/// lets it shine through walls and roofs.
/// </summary>
/// <remarks>
/// It draws no light of its own. Its part of the shaders (<c>IndoorSkyLight</c>) comes right before Stride's for the sky and is always
/// there, so neither a level nor <see cref="IsOn"/> needs new shaders. See section 3 of <c>Docs/Stride/STRIDE-RENDERING.md</c>.
/// Game thread only.
/// </remarks>
public sealed class SkyLightRenderer : LightGroupRendererBase
{
  /// <summary>The part of the shaders.</summary>
  private readonly Group _group = new();

  /// <summary>Backing field of <see cref="Light"/>.</summary>
  private LilSkyLight? _light;

  /// <summary>Whether the texture still has to follow <see cref="_light"/>.</summary>
  private bool _isTextureOld;

  /// <summary>
  /// Creates a renderer.
  /// </summary>
  private SkyLightRenderer() => IsEnvironmentLight = true;

  /// <summary>None: lights are left to Stride's renderers.</summary>
  public override Type[] LightTypes => [];

  /// <summary>Whether the sky's light is dimmed. Otherwise it reaches everything, as Stride has it.</summary>
  public bool IsOn { get; set; } = true;

  /// <summary>How much of the sky's light reaches each place of the level; null for free sky everywhere.</summary>
  public LilSkyLight? Light
  {
    get => _light;
    set
    {
      if (ReferenceEquals(value, _light)) return;
      _light = value;
      _isTextureOld = true;
    }
  }

  /// <summary>
  /// Adds a renderer to a compositor, right in front of Stride's for the light of the sky.
  /// </summary>
  /// <param name="compositor">The compositor.</param>
  /// <returns>The renderer; null when the compositor draws no light of a sky, and nothing is changed then.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="compositor"/> is null.</exception>
  public static SkyLightRenderer? AddTo(GraphicsCompositor compositor)
  {
    ArgumentNullException.ThrowIfNull(compositor);
    ForwardLightingRenderFeature? lighting = compositor.RenderFeatures.OfType<MeshRenderFeature>().SelectMany(meshes => meshes.RenderFeatures)
      .OfType<ForwardLightingRenderFeature>().FirstOrDefault();
    int sky = lighting?.LightRenderers.ToList().FindIndex(renderer => renderer is LightSkyboxRenderer) ?? -1;
    if (lighting == null || sky < 0) return null;

    var added = new SkyLightRenderer();
    lighting.LightRenderers.Insert(sky, added);
    return added;
  }

  /// <inheritdoc />
  public override void Unload()
  {
    _group.Dispose();
    _isTextureOld = true;
    base.Unload();
  }

  /// <inheritdoc />
  public override void ProcessLights(ProcessLightsParameters parameters)
  {
    // Has no lights.
  }

  /// <inheritdoc />
  public override void PrepareResources(RenderDrawContext drawContext)
  {
    _group.Strength = IsOn && _light != null ? 1f : 0f;
    if (!_isTextureOld && _group.HasTexture) return;
    _group.SetLight(drawContext.GraphicsDevice, _light);
    _isTextureOld = false;
  }

  /// <inheritdoc />
  public override void UpdateShaderPermutationEntry(ForwardLightingRenderFeature.LightShaderPermutationEntry shaderEntry)
  {
    // Also without a level: leaving it out would need other shaders.
    shaderEntry.EnvironmentLights.Add(_group);
  }

  /// <summary>
  /// The part of every material's shader, with the texture it reads.
  /// </summary>
  private sealed class Group() : LightShaderGroup(new ShaderClassSource("IndoorSkyLight")), IDisposable
  {
    /// <summary>What stands for free sky: one cell that is never dimmed.</summary>
    private static readonly byte[] FreeSky = Enumerable.Repeat(byte.MaxValue, 8).ToArray();

    /// <summary>The corner values; null before the first frame.</summary>
    private Texture? _texture;

    /// <summary>First cell of the texture.</summary>
    private Vector3 _firstCell;

    /// <summary>Number of cells in the texture.</summary>
    private Vector3 _cellCount;

    /// <summary>Where the shader wants the first cell.</summary>
    private ValueParameterKey<Vector3>? _firstCellKey;

    /// <summary>Where the shader wants the number of cells.</summary>
    private ValueParameterKey<Vector3>? _cellCountKey;

    /// <summary>Where the shader wants the strength.</summary>
    private ValueParameterKey<float>? _strengthKey;

    /// <summary>Where the shader wants the texture.</summary>
    private ObjectParameterKey<Texture>? _textureKey;

    /// <summary>How much the values count, 0 to 1.</summary>
    public float Strength { get; set; }

    /// <summary>Whether there is a texture. The shader needs one also when it doesn't count.</summary>
    public bool HasTexture => _texture != null;

    /// <summary>
    /// Replaces the texture.
    /// </summary>
    /// <param name="device">Graphics device.</param>
    /// <param name="light">The values; null for free sky.</param>
    public void SetLight(GraphicsDevice device, LilSkyLight? light)
    {
      _texture?.Dispose();
      LilSkyLight? covered = light is { Box.IsValid: true } ? light : null;
      byte[] values = covered == null ? FreeSky : ToArray(covered.Corners);
      Vector3 size = covered == null ? Vector3.One : new Vector3(covered.Box.Size.X, covered.Box.Size.Y, covered.Box.Size.Z);
      _firstCell = covered == null ? Vector3.Zero : new Vector3(covered.Box.Min.X, covered.Box.Min.Y, covered.Box.Min.Z);
      _cellCount = size;
      const int perCell = LilSkyLight.CornersPerAxis;
      _texture = Texture.New3D(device, (int)size.X * perCell, (int)size.Y * perCell, (int)size.Z * perCell, PixelFormat.R8_UNorm, values);
    }

    /// <inheritdoc />
    public void Dispose()
    {
      _texture?.Dispose();
      _texture = null;
    }

    /// <inheritdoc />
    public override void UpdateLayout(string compositionName)
    {
      base.UpdateLayout(compositionName);
      _firstCellKey = IndoorSkyLightKeys.FirstCell.ComposeWith(compositionName);
      _cellCountKey = IndoorSkyLightKeys.CellCount.ComposeWith(compositionName);
      _strengthKey = IndoorSkyLightKeys.Strength.ComposeWith(compositionName);
      _textureKey = IndoorSkyLightKeys.CornerLight.ComposeWith(compositionName);
    }

    /// <inheritdoc />
    public override void ApplyViewParameters(RenderDrawContext context, int viewIndex, ParameterCollection parameters)
    {
      base.ApplyViewParameters(context, viewIndex, parameters);
      parameters.Set(_firstCellKey, _firstCell);
      parameters.Set(_cellCountKey, _cellCount);
      parameters.Set(_strengthKey, Strength);
      if (_texture != null) parameters.Set(_textureKey, _texture); // always there: made before anything is drawn
    }

    /// <summary>
    /// Gets the values as an array, without copying them if possible.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>An array that must not be changed.</returns>
    private static byte[] ToArray(ReadOnlyMemory<byte> values) =>
      MemoryMarshal.TryGetArray(values, out ArraySegment<byte> segment) && segment.Array is { } array && array.Length == values.Length
        ? array : values.ToArray();
  }
}
