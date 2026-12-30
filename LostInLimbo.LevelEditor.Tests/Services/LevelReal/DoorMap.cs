using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal;

/// <summary>
/// A hand-made map with rooms, which are areas without walls, and openings between them or to the outside. It has no pieces.
/// </summary>
internal sealed class DoorMap
{
  /// <summary>Id of its space.</summary>
  private readonly int _space;

  /// <summary>Creates it empty.</summary>
  public DoorMap()
  {
    Editor = new LevelMapEditor(new LilMap { Revision = -1000, RealizedRevision = -1000 }, 1L);
    _space = Editor.AddSpace();
  }

  /// <summary>Editor of the map.</summary>
  public LevelMapEditor Editor { get; }

  /// <summary>The map.</summary>
  public LilMap Map => Editor.Map;

  /// <summary>Adds an area.</summary>
  /// <param name="min">Lowest cell.</param>
  /// <param name="size">Size.</param>
  /// <param name="tag">Its tag.</param>
  public void AddArea(LilPoint min, LilPoint size, string tag = "f.room")
  {
    int area = Editor.AddArea(new LilAreaSpec { SpaceId = _space, Builder = "test", Theme = "test", Tags = [tag] });
    Editor.FillOwners(_space, new LilBox(min, size), area);
  }

  /// <summary>Adds an opening, one cell wide and two high. The library only needs a wall there.</summary>
  /// <param name="axis">Normal of its wall.</param>
  /// <param name="cell">Cell on whose minimum side it lies.</param>
  /// <param name="kind">What it is.</param>
  /// <returns>Its id.</returns>
  public int AddOpening(EnDimension axis, LilPoint cell, EnOpeningKind kind = EnOpeningKind.Doorway)
  {
    LilFaceRect rect = axis == EnDimension.X
      ? new LilFaceRect(axis, cell.X, cell.Y, cell.Z, 1, 2)
      : new LilFaceRect(axis, cell.Y, cell.X, cell.Z, 1, 2);
    int id = Map.Openings.Count + 1;
    Map.Openings.Add(new LilOpening { Id = id, SpaceId = _space, Rect = rect, Kind = kind });
    return id;
  }
}
