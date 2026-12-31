using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="PieceBoxes"/>.
/// </summary>
public sealed class PieceBoxesTests
{
  /// <summary>
  /// Asks <see cref="PlaceholderRealizer"/> whether it draws a piece. The context refuses to create anything, so a piece that is drawn throws.
  /// </summary>
  /// <param name="world">World of the piece.</param>
  /// <param name="openings">Index of its openings.</param>
  /// <param name="index">Index of the piece.</param>
  /// <returns>True when something of it is drawn.</returns>
  private static bool IsDrawn(LilWorld world, OpeningPieceIndex openings, int index)
  {
    var context = new RealizerContext(
      () => throw new NotSupportedException(), () => throw new NotSupportedException(), () => throw new NotSupportedException(),
      () => throw new NotSupportedException(), world.Meta.Catalog, new Lazy<OpeningPieceIndex>(openings));
    LilPiece piece = world.Map.Pieces[index];
    try
    {
      return new PlaceholderRealizer().RealizePiece(context, world.Map, index, piece, PieceKeys.Resolve(world.Map, piece)).Outcome != EnPieceOutcome.Broken;
    }
    catch (NotSupportedException)
    {
      return true;
    }
  }

  /// <summary>
  /// Every piece that is drawn has boxes, whatever its kind, and one that is broken has none. A kind that is forgotten here would let the
  /// view through walls.
  /// </summary>
  [Fact]
  public void Of_GeneratedRooms_AsManyAsAreDrawn()
  {
    // Arrange: The kinds to meet. Only some rooms have dressings, so these are left out here, see below. A moving part of an entity is
    // no piece at all. Other kinds are missing in some rooms too, so rooms are made until each was met.
    const int leastRooms = 4;
    const int mostRooms = 200;
    HashSet<EnThmAssetKind> missing = [.. Enum.GetValues<EnThmAssetKind>().Except([EnThmAssetKind.None, EnThmAssetKind.EntityPart, EnThmAssetKind.Dressing])];

    for (int seed = 0; seed < leastRooms || (missing.Count > 0 && seed < mostRooms); seed++)
    {
      LilWorld world = GeneratedRooms.Steps($"boxes-{seed}").Last();
      LilMap map = world.Map;
      ThmCatalog catalog = world.Meta.Catalog!;
      var openings = new OpeningPieceIndex(map, catalog);
      for (int index = 0; index < map.Pieces.Count; index++)
      {
        if (PoiMarkers.IsPoi(map, map.Pieces[index])) continue; // drawn by the overlay

        // Act
        IReadOnlyList<LevelBox> boxes = PieceBoxes.Of(map, catalog, openings, index);

        // Assert
        string key = PieceKeys.Resolve(map, map.Pieces[index]);
        Assert.True(boxes.Count > 0 == IsDrawn(world, openings, index), $"seed {seed}, piece {index} ({key}): {boxes.Count} boxes.");
        missing.Remove(catalog.Assets.Assets[key].Kind);
      }
    }

    // Assert: Nothing was missed because no room had it.
    Assert.Empty(missing);
  }

