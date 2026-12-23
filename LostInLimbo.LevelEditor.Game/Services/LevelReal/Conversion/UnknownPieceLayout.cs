using LostInLimbo.LevelGen.Data.Result.Map.En;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Places the magenta error box of a piece whose key the realizer does not know. A piece with a known key but broken
/// data gets no box, it is only reported (see <see cref="Realizers.Common.EnPieceOutcome.Broken"/>). Engine-free.
/// </summary>
/// <remarks>
/// The key is no help here, so where the box goes follows the pivot convention of the piece's source:
/// <list type="bullet">
///   <item><see cref="EnPieceSource.Faces"/>, <see cref="EnPieceSource.Opening"/>: panel frame, pivot at the
///   rect's minimum corner; the box spans the rect along local X (U) and Z (V), centered across the plane (local Y).
///   A strip filler beside an opening has the source <see cref="EnPieceSource.Opening"/> too, but its pivot at the box's
///   minimum corner. With an unknown key it cannot be told from a panel, so its box is off by half its Y size.</item>
///   <item><see cref="EnPieceSource.Cells"/>: pivot at the box's minimum corner (notch fillers); the box spans
///   from the pivot to pivot + scale.</item>
///   <item>Anything else (entities, features): no general corner rule, so the box is centered on the pivot.</item>
/// </list>
/// </remarks>
public static class UnknownPieceLayout
{
  /// <summary>
  /// Lays out a box of the piece's scale at the piece's pivot, with the piece's rotation.
  /// </summary>
  /// <param name="position">Piece position (pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="scale">Piece scale, library frame; non-positive components count as 1.</param>
  /// <param name="source">Kind of the piece's source; decides where the pivot sits on the box.</param>
  /// <returns>Stride box.</returns>
  public static LevelBox Layout(NumVector3 position, NumQuaternion rotation, NumVector3 scale, EnPieceSource source)
  {
    var size = new NumVector3(Positive(scale.X), Positive(scale.Y), Positive(scale.Z));
    NumVector3 half = size / 2.0f;

    (NumVector3 localMin, NumVector3 localMax) = source switch
    {
      // Panel frame: pivot at the rect's minimum corner, thickness centered on the plane.
      EnPieceSource.Faces or EnPieceSource.Opening => (new NumVector3(0.0f, -half.Y, 0.0f), new NumVector3(size.X, half.Y, size.Z)),
      // Box of cells: pivot at the minimum corner.
      EnPieceSource.Cells => (NumVector3.Zero, size),
      // Unknown convention: centered on the pivot.
      _ => (-half, half),
    };
    return LocalFrame.ToStrideBox(position, rotation, localMin, localMax);
  }

  /// <summary>A scale component, or 1 when it is not positive and finite.</summary>
  private static float Positive(float value) => float.IsFinite(value) && value > 0.0f ? value : 1.0f;
}
