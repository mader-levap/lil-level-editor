using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Storage;

/// <summary>
/// Converts machinima animations to and from JSON text (the files in the editor's <c>Machinima</c> folder).
/// </summary>
/// <remarks>
/// <para>
/// JSON conventions follow the editor settings file (<c>EditorSettingsSerializer</c>): camelCase names, indented
/// output, enums as member names, case-insensitive reading, unknown members ignored. Waypoints and targets are written
/// on one line each, so long generated tracks stay readable.
/// </para>
/// <para>
/// Waypoint rotation, when reading: <c>lookAt</c> makes the object aim at a point (as
/// <see cref="MchWaypoint.FromLookAt"/>); it may come with a key rotation (<c>yawPitchRoll</c> or <c>rotation</c>), used
/// when blending toward plain waypoints. Without <c>lookAt</c>, exactly one of <c>yawPitchRoll</c> (degrees, as
/// <see cref="MchWaypoint.FromYawPitchRoll"/>) and <c>rotation</c> (quaternion x, y, z, w) is required.
/// When writing: <c>lookAt</c> when the waypoint has one (with the key rotation only if it differs from the aim), else
/// <c>yawPitchRoll</c>; the quaternion is written instead only when the rounded angles would not rebuild the same
/// rotation.
/// </para>
/// <para>Only strings cross this boundary; reading and writing files stays with the callers.</para>
/// </remarks>
public static class MchAnimationSerializer
{
  /// <summary>Decimals kept for yaw, pitch and roll when writing.</summary>
  private const int AngleDecimals = 4;

  /// <summary>Largest angle, in degrees, between two rotations still treated as the same rotation.</summary>
  private const float SameRotationDegrees = 1e-3f;

  /// <summary>Number of components of a vector.</summary>
  private const int VectorLength = 3;

  /// <summary>Number of components of a quaternion.</summary>
  private const int QuaternionLength = 4;

  /// <summary>Options for one-line objects (see <see cref="CollapseFlatObjects"/>).</summary>
  private static readonly JsonSerializerOptions CompactOptions = CreateOptions(writeIndented: false);

  /// <summary>Options for the whole file (indented; flat objects are collapsed afterward).</summary>
  private static readonly JsonSerializerOptions Options = CreateOptions(writeIndented: true);

  /// <summary>
  /// Serializes an animation into JSON.
  /// </summary>
  /// <param name="animation">Animation to write.</param>
  /// <returns>JSON text.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="animation"/> is null.</exception>
  public static string Serialize(MchAnimation animation)
  {
    ArgumentNullException.ThrowIfNull(animation);

    var tracks = new DatMchTrack[animation.Tracks.Count];
    for (int i = 0; i < tracks.Length; i++) tracks[i] = ToData(animation.Tracks[i]);

    var file = new DatMchAnimationFile
    {
      Name = animation.Name,
      Description = CleanDescription(animation.Description) is { Length: > 0 } description ? description : null,
      PreRollSeconds = animation.PreRollSeconds,
      PostRollSeconds = animation.PostRollSeconds,
      Loop = animation.Loop,
      Tracks = tracks,
    };
    return CollapseFlatObjects(JsonSerializer.Serialize(file, Options));
  }

  /// <summary>
  /// Deserializes JSON into a validated animation.
  /// </summary>
  /// <param name="json">JSON text written by <see cref="Serialize"/> or by hand.</param>
  /// <param name="fallbackName">Name used when the file has none (usually the file name); null to require a name.</param>
  /// <returns>The animation.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
  /// <exception cref="ArgumentException">
  /// The JSON is empty or malformed, has another format version, or describes an invalid animation; the message names
  /// the track and waypoint at fault.
  /// </exception>
  public static MchAnimation Deserialize(string json, string? fallbackName = null)
  {
    ArgumentNullException.ThrowIfNull(json);
    if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("JSON must not be empty.", nameof(json));

    DatMchAnimationFile? file;
    try
    {
      file = JsonSerializer.Deserialize<DatMchAnimationFile>(json, Options);
    }
    catch (JsonException exception)
    {
      throw new ArgumentException($"JSON is not a valid machinima file: {exception.Message}", nameof(json), exception);
    }

    if (file == null) throw new ArgumentException("JSON deserialized to null.", nameof(json));
    if (file.FormatVersion != DatMchAnimationFile.CurrentVersion)
    {
      throw new ArgumentException(
        $"Format version {file.FormatVersion} is different than the supported version {DatMchAnimationFile.CurrentVersion}.", nameof(json));
    }

    string name = !string.IsNullOrWhiteSpace(file.Name) ? file.Name.Trim()
      : !string.IsNullOrWhiteSpace(fallbackName) ? fallbackName.Trim()
      : throw new ArgumentException("The animation has no name.", nameof(json));

    if (file.Tracks is not { Length: > 0 }) throw new ArgumentException("The animation has no tracks.", nameof(json));
    var tracks = new MchTrack[file.Tracks.Length];
    for (int i = 0; i < tracks.Length; i++) tracks[i] = ToTrack(file.Tracks[i], i);

    try
    {
      return new MchAnimation(name, tracks, file.PreRollSeconds, file.PostRollSeconds, file.Loop)
      {
        Description = CleanDescription(file.Description),
      };
    }
    catch (ArgumentException exception)
    {
      throw new ArgumentException($"Invalid animation: {exception.Message}", nameof(json), exception);
    }
  }

