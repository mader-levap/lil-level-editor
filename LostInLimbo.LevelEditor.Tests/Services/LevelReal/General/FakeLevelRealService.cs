using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;

/// <summary>
/// <see cref="ILevelRealService"/> that draws nothing: it holds the view options, reports sync as set and records framing
/// requests.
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
  public DebugOverlayParts DebugOverlayParts { get; set; } = DebugOverlayParts.All;

  /// <inheritdoc />
  public IReadOnlyList<string> RealizerNames => ["First", "Second one"];

  /// <inheritdoc />
  public string SelectedRealizer { get; set; } = "First";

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
}
