using System.Text.Json.Serialization;

namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Where the framed editor window was: the top-left corner of its client area (inside the frame) in desktop coordinates.
/// Restored at startup, so the window reopens on the same monitor (and borderless mode goes to that monitor).
/// </summary>
/// <remarks>Not a user option (not edited in the Options panel); saved with the other editor state.</remarks>
public sealed record DatWindowPlacement
{
  /// <summary>Default: never saved, the window opens where Stride places it.</summary>
  public static DatWindowPlacement Default { get; } = new();

  /// <summary>Left edge of the client area, in desktop pixels; null when never saved.</summary>
  public int? X { get; init; }

  /// <summary>Top edge of the client area, in desktop pixels; null when never saved.</summary>
  public int? Y { get; init; }

  /// <summary>Whether a position was saved.</summary>
  [JsonIgnore]
  public bool HasPosition => X.HasValue && Y.HasValue;
}
