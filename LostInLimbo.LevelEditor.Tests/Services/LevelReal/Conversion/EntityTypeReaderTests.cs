using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="EntityTypeReader"/>: each failure branch on its own.
/// </summary>
public sealed class EntityTypeReaderTests
{
  /// <summary>Entity id used in problem texts.</summary>
  private const int EntityId = 7;

  /// <summary>Minimum corner of the test chair type's local box.</summary>
  private static readonly NumVector3 BoxMin = new(-0.25f, -0.25f, 0.0f);

  /// <summary>Maximum corner of the test chair type's local box.</summary>
  private static readonly NumVector3 BoxMax = new(0.25f, 0.25f, 0.9f);

  /// <summary>
  /// Builds a map with one chair entity type.
  /// </summary>
  /// <returns>The map and the type index.</returns>
  private static (LilMap Map, ushort Type) BuildMap()
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    ushort type = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.chair",
      Box = new(BoxMin, BoxMax),
      Occupancy = EnOccupancy.Body,
    });
    return (map, type);
  }

  /// <summary>
  /// A sound type yields its key and box.
  /// </summary>
  [Fact]
  public void TryRead_SoundType_ReadsKeyAndBox()
  {
    // Arrange
    (LilMap map, ushort type) = BuildMap();

    // Act
    bool ok = EntityTypeReader.TryRead(map, EntityId, type, out EntityTypeData? data, out string? problem);

    // Assert: Key, box and the type itself, no problem.
    Assert.True(ok, problem);
    Assert.NotNull(data);
    Assert.Equal("test.chair", data.Key);
    Assert.Equal(BoxMin, data.BoxMin);
    Assert.Equal(BoxMax, data.BoxMax);
    Assert.Same(map.EntityTypes[type], data.Type);
  }

  /// <summary>
  /// Type 0 (none) and a type past the table are rejected, naming the entity.
  /// </summary>
  /// <param name="pastEnd">Whether to use the index past the end instead of 0.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void TryRead_NoOrOutOfRangeType_ReportsProblem(bool pastEnd)
  {
    // Arrange
    (LilMap map, _) = BuildMap();
    ushort typeIndex = pastEnd ? (ushort)map.EntityTypes.Count : (ushort)0;

    // Act
    bool ok = EntityTypeReader.TryRead(map, EntityId, typeIndex, out EntityTypeData? data, out string? problem);

    // Assert: Rejected with a reason that names the entity.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains($"entity {EntityId}", problem);
    Assert.Contains("out of range", problem);
  }

  /// <summary>
  /// A type whose key points outside the string table is rejected.
  /// </summary>
  /// <param name="pastEnd">Whether to use the index past the end instead of -1.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void TryRead_BadKeyIndex_ReportsProblem(bool pastEnd)
  {
    // Arrange: Corrupt the key index after the type was added.
    (LilMap map, ushort type) = BuildMap();
    map.EntityTypes[type].Key = pastEnd ? map.Strings.Count : -1;

    // Act
    bool ok = EntityTypeReader.TryRead(map, EntityId, type, out EntityTypeData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("key index", problem);
  }

  /// <summary>
  /// A box that is flat (or inverted) along any axis is rejected.
  /// </summary>
  /// <param name="axis">Axis to flatten: 0 = X, 1 = Y, 2 = Z.</param>
  /// <param name="inverted">Whether to invert the box instead of flattening it.</param>
  [Theory]
  [InlineData(0, false)]
  [InlineData(1, false)]
  [InlineData(2, false)]
  [InlineData(2, true)]
  public void TryRead_EmptyBox_ReportsProblem(int axis, bool inverted)
  {
    // Arrange: Corrupt the box after the type was added.
    (LilMap map, ushort type) = BuildMap();
    LilEntityType entityType = map.EntityTypes[type];
    (NumVector3 min, NumVector3 max) = (entityType.Box.Min, entityType.Box.Max);
    float Corrupt(float lower) => inverted ? lower - 1.0f : lower;
    entityType.Box = new(min, axis switch
    {
      0 => max with { X = Corrupt(min.X) },
      1 => max with { Y = Corrupt(min.Y) },
      _ => max with { Z = Corrupt(min.Z) },
    });

    // Act
    bool ok = EntityTypeReader.TryRead(map, EntityId, type, out EntityTypeData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("empty box", problem);
  }

  /// <summary>
  /// A type without a box, as a damaged file may hold, is rejected.
  /// </summary>
  [Fact]
  public void TryRead_NoBox_ReportsProblem()
  {
    // Arrange: Take the box away after the type was added (null! on purpose: a file isn't bound by nullability).
    (LilMap map, ushort type) = BuildMap();
    map.EntityTypes[type].Box = null!;

    // Act
    bool ok = EntityTypeReader.TryRead(map, EntityId, type, out EntityTypeData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("no box", problem);
  }
}
