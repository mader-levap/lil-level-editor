using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="PieceBase"/>.
/// </summary>
public sealed class PieceBaseTests
{
  /// <summary>Catalog of the pieces' assets.</summary>
  private static readonly ThmCatalog Catalog = TestCatalogs.Surfaces();

  /// <summary>The map.</summary>
  private readonly LilMap _map = new();

  /// <summary>Its editor.</summary>
  private readonly LevelMapEditor _editor;

  /// <summary>Its only space.</summary>
  private readonly int _space;

  /// <summary>Creates the map.</summary>
  public PieceBaseTests()
  {
    _editor = new LevelMapEditor(_map, 1L);
    _space = _editor.AddSpace();
  }

  /// <summary>Adds a piece and gets its base.</summary>
  /// <param name="source">What it is made for.</param>
  /// <param name="z">Height of its position, meters.</param>
  /// <param name="key">Its asset.</param>
  /// <returns>The base.</returns>
  private int BaseOf(LilPieceSource source, float z = 50.5f, string key = TestCatalogs.PanelKey)
  {
    int index = _editor.AddPiece(new LilPieceSpec { Key = key, SpaceId = _space, Position = new NumVector3(0.5f, 0.5f, z), Source = source });
    return PieceBase.Of(_map, Catalog, _map.Pieces[index]);
  }

