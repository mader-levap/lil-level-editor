using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// One box of a piece, in the piece's own frame.
/// </summary>
/// <param name="Material">Key of its material; empty for none.</param>
/// <param name="Min">Minimum corner, meters.</param>
/// <param name="Max">Maximum corner, meters.</param>
/// <param name="Covered">Sides that can't be seen, as they lie completely against another box of the piece or a surface.</param>
public sealed record ShapeBox(string Material, NumVector3 Min, NumVector3 Max, EnPieceSides Covered = EnPieceSides.None)
{
  /// <summary>
  /// Places the box in the level.
  /// </summary>
  /// <param name="piece">Its piece.</param>
  /// <returns>The box in Stride coordinates.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="piece"/> is null.</exception>
  public LevelBox ToStride(LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(piece);
    return LocalFrame.ToStrideBox(piece.Position, piece.Rotation, Min, Max);
  }
}

/// <summary>
/// What is drawn of a piece made of boxes: a piece of a door or window, a seam, a dressing, or a feature without a shape of its
/// own.
/// </summary>
/// <param name="Boxes">Its boxes; none overlaps another.</param>
/// <param name="Glass">
/// Its glass; null when it has none. Drawn as a flat two-sided pane, so only its center, rotation and size in the plane of the
/// wall matter.
/// </param>
/// <param name="IsDoorLeaf">Whether it is a leaf of a door: a single box that the game may move.</param>
public sealed record PieceShape(IReadOnlyList<ShapeBox> Boxes, ShapeBox? Glass, bool IsDoorLeaf = false);
