using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Objects;

/// <summary>
/// Finds what can be opened, such as the leaf of a door, that lies under a point of the picture, as the leaf stands now. Needs no graphics device.
/// </summary>
public static class LeafPicker
{
  /// <summary>How far away a leaf can be picked, meters.</summary>
  public const float Reach = 100.0f;

  /// <summary>How far in front of a leaf a wall may lie and not hide it, meters: an open leaf almost touches the wall beside it.</summary>
  private const float Tolerance = 0.05f;

  /// <summary>
  /// Finds the end of the line of sight through a point of the picture.
  /// </summary>
  /// <param name="point">Point, from (0, 0) at the upper left to (1, 1) at the lower right.</param>
  /// <param name="lens">What the camera takes in.</param>
  /// <param name="position">Where the camera is.</param>
  /// <param name="rotation">Its rotation.</param>
  /// <returns>Point at <see cref="Reach"/> along the line, Stride coordinates.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="lens"/> is null.</exception>
  public static Vector3 EndOfSight(Vector2 point, ViewLens lens, Vector3 position, Quaternion rotation)
  {
    ArgumentNullException.ThrowIfNull(lens);
    float up = MathF.Tan(lens.VerticalFieldOfView / 2.0f);
    var direction = new Vector3((2.0f * point.X - 1.0f) * up * lens.AspectRatio, (1.0f - 2.0f * point.Y) * up, -1.0f);
    return position + Vector3.Transform(Vector3.Normalize(direction), rotation) * Reach;
  }

  /// <summary>
  /// Finds the first leaf on a line.
  /// </summary>
  /// <param name="start">Start of the line, Stride coordinates.</param>
  /// <param name="end">Its end.</param>
  /// <param name="leaves">Leaves to choose from. Their entities have to be in the coordinates of the level as they are.</param>
  /// <param name="walls">Gets what hides leaves. Only asked for if a leaf is on the line.</param>
  /// <returns>The leaf; null when there is none, or a wall is in front of it.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static Leaf? FindFirst(Vector3 start, Vector3 end, IEnumerable<LeafComponent> leaves, Func<IEnumerable<LevelBox>> walls)
  {
    ArgumentNullException.ThrowIfNull(leaves);
    ArgumentNullException.ThrowIfNull(walls);
    Leaf? first = null;
    float closest = float.PositiveInfinity;
    foreach (LeafComponent leaf in leaves)
    {
      if (EntryOf(leaf.Entity, start, end) is not { } entry || entry >= closest) continue;
      closest = entry;
      first = leaf.Leaf;
    }
    if (first == null) return null;

    float length = Vector3.Distance(start, end);
    foreach (LevelBox wall in walls())
      if (new SightBox(wall).EntryOf(start, end) is { } entry && (closest - entry) * length > Tolerance) return null;
    return first;
  }

  /// <summary>Where a line first enters the box of a model at or below an entity, as a share of the line; null when it misses all.</summary>
  private static float? EntryOf(Entity entity, Vector3 start, Vector3 end)
  {
    float? first = null;
    foreach (ModelComponent model in LevelEntities.Find<ModelComponent>(entity))
    {
      if (model.Model == null) continue;
      model.Entity.Transform.UpdateWorldMatrix();
      Matrix toModel = Matrix.Invert(model.Entity.Transform.WorldMatrix);
      BoundingBox bounds = model.Model.BoundingBox;
      // The share of the line is the same in the axes of the model, whatever its scale.
      var box = new SightBox(new LevelBox(bounds.Center, Quaternion.Identity, bounds.Maximum - bounds.Minimum));
      float? entry = box.EntryOf(Vector3.TransformCoordinate(start, toModel), Vector3.TransformCoordinate(end, toModel));
      if (entry < (first ?? float.PositiveInfinity)) first = entry;
    }
    return first;
  }
}
