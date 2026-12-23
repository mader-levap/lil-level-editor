using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;

/// <summary>
/// Map counts shown in the status log when a run ends.
/// </summary>
/// <param name="Faces">
/// Unit faces with a boundary (walls, floors, ceilings) in all spaces; a face between two cells counts once.
/// </param>
/// <param name="Openings">Openings that are not removed.</param>
/// <param name="Pieces">Realized pieces of every kind.</param>
/// <param name="EntityPieces">Realized pieces whose source is an entity.</param>
public sealed record LevelMapCounts(int Faces, int Openings, int Pieces, int EntityPieces)
{
  /// <summary>Counts of a run without a map.</summary>
  public static LevelMapCounts Empty { get; } = new(0, 0, 0, 0);

  /// <summary>
  /// Counts the faces, openings and pieces of a map.
  /// </summary>
  /// <param name="map">The map; null gives <see cref="Empty"/>.</param>
  /// <returns>The counts.</returns>
  public static LevelMapCounts Of(LilMap? map)
  {
    if (map == null) return Empty;

    int faces = 0;
    foreach (LilSpace space in map.Spaces)
    {
      if (!space.Removed) faces += CountFaces(space);
    }

    int openings = 0;
    foreach (LilOpening opening in map.Openings)
    {
      if (!opening.Removed) openings++;
    }

    int entityPieces = 0;
    foreach (LilPiece piece in map.Pieces)
    {
      if (piece.Source.Kind == EnPieceSource.Entity) entityPieces++;
    }

    return new LevelMapCounts(faces, openings, map.Pieces.Count, entityPieces);
  }

  /// <summary>
  /// Counts the faces with a boundary in a space. A cell owns its −X, −Y and −Z faces, so the faces on the
  /// max sides of the bounds belong to cells just past them.
  /// </summary>
  /// <param name="space">The space.</param>
  /// <returns>Number of faces with a boundary.</returns>
  private static int CountFaces(LilSpace space)
  {
    if (space.Bounds is not { } bounds) return 0;

    SpaceAccessor accessor = space.CreateAccessor();
    LilPoint min = bounds.Min, max = bounds.Max;
    int count = 0;
    for (int z = min.Z; z <= max.Z; z++)
    {
      for (int y = min.Y; y <= max.Y; y++)
      {
        for (int x = min.X; x <= max.X; x++)
        {
          var cell = new LilPoint(x, y, z);
          // Face along an axis: the cell may sit one past the bounds on that axis only.
          bool insideX = x < max.X, insideY = y < max.Y, insideZ = z < max.Z;
          if (insideY && insideZ && HasBoundary(accessor, cell, EnDimension.X)) count++;
          if (insideX && insideZ && HasBoundary(accessor, cell, EnDimension.Y)) count++;
          if (insideX && insideY && HasBoundary(accessor, cell, EnDimension.Z)) count++;
        }
      }
    }
    return count;
  }

  /// <summary>
  /// Tells whether a face has a boundary type (is not open).
  /// </summary>
  /// <param name="accessor">Accessor of the space.</param>
  /// <param name="cell">Cell that owns the face.</param>
  /// <param name="axis">Axis the face is perpendicular to.</param>
  /// <returns>True when it has one.</returns>
  private static bool HasBoundary(SpaceAccessor accessor, LilPoint cell, EnDimension axis)
    => accessor.GetFace(new LilFaceRef(cell, axis)).BoundaryType != 0;
}
