using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Collects the pieces made of boxes (<see cref="PieceShape"/>) as rectangles, without their glass. Engine-free.
/// </summary>
/// <remarks>
/// A box whose material has a pattern with lines along it (<see cref="SurfacePattern.LineSpacing"/>), like wood, is a board: its
/// grain runs along its longer side in the plane of local X and Z, for doors and windows that of the wall. As the pattern follows
/// the longer side of a rectangle, a side deeper than the board is long is made of several boards beside each other.
/// </remarks>
public static class ShapeRectangles
{
  /// <summary>How far a board behind a joint lies below the surface, meters.</summary>
  public const float JointStep = 0.001f;

  /// <summary>Greatest width of a board, as a part of its length: clearly below 1, or rounding could turn the grain.</summary>
  private const float MaxBoardWidthShare = 0.9f;

  /// <summary>Most boards side by side, so a tiny opening in a deep wall can't make thousands.</summary>
  private const int MaxBoards = 8;

  /// <summary>Axes of a piece.</summary>
  private static readonly EnDimension[] Axes = [EnDimension.X, EnDimension.Y, EnDimension.Z];

  /// <summary>
  /// Adds a piece: the sides of its boxes that aren't covered, or a door's leaf as <see cref="DoorLeafRectangles"/> draws it.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="shape">Its shape.</param>
  /// <param name="catalog">Catalog of the drawn world, which tells what is wood; null for one without materials.</param>
  /// <returns>
  /// False, with nothing added, when the piece can't be drawn as rectangles (see <see cref="BoxSides.CanConvert"/>).
  /// </returns>
  /// <exception cref="ArgumentNullException">An argument other than <paramref name="catalog"/> is null.</exception>
  public static bool TryAdd(ChunkRectangles target, LilPiece piece, PieceShape shape, ThmCatalog? catalog)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(shape);
    if (shape.IsDoorLeaf) return DoorLeafRectangles.TryAdd(target, piece, shape, catalog);
    foreach (ShapeBox box in shape.Boxes)
      if (!BoxSides.CanConvert(box.ToStride(piece))) return false;

    foreach (ShapeBox box in shape.Boxes)
    {
      EnDimension? grain = SurfacePatterns.Of(box.Material, catalog).LineSpacing > 0.0f
        ? box.Max.X - box.Min.X > box.Max.Z - box.Min.Z ? EnDimension.X : EnDimension.Z
        : null;
      foreach (EnDimension normal in Axes)
      {
        foreach (EnPieceSides side in (ReadOnlySpan<EnPieceSides>)[MinSideOf(normal), MaxSideOf(normal)])
        {
          if ((box.Covered & side) != 0) continue;
          if (grain is { } along && along != normal) AddBoards(box, side, normal, along);
          else target.Add(box.Material, box.ToStride(piece), side);
        }
      }
    }
    return true;

    // One side of a wooden box, as one or more boards beside each other. Behind each joint lies another board.
    void AddBoards(ShapeBox box, EnPieceSides side, EnDimension normal, EnDimension grain)
    {
      EnDimension across = Array.Find(Axes, axis => axis != normal && axis != grain);
      NumVector3 size = box.Max - box.Min;
      float width = Along(size, across), length = ChunkRectangles.StripPartLengthOf(Along(size, grain));
      int count = (int)Math.Clamp(MathF.Ceiling(width / (length * MaxBoardWidthShare)), 1, MaxBoards);
      float boardWidth = width / count, start = Along(box.Min, across);
      for (int board = 0; board < count; board++)
        AddBoard(start + board * boardWidth, 0.0f);
      float behind = MathF.Min(JointStep, Along(size, normal) / 4.0f);
      for (int joint = 1; joint < count; joint++)
        AddBoard(start + (joint - 0.5f) * boardWidth, behind);

      void AddBoard(float from, float below)
      {
        NumVector3 boardMin = With(box.Min, across, from), boardMax = With(box.Max, across, from + boardWidth);
        if (side == MinSideOf(normal)) boardMin = With(boardMin, normal, Along(boardMin, normal) + below);
        else boardMax = With(boardMax, normal, Along(boardMax, normal) - below);
        target.AddStrip(box.Material, (box with { Min = boardMin, Max = boardMax }).ToStride(piece), grain, side);
      }
    }
  }

  /// <summary>The side at the minimum end of an axis.</summary>
  private static EnPieceSides MinSideOf(EnDimension axis) => axis switch
  {
    EnDimension.X => EnPieceSides.MinX,
    EnDimension.Y => EnPieceSides.MinY,
    _ => EnPieceSides.MinZ,
  };

  /// <summary>The side at the maximum end of an axis.</summary>
  private static EnPieceSides MaxSideOf(EnDimension axis) => axis switch
  {
    EnDimension.X => EnPieceSides.MaxX,
    EnDimension.Y => EnPieceSides.MaxY,
    _ => EnPieceSides.MaxZ,
  };

  /// <summary>The component of a vector along an axis.</summary>
  private static float Along(NumVector3 vector, EnDimension axis) => axis switch
  {
    EnDimension.X => vector.X,
    EnDimension.Y => vector.Y,
    _ => vector.Z,
  };

  /// <summary>A vector with another component along an axis.</summary>
  private static NumVector3 With(NumVector3 vector, EnDimension axis, float value) => axis switch
  {
    EnDimension.X => vector with { X = value },
    EnDimension.Y => vector with { Y = value },
    _ => vector with { Z = value },
  };
}
