using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="OverlayChunkPlan"/> on maps built with the library's map editor. Chunks are
/// 16 × 16 × 4 cells.
/// </summary>
public sealed class OverlayChunkPlanTests
{
  /// <summary>
  /// A map with two spaces whose areas own some cells (which changes the cells' chunks).
  /// </summary>
  /// <param name="Map">The map.</param>
  /// <param name="SpaceA">Id of the first space.</param>
  /// <param name="SpaceB">Id of the second space.</param>
  private sealed record TestMap(LilMap Map, int SpaceA, int SpaceB);

  /// <summary>
  /// Builds two spaces: A owns cells (0,0,0) and (17,0,0) (chunks (0,0,0) and (1,0,0)); B owns (-1,0,0) (chunk (-1,0,0)).
  /// </summary>
  /// <returns>The map and the space ids.</returns>
  private static TestMap BuildMap()
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int spaceA = editor.AddSpace();
    int spaceB = editor.AddSpace();
    int areaA = editor.AddArea(new LilAreaSpec { SpaceId = spaceA });
    int areaB = editor.AddArea(new LilAreaSpec { SpaceId = spaceB });
    editor.SetOwner(spaceA, new LilPoint(0, 0, 0), areaA);
    editor.SetOwner(spaceA, new LilPoint(17, 0, 0), areaA);
    editor.SetOwner(spaceB, new LilPoint(-1, 0, 0), areaB);
    return new TestMap(map, spaceA, spaceB);
  }

  /// <summary>
  /// A reservation box starting at a cell and running <paramref name="lengthX"/> cells along X, one cell deep and high.
  /// </summary>
  /// <param name="spaceId">Space id.</param>
  /// <param name="entityId">Entity id.</param>
  /// <param name="firstCell">Minimum cell.</param>
  /// <param name="lengthX">Length along X, meters.</param>
  /// <returns>The box.</returns>
  private static ReservedBox Box(int spaceId, int entityId, LilPoint firstCell, float lengthX)
  {
    var min = new System.Numerics.Vector3(firstCell.X, firstCell.Y, firstCell.Z);
    return new ReservedBox(spaceId, entityId, "reserve.test", firstCell, min, min + new System.Numerics.Vector3(lengthX, 1.0f, 1.0f));
  }

  /// <summary>
  /// Projects chunks to comparable tuples.
  /// </summary>
  /// <param name="chunks">Chunks.</param>
  /// <returns>(space id, X, Y, Z) per chunk.</returns>
  private static (int, int, int, int)[] Keys(IReadOnlyList<OverlayChunk> chunks) =>
    chunks.Select(chunk => (chunk.SpaceId, chunk.ChunkKey.X, chunk.ChunkKey.Y, chunk.ChunkKey.Z)).ToArray();

  /// <summary>
  /// Changed chunks of live spaces are drawn even without reservation boxes, each once, sorted by space then key.
  /// </summary>
  [Fact]
  public void Collect_ChangedChunks_SortedBySpaceThenKey()
  {
    // Arrange
    TestMap test = BuildMap();

    // Act
    IReadOnlyList<OverlayChunk> chunks = OverlayChunkPlan.Collect(test.Map, []);

    // Assert: Every changed chunk once, no boxes, in deterministic order.
    (int, int, int, int)[] expected = new[]
      {
        (test.SpaceA, 0, 0, 0), (test.SpaceA, 1, 0, 0), (test.SpaceB, -1, 0, 0),
      }
      .OrderBy(key => key.Item1).ThenBy(key => key.Item2).ThenBy(key => key.Item3).ThenBy(key => key.Item4)
      .ToArray();
    Assert.Equal(expected, Keys(chunks));
    Assert.All(chunks, chunk => Assert.Empty(chunk.Boxes));
  }

  /// <summary>
  /// Reservation boxes join the changed chunk of their first cell, or add a chunk of their own; boxes in a chunk keep
  /// their given order. A box reaching into the next chunk is filed once, under its first cell's chunk.
  /// </summary>
  [Fact]
  public void Collect_ReservedBoxes_JoinOrAddChunks()
  {
    // Arrange: Two boxes from A's chunk (0,0,0), given in reverse order (the second reaching into chunk (1,0,0)), and
    // one in A's untouched chunk (0,0,1).
    TestMap test = BuildMap();
    var second = Box(test.SpaceA, 2, new LilPoint(15, 3, 0), 2.0f);
    var first = Box(test.SpaceA, 1, new LilPoint(1, 1, 0), 1.0f);
    var upper = Box(test.SpaceA, 3, new LilPoint(0, 0, 5), 1.0f);

    // Act
    IReadOnlyList<OverlayChunk> chunks = OverlayChunkPlan.Collect(test.Map, [second, upper, first]);

    // Assert: Chunk (0,0,0) holds both boxes in input order; chunk (0,0,1) was added; nothing else gained boxes.
    OverlayChunk origin = chunks.Single(chunk => chunk.SpaceId == test.SpaceA && chunk.ChunkKey == new LilPoint(0, 0, 0));
    Assert.Equal([second, first], origin.Boxes);
    OverlayChunk added = chunks.Single(chunk => chunk.SpaceId == test.SpaceA && chunk.ChunkKey == new LilPoint(0, 0, 1));
    Assert.Equal([upper], added.Boxes);
    Assert.Equal(4, chunks.Count);
    Assert.Equal(3, chunks.Sum(chunk => chunk.Boxes.Count));
  }

  /// <summary>
  /// A removed space adds no chunks of its own, but a reservation box in it still adds its chunk.
  /// </summary>
  [Fact]
  public void Collect_RemovedSpace_OnlyReservedChunks()
  {
    // Arrange: Remove space B; one reservation box stays in it.
    TestMap test = BuildMap();
    test.Map.Spaces.Single(space => space.Id == test.SpaceB).Removed = true;
    var cell = Box(test.SpaceB, 1, new LilPoint(-1, -1, 0), 1.0f);

    // Act
    IReadOnlyList<OverlayChunk> withoutCell = OverlayChunkPlan.Collect(test.Map, []);
    IReadOnlyList<OverlayChunk> withCell = OverlayChunkPlan.Collect(test.Map, [cell]);

    // Assert: Without the box B has no chunk; with it, only the box's own.
    Assert.DoesNotContain(withoutCell, chunk => chunk.SpaceId == test.SpaceB);
    OverlayChunk chunkB = Assert.Single(withCell, chunk => chunk.SpaceId == test.SpaceB);
    Assert.Equal(new LilPoint(-1, -1, 0), chunkB.ChunkKey);
    Assert.Equal([cell], chunkB.Boxes);
  }

  /// <summary>
  /// An empty map without reservation boxes has no overlay chunks.
  /// </summary>
  [Fact]
  public void Collect_EmptyMap_Empty()
  {
    // Act + Assert: No chunks.
    Assert.Empty(OverlayChunkPlan.Collect(new LilMap(), []));
  }
}
