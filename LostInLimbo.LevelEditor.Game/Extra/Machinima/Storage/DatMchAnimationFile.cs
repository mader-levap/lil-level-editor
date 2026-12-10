using LostInLimbo.LevelEditor.Extra.Machinima.Data;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Storage;

/// <summary>
/// Root of a machinima animation file (JSON), as read and written by <see cref="MchAnimationSerializer"/>.
/// </summary>
/// <remarks>
/// Plain data, close to what a person writes by hand: vectors are number arrays, and optional members may be left out.
/// <see cref="MchAnimationSerializer"/> converts it to and from the validated runtime model (<see cref="MchAnimation"/>).
/// </remarks>
public sealed record DatMchAnimationFile
{
  /// <summary>File format version written by this editor.</summary>
  public const int CurrentVersion = 1;

  /// <summary>Format version of the file; files of another version are rejected.</summary>
  public int FormatVersion { get; init; } = CurrentVersion;

  /// <summary>Animation name shown in the editor; when missing, the file name is used.</summary>
  public string? Name { get; init; }

  /// <summary>
  /// Optional description for people; may span lines (<c>\n</c> in JSON). Missing, empty or blank means none.
  /// Written right after the name, when set.
  /// </summary>
  public string? Description { get; init; }

  /// <summary>Hold of the first poses before the motion starts, in seconds.</summary>
  public float PreRollSeconds { get; init; } = MchAnimation.DefaultPreRollSeconds;

  /// <summary>Hold of the last poses after the motion ends, in seconds (unused when looping).</summary>
  public float PostRollSeconds { get; init; } = MchAnimation.DefaultPostRollSeconds;

  /// <summary>Whether the motion repeats until playback is stopped.</summary>
  public bool Loop { get; init; }

  /// <summary>Tracks; at least one.</summary>
  public DatMchTrack[]? Tracks { get; init; }
}

/// <summary>
/// One track of a machinima file: the object it animates and its waypoints.
/// </summary>
public sealed record DatMchTrack
{
  /// <summary>Track name, for logs; when missing, "Track N" is used.</summary>
  public string? Name { get; init; }

  /// <summary>Object the track animates; when missing, the main camera.</summary>
  public DatMchTarget? Target { get; init; }

  /// <summary>How the track interpolates between waypoints.</summary>
  public EnMchInterpolation Interpolation { get; init; } = EnMchInterpolation.Smooth;

  /// <summary>Waypoints in time order; at least one.</summary>
  public DatMchWaypoint[]? Waypoints { get; init; }
}

/// <summary>
/// Object a track animates, as written in a machinima file.
/// </summary>
public sealed record DatMchTarget
{
  /// <summary>How the object is found.</summary>
  public EnMchTargetKind Kind { get; init; } = EnMchTargetKind.MainCamera;

  /// <summary>Entity name; required for <see cref="EnMchTargetKind.EntityByName"/>, ignored otherwise.</summary>
  public string? EntityName { get; init; }
}

/// <summary>
/// One waypoint of a machinima file. Rotation is given as <see cref="LookAt"/>, as <see cref="YawPitchRoll"/>, or as a
/// raw <see cref="Rotation"/> quaternion (see <see cref="MchAnimationSerializer"/> for the rules).
/// </summary>
public sealed record DatMchWaypoint
{
  /// <summary>Optional name, only a label for people; missing or empty means no name. Written first, when set.</summary>
  public string? Name { get; init; }

  /// <summary>Time in seconds from the start of the track (after pre-roll).</summary>
  public float Time { get; init; }

  /// <summary>World position [x, y, z] (Stride frame: Y up).</summary>
  public float[]? Position { get; init; }

  /// <summary>World point [x, y, z] the object aims at, or null.</summary>
  public float[]? LookAt { get; init; }

  /// <summary>Rotation as [yaw, pitch, roll] in degrees (as <see cref="MchWaypoint.FromYawPitchRoll"/>), or null.</summary>
  public float[]? YawPitchRoll { get; init; }

  /// <summary>Rotation as a quaternion [x, y, z, w], or null.</summary>
  public float[]? Rotation { get; init; }

  /// <summary>Easing of the segment that leaves this waypoint; null means linear.</summary>
  public EnMchEasing? Easing { get; init; }
}