  /// <summary>Adds an entity in the raw map, so also a broken one, 0.8 m wide and high with its pivot below its middle.</summary>
  /// <param name="z">Height of its position, meters.</param>
  /// <param name="support">Id of what it stands on; 0 for nothing.</param>
  /// <param name="height">Its height, meters.</param>
  /// <param name="anchor">Z of its anchor cell; null for the cell of its position.</param>
  /// <returns>Its id.</returns>
  private int AddEntity(float z, int support = 0, float height = 0.8f, int? anchor = null)
  {
    ushort type = _editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = $"test.type{_map.EntityTypes.Count}", Occupancy = EnOccupancy.Body,
      Box = new LilLocalBox(new NumVector3(-0.4f, -0.4f, 0.0f), new NumVector3(0.4f, 0.4f, height)),
    });
    int id = _map.Entities.Count + 1;
    _map.Entities.Add(new LilEntity
    {
      Id = id, Kind = EnEntityKind.Prop, Type = type, SpaceId = _space, Position = new NumVector3(0.5f, 0.5f, z), Support = support,
      Rotation = System.Numerics.Quaternion.Identity, Anchor = new LilPoint(0, 0, anchor ?? (int)MathF.Floor(z)),
    });
    return id;
  }

  /// <summary>
  /// A piece of a wall belongs to its lowest row of cells, one of a floor or ceiling to the cells above it.
  /// </summary>
  /// <param name="axis">Normal of the faces.</param>
  /// <param name="plane">Plane of the faces.</param>
  /// <param name="minV">Lowest row, or for a floor the lowest Y.</param>
  /// <param name="expected">Base.</param>
  [Theory]
  [InlineData(EnDimension.X, 7, 2, 2)]
  [InlineData(EnDimension.Y, 7, -3, -3)]
  [InlineData(EnDimension.Z, 3, 9, 3)]
  [InlineData(EnDimension.Z, -4, 9, -4)]
  public void Of_Faces(EnDimension axis, int plane, int minV, int expected)
  {
    // Act: The position is far off, so using it would show.
    int result = BaseOf(new LilPieceSource(EnPieceSource.Faces, null, new LilFaceRect(axis, plane, 1, minV, 1, 2), 0));

    // Assert
    Assert.Equal(expected, result);
  }

  /// <summary>
  /// Every part of a door, window or hatch has the base of the opening, however high the part is.
  /// </summary>
  /// <param name="axis">Normal of its wall or floor.</param>
  /// <param name="expected">Base.</param>
  [Theory]
  [InlineData(EnDimension.Y, 2)]
  [InlineData(EnDimension.Z, 5)]
  public void Of_Opening_IsThatOfTheOpening(EnDimension axis, int expected)
  {
    // Arrange
    _map.Openings.Add(new LilOpening { Id = 1, SpaceId = _space, Rect = new LilFaceRect(axis, 5, 1, 2, 1, 2) });

    // Act + Assert: A door that is two cells high is one thing.
    Assert.Equal(expected, BaseOf(new LilPieceSource(EnPieceSource.Opening, null, null, 1), 3.9f));
  }

  /// <summary>
  /// Stairs start at the bottom of their box.
  /// </summary>
  [Fact]
  public void Of_Feature_IsBottomOfItsBox()
  {
    // Arrange: From a basement up through two storeys.
    _map.Features.Add(new LilFeature { Id = 1, SpaceId = _space, Box = new LilBox(new LilPoint(0, 0, -3), new LilPoint(1, 4, 6)) });

    // Act + Assert
    Assert.Equal(-3, BaseOf(new LilPieceSource(EnPieceSource.Feature, null, null, 1), 1.5f));
  }

  /// <summary>
  /// An entity belongs to its lowest cell, whatever its anchor: a lamp below the ceiling is anchored in the cell it hangs in.
  /// </summary>
  /// <param name="z">Height of its lower end, meters.</param>
  /// <param name="height">Its height, meters.</param>
  /// <param name="expected">Base.</param>
  [Theory]
  [InlineData(0.0f, 0.8f, 0)]
  [InlineData(-3.0f, 2.5f, -3)]
  [InlineData(1.6f, 1.3f, 1)]
  [InlineData(2.9f, 0.1f, 2)]
  public void Of_Entity_IsItsLowestCell(float z, float height, int expected)
  {
    // Arrange: The anchor lies elsewhere.
    int id = AddEntity(z, height: height, anchor: 20);

    // Act + Assert
    Assert.Equal(expected, BaseOf(new LilPieceSource(EnPieceSource.Entity, null, null, id)));
    Assert.Equal(expected, PieceBase.OfEntity(_map, _map.Entities[id - 1]));
  }

  /// <summary>
  /// What stands on something goes with it, also over several steps.
  /// </summary>
  [Fact]
  public void Of_EntityOnOthers_IsThatOfTheLowest()
  {
    // Arrange: A cup on a tray on a cupboard.
    int cupboard = AddEntity(1.0f, height: 1.1f), tray = AddEntity(2.1f, cupboard), cup = AddEntity(3.2f, tray);

    // Act + Assert
    Assert.Equal(1, BaseOf(new LilPieceSource(EnPieceSource.Entity, null, null, cup)));
  }

  /// <summary>
  /// A filler belongs to the cell it starts in, with rounding, and not to the lowest cell it depends on.
  /// </summary>
  /// <param name="z">Its lower end, meters.</param>
  /// <param name="expected">Base.</param>
  [Theory]
  [InlineData(2.0f, 2)]
  [InlineData(1.99999f, 2)]
  [InlineData(1.9f, 1)]
  [InlineData(-0.1f, -1)]
  public void Of_Filler_IsWhereItStarts(float z, int expected)
  {
    // Arrange: It depends on cells below and above.
    var source = new LilPieceSource(EnPieceSource.Cells, new LilBox(new LilPoint(0, 0, -9), new LilPoint(1, 1, 9)), null, 0);

    // Act + Assert
    Assert.Equal(expected, BaseOf(source, z, TestCatalogs.FillerKey));
  }

  /// <summary>
  /// A seam goes with the floor or ceiling it lies on: one just below a ceiling disappears with the ceiling.
  /// </summary>
  /// <param name="z">Its height, meters.</param>
  /// <param name="expected">Base.</param>
  [Theory]
  [InlineData(2.9f, 3)]
  [InlineData(0.1f, 0)]
  [InlineData(-2.9f, -3)]
  public void Of_Seam_IsNearestPlane(float z, int expected)
  {
    // Arrange
    var source = new LilPieceSource(EnPieceSource.Cells, new LilBox(new LilPoint(0, 0, -9), new LilPoint(1, 1, 9)), null, 0);

    // Act + Assert
    Assert.Equal(expected, BaseOf(source, z, TestCatalogs.SeamKey));
  }

  /// <summary>
  /// Broken references don't throw: the cell of the position is used.
  /// </summary>
  /// <param name="kind">Kind of source.</param>
  /// <param name="id">Id that nothing has.</param>
  [Theory]
  [InlineData(EnPieceSource.Faces, 0)]
  [InlineData(EnPieceSource.Opening, 0)]
  [InlineData(EnPieceSource.Opening, 9)]
  [InlineData(EnPieceSource.Feature, -1)]
  [InlineData(EnPieceSource.Entity, 9)]
  public void Of_BrokenSource_UsesPosition(EnPieceSource kind, int id)
  {
    // Arrange: Changed afterwards, as the editor refuses it.
    int index = _editor.AddPiece(new LilPieceSpec
    {
      Key = TestCatalogs.PanelKey, SpaceId = _space, Position = new NumVector3(0.5f, 0.5f, 4.5f),
      Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint(0, 0, 4)), null, 0),
    });
    _map.Pieces[index].Source = new LilPieceSource(kind, null, null, id);

    // Act + Assert
    Assert.Equal(4, PieceBase.Of(_map, Catalog, _map.Pieces[index]));
    _map.Pieces[index].Position = new NumVector3(0.0f, 0.0f, float.NaN);
    Assert.Equal(0, PieceBase.Of(_map, null, _map.Pieces[index]));
  }

  /// <summary>
  /// Broken entities don't throw or loop: the anchor is used, and a support that isn't an earlier entity is ignored.
  /// </summary>
  [Fact]
  public void OfEntity_Broken_UsesAnchor()
  {
    // Arrange: One without a type, one somewhere infinite, one standing on itself and one on a later one.
    int typeless = AddEntity(1.0f, anchor: 6), infinite = AddEntity(1.0f, anchor: 7);
    int onItself = AddEntity(2.0f, support: 3), onLater = AddEntity(3.0f, support: 9);
    _map.Entities[typeless - 1].Type = 999;
    _map.Entities[infinite - 1].Position = new NumVector3(0.0f, 0.0f, float.PositiveInfinity);

    // Act + Assert
    Assert.Equal([6, 7, 2, 3], new[] { typeless, infinite, onItself, onLater }.Select(id => PieceBase.OfEntity(_map, _map.Entities[id - 1])));
  }
}
