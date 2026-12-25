using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Collects the leaves of doors as rectangles, with panels on both faces. Engine-free.
/// </summary>
/// <remarks>
/// <para>
/// A face is divided into equal parts of at most <see cref="LevelRectangle.MaxSize"/>, each showing the panel's image once. So a
/// leaf of an ordinary height has two panels. The other sides are drawn like those of any box.
/// </para>
/// <para>
/// All of this is only looks: where the leaf is and how large, its box says. Its handle is a piece of its own
/// (<see cref="HandleLayout"/>).
/// </para>
/// </remarks>
public static class DoorLeafRectangles
{
  /// <summary>Width of the strip behind the joint between two parts, meters. No pixels shine through there.</summary>
  private const float JointWidth = 0.02f;

  /// <summary>How much longer than whole rectangles a side may be through rounding, in rectangles.</summary>
  private const float PartTolerance = 1e-4f;

  /// <summary>
  /// Adds a leaf.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The leaf's piece.</param>
  /// <param name="shape">Its shape: a single box, without glass.</param>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <returns>
  /// False, with nothing added, when the piece can't be drawn as rectangles (see <see cref="BoxSides.CanConvert"/>).
  /// </returns>
  /// <exception cref="ArgumentNullException">An argument other than <paramref name="catalog"/> is null.</exception>
  /// <exception cref="ArgumentException">The shape is not the one of a leaf.</exception>
  public static bool TryAdd(ChunkRectangles target, LilPiece piece, PieceShape shape, ThmCatalog? catalog)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(shape);
    if (!shape.IsDoorLeaf || shape.Boxes.Count != 1) throw new ArgumentException("Not the shape of a door's leaf.", nameof(shape));
    ShapeBox leaf = shape.Boxes[0];

    var parts = new List<ShapeBox>();
    AddFace(EnPieceSides.MinY);
    AddFace(EnPieceSides.MaxY);
    foreach (ShapeBox part in parts)
      if (!BoxSides.CanConvert(part.ToStride(piece))) return false;

    // The four narrow sides, in the plain material.
    var edges = new PieceShape([leaf with { Covered = leaf.Covered | EnPieceSides.MinY | EnPieceSides.MaxY }], Glass: null);
    if (!ShapeRectangles.TryAdd(target, piece, edges, catalog)) return false;
    foreach (ShapeBox part in parts)
      foreach (EnPieceSides side in AllSides)
        if ((part.Covered & side) == 0) target.Add(part.Material, part.ToStride(piece), side);
    return true;

    // One face: its parts, and strips just behind their joints.
    void AddFace(EnPieceSides side)
    {
      if ((leaf.Covered & side) != 0) return;
      (NumVector3 min, NumVector3 max) = (leaf.Min, leaf.Max);
      int columns = PartsOf(max.X - min.X), rows = PartsOf(max.Z - min.Z);
      float width = (max.X - min.X) / columns, height = (max.Z - min.Z) / rows;
      for (int row = 0; row < rows; row++)
        for (int column = 0; column < columns; column++)
          AddPart(min.X + column * width, min.X + (column + 1) * width, min.Z + row * height, min.Z + (row + 1) * height, 0.0f);

      float behind = MathF.Min(ShapeRectangles.JointStep, (max.Y - min.Y) / 4.0f);
      for (int joint = 1; joint < columns; joint++)
        AddPart(min.X + joint * width - JointWidth / 2.0f, min.X + joint * width + JointWidth / 2.0f, min.Z, max.Z, behind);
      for (int joint = 1; joint < rows; joint++)
        AddPart(min.X, max.X, min.Z + joint * height - JointWidth / 2.0f, min.Z + joint * height + JointWidth / 2.0f, behind);

      void AddPart(float fromX, float toX, float fromZ, float toZ, float below)
      {
        float minY = side == EnPieceSides.MinY ? min.Y + below : min.Y, maxY = side == EnPieceSides.MaxY ? max.Y - below : max.Y;
        parts.Add(new ShapeBox(SurfacePatterns.PanelOf(leaf.Material), new NumVector3(fromX, minY, fromZ), new NumVector3(toX, maxY, toZ), EnPieceSides.All & ~side));
      }
    }
  }

  /// <summary>The sides of a box, one by one.</summary>
  private static readonly EnPieceSides[] AllSides =
    [EnPieceSides.MinX, EnPieceSides.MaxX, EnPieceSides.MinY, EnPieceSides.MaxY, EnPieceSides.MinZ, EnPieceSides.MaxZ];

  /// <summary>Into how many parts a side of the leaf is divided.</summary>
  private static int PartsOf(float length) => Math.Max(1, (int)MathF.Ceiling(length / LevelRectangle.MaxSize - PartTolerance));
}
