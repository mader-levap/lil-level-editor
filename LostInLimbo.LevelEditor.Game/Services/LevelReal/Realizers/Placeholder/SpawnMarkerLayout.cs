using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// The parts of the spawn marker, each a placement of a shared unit mesh. Stride coordinates.
/// </summary>
/// <param name="Capsule">Unit capsule (radius 0.5, length 1: spans 1 × 2 × 1 along Stride Y) filling the type box.</param>
/// <param name="ArrowShaft">Unit cylinder (radius 0.5, height 1, along Stride Y) for the arrow's shaft.</param>
/// <param name="ArrowHead">Unit cone (radius 0.5, height 1, tip at +Y) for the arrow's head.</param>
public sealed record SpawnMarkerParts(LevelBox Capsule, LevelBox ArrowShaft, LevelBox ArrowHead);

/// <summary>
/// Lays out the spawn marker: a capsule filling the type box plus an arrow along the entity's facing
/// (local +Y). Engine-free.
/// </summary>
public static class SpawnMarkerLayout
{
  /// <summary>Key of the only asset drawn as a spawn marker, the start spawn of the debug catalog.</summary>
  public const string Key = "debug.ent.spawn.start";

  /// <summary>Height of the unit capsule mesh along its axis (two radii plus the length).</summary>
  public const float UnitCapsuleHeight = 2.0f;

  /// <summary>Height of the arrow above the box bottom, as a fraction of the box height.</summary>
  public const float ArrowHeightFraction = 0.75f;

  /// <summary>How far the arrow's tip reaches past the box's +Y face, meters.</summary>
  public const float ArrowReach = 0.3f;

  /// <summary>Length of the arrow head, meters.</summary>
  public const float ArrowHeadLength = 0.15f;

  /// <summary>Diameter of the arrow head's base, meters.</summary>
  public const float ArrowHeadDiameter = 0.12f;

  /// <summary>Diameter of the arrow shaft, meters.</summary>
  public const float ArrowShaftDiameter = 0.05f;

  /// <summary>
  /// Lays out the spawn marker.
  /// </summary>
  /// <param name="position">Piece position (the entity's pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="data">Entity data read from the map.</param>
  /// <returns>Capsule and arrow placements, Stride coordinates.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  public static SpawnMarkerParts Layout(NumVector3 position, NumQuaternion rotation, EntityPieceData data)
  {
    ArgumentNullException.ThrowIfNull(data);
    NumVector3 min = data.BoxMin, max = data.BoxMax;
    NumVector3 center = (min + max) / 2.0f;
    NumVector3 size = max - min;
    Quaternion strideRotation = LevelCoordinates.ToStrideRotation(rotation);

    // Capsule: its axis is Stride Y = library Z (up); scale the unit capsule to the box.
    var capsule = new LevelBox(
      EntityLayout.LocalPoint(position, rotation, center),
      strideRotation,
      LevelCoordinates.ToStrideScale(new NumVector3(size.X, size.Y, size.Z / UnitCapsuleHeight)));

    // Arrow along local +Y, from the box's center line to past the +Y face, at a fixed fraction of the height.
    float z = min.Z + size.Z * ArrowHeightFraction;
    float tipY = max.Y + ArrowReach;
    float headBaseY = tipY - ArrowHeadLength;
    Vector3 facing = EntityLayout.LocalDirection(rotation, NumVector3.UnitY);
    Quaternion alongFacing = Orientation.FromTo(Vector3.UnitY, facing);

    float shaftLength = headBaseY - center.Y;
    var shaft = new LevelBox(
      EntityLayout.LocalPoint(position, rotation, new NumVector3(center.X, (center.Y + headBaseY) / 2.0f, z)),
      alongFacing,
      new Vector3(ArrowShaftDiameter, shaftLength, ArrowShaftDiameter));
    var head = new LevelBox(
      EntityLayout.LocalPoint(position, rotation, new NumVector3(center.X, headBaseY + ArrowHeadLength / 2.0f, z)),
      alongFacing,
      new Vector3(ArrowHeadDiameter, ArrowHeadLength, ArrowHeadDiameter));

    return new SpawnMarkerParts(capsule, shaft, head);
  }
}
