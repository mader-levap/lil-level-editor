using System.Text.Json.Serialization;

namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Where the main camera was and where it looked when the editor quit. Restored at startup.
/// </summary>
/// <remarks>
/// Not a user option (not edited in the Options panel); saved with the other editor state. Values are not validated
/// on reading: the restore step ignores a pose it cannot use (see <c>CameraPoseSettings.TryRestore</c>).
/// </remarks>
public sealed record DatCameraPose
{
  /// <summary>Default: never saved, the camera starts where the scene places it.</summary>
  public static DatCameraPose Default { get; } = new();

  /// <summary>Camera position in world space (Stride coordinates); null when never saved.</summary>
  public DatVector3? Position { get; init; }

  /// <summary>Camera rotation in world space; null when never saved.</summary>
  public DatQuaternion? Rotation { get; init; }

  /// <summary>Whether a whole pose (position and rotation) was saved.</summary>
  [JsonIgnore]
  public bool HasPose => Position != null && Rotation != null;
}
