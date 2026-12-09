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
  /// The name is empty, there is no waypoint, times are not strictly rising or start below 0, the interpolation is
  /// unknown, or only some waypoints have a look-at point (all or none must have one).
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

    int lookAtCount = copy.Count(waypoint => waypoint.LookAtPoint.HasValue);
    if (lookAtCount != 0 && lookAtCount != copy.Length)
      throw new ArgumentException(
        $"Track '{name}': {lookAtCount} of {copy.Length} waypoints have a look-at point; either all waypoints aim at a point (FromLookAt) or none does.",
        nameof(waypoints));

    Name = name;
    Target = target;
    UsesLookAt = lookAtCount == copy.Length;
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
  /// Gets whether every waypoint has a look-at point: the sampler then interpolates the point and re-aims every frame,
  /// so the object keeps facing it between waypoints.
  /// </summary>
  public bool UsesLookAt { get; }

  /// <summary>Gets the time of the last waypoint: the track holds its last pose from then on.</summary>
  public float EndSeconds => Waypoints[^1].TimeSeconds;
}
