namespace LostInLimbo.LevelEditor.Services.LevelReal.General;

/// <summary>
/// Which parts of the debug overlay are shown while the overlay itself is visible (see
/// <see cref="ILevelRealService.DebugOverlayVisible"/>). Engine-free.
/// </summary>
public sealed record DebugOverlayParts
{
  /// <summary>Every part shown (the default).</summary>
  public static DebugOverlayParts All { get; } = new();

  /// <summary>Whether the boundary wires of chunks are shown.</summary>
  public bool ChunkBorders { get; init; } = true;

  /// <summary>Whether area wireframes and their labels (area tags) are shown.</summary>
  public bool Areas { get; init; } = true;

  /// <summary>Whether reservation boxes (translucent boxes with edge lines) are shown.</summary>
  public bool Reservations { get; init; } = true;

  /// <summary>Whether points of interest are marked: so far the player spawn point.</summary>
  public bool Pois { get; init; } = true;
}
