using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Playback;

/// <summary>
/// Puts animated entities at their world poses, also below parents that are moved, turned or scaled. Needs no graphics
/// device.
/// </summary>
/// <remarks>
/// <para>Only position and rotation are written; an entity keeps its own scale and still takes over that of its parents.</para>
/// <para>
/// Limits: below a parent that is turned and unevenly scaled the entity is at the right place, but its shape is skewed,
/// which no local rotation can undo. An entity attached to a model's bone (<see cref="ModelNodeLinkComponent"/>) is not
/// supported: the bone is ignored.
/// </para>
/// </remarks>
public static class MchPoseWriter
{
  /// <summary>
  /// Moves an entity so that it has the given pose in the world, with its parents where they are now.
  /// </summary>
  /// <param name="transform">Transform of the entity.</param>
  /// <param name="pose">World pose.</param>
  /// <exception cref="ArgumentNullException"><paramref name="transform"/> is null.</exception>
  public static void Write(TransformComponent transform, MchPose pose)
  {
    ArgumentNullException.ThrowIfNull(transform);
    // SetWorld reads the parents' matrices, which are otherwise those of the last frame. This updates all of them and the
    // scene's.
    transform.UpdateWorldMatrix();
    transform.SetWorld(pose.Position, pose.Rotation);
  }

  /// <summary>
  /// Finds the order in which the poses of several tracks must be written: a parent before its children, because a
  /// child's place is computed from where its parents are.
  /// </summary>
  /// <param name="targets">Transform each track animates, in track order; null for a track without a target.</param>
  /// <returns>Indices of the tracks that have a target. Tracks at the same depth of the hierarchy keep their order.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="targets"/> is null.</exception>
  public static IReadOnlyList<int> ParentsFirst(IReadOnlyList<TransformComponent?> targets)
  {
    ArgumentNullException.ThrowIfNull(targets);
    // OrderBy is stable: of two tracks on one entity the later one still wins.
    return Enumerable.Range(0, targets.Count).Where(index => targets[index] != null).OrderBy(index => Depth(targets[index])).ToArray();
  }

  /// <summary>
  /// Counts the parents above a transform.
  /// </summary>
  /// <param name="transform">Transform; null counts as one without parents.</param>
  /// <returns>Number of parents.</returns>
  private static int Depth(TransformComponent? transform)
  {
    int depth = 0;
    for (TransformComponent? parent = transform?.Parent; parent != null; parent = parent.Parent) depth++;
    return depth;
  }
}
