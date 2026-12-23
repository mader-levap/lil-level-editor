using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="EntityPieceReader"/> on maps built with the library's map editor.
/// </summary>
public sealed class EntityPieceReaderTests
{
  /// <summary>Minimum corner of the test chair type's local box.</summary>
  private static readonly NumVector3 BoxMin = new(-0.25f, -0.25f, 0.0f);

  /// <summary>Maximum corner of the test chair type's local box.</summary>
  private static readonly NumVector3 BoxMax = new(0.25f, 0.25f, 0.9f);

  /// <summary>
  /// Builds a map with one chair entity and its piece.
  /// </summary>
  /// <param name="surfaces">Surfaces of the chair type; null for none.</param>
  /// <returns>The map and the entity id.</returns>
  private static (LilMap Map, int EntityId) BuildMap(IReadOnlyList<LilEntitySurface>? surfaces = null)
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int spaceId = editor.AddSpace();
    ushort type = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = DebugAssetCatalog.ChairKey,
      BoxMin = BoxMin,
      BoxMax = BoxMax,
      Occupancy = EnOccupancy.Body,
      Surfaces = surfaces ?? [],
    });

    // Entities must stand in cells owned by an area.
    int areaId = editor.AddArea(new LilAreaSpec { SpaceId = spaceId });
    editor.SetOwner(spaceId, new LilPoint(0, 0, 0), areaId);

    var position = new NumVector3(0.5f, 0.5f, 0.0f);
    int entityId = editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop,
      Type = type,
      SpaceId = spaceId,
      Position = position,
      Rotation = NumQuaternion.Identity,
      Anchor = new LilPoint(0, 0, 0),
      Mount = EnMount.None,
    });
    editor.AddPiece(new LilPieceSpec
    {
      Key = DebugAssetCatalog.ChairKey,
      SpaceId = spaceId,
      Position = position,
      Rotation = NumQuaternion.Identity,
      Scale = NumVector3.One,
      Source = new LilPieceSource(EnPieceSource.Entity, null, null, entityId),
    });
    return (map, entityId);
  }

  /// <summary>
  /// A sound entity piece yields its entity id, type key and box.
  /// </summary>
  [Fact]
  public void TryRead_SoundPiece_ReadsEntity()
  {
    // Arrange
    (LilMap map, int entityId) = BuildMap();

    // Act
    bool ok = EntityPieceReader.TryRead(map, map.Pieces[0], out EntityPieceData? data, out string? problem);

    // Assert: Everything read, no problem.
    Assert.True(ok, problem);
    Assert.NotNull(data);
    Assert.Equal((entityId, DebugAssetCatalog.ChairKey, BoxMin, BoxMax), (data.EntityId, data.TypeKey, data.BoxMin, data.BoxMax));
    Assert.Empty(data.Surfaces);
  }

  /// <summary>
  /// The surfaces of the entity's type reach the piece data, in order.
  /// </summary>
  [Fact]
  public void TryRead_TypeWithSurfaces_ReadsThem()
  {
    // Arrange: The chair with a seat surface and a 0.1 m high compartment under it.
    LilEntitySurface[] surfaces =
    [
      new(new NumVector3(-0.25f, -0.25f, 0.45f), new NumVector3(0.25f, 0.25f, 0.45f)),
      new(new NumVector3(-0.2f, -0.2f, 0.2f), new NumVector3(0.2f, 0.2f, 0.3f)),
    ];
    (LilMap map, _) = BuildMap(surfaces);

    // Act
    bool ok = EntityPieceReader.TryRead(map, map.Pieces[0], out EntityPieceData? data, out string? problem);

    // Assert: Both surfaces, in the type's order.
    Assert.True(ok, problem);
    Assert.NotNull(data);
    Assert.Equal(surfaces, data.Surfaces);
  }

  /// <summary>
  /// A piece pointing at an unknown entity is reported.
  /// </summary>
  [Fact]
  public void TryRead_UnknownEntity_ReportsProblem()
  {
    // Arrange
    (LilMap map, _) = BuildMap();
    map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Entity, null, null, 99);

    // Act
    bool ok = EntityPieceReader.TryRead(map, map.Pieces[0], out EntityPieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("entity 99", problem);
  }

  /// <summary>
  /// A piece whose source is not an entity is reported.
  /// </summary>
  [Fact]
  public void TryRead_NotAnEntitySource_ReportsProblem()
  {
    // Arrange
    (LilMap map, _) = BuildMap();
    map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Opening, null, null, 1);

    // Act
    bool ok = EntityPieceReader.TryRead(map, map.Pieces[0], out _, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Contains("not an entity", problem);
  }
}
