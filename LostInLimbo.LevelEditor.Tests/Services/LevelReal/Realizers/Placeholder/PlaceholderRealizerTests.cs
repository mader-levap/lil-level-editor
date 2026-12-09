using LostInLimbo.LevelEditor.Services.LevelReal.Realizers;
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
    () => throw new InvalidOperationException("materials requested"));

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
  [Fact]
  public void RealizePiece_BrokenFacePiece_ReturnsBrokenWithProblem()
  {
    // Arrange: Open the face after the piece was placed.
    (LilMap map, int spaceId) = BuildMap(DebugAssetCatalog.WallKey);
    new LevelMapEditor(map, 1L).SetFace(spaceId, Face, default);
    var realizer = new PlaceholderRealizer();

    // Act
    PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], DebugAssetCatalog.WallKey);

    // Assert: Broken with the reader's reason.
    Assert.Equal(EnPieceOutcome.Broken, result.Outcome);
    Assert.Contains("boundary type", result.Problem);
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
