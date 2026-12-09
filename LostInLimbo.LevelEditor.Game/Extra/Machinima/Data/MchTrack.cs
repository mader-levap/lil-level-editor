using System;
using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Data;

/// <summary>
/// Motion of one object: the target it animates and its waypoints in time order.
/// </summary>
/// <remarks>Equality of the waypoint list is by reference (record default), which is enough for immutable data.</remarks>
public sealed record MchTrack
{
  /// <summary>
  /// Initializes a new instance of the <see cref="MchTrack"/> class.
  /// </summary>
  /// <param name="name">Track name, for logs.</param>
  /// <param name="target">Object the track animates.</param>
  /// <param name="waypoints">At least one waypoint; times strictly rising, the first one at or after 0. Copied.</param>
  /// <param name="interpolation">How the track interpolates between waypoints.</param>
  /// <exception cref="ArgumentNullException">An argument or a waypoint is null.</exception>
  /// <exception cref="ArgumentException">
  /// The name is empty, there is no waypoint, times are not strictly rising or start below 0, or the interpolation is
  /// unknown.
  /// </exception>
  public MchTrack(string name, MchTarget target, IReadOnlyList<MchWaypoint> waypoints, EnMchInterpolation interpolation = EnMchInterpolation.Smooth)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(name);
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(waypoints);
    if (!Enum.IsDefined(interpolation)) throw new ArgumentException($"Unknown interpolation {interpolation}.", nameof(interpolation));

    MchWaypoint[] copy = waypoints.ToArray();
    if (copy.Length == 0) throw new ArgumentException($"Track '{name}' needs at least one waypoint.", nameof(waypoints));
    for (int i = 0; i < copy.Length; i++)
    {
      if (copy[i] is null) throw new ArgumentNullException(nameof(waypoints), $"Track '{name}' has a null waypoint at index {i}.");
    }
    if (copy[0].TimeSeconds < 0f)
      throw new ArgumentException($"Track '{name}': the first waypoint is at {copy[0].TimeSeconds} s; times must not be negative.", nameof(waypoints));
    for (int i = 1; i < copy.Length; i++)
    {
      if (copy[i].TimeSeconds <= copy[i - 1].TimeSeconds)
        throw new ArgumentException(
          $"Track '{name}': waypoint {i} at {copy[i].TimeSeconds} s does not come after waypoint {i - 1} at {copy[i - 1].TimeSeconds} s.",
          nameof(waypoints));
    }

    // Look-at and plain waypoints may be mixed; the sampler blends between aiming and key rotations.
    MchWaypoint[] lookAtWaypoints = copy.Where(waypoint => waypoint.LookAtPoint.HasValue).ToArray();

    Name = name;
    Target = target;
    LookAtWaypoints = lookAtWaypoints;
    Waypoints = copy;
    Interpolation = interpolation;
  }

  /// <summary>Gets the track name, for logs.</summary>
  public string Name { get; }

  /// <summary>Gets the object the track animates.</summary>
  public MchTarget Target { get; }

  /// <summary>Gets the waypoints in time order (at least one).</summary>
  public IReadOnlyList<MchWaypoint> Waypoints { get; }

  /// <summary>Gets how the track interpolates between waypoints.</summary>
  public EnMchInterpolation Interpolation { get; }

  /// <summary>
  /// Gets the waypoints that have a look-at point, in time order; empty when none has one. The sampler interpolates
  /// the look-at point over these only (held before the first and after the last of them).
  /// </summary>
  public IReadOnlyList<MchWaypoint> LookAtWaypoints { get; }

  /// <summary>
  /// Gets whether at least one waypoint has a look-at point. Near look-at waypoints the object aims at the
  /// interpolated point every frame; towards plain waypoints the aim fades smoothly into the key rotations.
  /// </summary>
  public bool UsesLookAt => LookAtWaypoints.Count > 0;

  /// <summary>Gets the time of the last waypoint: the track holds its last pose from then on.</summary>
  public float EndSeconds => Waypoints[^1].TimeSeconds;
}