  #region Reading

  /// <summary>
  /// Converts one track from file data.
  /// </summary>
  /// <param name="data">Track data; may be null (a JSON null in the array).</param>
  /// <param name="index">Track index, for messages.</param>
  /// <returns>The track.</returns>
  /// <exception cref="ArgumentException">The track is invalid.</exception>
  private static MchTrack ToTrack(DatMchTrack? data, int index)
  {
    string label = $"Track {index + 1}";
    if (data == null) throw new ArgumentException($"{label} is null.");

    string name = string.IsNullOrWhiteSpace(data.Name) ? label : data.Name.Trim();
    if (!string.IsNullOrWhiteSpace(data.Name)) label = $"{label} ('{name}')";
    if (data.Waypoints is not { Length: > 0 }) throw new ArgumentException($"{label} has no waypoints.");

    var waypoints = new MchWaypoint[data.Waypoints.Length];
    for (int i = 0; i < waypoints.Length; i++)
    {
      try
      {
        waypoints[i] = ToWaypoint(data.Waypoints[i]);
      }
      catch (ArgumentException exception)
      {
        string? waypointName = CleanName(data.Waypoints[i]?.Name);
        string waypointLabel = waypointName == null ? $"waypoint {i + 1}" : $"waypoint {i + 1} ('{waypointName}')";
        throw new ArgumentException($"{label}, {waypointLabel}: {exception.Message}", exception);
      }
    }

    try
    {
      return new MchTrack(name, ToTarget(data.Target), waypoints, data.Interpolation);
    }
    catch (ArgumentException exception)
    {
      throw new ArgumentException($"{label}: {exception.Message}", exception);
    }
  }

  /// <summary>
  /// Converts a target from file data.
  /// </summary>
  /// <param name="data">Target data; null means the main camera.</param>
  /// <returns>The target.</returns>
  /// <exception cref="ArgumentException">The kind is unknown or an entity target has no name.</exception>
  private static MchTarget ToTarget(DatMchTarget? data) => data?.Kind switch
  {
    null or EnMchTargetKind.MainCamera => MchTarget.MainCamera,
    EnMchTargetKind.EntityByName => MchTarget.Entity(data.EntityName ?? string.Empty),
    _ => throw new ArgumentException($"Unknown target kind {data.Kind}."),
  };

  /// <summary>
  /// Converts one waypoint from file data, applying the rotation rules (see the class remarks).
  /// </summary>
  /// <param name="data">Waypoint data; may be null (a JSON null in the array).</param>
  /// <returns>The waypoint, named when the data has a non-empty name.</returns>
  /// <exception cref="ArgumentException">
  /// The waypoint is null, its position is missing, a vector has the wrong length, the rotation is missing or doubled, or
  /// a value is not usable (see <see cref="MchWaypoint"/>).
  /// </exception>
  private static MchWaypoint ToWaypoint(DatMchWaypoint? data)
  {
    if (data == null) throw new ArgumentException("The waypoint is null.");
    return ToUnnamedWaypoint(data) with { Name = CleanName(data.Name) };
  }

