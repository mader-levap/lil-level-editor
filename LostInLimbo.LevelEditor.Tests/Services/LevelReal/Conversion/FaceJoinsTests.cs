using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="FaceJoins"/> on maps built with the library's map editor.
/// </summary>
public sealed class FaceJoinsTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-6f;

  /// <summary>Thickness of the thin wall type.</summary>
  private const float WallThickness = 0.2f;

  /// <summary>Thickness of the thick wall type.</summary>
  private const float ThickWallThickness = 0.4f;

  /// <summary>Thickness of the slab type.</summary>
  private const float SlabThickness = 0.3f;

  /// <summary>The X wall on plane x = 0 at cell (0, 0, 0).</summary>
  private static readonly LilFaceRef WallX = new(new LilPoint(0, 0, 0), EnDimension.X);

  /// <summary>The Y wall on plane y = 0 at cell (0, 0, 0).</summary>
  private static readonly LilFaceRef WallY = new(new LilPoint(0, 0, 0), EnDimension.Y);

  /// <summary>The floor slab on plane z = 0 at cell (0, 0, 0).</summary>
  private static readonly LilFaceRef Floor = new(new LilPoint(0, 0, 0), EnDimension.Z);

  /// <summary>
  /// A map with one space and three boundary types (thin wall, thick wall, slab).
  /// </summary>
  private sealed class TestMap
  {
    /// <summary>The map.</summary>
    public LilMap Map { get; } = new();

    /// <summary>Map editor.</summary>
    private readonly LevelMapEditor _editor;

    /// <summary>Space id.</summary>
    private readonly int _spaceId;

    /// <summary>Boundary type index of the thin wall.</summary>
    public ushort Wall { get; }

    /// <summary>Boundary type index of the thick wall.</summary>
    public ushort ThickWall { get; }

    /// <summary>Boundary type index of the slab.</summary>
    public ushort Slab { get; }

    /// <summary>
    /// Builds the empty map.
    /// </summary>
    public TestMap()
    {
      _editor = new LevelMapEditor(Map, 1L);
      _spaceId = _editor.AddSpace();
      Wall = AddType("test.wall", EnBoundaryKind.Wall, WallThickness);
      ThickWall = AddType("test.wall.thick", EnBoundaryKind.Wall, ThickWallThickness);
      Slab = AddType("test.slab", EnBoundaryKind.Slab, SlabThickness);
    }

    /// <summary>
    /// Adds a boundary type.
    /// </summary>
    private ushort AddType(string key, EnBoundaryKind kind, float thickness) => _editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = key,
      Kind = kind,
      Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight,
      Thickness = thickness,
    });

    /// <summary>
    /// Sets a face's boundary type.
    /// </summary>
    public TestMap Set(LilFaceRef face, ushort boundaryType)
    {
      _editor.SetFace(_spaceId, face, new LilFace(boundaryType, 0, 0, 0));
      return this;
    }

    /// <summary>
    /// Cuts a window into one face (the face keeps its boundary type). The face must already have a wall.
    /// </summary>
    public TestMap AddWindow(LilFaceRef face)
    {
      // Openings must lie within the space's bounds: mark the face's owning cell as in use.
      _editor.FillCells(_spaceId, LilBox.FromCell(face.Cell), LilCell.Solid(0));
      _editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = _spaceId,
        Rect = LilFaceRect.FromFace(face),
        Kind = EnOpeningKind.Window,
      });
      return this;
    }

    /// <summary>
    /// Computes a face's extensions.
    /// </summary>
    public FaceExtensions Joins(LilFaceRef face) => FaceJoins.Compute(Map.Spaces[_spaceId - 1], Map.BoundaryTypes, face);
  }

  /// <summary>
  /// Outside corner of an X wall and a Y wall: only the X wall's outside half (side A) reaches past
  /// the corner, by half the Y wall's thickness; the inside halves and the Y wall stay as they are.
  /// </summary>
  [Fact]
  public void Compute_OutsideCorner_OnlyXWallOutsideHalfExtends()
  {
    // Arrange: Room at x > 0, y > 0; the corner edge is the vertical line x = 0, y = 0.
    var map = new TestMap();
    map.Set(WallX, map.Wall).Set(WallY, map.ThickWall);

    // Act
    FaceExtensions x = map.Joins(WallX);
    FaceExtensions y = map.Joins(WallY);

    // Assert: X wall side A reaches to y = −0.2 (half the thick wall); nothing else moves.
    Assert.Equal(new EdgeExtensions(ThickWallThickness / 2.0f, 0, 0, 0), x.SideA);
    Assert.Equal(EdgeExtensions.None, x.SideB);
    Assert.Equal(FaceExtensions.None, y);
  }

  /// <summary>
  /// Two coplanar walls in a row and their free ends: nothing extends.
  /// </summary>
  [Fact]
  public void Compute_StraightRunAndFreeEnds_NoExtension()
  {
    // Arrange: X walls at y cells 0 and 1.
    var next = new LilFaceRef(new LilPoint(0, 1, 0), EnDimension.X);
    var map = new TestMap();
    map.Set(WallX, map.Wall).Set(next, map.Wall);

    // Act + Assert: No extension anywhere.
    Assert.Equal(FaceExtensions.None, map.Joins(WallX));
    Assert.Equal(FaceExtensions.None, map.Joins(next));
  }

  /// <summary>
  /// A wall standing on a floor slab: the wall's outside half reaches down by half the slab's
  /// thickness; the slab does not extend.
  /// </summary>
  [Fact]
  public void Compute_WallOnSlab_WallReachesDown()
  {
    // Arrange: Floor of cell (0, 0, 0) and its −X wall.
    var map = new TestMap();
    map.Set(WallX, map.Wall).Set(Floor, map.Slab);

    // Act
    FaceExtensions wall = map.Joins(WallX);
    FaceExtensions floor = map.Joins(Floor);

    // Assert: Wall side A extends at V− (down) by half the slab; slab untouched.
    Assert.Equal(0.0f, wall.SideA.UMin, Tolerance);
    Assert.Equal(SlabThickness / 2.0f, wall.SideA.VMin, Tolerance);
    Assert.Equal(EdgeExtensions.None, wall.SideB);
    Assert.Equal(FaceExtensions.None, floor);
  }

  /// <summary>
  /// Two walls and a floor meeting at a room corner: the X wall reaches past both the corner and the
  /// floor, which also closes the outer vertex; the Y wall reaches down only.
  /// </summary>
  [Fact]
  public void Compute_ThreeWayCorner_ClosesVertex()
  {
    // Arrange
    var map = new TestMap();
    map.Set(WallX, map.Wall).Set(WallY, map.Wall).Set(Floor, map.Slab);

    // Act
    FaceExtensions x = map.Joins(WallX);
    FaceExtensions y = map.Joins(WallY);

    // Assert: X wall extends at U− and V−; Y wall at V− only.
    Assert.Equal(new EdgeExtensions(WallThickness / 2.0f, 0, SlabThickness / 2.0f, 0), x.SideA);
    Assert.Equal(new EdgeExtensions(0, 0, SlabThickness / 2.0f, 0), y.SideA);
    Assert.Equal(FaceExtensions.None, map.Joins(Floor));
  }

  /// <summary>
  /// Outside corner whose X wall face is a window (no face piece): the Y wall must fill the notch
  /// instead, or the corner stays open next to the window (seed 65).
  /// </summary>
  [Fact]
  public void Compute_OutsideCornerWithWindowOnOwner_OtherWallFills()
  {
    // Arrange: Window cut into the X wall face at the corner.
    var map = new TestMap();
    map.Set(WallX, map.Wall).Set(WallY, map.ThickWall).AddWindow(WallX);

    // Act
    FaceExtensions y = map.Joins(WallY);

    // Assert: Y wall side A reaches past the corner by half the X wall's thickness; inside half untouched.
    Assert.Equal(new EdgeExtensions(WallThickness / 2.0f, 0, 0, 0), y.SideA);
    Assert.Equal(EdgeExtensions.None, y.SideB);
  }

  /// <summary>
  /// Mirror case: the Y wall face is a window; the X wall fills the notch as usual.
  /// </summary>
  [Fact]
  public void Compute_OutsideCornerWithWindowOnOther_XWallStillFills()
  {
    // Arrange: Window cut into the Y wall face at the corner.
    var map = new TestMap();
    map.Set(WallX, map.Wall).Set(WallY, map.ThickWall).AddWindow(WallY);

    // Act
    FaceExtensions x = map.Joins(WallX);

    // Assert: X wall side A reaches past the corner by half the Y wall's thickness.
    Assert.Equal(new EdgeExtensions(ThickWallThickness / 2.0f, 0, 0, 0), x.SideA);
  }
}
