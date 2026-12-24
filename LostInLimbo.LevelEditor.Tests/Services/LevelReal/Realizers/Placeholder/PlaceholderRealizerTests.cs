using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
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
  /// <param name="map">Map whose openings it knows; null for none.</param>
  private static RealizerContext ThrowingContext(LilMap? map = null) => new(
    () => throw new InvalidOperationException("chunk entity created"),
    () => throw new InvalidOperationException("meshes requested"),
    () => throw new InvalidOperationException("materials requested"),
    TestCatalogs.Surfaces(),
    new Lazy<OpeningPieceIndex>(() => new OpeningPieceIndex(map ?? new LilMap(), TestCatalogs.Surfaces())));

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
  /// A panel, half panel or filler that can't be read is reported as broken with the reader's reason, without drawing anything.
  /// </summary>
  /// <param name="key">Key of an asset made of surfaces.</param>
  [Theory]
  [InlineData(TestCatalogs.PanelKey)]
  [InlineData(TestCatalogs.HalfPanelKey)]
  [InlineData(TestCatalogs.FillerKey)]
  public void RealizePiece_BrokenSurface_ReturnsBrokenWithProblem(string key)
  {
    // Arrange: Made for an entity.
    (LilMap map, _) = BuildMap(key);
    map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Entity, null, null, 1);
    var realizer = new PlaceholderRealizer();

    // Act
    PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], key);

    // Assert: Broken with the reader's reason.
    Assert.Equal(EnPieceOutcome.Broken, result.Outcome);
    Assert.Contains("source Entity", result.Problem);
  }

  /// <summary>
  /// Sound panels and half panels are drawn at once, which the context refuses.
  /// </summary>
  /// <param name="key">Key of an asset that suits a face.</param>
  [Theory]
  [InlineData(TestCatalogs.PanelKey)]
  [InlineData(TestCatalogs.ConcretePanelKey)]
  [InlineData(TestCatalogs.HalfPanelKey)]
  public void RealizePiece_SoundSurface_IsDrawn(string key)
  {
    // Arrange
    (LilMap map, _) = BuildMap(key);
    var realizer = new PlaceholderRealizer();

    // Act + Assert: Something is asked for.
    Assert.Throws<InvalidOperationException>(() => realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], key));
  }

  /// <summary>
  /// The pieces of doors and windows are drawn at once, which the context refuses. Made for something else, they are broken; a
  /// seam then isn't known yet.
  /// </summary>
  /// <param name="key">Key of an asset for openings.</param>
  /// <param name="elsewhere">Expected outcome of a piece made for a wall.</param>
  [Theory]
  [InlineData(TestCatalogs.DoorKey, EnPieceOutcome.Broken)]
  [InlineData(TestCatalogs.LiningKey, EnPieceOutcome.Broken)]
  [InlineData(TestCatalogs.ThresholdKey, EnPieceOutcome.Unknown)]
  public void RealizePiece_OpeningPiece_IsDrawnAtAnOpening(string key, EnPieceOutcome elsewhere)
  {
    // Arrange: A door with the piece, and the same piece on a wall.
    var doors = new OpeningMap();
    int opening = doors.AddBareOpening(new LilPoint(0, 0, 0));
    if (key != TestCatalogs.DoorKey) doors.AddPiece(opening, TestCatalogs.DoorKey, NumVector3.Zero);
    int index = doors.AddPiece(opening, key, NumVector3.Zero);
    (LilMap wall, _) = BuildMap(key);
    var realizer = new PlaceholderRealizer();

    // Act + Assert: Something is asked for.
    Assert.Throws<InvalidOperationException>(() => realizer.RealizePiece(ThrowingContext(doors.Map), doors.Map, index, doors.Map.Pieces[index], key));

    // Act + Assert: Not drawn.
    PieceRealization result = realizer.RealizePiece(ThrowingContext(wall), wall, 0, wall.Pieces[0], key);
    Assert.Equal(elsewhere, result.Outcome);
    if (elsewhere == EnPieceOutcome.Broken) Assert.Contains("not an opening", result.Problem);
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
