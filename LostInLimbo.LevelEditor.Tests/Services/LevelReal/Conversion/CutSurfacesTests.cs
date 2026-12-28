using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="CutSurfaces"/>.
/// </summary>
public sealed class CutSurfacesTests
{
  /// <summary>Tolerance, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>The four narrow sides, which the library always hides on panels.</summary>
  private const EnPieceSides Narrow = EnPieceSides.MinX | EnPieceSides.MaxX | EnPieceSides.MinZ | EnPieceSides.MaxZ;

  /// <summary>Catalog of the pieces' assets.</summary>
  private static readonly ThmCatalog Catalog = TestCatalogs.Surfaces();

  /// <summary>Collects what closes a piece.</summary>
  /// <param name="map">Map.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <returns>Rectangles.</returns>
  private static List<LevelRectangle> Collect(LilMap map, int pieceIndex)
  {
    var result = new List<LevelRectangle>();
    LilPiece piece = map.Pieces[pieceIndex];
    CutSurfaces.Collect(map, piece, Catalog.Assets.Assets[map.Strings[piece.AssetKey]], result);
    return result;
  }

  /// <summary>Checks the only rectangle: the way it faces, and its corners in library axes.</summary>
  private static void AssertOnly(IReadOnlyList<LevelRectangle> rectangles, NumVector3 normal, NumVector3 min, NumVector3 max)
  {
    LevelRectangle rectangle = Assert.Single(rectangles);
    Assert.Equal(LevelCoordinates.ToStridePosition(normal), rectangle.Normal);
    Vector3 one = LevelCoordinates.ToStridePosition(min), other = LevelCoordinates.ToStridePosition(max);
    BoundingBox actual = rectangle.Bounds;
    Assert.True(Vector3.Distance(Vector3.Min(one, other), actual.Minimum) < Tolerance && Vector3.Distance(Vector3.Max(one, other), actual.Maximum) < Tolerance,
                $"Expected {min}..{max} in library axes, got {actual} in Stride's.");
  }

  /// <summary>
  /// A wall panel is closed just below its upper edge, over the whole thickness of the wall.
  /// </summary>
  /// <param name="axis">Normal of the wall.</param>
  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  public void Collect_WallPanel_ClosesTop(EnDimension axis)
  {
    // Arrange
    var map = new PanelMap();
    int piece = map.AddPanel(new LilPoint(2, 3, -1), axis, PanelMap.Facade, PanelMap.Facade, Narrow);

    // Act
    List<LevelRectangle> rectangles = Collect(map.Map, piece);

    // Assert: 5 mm below z = 0.
    float half = PanelMap.Thickness / 2.0f, top = -CutSurfaces.Inset;
    NumVector3 min = axis == EnDimension.X ? new(2.0f - half, 3.0f, top) : new(2.0f, 3.0f - half, top);
    NumVector3 max = axis == EnDimension.X ? new(2.0f + half, 4.0f, top) : new(3.0f, 3.0f + half, top);
    AssertOnly(rectangles, NumVector3.UnitZ, min, max);
  }

