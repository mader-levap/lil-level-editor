using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Boxes in the panel frame of face and opening pieces (UNDERTAKING_03, "Reading pieces"): pivot at the
/// rect's minimum corner, local X = U, local Z = V, local Y across the plane. Engine-free.
/// </summary>
public static class PanelFrame
{
  /// <summary>
  /// Converts an axis-aligned box given in a piece's panel frame into a Stride box.
  /// </summary>
  /// <param name="position">Piece position (pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="localMin">Minimum corner of the box in the panel frame.</param>
  /// <param name="localMax">Maximum corner of the box in the panel frame.</param>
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
}
