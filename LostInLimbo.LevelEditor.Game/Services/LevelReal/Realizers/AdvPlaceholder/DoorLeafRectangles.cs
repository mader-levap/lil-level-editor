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
/// Collects the leaves of doors as rectangles: panels on both faces, and a handle on each. Engine-free.
/// </summary>
/// <remarks>
/// <para>
/// A face is divided into equal parts of at most <see cref="LevelRectangle.MaxSize"/>, each showing the panel's image once. So a
/// leaf of an ordinary height has two panels. The other sides are drawn like those of any box.
/// </para>
/// <para>
/// The hinges are at the end nearer to the piece's pivot, as the game turns a leaf around its pivot. The handles are at the other
/// end. All of this is only looks: where the leaf is and how large, its box says.
/// </para>
/// </remarks>
public static class DoorLeafRectangles
{
  /// <summary>Height of the middle of the handles above the lower edge of the leaf, meters.</summary>
  public const float HandleHeight = 1.0f;

  /// <summary>Distance of the middle of a handle's neck from the edge opposite the hinges, meters.</summary>
  public const float HandleInset = 0.07f;

  /// <summary>Width and height of the neck, the part sticking out of the leaf, meters.</summary>
  public const float NeckSize = 0.03f;

  /// <summary>How far the neck sticks out of the leaf, meters.</summary>
  public const float NeckLength = 0.04f;

  /// <summary>Length of the lever at the end of the neck, from the neck toward the hinges, meters.</summary>
  public const float LeverLength = 0.12f;

  /// <summary>Height of the lever, meters.</summary>
  public const float LeverHeight = 0.025f;

  /// <summary>Thickness of the lever, meters.</summary>
  public const float LeverDepth = 0.02f;

  /// <summary>Least free space above and below a handle, meters. A leaf without it has the handle in the middle of its height.</summary>
  private const float HandleMargin = 0.1f;

  /// <summary>Narrowest leaf with handles, meters: the lever stays as far from the hinges as the neck from the other edge.</summary>
  private const float MinWidthForHandle = 2.0f * (HandleInset - NeckSize / 2.0f) + LeverLength;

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
    AddHandles();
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

    // A neck and a lever on each face, unless the leaf is too small for them.
    void AddHandles()
    {
      (NumVector3 min, NumVector3 max) = (leaf.Min, leaf.Max);
      float height = max.Z - min.Z;
      if (max.X - min.X < MinWidthForHandle || height < NeckSize + 2.0f * HandleMargin) return;
      float z = min.Z + (height < HandleHeight + NeckSize / 2.0f + HandleMargin ? height / 2.0f : HandleHeight);
      bool isHingedAtMin = MathF.Abs(min.X) <= MathF.Abs(max.X);
      float toHinges = isHingedAtMin ? -1.0f : 1.0f;
      float neck = (isHingedAtMin ? max.X : min.X) + toHinges * HandleInset;
      float leverStart = neck - toHinges * NeckSize / 2.0f, leverEnd = leverStart + toHinges * LeverLength;

      foreach ((float face, float outward, EnPieceSides inner) in (ReadOnlySpan<(float, float, EnPieceSides)>)[(min.Y, -1.0f, EnPieceSides.MaxY), (max.Y, 1.0f, EnPieceSides.MinY)])
      {
        float neckEnd = face + outward * NeckLength;
        AddHandlePart(neck - NeckSize / 2.0f, neck + NeckSize / 2.0f, face, neckEnd, NeckSize, inner);
        AddHandlePart(leverStart, leverEnd, neckEnd, neckEnd + outward * LeverDepth, LeverHeight, EnPieceSides.None);
      }

      void AddHandlePart(float x, float otherX, float y, float otherY, float size, EnPieceSides covered)
      {
        NumVector3 one = new(x, y, z - size / 2.0f), other = new(otherX, otherY, z + size / 2.0f);
        parts.Add(new ShapeBox(SurfacePatterns.HandleKey, NumVector3.Min(one, other), NumVector3.Max(one, other), covered));
      }
    }
  }

  /// <summary>The sides of a box, one by one.</summary>
  private static readonly EnPieceSides[] AllSides =
    [EnPieceSides.MinX, EnPieceSides.MaxX, EnPieceSides.MinY, EnPieceSides.MaxY, EnPieceSides.MinZ, EnPieceSides.MaxZ];

  /// <summary>Into how many parts a side of the leaf is divided.</summary>
  private static int PartsOf(float length) => Math.Max(1, (int)MathF.Ceiling(length / LevelRectangle.MaxSize - PartTolerance));
}
