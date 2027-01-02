using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="PlacementSpots"/> on maps built with the library's map editor.
/// </summary>
public sealed class PlacementSpotsTests
{
  /// <summary>Key of the test type.</summary>
  private const string ShelfKey = "test.shelf";

  /// <summary>Cells per side of the owned test floor (x and y from 0, z = 0).</summary>
  private const int FloorSize = 4;

  /// <summary>Tolerance for float comparisons, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Lower and upper side of a surface's rectangle above the surface, meters.</summary>
  private const float Low = OverlayLayout.SurfaceLift, High = OverlayLayout.SurfaceLift + OverlayLayout.SpotThickness;

  /// <summary>Box of the test type: 0.4 × 0.6 × 0.8 m, standing on its pivot.</summary>
  private static readonly LilLocalBox Body = new(new NumVector3(-0.2f, -0.3f, 0.0f), new NumVector3(0.2f, 0.3f, 0.8f));

  /// <summary>Open surface: the top.</summary>
  private static readonly LilEntitySurface TopSurface = new(new NumVector3(-0.2f, -0.3f, 0.8f), new NumVector3(0.2f, 0.3f, 0.8f));

  /// <summary>Compartment, 0.3 m high.</summary>
  private static readonly LilEntitySurface Compartment = new(new NumVector3(-0.1f, -0.2f, 0.1f), new NumVector3(0.1f, 0.2f, 0.4f));

  /// <summary>Surface there is while the type lies on its -X side: its +X side.</summary>
  private static readonly LilEntitySurface SideSurface = new(new NumVector3(0.2f, -0.3f, 0.1f), new NumVector3(0.2f, 0.3f, 0.7f), EnRestFaces.XMinus);

  /// <summary>Point of a holder.</summary>
  private static readonly NumVector3 Hold = new(0.0f, 0.1f, 0.5f);

  /// <summary>A map with one space whose floor cells are owned by an area.</summary>
  private readonly LilMap _map = new();

  /// <summary>The library's map editor on the map.</summary>
  private readonly LevelMapEditor _editor;

  /// <summary>Id of the space.</summary>
  private readonly int _spaceId;

  /// <summary>
  /// Creates the map, its space and the owned floor.
  /// </summary>
  public PlacementSpotsTests()
  {
    _editor = new LevelMapEditor(_map, 1L);
    _spaceId = _editor.AddSpace();
    int areaId = _editor.AddArea(new LilAreaSpec { SpaceId = _spaceId });
    for (int x = 0; x < FloorSize; x++)
    {
      for (int y = 0; y < FloorSize; y++) _editor.SetOwner(_spaceId, new LilPoint(x, y, 0), areaId);
    }
  }

  /// <summary>Adds the test type.</summary>
  /// <param name="surfaces">Its surfaces.</param>
  /// <param name="holds">Its holders; none when null.</param>
  /// <param name="occupancy">What it takes.</param>
  /// <returns>Type index.</returns>
  private ushort AddType(LilEntitySurface[] surfaces, NumVector3[]? holds = null, EnOccupancy occupancy = EnOccupancy.Body) =>
    _editor.AddEntityType(new LilEntityTypeSpec { Key = ShelfKey, Box = Body, Surfaces = surfaces, Holds = holds ?? [], Occupancy = occupancy });

