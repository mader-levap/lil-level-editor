using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Collects the parts of doors and windows (<see cref="OpeningParts"/>) as rectangles. Engine-free.
/// </summary>
/// <remarks>
/// The grain of a rectangle runs along its longer side. In a wall deeper than a board is long that would be across the board, so
/// there several boards lie side by side.
/// </remarks>
public static class OpeningRectangles
{
  /// <summary>Greatest width of a board, as a part of its length: clearly below 1, or rounding could turn the grain.</summary>
  private const float MaxBoardWidthShare = 0.9f;

  /// <summary>Most boards side by side, so a tiny opening in a deep wall can't make thousands.</summary>
  private const int MaxBoards = 8;

  /// <summary>Axes of a piece.</summary>
  private static readonly EnDimension[] Axes = [EnDimension.X, EnDimension.Y, EnDimension.Z];

  /// <summary>
  /// Adds a door or window, without its glass.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="key">Its key, accepted by <see cref="DebugAssetCatalog.IsOpeningPiece"/>.</param>
  /// <param name="data">Its data, read from the map.</param>
  /// <returns>
  /// False, with nothing added, when the piece can't be drawn as rectangles (see <see cref="BoxSides.CanConvert"/>).
  /// </returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryAdd(ChunkRectangles target, LilPiece piece, string key, OpeningPieceData data)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(key);
    ArgumentNullException.ThrowIfNull(data);
    float outerDepth = data.Depth / 2.0f + data.FrameProtrusion;
    var min = new NumVector3(0.0f, -outerDepth, 0.0f);
    if (!BoxSides.CanConvert(ToBox(min, new NumVector3(data.Width, outerDepth, data.Height)))) return false;

    foreach (OpeningPart part in OpeningParts.Layout(key, data, FaceBoxLayout.IsSideBAtMaxY(piece.Rotation, data.Finishes.Axis)))
    {
      foreach (EnDimension normal in Axes)
      {
        foreach (EnPieceSides side in (ReadOnlySpan<EnPieceSides>)[MinSideOf(normal), MaxSideOf(normal)])
        {
          if ((part.Sides & side) == 0) continue;
          if (part.Grain is { } grain && grain != normal) AddBoards(part, side, normal, grain);
          else target.Add(part.SurfaceKey, ToBox(part.Min, part.Max), side);
        }
      }
    }
    return true;

    LevelBox ToBox(NumVector3 from, NumVector3 to) => LocalFrame.ToStrideBox(piece.Position, piece.Rotation, from, to);

    // One side of a wooden part, as one or more boards beside each other. Behind each joint lies another board.
    void AddBoards(OpeningPart part, EnPieceSides side, EnDimension normal, EnDimension grain)
    {
      EnDimension across = Array.Find(Axes, axis => axis != normal && axis != grain);
      NumVector3 size = part.Max - part.Min;
      float width = Along(size, across), length = ChunkRectangles.StripPartLengthOf(Along(size, grain));
      int count = (int)Math.Clamp(MathF.Ceiling(width / (length * MaxBoardWidthShare)), 1, MaxBoards);
      float boardWidth = width / count, start = Along(part.Min, across);
      for (int board = 0; board < count; board++)
        AddBoard(start + board * boardWidth, 0.0f);
      float behind = MathF.Min(OpeningParts.JointStep, Along(size, normal) / 4.0f);
      for (int joint = 1; joint < count; joint++)
        AddBoard(start + (joint - 0.5f) * boardWidth, behind);

      void AddBoard(float from, float below)
      {
        NumVector3 boardMin = With(part.Min, across, from), boardMax = With(part.Max, across, from + boardWidth);
        if (side == MinSideOf(normal)) boardMin = With(boardMin, normal, Along(boardMin, normal) + below);
        else boardMax = With(boardMax, normal, Along(boardMax, normal) - below);
        target.AddStrip(part.SurfaceKey, ToBox(boardMin, boardMax), grain, side);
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
