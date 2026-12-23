using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Collects the visible sides of wall, slab and filler pieces as rectangles: every side that isn't marked in
/// <see cref="LilPiece.HiddenSides"/>. Engine-free.
/// </summary>
/// <remarks>The boxes are those of the placeholder realizer, so both draw a piece at the same place.</remarks>
public static class PieceRectangles
{
  /// <summary>The thin sides of a panel; the other two are its large ones.</summary>
  private static readonly EnPieceSides[] RimSides = [EnPieceSides.MinX, EnPieceSides.MaxX, EnPieceSides.MinZ, EnPieceSides.MaxZ];

  /// <summary>
  /// Adds a wall or slab: a large side in the finish of the side of the wall it faces, a rim as two strips, one per half,
  /// each in its half's finish. A half without a finish takes the other's, so a wall's end never shows an unfinished strip.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="face">Its data, read from the map.</param>
  /// <returns>False, with nothing added, when the piece can't be drawn as rectangles (see <see cref="BoxSides.CanConvert"/>).</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryAddFace(ChunkRectangles target, LilPiece piece, FacePieceData face)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(face);
    FaceBoxes boxes = FaceBoxLayout.Layout(piece.Position, piece.Rotation, face.Face.Axis, face.Thickness);
    if (!BoxSides.CanConvert(boxes.SideA) || !BoxSides.CanConvert(boxes.SideB)) return false;

    (EnPieceSides outerA, EnPieceSides outerB) = FaceBoxLayout.IsSideBAtMaxY(piece.Rotation, face.Face.Axis)
      ? (EnPieceSides.MinY, EnPieceSides.MaxY)
      : (EnPieceSides.MaxY, EnPieceSides.MinY);
    if (IsVisible(piece, outerA)) target.Add(face.FinishKeyA, boxes.SideA, outerA);
    if (IsVisible(piece, outerB)) target.Add(face.FinishKeyB, boxes.SideB, outerB);

    string rimKeyA = face.FinishKeyA.Length > 0 ? face.FinishKeyA : face.FinishKeyB;
    string rimKeyB = face.FinishKeyB.Length > 0 ? face.FinishKeyB : face.FinishKeyA;
    foreach (EnPieceSides side in RimSides)
    {
      if (!IsVisible(piece, side)) continue;
      target.Add(rimKeyA, boxes.SideA, side);
      target.Add(rimKeyB, boxes.SideB, side);
    }
    return true;
  }

  /// <summary>
  /// Adds a filler: each side in the finish of the axis it faces along.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="filler">Its data, read from the map.</param>
  /// <returns>False, with nothing added, when the piece can't be drawn as rectangles (see <see cref="BoxSides.CanConvert"/>).</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryAddFiller(ChunkRectangles target, LilPiece piece, FillerPieceData filler)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(filler);
    LevelBox box = FillerLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
    if (!BoxSides.CanConvert(box)) return false;

    AddVisible(EnPieceSides.MinX, filler.FinishKeyX);
    AddVisible(EnPieceSides.MaxX, filler.FinishKeyX);
    AddVisible(EnPieceSides.MinY, filler.FinishKeyY);
    AddVisible(EnPieceSides.MaxY, filler.FinishKeyY);
    AddVisible(EnPieceSides.MinZ, filler.FinishKeyZ);
    AddVisible(EnPieceSides.MaxZ, filler.FinishKeyZ);
    return true;

    void AddVisible(EnPieceSides side, string finishKey)
    {
      if (IsVisible(piece, side)) target.Add(finishKey, box, side);
    }
  }

  /// <summary>Whether a side of a piece has to be drawn.</summary>
  private static bool IsVisible(LilPiece piece, EnPieceSides side) => (piece.HiddenSides & side) == 0;
}
