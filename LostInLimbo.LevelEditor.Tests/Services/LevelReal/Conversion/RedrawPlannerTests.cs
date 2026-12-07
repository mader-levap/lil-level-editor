using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="RedrawPlanner"/> on maps written through the library's public map editor, which
/// stamps chunk revisions the way generation does.
/// </summary>
public sealed class RedrawPlannerTests
{
  /// <summary>Run id of the drawn world in most tests.</summary>
  private const long RunId = 7;

  /// <summary>Key of every test piece (drawn as unknown; only the grouping matters here).</summary>
  private const string PieceKey = "test.piece";

  /// <summary>
  /// Position inside a chunk, offset from its minimum corner.
  /// </summary>
  /// <param name="chunk">Chunk key.</param>
  /// <param name="offset">Offset in metres from the chunk's minimum corner.</param>
  /// <returns>Library position.</returns>
  private static NumVector3 InChunk(LilPoint chunk, float offset = 0.5f)
  {
    LilPoint min = LilSpace.ChunkBox(chunk).Min;
    return new NumVector3(min.X + offset, min.Y + offset, min.Z + offset);
  }

  /// <summary>
  /// Adds a piece at a position (a one-cell Cells source under it).
  /// </summary>
  /// <param name="editor">Map editor.</param>
  /// <param name="spaceId">Space of the piece.</param>
  /// <param name="position">Library position.</param>
  private static void AddPiece(LevelMapEditor editor, int spaceId, NumVector3 position)
  {
    var cell = new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z));
    editor.AddPiece(new LilPieceSpec
    {
      Key = PieceKey,
      SpaceId = spaceId,
      Position = position,
      Source = new LilPieceSource(EnPieceSource.Cells, new LilBox(cell, new LilPoint(1, 1, 1)), null, 0),
    });
  }

  /// <summary>
  /// A map with one space and a realized piece in the origin chunk.
  /// </summary>
  /// <returns>The editor of the map.</returns>
  private static LevelMapEditor RealizedMap()
  {
    var editor = new LevelMapEditor(new LilMap(), worldSeed: 1);
    int space = editor.AddSpace();
    editor.BeginRevision();
    AddPiece(editor, space, InChunk(new LilPoint(0, 0, 0)));
    editor.MarkRealized();
    return editor;
  }

  /// <summary>
  /// What a consumer that drew this map shows.
  /// </summary>
  /// <param name="map">The drawn map.</param>
  /// <param name="runId">Run id of the drawn world.</param>
  /// <returns>Drawn level.</returns>
  private static DrawnLevel Drawn(LilMap map, long runId = RunId) =>
    new(runId, map.RealizedRevision, map.Pieces.Select(piece => piece.SpaceId).Distinct().ToArray());

  /// <summary>
  /// Nothing drawn, a loaded world (run id 0), another run, or a realized revision that went down: full redraw.
  /// </summary>
  [Fact]
  public void Plan_NewRunOrUnknownState_Full()
  {
    // Arrange: A realized map, drawn by run 7.
    LilMap map = RealizedMap().Map;
    DrawnLevel drawn = Drawn(map);

    // Act + Assert: Every case that cannot be compared is a full redraw.
    Assert.Equal(EnRedrawKind.Full, RedrawPlanner.Plan(null, RunId, map).Kind);
    Assert.Equal(EnRedrawKind.Full, RedrawPlanner.Plan(drawn, 0, map).Kind);
    Assert.Equal(EnRedrawKind.Full, RedrawPlanner.Plan(drawn with { RunId = 0 }, 0, map).Kind);
    Assert.Equal(EnRedrawKind.Full, RedrawPlanner.Plan(drawn, RunId + 1, map).Kind);
    Assert.Equal(EnRedrawKind.Full, RedrawPlanner.Plan(drawn with { RealizedRevision = map.RealizedRevision + 1 }, RunId, map).Kind);
  }

  /// <summary>
  /// The same realized revision means the pieces did not change, even when the map moved on to a new revision.
  /// </summary>
  [Fact]
  public void Plan_SameRealizedRevision_Nothing()
  {
    // Arrange: A drawn map; then a new revision begun without a realization (an areas-only step).
    LevelMapEditor editor = RealizedMap();
    DrawnLevel drawn = Drawn(editor.Map);
    editor.BeginRevision();

    // Act: Plan.
    RedrawPlan plan = RedrawPlanner.Plan(drawn, RunId, editor.Map);

    // Assert: Pieces kept.
    Assert.Equal(EnRedrawKind.Nothing, plan.Kind);
    Assert.Empty(plan.Chunks);
  }

  /// <summary>
  /// A later realization lists exactly the chunks it stamped, ordered by space then key, and no others.
  /// </summary>
  [Fact]
  public void Plan_LaterRealization_ListsStampedChunks()
  {
    // Arrange: A drawn map with a second space; then pieces added in two chunks of space 2 and one of space 1.
    LevelMapEditor editor = RealizedMap();
    int second = editor.AddSpace();
    DrawnLevel drawn = Drawn(editor.Map);
    var far = new LilPoint(1, 0, 0);
    var below = new LilPoint(0, -1, 0);
    editor.BeginRevision();
    AddPiece(editor, second, InChunk(far));
    AddPiece(editor, second, InChunk(below));
    AddPiece(editor, 1, InChunk(far));
    editor.MarkRealized();

    // Act: Plan.
    RedrawPlan plan = RedrawPlanner.Plan(drawn, RunId, editor.Map);

    // Assert: Partial; space 1's far chunk, then space 2's chunks by X, Y, Z; the untouched origin chunk is not listed.
    Assert.Equal(EnRedrawKind.Partial, plan.Kind);
    Assert.Equal([new SpaceChunk(1, far), new SpaceChunk(second, below), new SpaceChunk(second, far)], plan.Chunks);
    Assert.Empty(plan.RemovedSpaces);
  }

  /// <summary>
  /// A removed space is listed for dropping and its chunks are not planned.
  /// </summary>
  [Fact]
  public void Plan_RemovedSpace_Dropped()
  {
    // Arrange: A drawn map with a piece in space 2; then the space emptied and removed.
    LevelMapEditor editor = RealizedMap();
    int second = editor.AddSpace();
    editor.BeginRevision();
    AddPiece(editor, second, InChunk(new LilPoint(2, 0, 0)));
    editor.MarkRealized();
    DrawnLevel drawn = Drawn(editor.Map);
    editor.BeginRevision();
    editor.RemoveSpace(second);
    editor.MarkRealized();

    // Act: Plan.
    RedrawPlan plan = RedrawPlanner.Plan(drawn, RunId, editor.Map);

    // Assert: Space 2 dropped; nothing of it redrawn.
    Assert.Equal(EnRedrawKind.Partial, plan.Kind);
    Assert.Equal([second], plan.RemovedSpaces);
    Assert.DoesNotContain(plan.Chunks, chunk => chunk.SpaceId == second);
  }

  /// <summary>
  /// A consumer that keeps piece groups and redraws only the planned chunks ends up with exactly the map's groups after
  /// every realization (pieces added, moved across chunks, deleted).
  /// </summary>
  [Fact]
  public void Plan_ConsumerRedrawingPlannedChunks_MatchesAllPieces()
  {
    // Arrange: A drawn map and its groups.
    LevelMapEditor editor = RealizedMap();
    LilMap map = editor.Map;
    Dictionary<SpaceChunk, NumVector3[]> drawnGroups = Groups(map);
    DrawnLevel drawn = Drawn(map);
    var origin = new LilPoint(0, 0, 0);
    var east = new LilPoint(1, 0, 0);
    var up = new LilPoint(0, 0, 1);
    Action[] realizations =
    [
      () => AddPiece(editor, 1, InChunk(east)),
      () => { editor.RemovePieces(piece => PieceGrouping.ChunkOf(piece) == origin); AddPiece(editor, 1, InChunk(up)); },
      () => AddPiece(editor, 1, InChunk(east, 1.5f)),
      () => editor.RemovePieces(piece => PieceGrouping.ChunkOf(piece) == east),
      () => editor.ClearPieces(),
      () => AddPiece(editor, 1, InChunk(origin)),
    ];

    foreach ((Action write, int index) in realizations.Select((write, index) => (write, index)))
    {
      // Act: One realization; the consumer redraws only the planned chunks.
      editor.BeginRevision();
      write();
      editor.MarkRealized();
      RedrawPlan plan = RedrawPlanner.Plan(drawn, RunId, map);
      Dictionary<SpaceChunk, NumVector3[]> current = Groups(map);
      foreach (SpaceChunk chunk in plan.Chunks)
      {
        if (current.TryGetValue(chunk, out NumVector3[]? pieces)) drawnGroups[chunk] = pieces;
        else drawnGroups.Remove(chunk);
      }
      drawn = Drawn(map);

      // Assert: Partial, and the consumer's groups equal the map's.
      Assert.Equal(EnRedrawKind.Partial, plan.Kind);
      Assert.Equal(current.Keys.ToHashSet(), drawnGroups.Keys.ToHashSet());
      foreach ((SpaceChunk chunk, NumVector3[] pieces) in current)
      {
        Assert.True(pieces.SequenceEqual(drawnGroups[chunk]), $"Realization {index}: chunk {chunk} differs.");
      }
    }
  }

  /// <summary>
  /// Piece groups of a map by space chunk, each as its piece positions in list order (identifies the pieces).
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>Groups.</returns>
  private static Dictionary<SpaceChunk, NumVector3[]> Groups(LilMap map) =>
    PieceGrouping.Group(map.Pieces).ToDictionary(
      group => new SpaceChunk(group.SpaceId, group.ChunkKey),
      group => group.PieceIndices.Select(index => map.Pieces[index].Position).ToArray());
}