  /// <summary>
  /// Floors, panels whose upper edge is drawn anyway, walls one can see through and pieces that can't be converted get nothing.
  /// </summary>
  [Fact]
  public void Collect_NothingToClose_IsEmpty()
  {
    // Arrange
    var map = new PanelMap();
    int floor = map.AddPanel(new LilPoint(0, 0, 0), EnDimension.Z, PanelMap.Facade, PanelMap.Facade, Narrow);
    int open = map.AddPanel(new LilPoint(5, 0, 0), EnDimension.X, PanelMap.Facade, PanelMap.Facade);
    int broken = map.AddPanel(new LilPoint(9, 0, 0), EnDimension.X, PanelMap.Facade, PanelMap.Facade, Narrow);
    map.Map.Pieces[broken].Scale = new NumVector3(1.0f, float.NaN, 1.0f);
    int grate = map.AddPanel(new LilPoint(12, 0, 0), EnDimension.X, PanelMap.Facade, PanelMap.Facade, Narrow);
    ushort type = map.Editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = "test.grate", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = PanelMap.Thickness,
    });
    map.Editor.SetFace(1, new LilFaceRef(new LilPoint(12, 0, 0), EnDimension.X), new LilFace(type, 0, 0, 0));

    // Act + Assert
    Assert.All(new[] { floor, open, broken, grate }, piece => Assert.Empty(Collect(map.Map, piece)));
  }

  /// <summary>
  /// A half panel is closed at the top, from its surface to the middle of the wall, and at its back; one across the wall, which covers a free edge, not at all.
  /// </summary>
  /// <param name="isTowardPlus">Side of the wall it is on.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Collect_HalfPanel_ClosesItsHalf(bool isTowardPlus)
  {
    // Arrange: On the wall at y = 3, whose surfaces lie 0.1 m beside it.
    var map = new PanelMap();
    map.AddPanel(new LilPoint(2, 3, 0), EnDimension.Y, PanelMap.Facade, PanelMap.Facade);
    float surface = isTowardPlus ? 3.1f : 2.9f;
    int half = map.AddHalfPanel(new NumVector3(isTowardPlus ? 2.0f : 3.0f, surface, 0.0f), EnDimension.Y, isTowardPlus, 1.0f, 1.0f, PanelMap.Facade,
                                Narrow | EnPieceSides.MinY);
    int across = map.AddHalfPanel(new NumVector3(3.0f, 3.0f, 0.0f), EnDimension.X, true, 0.1f, 1.0f, PanelMap.Facade, Narrow);
    var wall = new LilPieceSource(EnPieceSource.Faces, null, new LilFaceRect(EnDimension.Y, 3, 2, 0, 1, 1), 0);
    map.Map.Pieces[half].Source = wall;
    map.Map.Pieces[across].Source = wall;

    // Act + Assert
    float top = 1.0f - CutSurfaces.Inset;
    List<LevelRectangle> rectangles = Collect(map.Map, half);
    AssertOnly([rectangles[0]], NumVector3.UnitZ, new NumVector3(2.0f, MathF.Min(surface, 3.0f), top), new NumVector3(3.0f, MathF.Max(surface, 3.0f), top));
    float side = isTowardPlus ? 1.0f : -1.0f, back = 3.0f + side * CutSurfaces.Inset;
    AssertOnly(rectangles[1..], -side * NumVector3.UnitY, new NumVector3(2.0f, back, 0.0f), new NumVector3(3.0f, back, 1.0f));
    Assert.Empty(Collect(map.Map, across));
  }

  /// <summary>
  /// A wall strip beside a door is closed at its sides and back too: it stays with the door when the wall beside it is hidden.
  /// </summary>
  [Fact]
  public void Collect_StripAtOpening_ClosesSidesToo()
  {
    // Arrange: A strip 0.2 m wide and 2 m high, to the left of a door at y = 3.
    var map = new OpeningMap();
    int opening = map.AddBareOpening(new LilPoint(2, 3, 0));
    int strip = map.AddPiece(opening, TestCatalogs.HalfPanelKey, new NumVector3(2.0f, 3.1f, 0.0f), scale: new NumVector3(0.2f, 1.0f, 2.0f));
    map.Map.Pieces[strip].HiddenSides = Narrow | EnPieceSides.MinY;

    // Act
    List<LevelRectangle> rectangles = Collect(map.Map, strip);

    // Assert: One at the top, two (one per meter) at each side and at the back, nothing below.
    Assert.Equal([(1, Vector3.UnitY), (2, -Vector3.UnitX), (2, Vector3.UnitX), (2, Vector3.UnitZ)],
                 rectangles.GroupBy(rectangle => rectangle.Normal).Select(group => (group.Count(), group.Key)));
    Assert.All(rectangles, rectangle =>
    {
      Assert.InRange(rectangle.Center.X, 2.0f + CutSurfaces.Inset - Tolerance, 2.2f - CutSurfaces.Inset + Tolerance);
      Assert.InRange(rectangle.Bounds.Maximum.Y, 0.0f, 2.0f + Tolerance);
      Assert.InRange(-rectangle.Bounds.Minimum.Z, 3.0f, 3.1f + Tolerance);
    });
  }

  /// <summary>
  /// A filler is closed at its hidden sides, except below.
  /// </summary>
  [Fact]
  public void Collect_Filler_ClosesHiddenSidesButTheLower()
  {
    // Arrange
    var map = new PanelMap();
    var min = new NumVector3(1.9f, 2.9f, 0.0f);
    int top = map.AddFiller(min, new NumVector3(0.2f, 0.2f, 1.0f), (PanelMap.Facade, PanelMap.Facade, PanelMap.Facade), EnPieceSides.MinZ | EnPieceSides.MaxZ);
    int all = map.AddFiller(min, new NumVector3(0.2f, 0.2f, 1.0f), (PanelMap.Facade, PanelMap.Facade, PanelMap.Facade),
                            Narrow | EnPieceSides.MinY | EnPieceSides.MaxY);

    // Act + Assert: Sides that are drawn stay where they are.
    float height = 1.0f - CutSurfaces.Inset;
    AssertOnly(Collect(map.Map, top), NumVector3.UnitZ, new NumVector3(1.9f, 2.9f, height), new NumVector3(2.1f, 3.1f, height));
    List<LevelRectangle> closed = Collect(map.Map, all);
    Assert.Equal(5, closed.Select(rectangle => rectangle.Normal).Distinct().Count());
    Assert.DoesNotContain(closed, rectangle => rectangle.Normal == -Vector3.UnitY);
  }
}
