using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Boxes in a piece's local frame (library axes, rotated by the piece rotation, origin at its pivot),
/// converted to Stride. Used, among others, for the panel frame of face and opening pieces (pivot at the rect's minimum
/// corner, local X = U, local Z = V, local Y across the plane) and for entity boxes (pivot at the entity's position,
/// local +Y = facing). Engine-free.
/// </summary>
public static class LocalFrame
{
  /// <summary>
  /// Converts an axis-aligned box given in a piece's local frame into a Stride box.
  /// </summary>
  /// <param name="position">Piece position (pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="localMin">Minimum corner of the box in the local frame.</param>
  /// <param name="localMax">Maximum corner of the box in the local frame.</param>
  /// <returns>Stride box.</returns>
  public static LevelBox ToStrideBox(NumVector3 position, NumQuaternion rotation, NumVector3 localMin, NumVector3 localMax)
  {
    NumVector3 localCenter = (localMin + localMax) / 2.0f;
    NumVector3 localScale = localMax - localMin;
    NumVector3 center = position + NumVector3.Transform(localCenter, rotation);
    return new LevelBox(
      LevelCoordinates.ToStridePosition(center),
      LevelCoordinates.ToStrideRotation(rotation),
      LevelCoordinates.ToStrideScale(localScale));
  }

  /// <summary>
  /// Converts a local point of a piece to Stride coordinates.
  /// </summary>
  /// <param name="position">Pivot, library frame.</param>
  /// <param name="rotation">Rotation, library frame.</param>
  /// <param name="local">Point in the piece's local frame.</param>
  /// <returns>Stride position.</returns>
  public static Vector3 ToStridePoint(NumVector3 position, NumQuaternion rotation, NumVector3 local)
    => LevelCoordinates.ToStridePosition(position + NumVector3.Transform(local, rotation));

  /// <summary>
  /// Converts a local direction of a piece to a Stride direction.
  /// </summary>
  /// <param name="rotation">Rotation, library frame.</param>
  /// <param name="local">Direction in the piece's local frame.</param>
  /// <returns>Stride direction.</returns>
  public static Vector3 ToStrideDirection(NumQuaternion rotation, NumVector3 local)
    => LevelCoordinates.ToStridePosition(NumVector3.Transform(local, rotation));
}
