using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="PieceGrouping"/>.
/// </summary>
public sealed class PieceGroupingTests
{
  /// <summary>
  /// Creates a piece at a position in a space.
  /// </summary>
  /// <param name="spaceId">Space id.</param>
  /// <param name="position">Position, library frame.</param>
  /// <returns>The piece.</returns>
  private static LilPiece Piece(int spaceId, NumVector3 position) => new() { SpaceId = spaceId, Position = position };

  /// <summary>
  /// A piece's chunk is the chunk of the cell holding its position, rounding down (also below zero).
  /// </summary>
  [Fact]
  public void ChunkOf_UsesFlooredCell()
  {
    // Act + Assert: Positive and negative positions floor to their cell's chunk.
    Assert.Equal(LilSpace.ChunkKeyOf(new LilPoint(1, 2, 3)), PieceGrouping.ChunkOf(Piece(1, new NumVector3(1.9f, 2.1f, 3.5f))));
    Assert.Equal(LilSpace.ChunkKeyOf(new LilPoint(-1, 0, 0)), PieceGrouping.ChunkOf(Piece(1, new NumVector3(-0.5f, 0.0f, 0.0f))));
    Assert.NotEqual(PieceGrouping.ChunkOf(Piece(1, NumVector3.Zero)), PieceGrouping.ChunkOf(Piece(1, new NumVector3(-0.5f, 0.0f, 0.0f))));
  }

  /// <summary>
  /// Pieces are grouped by space and chunk, ordered by space then chunk key, indices in list order.
  /// </summary>
  [Fact]
  public void Group_SplitsBySpaceAndChunk_InOrder()
  {
    // Arrange: Two chunks in space 1 (given out of order) and one in space 2.
    LilPoint farChunk = LilSpace.ChunkKeyOf(LilSpace.ChunkBox(new LilPoint(1, 0, 0)).Min);
    NumVector3 farPosition = new(LilSpace.ChunkBox(farChunk).Min.X, 0, 0);
    var pieces = new List<LilPiece>
    {
      Piece(2, NumVector3.Zero),          // 0: space 2, origin chunk
      Piece(1, farPosition),              // 1: space 1, far chunk
      Piece(1, new NumVector3(0.5f)),     // 2: space 1, origin chunk
      Piece(1, new NumVector3(1.5f)),     // 3: space 1, origin chunk
    };

    // Act
    IReadOnlyList<PieceGroup> groups = PieceGrouping.Group(pieces);

    // Assert: Three groups, in space then chunk order.
    LilPoint origin = LilSpace.ChunkKeyOf(new LilPoint(0, 0, 0));
    Assert.Equal(3, groups.Count);
    Assert.Equal((1, origin), (groups[0].SpaceId, groups[0].ChunkKey));
    Assert.Equal([2, 3], groups[0].PieceIndices);
    Assert.Equal((1, farChunk), (groups[1].SpaceId, groups[1].ChunkKey));
    Assert.Equal([1], groups[1].PieceIndices);
    Assert.Equal((2, origin), (groups[2].SpaceId, groups[2].ChunkKey));
    Assert.Equal([0], groups[2].PieceIndices);
  }

  /// <summary>
  /// Layers go from the lowest base up, also from below zero; the pieces of each stay in list order, and none is lost.
  /// </summary>
  [Fact]
  public void Layers_OrderedByBase()
  {
    // Arrange: Pieces 1, 4, 6, 8 and 9 of a chunk, with these bases.
    var bases = new Dictionary<int, int> { [1] = 3, [4] = -1, [6] = 3, [8] = 0, [9] = -1 };
    var group = new PieceGroup(1, new LilPoint(0, 0, 0), [1, 4, 6, 8, 9]);

    // Act
    IReadOnlyList<PieceLayer> layers = PieceGrouping.Layers(group, index => bases[index]);

    // Assert
    Assert.Equal([-1, 0, 3], layers.Select(layer => layer.Base));
    Assert.Equal([[4, 9], [8], [1, 6]], layers.Select(layer => layer.PieceIndices));
  }

  /// <summary>
  /// No pieces give no groups.
  /// </summary>
  [Fact]
  public void Group_Empty_ReturnsEmpty()
  {
    // Act + Assert: Empty in, empty out.
    Assert.Empty(PieceGrouping.Group([]));
  }
}
