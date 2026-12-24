using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="PlaceholderRealizer"/>: the paths that draw nothing, so no engine is needed. The
/// context's factories throw, which proves those paths never touch it.
/// </summary>
public sealed class PlaceholderRealizerTests
{
  /// <summary>The test face: the −Y face of cell (1, 2, 0).</summary>
  private static readonly LilFaceRef Face = new(new LilPoint(1, 2, 0), EnDimension.Y);

  /// <summary>
  /// Builds a map with one space and one piece of the given key on a closed wall face.
  /// </summary>
  /// <param name="key">Piece key.</param>
  /// <returns>The map and the space id.</returns>
  private static (LilMap Map, int SpaceId) BuildMap(string key)
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int spaceId = editor.AddSpace();
    ushort wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = "test.wall",
      Kind = EnBoundaryKind.Wall,
      Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight,
      Thickness = 0.15f,
    });
    editor.SetFace(spaceId, Face, new LilFace(wall, 0, 0, 0));
    editor.AddPiece(new LilPieceSpec
    {
      Key = key,
      SpaceId = spaceId,
      Position = new NumVector3(1, 2, 0),
      Rotation = NumQuaternion.Identity,
      Scale = NumVector3.One,
      Source = new LilPieceSource(EnPieceSource.Faces, null, LilFaceRect.FromFace(Face), 0),
    });
    return (map, spaceId);
  }

  /// <summary>
  /// A context that fails the test as soon as anything is created through it.
  /// </summary>
  /// <returns>The context.</returns>
  private static RealizerContext ThrowingContext() => new(
    () => throw new InvalidOperationException("chunk entity created"),
    () => throw new InvalidOperationException("meshes requested"),
    () => throw new InvalidOperationException("materials requested"),
    catalog: null);

  /// <summary>
  /// A key the placeholder does not know is reported as unknown, without drawing anything.
  /// </summary>
  [Fact]
  public void RealizePiece_UnknownKey_ReturnsUnknown()
  {
    // Arrange: A piece with a key outside the catalog.
    const string key = "test.unknown";
    (LilMap map, _) = BuildMap(key);
    var realizer = new PlaceholderRealizer();

    // Act
    PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], key);

    // Assert: Unknown, no kind, no problem.
    Assert.Equal(EnPieceOutcome.Unknown, result.Outcome);
    Assert.Null(result.Kind);
    Assert.Null(result.Problem);
  }

  /// <summary>
  /// A wall piece whose face has been opened is reported as broken with the reader's reason, without drawing anything.
  /// </summary>
  /// <param name="key">Face piece key: a thin or a thick wall, both drawn as face pieces.</param>
  [Theory]
  [InlineData("debug.geo.wall")]
  [InlineData("debug.geo.wall.thick")]
  public void RealizePiece_BrokenFacePiece_ReturnsBrokenWithProblem(string key)
  {
    // Arrange: Open the face after the piece was placed.
    (LilMap map, int spaceId) = BuildMap(key);
    new LevelMapEditor(map, 1L).SetFace(spaceId, Face, default);
    var realizer = new PlaceholderRealizer();

    // Act
    PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], key);

    // Assert: Broken with the reader's reason.
    Assert.Equal(EnPieceOutcome.Broken, result.Outcome);
    Assert.Contains("boundary type", result.Problem);
  }

  /// <summary>
  /// A staircase piece whose feature is gone, or that names a staircase over another kind of feature, is reported
  /// as broken without drawing anything.
  /// </summary>
  /// <param name="removed">Remove the feature (true) or turn it into a ramp (false).</param>
  /// <param name="expected">Expected part of the problem.</param>
  [Theory]
  [InlineData(true, "unknown or removed")]
  [InlineData(false, "is a Ramp")]
  public void RealizePiece_BrokenFeaturePiece_ReturnsBrokenWithProblem(bool removed, string expected)
  {
    // Arrange: The staircase map; break its feature.
    (LevelMapEditor editor, _, int featureId) = Conversion.FeaturePieceReaderTests.BuildMap();
    LilMap map = editor.Map;
    if (removed) map.Features[featureId - 1].Removed = true; // RemoveFeature would drop the piece too.
    else map.Features[featureId - 1].Kind = EnFeatureKind.Ramp;
    var realizer = new PlaceholderRealizer();

    // Act
    PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], DebugAssetCatalog.StairsStraightKey);

    // Assert: Broken with the reason.
    Assert.Equal(EnPieceOutcome.Broken, result.Outcome);
    Assert.Contains(expected, result.Problem);
  }

  /// <summary>
  /// A staircase shape the placeholder never emits stays unknown (its magenta box), even over a sound feature.
  /// </summary>
  [Fact]
  public void RealizePiece_UTurnStairsKey_ReturnsUnknown()
  {
    // Arrange: The staircase map.
    (LevelMapEditor editor, _, _) = Conversion.FeaturePieceReaderTests.BuildMap();
    LilMap map = editor.Map;
    var realizer = new PlaceholderRealizer();

    // Act
    PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], "debug.feat.stairs.uturn");

    // Assert: Unknown.
    Assert.Equal(EnPieceOutcome.Unknown, result.Outcome);
  }

  /// <summary>
  /// Finishing a chunk spawns nothing: the context would throw.
  /// </summary>
  [Fact]
  public void FinishChunk_TouchesNothing()
  {
    // Arrange
    var realizer = new PlaceholderRealizer();
    RealizerContext context = ThrowingContext();

    // Act
    realizer.FinishChunk(context);

    // Assert: No chunk entity.
    Assert.False(context.HasChunkEntity);
  }

  /// <summary>
  /// Finishing a draw with nothing drawn and no root, and clearing, need no engine.
  /// </summary>
  [Fact]
  public void FinishDrawAndClear_NothingDrawn_DoNotThrow()
  {
    // Arrange
    var realizer = new PlaceholderRealizer();

    // Act + Assert: Neither call needs a root or throws.
    realizer.FinishDraw(null, hasPieces: false);
    realizer.Clear();
  }
}
