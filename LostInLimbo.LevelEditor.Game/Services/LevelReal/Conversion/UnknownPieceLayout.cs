using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Places the magenta error box of a piece whose key the world's catalog lacks. A piece with a known key but broken
/// data gets no box, it is only reported (see <see cref="Realizers.Common.EnPieceOutcome.Broken"/>). Engine-free.
/// </summary>
/// <remarks>
/// The key is no help here, so where the box goes follows the piece's source:
/// <list type="bullet">
///   <item><see cref="EnPieceSource.Entity"/>: the box of the entity's type, which the map knows; when that can't be read, a box
///   around the pivot.</item>
///   <item><see cref="EnPieceSource.Faces"/>, <see cref="EnPieceSource.Opening"/>: panel frame, pivot at the
///   rect's minimum corner; the box spans the rect along local X (U) and Z (V), centered across the plane (local Y).</item>
///   <item><see cref="EnPieceSource.Feature"/>: pivot in the middle of the box's lower edge at −Y.</item>
///   <item><see cref="EnPieceSource.Cells"/>: pivot at the box's minimum corner (notch fillers). A seam can't be told from
///   them, but it is so thin that it doesn't matter.</item>
///   <item>Anything else: no rule, so the box is centered on the pivot.</item>
/// </list>
/// </remarks>
public static class UnknownPieceLayout
{
  /// <summary>
  /// Lays out the error box of a piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece; non-positive components of its scale count as 1.</param>
  /// <returns>Stride box.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static LevelBox Layout(LilMap map, LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    if (piece.Source.Kind == EnPieceSource.Entity && EntityPieceReader.TryRead(map, piece, out EntityPieceData? entity, out _))
      return LocalFrame.ToStrideBox(piece.Position, piece.Rotation, entity.BoxMin, entity.BoxMax);

    var size = new NumVector3(Positive(piece.Scale.X), Positive(piece.Scale.Y), Positive(piece.Scale.Z));
    NumVector3 half = size / 2.0f;
    NumVector3 localMin = piece.Source.Kind switch
    {
      EnPieceSource.Faces or EnPieceSource.Opening => new NumVector3(0.0f, -half.Y, 0.0f),
      EnPieceSource.Feature => new NumVector3(-half.X, 0.0f, 0.0f),
      EnPieceSource.Cells => NumVector3.Zero,
      _ => -half,
    };
    return LocalFrame.ToStrideBox(piece.Position, piece.Rotation, localMin, localMin + size);
  }

  /// <summary>A scale component, or 1 when it is not positive and finite.</summary>
  private static float Positive(float value) => float.IsFinite(value) && value > 0.0f ? value : 1.0f;
}
