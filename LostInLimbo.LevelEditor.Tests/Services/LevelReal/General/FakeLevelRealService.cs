using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelGen.Data.Result;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;

/// <summary>
/// <see cref="ILevelRealService"/> that draws nothing: it holds the view options, reports sync and bounds as set, and records
/// framing.
/// </summary>
internal sealed class FakeLevelRealService : ILevelRealService
{
  /// <inheritdoc />
  public bool IsInSync { get; set; } = true;

  /// <summary>Framing requests, in order.</summary>
  public List<EnCameraFraming> Framings { get; } = [];

  /// <inheritdoc />
  public bool DebugOverlayVisible { get; set; }

  /// <inheritdoc />
  public DebugOverlayParts DebugOverlayParts { get; set; } = DebugOverlayParts.Default;

  /// <inheritdoc />
  public LevelHeights? Heights { get; set; }

  /// <inheritdoc />
  public int? HeightLimit { get; set; }

  /// <inheritdoc />
  public LevelWear Wear { get; set; } = LevelWear.None;

  /// <inheritdoc />
  public IReadOnlyList<Leaf> Leaves { get; set; } = [];

  /// <summary>Leaf that is seen at a point; none by default.</summary>
  public Func<Vector2, Leaf?> FindLeaf { get; set; } = _ => null;

  /// <inheritdoc />
  public Leaf? LeafAt(Vector2 point) => FindLeaf(point);

  /// <inheritdoc />
  public int? ShownHeightLimit => Heights?.Fit(HeightLimit);

  /// <inheritdoc />
  public IReadOnlyList<string> RealizerNames => ["First", "Second one"];

  /// <inheritdoc />
  public string SelectedRealizer { get; set; } = "First";

  /// <inheritdoc />
  public string CatalogId => "debug";

  /// <inheritdoc />
  public IReadOnlyDictionary<string, string> RealizerChoices => new Dictionary<string, string>();

  /// <inheritdoc />
  public void RestoreRealizerChoices(IReadOnlyDictionary<string, string>? choices)
  {
  }

  /// <inheritdoc />
  public IReadOnlyList<string> Problems { get; set; } = [];

  /// <inheritdoc />
  public IReadOnlyList<OverlayLabel> OverlayLabels => [];

  /// <inheritdoc />
  public int OverlayLabelsVersion => 0;

  /// <inheritdoc />
  public void Clear()
  {
  }

  /// <inheritdoc />
  public void Rebuild(LilWorld world)
  {
  }

  /// <inheritdoc />
  public void Sync()
  {
  }

  /// <inheritdoc />
  public void RequestFraming(EnCameraFraming mode) => Framings.Add(mode);

  /// <inheritdoc />
  public BoundingBox? ShownBounds { get; set; }

  /// <summary>Whether there is a camera to frame with.</summary>
  public bool HasCamera { get; set; } = true;

  /// <summary>What was framed at once, in order.</summary>
  public List<(BoundingBox Bounds, float? Yaw, float? Pitch)> Frames { get; } = [];

  /// <inheritdoc />
  public bool FrameCamera(BoundingBox bounds, float? yaw = null, float? pitch = null)
  {
    if (HasCamera) Frames.Add((bounds, yaw, pitch));
    return HasCamera;
  }
}
