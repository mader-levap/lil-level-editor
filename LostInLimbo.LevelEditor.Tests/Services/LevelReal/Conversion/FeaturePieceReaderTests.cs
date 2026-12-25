using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="FeaturePieceReader"/> on maps built with the library's map editor.
/// </summary>
public sealed class FeaturePieceReaderTests
{
  /// <summary>Scale of the staircase piece: 1 wide, 5 long, a 3 m rise.</summary>
  private static readonly NumVector3 StairsScale = new(1, 5, 3);

  /// <summary>Asset of the staircase: a unit box with its pivot at the foot.</summary>
  private static readonly ThmAsset Stairs = TestCatalogs.Surfaces().Assets.Assets[TestCatalogs.StairsKey];

  /// <summary>
  /// Builds a map with one owned room, a Straight staircase 1 × 5 × 4 heading N from the origin, and its piece.
  /// </summary>
  /// <returns>The editor, the space id and the feature id.</returns>
  internal static (LevelMapEditor Editor, int SpaceId, int FeatureId) BuildMap()
  {
    var editor = new LevelMapEditor(new LilMap(), 1L);
    int spaceId = editor.AddSpace();
    int areaId = editor.AddArea(new LilAreaSpec { SpaceId = spaceId });
    editor.FillOwners(spaceId, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 7, 4)), areaId);
    int featureId = editor.AddFeature(new LilFeatureSpec
    {
      SpaceId = spaceId,
      Kind = EnFeatureKind.Stairs,
      Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 5, 4)),
      Direction = EnDir.N,
      Shape = EnFeatureShape.Straight,
    });
    editor.AddPiece(new LilPieceSpec
    {
      Key = TestCatalogs.StairsKey,
      SpaceId = spaceId,
      Position = new NumVector3(0.5f, 0, 0),
      Rotation = NumQuaternion.Identity,
      Scale = StairsScale,
      Source = new LilPieceSource(EnPieceSource.Feature, null, null, featureId),
    });
    return (editor, spaceId, featureId);
  }

  /// <summary>
  /// A sound feature piece yields its feature's id, kind and shape, its asset's box at its scale, and its material.
  /// </summary>
  [Fact]
  public void TryRead_SoundPiece_ReadsFeature()
  {
    // Arrange
    (LevelMapEditor editor, _, int featureId) = BuildMap();
    LilMap map = editor.Map;

    // Act
    bool ok = FeaturePieceReader.TryRead(map, map.Pieces[0], Stairs, out FeaturePieceData? data, out string? problem);

    // Assert: Everything read, no problem.
    Assert.True(ok, problem);
    Assert.Equal(new FeaturePieceData(featureId, EnFeatureKind.Stairs, EnFeatureShape.Straight, new PieceBox(new NumVector3(-0.5f, 0, 0), new NumVector3(0.5f, 5, 3)), TestCatalogs.Wood), data);
    Assert.Equal((StairsScale, new NumVector3(0.5f, 0, 0)), (data!.Size, data.FootOf(map.Pieces[0])));
  }

  /// <summary>
  /// What a feature is drawn as follows from its kind and shape in the map.
  /// </summary>
  /// <param name="kind">Kind.</param>
  /// <param name="shape">Shape.</param>
  /// <param name="isStairs">Whether it is drawn as steps.</param>
  /// <param name="isLadder">Whether it is drawn with rungs.</param>
  [Theory]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Straight, true, false)]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.UTurn, false, false)]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Spiral, false, false)]
  [InlineData(EnFeatureKind.Ladder, EnFeatureShape.None, false, true)]
  [InlineData(EnFeatureKind.Ramp, EnFeatureShape.None, false, false)]
  [InlineData(EnFeatureKind.Rope, EnFeatureShape.None, false, false)]
  public void TryRead_AnyFeature_TellsWhatItIsDrawnAs(EnFeatureKind kind, EnFeatureShape shape, bool isStairs, bool isLadder)
  {
    // Arrange
    (LevelMapEditor editor, _, int featureId) = BuildMap();
    LilFeature feature = editor.Map.Features[featureId - 1];
    (feature.Kind, feature.Shape) = (kind, shape);

    // Act
    bool ok = FeaturePieceReader.TryRead(editor.Map, editor.Map.Pieces[0], Stairs, out FeaturePieceData? data, out string? problem);

    // Assert
    Assert.True(ok, problem);
    Assert.Equal((isStairs, isLadder), (data!.IsStraightStairs, data.IsLadder));
  }

  /// <summary>
  /// A piece whose source is not a feature is reported.
  /// </summary>
  [Fact]
  public void TryRead_NotAFeatureSource_ReportsProblem()
  {
    // Arrange
    (LevelMapEditor editor, _, _) = BuildMap();
    LilMap map = editor.Map;
    map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Entity, null, null, 1);

    // Act
    bool ok = FeaturePieceReader.TryRead(map, map.Pieces[0], Stairs, out FeaturePieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok, "An entity source was read as a feature.");
    Assert.Null(data);
    Assert.Contains("not a feature", problem);
  }

  /// <summary>
  /// A piece pointing at an unknown or a removed feature is reported.
  /// </summary>
  /// <param name="removed">Remove the feature (true) or point at an unknown id (false).</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void TryRead_UnknownOrRemovedFeature_ReportsProblem(bool removed)
  {
    // Arrange
    (LevelMapEditor editor, _, int featureId) = BuildMap();
    LilMap map = editor.Map;
    if (removed) map.Features[featureId - 1].Removed = true; // RemoveFeature would drop the piece too.
    else map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Feature, null, null, 99);

    // Act
    bool ok = FeaturePieceReader.TryRead(map, map.Pieces[0], Stairs, out _, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok, "A missing feature was read.");
    Assert.Contains("unknown or removed", problem);
  }

  /// <summary>
  /// A piece in another space than its feature is reported.
  /// </summary>
  [Fact]
  public void TryRead_OtherSpace_ReportsProblem()
  {
    // Arrange: A second space; move the piece there.
    (LevelMapEditor editor, _, _) = BuildMap();
    LilMap map = editor.Map;
    int other = editor.AddSpace();
    map.Pieces[0].SpaceId = other;

    // Act
    bool ok = FeaturePieceReader.TryRead(map, map.Pieces[0], Stairs, out _, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok, "A piece in another space was read.");
    Assert.Contains($"the piece in space {other}", problem);
  }

  /// <summary>
  /// A scale with a zero, negative or non-finite component is reported, not handed to the layouts (which would throw).
  /// </summary>
  /// <param name="rise">Corrupt rise (scale Z).</param>
  [Theory]
  [InlineData(0.0f)]
  [InlineData(-1.0f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void TryRead_BadScale_ReportsProblem(float rise)
  {
    // Arrange
    (LevelMapEditor editor, _, _) = BuildMap();
    LilMap map = editor.Map;
    map.Pieces[0].Scale = StairsScale with { Z = rise };

    // Act
    bool ok = FeaturePieceReader.TryRead(map, map.Pieces[0], Stairs, out _, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok, $"Rise {rise} was read.");
    Assert.Contains("scale", problem);
  }

  /// <summary>
  /// The foot is the middle of the box's lower −Y edge, turned with the piece, wherever the pivot is; a variant changes the
  /// material.
  /// </summary>
  [Fact]
  public void TryRead_PivotAtACornerTurnedInAnotherLook_FindsFootAndMaterial()
  {
    // Arrange: The ramp's box is 2 × 4 × 0.5 m from its pivot; a quarter turn takes its width along +Y.
    LilMap map = BuildMap().Editor.Map;
    LilPiece piece = map.Pieces[0];
    (piece.Scale, piece.Rotation, piece.Variant) = (new NumVector3(1, 2, 3), NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2), 1);

    // Act
    bool ok = FeaturePieceReader.TryRead(map, piece, TestCatalogs.Surfaces().Assets.Assets[TestCatalogs.RampKey], out FeaturePieceData? data, out string? problem);

    // Assert
    Assert.True(ok, problem);
    Assert.Equal((new PieceBox(NumVector3.Zero, new NumVector3(2, 8, 1.5f)), TestCatalogs.Concrete), (data!.Box, data.Material));
    Assert.True(NumVector3.Distance(new NumVector3(0.5f, 1, 0), data.FootOf(piece)) < 1e-5f, $"Foot at {data.FootOf(piece)}.");
  }

  /// <summary>
  /// An asset without a box, one whose box makes no sense and a look it lacks are reported: catalogs of loaded worlds are never
  /// checked.
  /// </summary>
  [Fact]
  public void TryRead_BadAsset_ReportsProblem()
  {
    // Arrange
    LilMap map = BuildMap().Editor.Map;
    LilPiece other = map.Pieces[0] with { Variant = 2 };

    foreach ((LilPiece piece, ThmAsset asset, string expected) in new[]
             {
               (map.Pieces[0], Stairs with { BoxMin = null, BoxMax = null }, "has no box"), (map.Pieces[0], Stairs with { BoxMax = NumVector3.Zero }, "makes no sense"), (other, Stairs, "look 2"),
             })
    {
      // Act + Assert
      Assert.False(FeaturePieceReader.TryRead(map, piece, asset, out _, out string? problem), $"Read in spite of: {expected}.");
      Assert.Contains(expected, problem);
    }
  }
}