  /// <summary>Adds an entity.</summary>
  /// <param name="type">Type index.</param>
  /// <param name="position">Pivot position.</param>
  /// <param name="rotation">Rotation; identity when null.</param>
  /// <param name="kind">Entity kind.</param>
  /// <param name="mount">What it is mounted on.</param>
  /// <param name="support">Entity that carries it, 0 for none.</param>
  /// <param name="hold">Holder of the support that holds it; null for none.</param>
  /// <returns>Entity id.</returns>
  private int AddEntity(ushort type, NumVector3 position, NumQuaternion? rotation = null, EnEntityKind kind = EnEntityKind.Prop,
                        EnMount mount = EnMount.None, int support = 0, int? hold = null) =>
    _editor.AddEntity(new LilEntitySpec
    {
      Kind = kind,
      Type = type,
      SpaceId = _spaceId,
      Position = position,
      Rotation = rotation ?? NumQuaternion.Identity,
      Anchor = new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z)),
      Mount = mount,
      Support = support,
      Hold = hold,
    });

  /// <summary>Asserts that a drawn box is a box given in library axes.</summary>
  /// <param name="min">Expected minimum corner, library frame.</param>
  /// <param name="max">Expected maximum corner, library frame.</param>
  /// <param name="actual">The drawn box.</param>
  private static void AssertBox(NumVector3 min, NumVector3 max, LevelBox actual)
  {
    float slack = Tolerance;
    Vector3 half = actual.Scale / 2.0f;
    BoundingBox drawn = BoundingBox.Empty;
    for (int corner = 0; corner < 8; corner++)
    {
      var local = new Vector3((corner & 1) == 0 ? -half.X : half.X, (corner & 2) == 0 ? -half.Y : half.Y, (corner & 4) == 0 ? -half.Z : half.Z);
      Vector3 point = actual.Center + Vector3.Transform(local, actual.Rotation);
      drawn = BoundingBox.Merge(drawn, new BoundingBox(point, point));
    }
    Vector3 one = LevelCoordinates.ToStridePosition(min), other = LevelCoordinates.ToStridePosition(max);
    (Vector3 expectedMin, Vector3 expectedMax) = (Vector3.Min(one, other), Vector3.Max(one, other));
    Assert.True(Vector3.Distance(expectedMin, drawn.Minimum) <= slack && Vector3.Distance(expectedMax, drawn.Maximum) <= slack,
                $"Expected {expectedMin}..{expectedMax}, got {drawn.Minimum}..{drawn.Maximum}.");
  }

  /// <summary>
  /// Open surfaces and compartments give a rectangle where things stand, in the order of the type.
  /// </summary>
  [Fact]
  public void Collect_Surfaces_RectanglesWhereThingsStand()
  {
    // Arrange
    int id = AddEntity(AddType([TopSurface, Compartment]), new NumVector3(1.5f, 1.5f, 0.0f));

    // Act
    PlacementSpotsResult result = PlacementSpots.Collect(_map);

    // Assert: The compartment has its rectangle at its bottom.
    Assert.Empty(result.Problems);
    Assert.Equal([(_spaceId, id, ShelfKey, false), (_spaceId, id, ShelfKey, false)],
                 result.Spots.Select(spot => (spot.SpaceId, spot.EntityId, spot.Key, spot.Holder)));
    AssertBox(new NumVector3(1.3f, 1.2f, 0.8f + Low), new NumVector3(1.7f, 1.8f, 0.8f + High), result.Spots[0].Box);
    AssertBox(new NumVector3(1.4f, 1.3f, 0.1f + Low), new NumVector3(1.6f, 1.7f, 0.1f + High), result.Spots[1].Box);
  }

  /// <summary>
  /// Rectangles turn with their entity and are where it is drawn, which may be off its place in the map.
  /// </summary>
  [Fact]
  public void Collect_TurnedAndShifted_RectanglesAtThePiece()
  {
    // Arrange: A quarter turn about Z; the piece is 0.1 m off along X.
    NumQuaternion turn = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f);
    int id = AddEntity(AddType([TopSurface]), new NumVector3(1.5f, 1.5f, 0.0f), turn);
    _map.Pieces.Add(new LilPiece
    {
      Position = new NumVector3(1.6f, 1.5f, 0.0f), Rotation = turn, Source = new LilPieceSource(EnPieceSource.Entity, null, null, id),
    });

    // Act
    PlacementSpotsResult result = PlacementSpots.Collect(_map);

    // Assert
    AssertBox(new NumVector3(1.3f, 1.3f, 0.8f + Low), new NumVector3(1.9f, 1.7f, 0.8f + High), Assert.Single(result.Spots).Box);
  }

  /// <summary>
  /// An entity has only the surfaces of the face it rests on.
  /// </summary>
  /// <param name="lying">Whether it lies on its -X side.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Collect_SurfacesOfOtherFaces_LeftOut(bool lying)
  {
    // Arrange: A turn of -90° about Y takes -X down, and local Z to -X. Lying, its pivot is half its width above the floor.
    ushort type = AddType([TopSurface, SideSurface]);
    if (lying) AddEntity(type, new NumVector3(1.9f, 1.5f, 0.2f), NumQuaternion.CreateFromAxisAngle(NumVector3.UnitY, -MathF.PI / 2.0f));
    else AddEntity(type, new NumVector3(1.5f, 1.5f, 0.0f));
    _map.Entities[0].Mount = EnMount.Floor; // the test floor has no slab to mount on

    // Act
    PlacementSpotsResult result = PlacementSpots.Collect(_map);

    // Assert: The top while upright, the side while lying.
    LevelBox box = Assert.Single(result.Spots).Box;
    if (lying) AssertBox(new NumVector3(1.2f, 1.2f, 0.4f + Low), new NumVector3(1.8f, 1.8f, 0.4f + High), box);
    else AssertBox(new NumVector3(1.3f, 1.2f, 0.8f + Low), new NumVector3(1.7f, 1.8f, 0.8f + High), box);
  }

  /// <summary>
  /// A surface gives a rectangle on the side things stand on, whatever its face.
  /// </summary>
  /// <param name="face">Face of the surface.</param>
  /// <param name="x">Expected center along X, without the lift.</param>
  /// <param name="y">The same along Y.</param>
  /// <param name="z">The same along Z.</param>
  [Theory]
  [InlineData(EnRestFaces.Bottom, 0.0f, 0.0f, 0.0f)]
  [InlineData(EnRestFaces.Top, 0.0f, 0.0f, 1.0f)]
  [InlineData(EnRestFaces.XMinus, -0.5f, 0.0f, 0.5f)]
  [InlineData(EnRestFaces.XPlus, 0.5f, 0.0f, 0.5f)]
  [InlineData(EnRestFaces.YMinus, 0.0f, -0.5f, 0.5f)]
  [InlineData(EnRestFaces.YPlus, 0.0f, 0.5f, 0.5f)]
  public void SurfaceRectangle_EveryFace_InsideNextToIt(EnRestFaces face, float x, float y, float z)
  {
    // Arrange: A compartment of one cubic meter.
    var surface = new LilEntitySurface(new NumVector3(-0.5f, -0.5f, 0.0f), new NumVector3(0.5f, 0.5f, 1.0f), face);

    // Act
    LevelBox box = OverlayLayout.SurfaceRectangle(NumVector3.Zero, NumQuaternion.Identity, surface);

    // Assert: Off the side by the lift, toward the middle of the compartment; flat.
    var side = new NumVector3(x, y, z);
    NumVector3 up = NumVector3.Normalize(new NumVector3(0.0f, 0.0f, 0.5f) - side);
    Vector3 expected = LevelCoordinates.ToStridePosition(side + up * ((Low + High) / 2.0f));
    Assert.True(Vector3.Distance(expected, box.Center) <= Tolerance, $"Expected {expected}, got {box.Center}.");
    Assert.Equal(OverlayLayout.SpotThickness, MathF.Min(box.Scale.X, MathF.Min(box.Scale.Y, box.Scale.Z)), Tolerance);
  }

  /// <summary>
  /// A holder gives a level square around its point, also of something that takes no space.
  /// </summary>
  /// <param name="occupancy">What the type takes.</param>
  [Theory]
  [InlineData(EnOccupancy.Body)]
  [InlineData(EnOccupancy.None)]
  public void Collect_Holder_SquareAroundThePoint(EnOccupancy occupancy)
  {
    // Arrange
    AddEntity(AddType([], [Hold], occupancy), new NumVector3(1.5f, 1.5f, 0.0f));

    // Act
    PlacementSpotsResult result = PlacementSpots.Collect(_map);

    // Assert
    PlacementSpot spot = Assert.Single(result.Spots);
    Assert.True(spot.Holder);
    var half = new NumVector3(OverlayLayout.HolderSize / 2.0f, OverlayLayout.HolderSize / 2.0f, OverlayLayout.SpotThickness / 2.0f);
    var point = new NumVector3(1.5f, 1.6f, 0.5f);
    AssertBox(point - half, point + half, spot.Box);
  }

  /// <summary>
  /// A holder in use is shown, but nothing stands on what it holds.
  /// </summary>
  [Fact]
  public void Collect_HeldEntity_HasNoSurfaces()
  {
    // Arrange: A tray hangs in the holder of a stand.
    int stand = AddEntity(AddType([], [Hold]), new NumVector3(1.5f, 1.5f, 0.0f));
    ushort tray = _editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.tray", Box = new(new NumVector3(-0.05f), new NumVector3(0.05f)), Occupancy = EnOccupancy.Body,
      Surfaces = [new LilEntitySurface(new NumVector3(-0.05f, -0.05f, 0.05f), new NumVector3(0.05f, 0.05f, 0.05f))],
    });
    AddEntity(tray, new NumVector3(1.5f, 1.6f, 0.5f), support: stand, hold: 0);

    // Act
    PlacementSpotsResult result = PlacementSpots.Collect(_map);

    // Assert
    Assert.Equal((stand, true), (Assert.Single(result.Spots).EntityId, result.Spots[0].Holder));
  }

  /// <summary>
  /// Removed entities and reservations have none.
  /// </summary>
  [Fact]
  public void Collect_RemovedAndReserved_LeftOut()
  {
    // Arrange
    ushort type = AddType([TopSurface], [Hold]);
    int removed = AddEntity(type, new NumVector3(0.5f, 0.5f, 0.0f));
    _map.Entities[removed - 1].Removed = true;
    AddEntity(type, new NumVector3(1.5f, 0.5f, 0.0f), kind: EnEntityKind.Reserve);

    // Act
    PlacementSpotsResult result = PlacementSpots.Collect(_map);

    // Assert
    Assert.Empty(result.Spots);
    Assert.Empty(result.Problems);
  }

  /// <summary>
  /// An entity whose surfaces or holders can't be read is reported, not drawn; the others are.
  /// </summary>
  /// <param name="breakage">How it is broken: 0 = surface without area, 1 = NaN in a surface, 2 = surface without a face, 3 = NaN in a holder.</param>
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  public void Collect_BrokenType_Reported(int breakage)
  {
    // Arrange: A sound entity and one whose type is broken behind the editor's back.
    int sound = AddEntity(_editor.AddEntityType(new LilEntityTypeSpec { Key = "test.sound", Box = Body, Surfaces = [TopSurface], Occupancy = EnOccupancy.Body }),
                          new NumVector3(2.5f, 2.5f, 0.0f));
    ushort type = AddType([TopSurface], [Hold]);
    int id = AddEntity(type, new NumVector3(0.5f, 0.5f, 0.0f));
    LilEntityType broken = _map.EntityTypes[type];
    switch (breakage)
    {
      case 0:
        broken.Surfaces[0] = TopSurface with { Max = TopSurface.Max with { X = TopSurface.Min.X } };
        break;
      case 1:
        broken.Surfaces[0] = TopSurface with { Min = TopSurface.Min with { Z = float.NaN } };
        break;
      case 2:
        broken.Surfaces[0] = TopSurface with { Face = EnRestFaces.None };
        break;
      default:
        broken.Holds[0] = new NumVector3(float.NaN, 0.0f, 0.0f);
        break;
    }

    // Act
    PlacementSpotsResult result = PlacementSpots.Collect(_map);

    // Assert
    Assert.Equal(sound, Assert.Single(result.Spots).EntityId);
    Assert.Contains($"entity {id}", Assert.Single(result.Problems));
  }
}