  /// <summary>
  /// Converts the pose, time and easing of a waypoint (everything but its name).
  /// </summary>
  /// <param name="data">Waypoint data.</param>
  /// <returns>The waypoint, without a name.</returns>
  /// <exception cref="ArgumentException">
  /// The position is missing, a vector has the wrong length, the rotation is missing or doubled, or a value is not usable
  /// (see <see cref="MchWaypoint"/>).
  /// </exception>
  private static MchWaypoint ToUnnamedWaypoint(DatMchWaypoint data)
  {
    Vector3 position = ToVector3(data.Position ?? throw new ArgumentException("The position is missing."), "position");
    Vector3? lookAt = data.LookAt == null ? null : ToVector3(data.LookAt, "lookAt");
    EnMchEasing easing = data.Easing ?? EnMchEasing.Linear;

    if (data.YawPitchRoll != null && data.Rotation != null)
      throw new ArgumentException("Give either yawPitchRoll or rotation, not both.");

    Quaternion? rotation = null;
    if (data.YawPitchRoll != null)
    {
      Vector3 angles = ToVector3(data.YawPitchRoll, "yawPitchRoll");
      rotation = Quaternion.RotationYawPitchRoll(
        MathUtil.DegreesToRadians(angles.X), MathUtil.DegreesToRadians(angles.Y), MathUtil.DegreesToRadians(angles.Z));
    }
    else if (data.Rotation != null)
    {
      if (data.Rotation.Length != QuaternionLength) throw new ArgumentException($"rotation needs {QuaternionLength} numbers (x, y, z, w).");
      rotation = new Quaternion(data.Rotation[0], data.Rotation[1], data.Rotation[2], data.Rotation[3]);
    }

    if (lookAt is { } point)
    {
      return rotation is { } keyRotation
        ? new MchWaypoint(data.Time, position, keyRotation, easing, point)
        : MchWaypoint.FromLookAt(data.Time, position, point, easing);
    }

    if (rotation is not { } plainRotation) throw new ArgumentException("The rotation is missing: give lookAt, yawPitchRoll or rotation.");
    return new MchWaypoint(data.Time, position, plainRotation, easing);
  }

