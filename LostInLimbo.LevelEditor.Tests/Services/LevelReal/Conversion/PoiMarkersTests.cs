using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="PoiMarkers"/> on maps built with the library's map editor.
/// </summary>
public sealed class PoiMarkersTests
{
  /// <summary>Key of the entity type; deliberately not that of the placeholder catalog's spawn point.</summary>
  private const string Key = "test.thing";

  /// <summary>Place of the entity.</summary>
  private static readonly NumVector3 Position = new(0.5f, 0.5f, 0.0f);

  /// <summary>
  /// Builds a map with one entity and its piece.
  /// </summary>
  /// <param name="kind">Kind of the entity.</param>
  /// <returns>The map.</returns>
  private static LilMap BuildMap(EnEntityKind kind)
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int spaceId = editor.AddSpace();
    ushort type = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = Key,
      BoxMin = new NumVector3(-0.3f, -0.3f, 0.0f),
      BoxMax = new NumVector3(0.3f, 0.3f, 1.8f),
      Occupancy = EnOccupancy.Body,
    });
    int areaId = editor.AddArea(new LilAreaSpec { SpaceId = spaceId });
    editor.SetOwner(spaceId, new LilPoint(0, 0, 0), areaId);
    editor.SetOwner(spaceId, new LilPoint(0, 0, 1), areaId);
    int entityId = editor.AddEntity(new LilEntitySpec
    {
      Kind = kind,
      Type = type,
      SpaceId = spaceId,
      Position = Position,
      Rotation = NumQuaternion.Identity,
      Anchor = new LilPoint(0, 0, 0),
      Mount = EnMount.None,
      PoiId = kind == EnEntityKind.Poi ? new Guid("11111111-1111-1111-1111-111111111111") : null,
    });
    editor.AddPiece(new LilPieceSpec
    {
      Key = Key,
      SpaceId = spaceId,
      Position = Position,
      Rotation = NumQuaternion.Identity,
      Scale = NumVector3.One,
      Source = new LilPieceSource(EnPieceSource.Entity, null, null, entityId),
    });
    return map;
  }

  /// <summary>
  /// A spawn point is marked where its piece is, whatever its key.
  /// </summary>
  [Fact]
  public void Collect_Spawn_GivesItsMarker()
  {
    // Arrange
    LilMap map = BuildMap(EnEntityKind.Spawn);

    // Act
    PoiMarkersResult result = PoiMarkers.Collect(map);

    // Assert: One marker, its capsule in the middle of the type's box.
    PoiMarker marker = Assert.Single(result.Markers);
    LilPiece piece = map.Pieces[0];
    Assert.Equal((piece.SpaceId, piece.Source.Id, Key), (marker.SpaceId, marker.EntityId, marker.Key));
    Assert.Equal(LevelCoordinates.ToStridePosition(Position + new NumVector3(0.0f, 0.0f, 0.9f)), marker.Parts.Capsule.Center);
    Assert.Empty(result.Problems);
    Assert.True(PoiMarkers.IsPoi(map, piece), "Left to the realizer.");
  }

  /// <summary>
  /// Other entities, also those of the graph's POIs, stay with the realizer.
  /// </summary>
  /// <param name="kind">Kind of the entity.</param>
  [Theory]
  [InlineData(EnEntityKind.Prop)]
  [InlineData(EnEntityKind.Poi)]
  public void Collect_OtherKinds_GiveNothing(EnEntityKind kind)
  {
    // Arrange
    LilMap map = BuildMap(kind);

    // Act
    PoiMarkersResult result = PoiMarkers.Collect(map);

    // Assert
    Assert.Empty(result.Markers);
    Assert.Empty(result.Problems);
    Assert.False(PoiMarkers.IsPoi(map, map.Pieces[0]), "Taken from the realizer.");
  }

  /// <summary>
  /// A removed spawn point is not marked.
  /// </summary>
  [Fact]
  public void Collect_RemovedSpawn_GivesNothing()
  {
    // Arrange
    LilMap map = BuildMap(EnEntityKind.Spawn);
    map.Entities[0].Removed = true;

    // Act + Assert
    Assert.Empty(PoiMarkers.Collect(map).Markers);
  }

  /// <summary>
  /// A spawn point at a broken place is reported instead of marked.
  /// </summary>
  [Fact]
  public void Collect_BrokenPosition_ReportsProblem()
  {
    // Arrange
    LilMap map = BuildMap(EnEntityKind.Spawn);
    map.Pieces[0].Position = new NumVector3(float.NaN, 0.0f, 0.0f);

    // Act
    PoiMarkersResult result = PoiMarkers.Collect(map);

    // Assert
    Assert.Empty(result.Markers);
    Assert.Contains("not finite", Assert.Single(result.Problems));
  }

  /// <summary>
  /// A piece that isn't made for a known entity is no point of interest; the realizer reports it if it is broken.
  /// </summary>
  /// <param name="source">What the piece was made for.</param>
  /// <param name="id">Id of that.</param>
  [Theory]
  [InlineData(EnPieceSource.Feature, 1)]
  [InlineData(EnPieceSource.Entity, 0)]
  [InlineData(EnPieceSource.Entity, 2)]
  public void IsPoi_NoKnownEntity_IsFalse(EnPieceSource source, int id)
  {
    // Arrange
    LilMap map = BuildMap(EnEntityKind.Spawn);
    map.Pieces[0].Source = new LilPieceSource(source, null, null, id);

    // Act + Assert
    Assert.False(PoiMarkers.IsPoi(map, map.Pieces[0]), "It is one.");
  }
}