  /// <summary>
  /// A dressing, such as the lock on a door, is a box.
  /// </summary>
  [Fact]
  public void Of_Dressing_IsItsBox()
  {
    // Arrange
    var map = new OpeningMap();
    int opening = map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), kind: EnOpeningKind.Doorway).Id;
    int index = map.AddPiece(opening, TestCatalogs.LockKey, System.Numerics.Vector3.Zero);
    Assert.True(BoxLayout.TryLayout(map.Map, map.Index(), index, map.AssetOf(index), out PieceShape? shape, out string? problem), problem);

    // Act + Assert
    Assert.Equal(shape.Boxes.Select(box => box.ToStride(map.Map.Pieces[index])), PieceBoxes.Of(map.Map, map.Catalog, map.Index(), index));
  }

  /// <summary>
  /// A sphere takes the cube around it in the middle of its box: a marker on a door, whichever side it looks to, and a thing.
  /// </summary>
  [Fact]
  public void Of_Sphere_IsTheCubeAroundIt()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialShape.ShapeParameter, MaterialShape.Sphere));
    LilMap thing = EntityPieceReaderTests.BuildMap().Map;
    var cases = new List<(LilMap Map, int Index)> { (thing, 0) };
    foreach (bool isTowardPlus in new[] { false, true })
    {
      var door = new OpeningMap();
      int opening = door.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), isTowardPlus: isTowardPlus, kind: EnOpeningKind.Doorway).Id;
      cases.Add((door.Map, door.AddPiece(opening, TestCatalogs.LockKey, new System.Numerics.Vector3(0.1f, 0.2f, 0.3f),
                                         System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitZ, isTowardPlus ? MathF.PI : 0))));
    }

    foreach ((LilMap map, int index) in cases)
    {
      var openings = new OpeningPieceIndex(map, catalog);
      LevelBox box = Assert.Single(PieceBoxes.Of(map, TestCatalogs.Surfaces(), openings, index));

      // Act
      LevelBox sphere = Assert.Single(PieceBoxes.Of(map, catalog, openings, index));

      // Assert
      Assert.Equal((box.Center, box.Rotation), (sphere.Center, sphere.Rotation));
      Assert.Equal(new Vector3(new[] { box.Scale.X, box.Scale.Y, box.Scale.Z }.Min()), sphere.Scale);
    }
  }

  /// <summary>
  /// The boxes of a window or casement leave out its glass, so one can look through.
  /// </summary>
  /// <param name="key">Asset of the window.</param>
  /// <param name="part">Number of the piece with glass.</param>
  /// <param name="beyond">How far from the edge of the pane the frame is hit, meters.</param>
  [Theory]
  [InlineData(TestCatalogs.WindowKey, 0, 0.01f)]
  [InlineData(TestCatalogs.CasementWindowKey, 1, -0.01f)]
  public void Of_Window_GlassIsFree(string key, int part, float beyond)
  {
    // Arrange: A window in the plane y = 0 above cell (0, 0, 0), with a frame of 5 cm or more around.
    var map = new OpeningMap();
    int index = map.AddOpening(key, new LilPoint(0, 0, 0), kind: EnOpeningKind.Window).Pieces[part];
    Assert.True(BoxLayout.TryLayout(map.Map, map.Index(), index, map.AssetOf(index), out PieceShape? shape, out _));
    LevelBox glass = shape.Glass!.ToStride(map.Map.Pieces[index]);

    // Act
    SightBox[] boxes = PieceBoxes.Of(map.Map, map.Catalog, map.Index(), index).Select(box => new SightBox(box)).ToArray();

    // Assert: A line through the middle of the glass is free, one through the frame isn't.
    Vector3 across = Vector3.Transform(Vector3.UnitZ, glass.Rotation), beside = Vector3.Transform(Vector3.UnitX, glass.Rotation) * (glass.Scale.X / 2 + beyond);
    Assert.NotEmpty(boxes);
    Assert.DoesNotContain(boxes, box => box.EntryOf(glass.Center - across, glass.Center + across) != null);
    Assert.Contains(boxes, box => box.EntryOf(glass.Center + beside - across, glass.Center + beside + across) != null);
  }

  /// <summary>
  /// An unknown piece is drawn as an error box and hides what is behind it. So does every piece of a world without a catalog.
  /// </summary>
  [Fact]
  public void Of_UnknownPiece_IsItsErrorBox()
  {
    // Arrange
    var map = new OpeningMap();
    int index = map.AddPiece(map.AddBareOpening(new LilPoint(0, 0, 0)), "test.unknown", System.Numerics.Vector3.Zero);

    // Act + Assert
    LevelBox expected = UnknownPieceLayout.Layout(map.Map, map.Map.Pieces[index]);
    Assert.Equal([expected], PieceBoxes.Of(map.Map, map.Catalog, map.Index(), index));
    Assert.Equal([expected], PieceBoxes.Of(map.Map, null, map.Index(), index));
  }

  /// <summary>
  /// A piece whose place makes no sense isn't drawn and has no boxes.
  /// </summary>
  [Fact]
  public void Of_BrokenTransform_IsEmpty()
  {
    // Arrange
    var map = new OpeningMap();
    int index = map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), kind: EnOpeningKind.Doorway).Pieces[0];
    map.Map.Pieces[index].Position = new System.Numerics.Vector3(float.NaN, 0, 0);

    // Act + Assert
    Assert.Empty(PieceBoxes.Of(map.Map, map.Catalog, map.Index(), index));
  }
}