  /// <summary>
  /// Normalizes an optional name: trimmed, and null when missing, empty or whitespace.
  /// </summary>
  /// <param name="name">Name as given.</param>
  /// <returns>The name, or null.</returns>
  private static string? CleanName(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();

  /// <summary>
  /// Normalizes a description: line breaks become <c>\n</c>, the ends are trimmed, inner line breaks are kept.
  /// </summary>
  /// <param name="description">Description as given.</param>
  /// <returns>The description, or empty when missing or blank.</returns>
  private static string CleanDescription(string? description) =>
    string.IsNullOrWhiteSpace(description) ? string.Empty : description.Replace("\r\n", "\n").Replace('\r', '\n').Trim();

  /// <summary>
  /// Converts a number array to a vector.
  /// </summary>
  /// <param name="values">Numbers.</param>
  /// <param name="member">Member name, for messages.</param>
  /// <returns>Vector.</returns>
  /// <exception cref="ArgumentException">The array does not hold exactly three numbers.</exception>
  private static Vector3 ToVector3(float[] values, string member)
  {
    if (values.Length != VectorLength) throw new ArgumentException($"{member} needs {VectorLength} numbers.");
    return new Vector3(values[0], values[1], values[2]);
  }

  #endregion

  #region Writing

  /// <summary>
  /// Converts one track to file data.
  /// </summary>
  /// <param name="track">Track.</param>
  /// <returns>Track data.</returns>
  private static DatMchTrack ToData(MchTrack track)
  {
    var waypoints = new List<DatMchWaypoint>(track.Waypoints.Count);
    foreach (MchWaypoint waypoint in track.Waypoints) waypoints.Add(ToData(waypoint));

    return new DatMchTrack
    {
      Name = track.Name,
      Target = new DatMchTarget { Kind = track.Target.Kind, EntityName = track.Target.EntityName },
      Interpolation = track.Interpolation,
      Waypoints = waypoints.ToArray(),
    };
  }

  /// <summary>
  /// Converts one waypoint to file data (see the class remarks for which rotation members are written).
  /// </summary>
  /// <param name="waypoint">Waypoint.</param>
  /// <returns>Waypoint data.</returns>
  private static DatMchWaypoint ToData(MchWaypoint waypoint)
  {
    float[]? lookAt = null;
    bool writeKeyRotation = true;
    if (waypoint.LookAtPoint is { } point)
    {
      lookAt = ToArray(point);
      // The key rotation is implied when it is the aim at the point (what FromLookAt makes).
      writeKeyRotation = !MchWaypoint.TryLookRotation(point - waypoint.Position, out Quaternion aimed)
        || !IsSameRotation(aimed, waypoint.Rotation);
    }

    float[]? yawPitchRoll = null;
    float[]? rotation = null;
    if (writeKeyRotation)
    {
      yawPitchRoll = ToRoundedYawPitchRoll(waypoint.Rotation);
      Quaternion rebuilt = Quaternion.RotationYawPitchRoll(
        MathUtil.DegreesToRadians(yawPitchRoll[0]), MathUtil.DegreesToRadians(yawPitchRoll[1]), MathUtil.DegreesToRadians(yawPitchRoll[2]));
      if (!IsSameRotation(rebuilt, waypoint.Rotation))
      {
        // Rounded angles cannot express it closely enough: write the exact quaternion instead (never both).
        Quaternion q = waypoint.Rotation;
        rotation = [NoNegativeZero(q.X), NoNegativeZero(q.Y), NoNegativeZero(q.Z), NoNegativeZero(q.W)];
        yawPitchRoll = null;
      }
    }

    return new DatMchWaypoint
    {
      Name = CleanName(waypoint.Name),
      Time = waypoint.TimeSeconds,
      Position = ToArray(waypoint.Position),
      LookAt = lookAt,
      YawPitchRoll = yawPitchRoll,
      Rotation = rotation,
      Easing = waypoint.Easing == EnMchEasing.Linear ? null : waypoint.Easing,
    };
  }

  /// <summary>
  /// Computes yaw, pitch and roll of a rotation in degrees, rounded to <see cref="AngleDecimals"/> decimals.
  /// </summary>
  /// <param name="rotation">Rotation.</param>
  /// <returns>[yaw, pitch, roll] in degrees.</returns>
  private static float[] ToRoundedYawPitchRoll(Quaternion rotation)
  {
    // Stride's YawPitchRoll gives X = yaw, Y = pitch, Z = roll in radians, matching RotationYawPitchRoll.
    Vector3 angles = Quaternion.Normalize(rotation).YawPitchRoll;
    return [RoundDegrees(angles.X), RoundDegrees(angles.Y), RoundDegrees(angles.Z)];
  }

  /// <summary>Converts radians to degrees, rounded, without negative zero.</summary>
  /// <param name="radians">Angle in radians.</param>
  /// <returns>Degrees.</returns>
  private static float RoundDegrees(float radians)
  {
    return NoNegativeZero(MathF.Round(MathUtil.RadiansToDegrees(radians), AngleDecimals));
  }

  /// <summary>Converts a vector to a number array, without negative zeros.</summary>
  /// <param name="vector">Vector.</param>
  /// <returns>[x, y, z].</returns>
  private static float[] ToArray(Vector3 vector) => [NoNegativeZero(vector.X), NoNegativeZero(vector.Y), NoNegativeZero(vector.Z)];

  /// <summary>Replaces negative zero with zero, so files never show "-0".</summary>
  /// <param name="value">Value.</param>
  /// <returns>The value, or 0 for negative zero.</returns>
  private static float NoNegativeZero(float value) => value == 0f ? 0f : value;

  /// <summary>Checks whether two rotations differ by at most <see cref="SameRotationDegrees"/> (q and −q are the same).</summary>
  /// <param name="a">First rotation.</param>
  /// <param name="b">Second rotation.</param>
  /// <returns>True when they are the same rotation.</returns>
  private static bool IsSameRotation(Quaternion a, Quaternion b)
  {
    Quaternion first = Quaternion.Normalize(a), second = Quaternion.Normalize(b);
    if (Quaternion.Dot(first, second) < 0f) second = -second;
    // From the length of the difference: the dot product of nearly equal rotations rounds away angles this small.
    float distance = (first - second).Length();
    return MathUtil.RadiansToDegrees(4f * MathF.Asin(distance / 2f)) <= SameRotationDegrees;
  }

  #endregion

  #region Options

  /// <summary>
  /// Matches a JSON object holding only plain members: strings, numbers, literals and arrays of those (no nested
  /// objects). Strings are matched as whole tokens, so braces or brackets inside them do not confuse it.
  /// </summary>
  private static readonly Regex FlatObject = new(
    @"\{(?:[^{}\[\]""]|""(?:[^""\\]|\\.)*""|\[(?:[^{}\[\]""]|""(?:[^""\\]|\\.)*"")*\])*\}",
    RegexOptions.CultureInvariant);

  /// <summary>
  /// Creates serializer options with the shared conventions.
  /// </summary>
  /// <param name="writeIndented">Whether output is indented.</param>
  /// <returns>Options.</returns>
  private static JsonSerializerOptions CreateOptions(bool writeIndented) => new()
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = writeIndented,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    // Local files read by people: keep letters such as "ó" as they are instead of \u escapes.
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
  };

  /// <summary>
  /// Puts every flat object (waypoints, targets) of indented JSON on one line, so long tracks stay readable. Each
  /// object is parsed and written again compactly, so string contents are kept exactly.
  /// </summary>
  /// <param name="indentedJson">Indented JSON.</param>
  /// <returns>The same JSON with flat objects on one line each.</returns>
  private static string CollapseFlatObjects(string indentedJson) =>
    FlatObject.Replace(indentedJson, match => JsonNode.Parse(match.Value)?.ToJsonString(CompactOptions) ?? match.Value);

  #endregion
}
