using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Places the magenta error box of a piece the editor cannot draw: an unknown key, or a known key whose
/// data is broken. Engine-free.
/// </summary>
public static class UnknownPieceLayout
{
  /// <summary>
  /// Lays out a unit box centred on the piece's position, with the piece's rotation and scale.
  /// </summary>
  /// <param name="position">Piece position, library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="scale">Piece scale, library frame; non-positive components count as 1.</param>
  /// <returns>Stride box.</returns>
  public static LevelBox Layout(NumVector3 position, NumQuaternion rotation, NumVector3 scale)
  {
    var safeScale = new NumVector3(Positive(scale.X), Positive(scale.Y), Positive(scale.Z));
    return new LevelBox(
      LevelCoordinates.ToStridePosition(position),
      LevelCoordinates.ToStrideRotation(rotation),
      LevelCoordinates.ToStrideScale(safeScale));
  }

  /// <summary>A scale component, or 1 when it is not positive and finite.</summary>
  private static float Positive(float value) => float.IsFinite(value) && value > 0.0f ? value : 1.0f;
}
