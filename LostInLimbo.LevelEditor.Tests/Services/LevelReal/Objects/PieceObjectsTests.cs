using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using Stride.Core.Mathematics;
using Stride.Engine;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;

/// <summary>
/// Tests for <see cref="PieceObjects"/> and <see cref="LeafComponent"/>: entities work without an engine.
/// </summary>
public sealed class PieceObjectsTests
{
  /// <summary>Entity of the layer.</summary>
  private readonly Entity _layer = new("Layer");

  /// <summary>Asserts that a point lies where it should.</summary>
  private static void AssertAt(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"Expected {expected}, but it is at {actual}.");

  /// <summary>Where a point of an entity is in the level.</summary>
  private static Vector3 InLevel(Entity entity, Vector3 point)
  {
    entity.Transform.UpdateWorldMatrix();
    return Vector3.TransformCoordinate(point, entity.Transform.WorldMatrix);
  }

  /// <summary>
  /// Something that gets another parent stays where it is, turned and scaled as before.
  /// </summary>
  [Fact]
  public void MoveUnder_KeepsPlace()
  {
    // Arrange: Both turned about different axes.
    var child = new Entity("Child", new Vector3(3, 1, -2), Quaternion.RotationX(0.4f), new Vector3(2, 1, 0.5f));
    var parent = new Entity("Parent", new Vector3(1, 5, 2), Quaternion.RotationY(1.1f) * Quaternion.RotationZ(0.3f));
    _layer.AddChild(child);
    _layer.AddChild(parent);
    Vector3[] points = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
    Vector3[] before = [.. points.Select(point => InLevel(child, point))];

    // Act
    PieceObjects.MoveUnder(child, parent);

    // Assert
    Assert.Same(child, Assert.Single(parent.GetChildren()));
    Assert.Same(parent, Assert.Single(_layer.GetChildren()));
    for (int i = 0; i < points.Length; i++) AssertAt(before[i], InLevel(child, points[i]));
  }

  /// <summary>
  /// The parts of a door with two leaves: each leaf gets an entity at its hinge, a handle goes with its leaf, and what is fixed stays in the
  /// layer. Opened, each leaf swings about its hinge, both toward the same side.
  /// </summary>
  [Fact]
  public void Hang_DoorWithTwoLeaves_EachTurnsWithItsParts()
  {
    // Arrange: The door as the realizers would draw it, with one entity per piece at its pivot.
    ThmCatalog catalog = HingedOpenings.Catalog();
    var doors = new OpeningMap(catalog);
    (int id, int[] pieces) = doors.AddOpening(TestCatalogs.DoorKey, new LilPoint(2, 3, 0), kind: EnOpeningKind.Doorway);
    var openings = new Lazy<OpeningPieceIndex>(doors.Index);
    var context = new RealizerContext(() => _layer, () => throw new InvalidOperationException(), () => throw new InvalidOperationException(),
                                      () => throw new InvalidOperationException(), catalog, openings);
    var parts = new Entity[pieces.Length];

    // Act
    for (int i = 0; i < pieces.Length; i++)
    {
      int before = context.SpawnedCount;
      var piece = doors.Map.Pieces[pieces[i]];
      parts[i] = new Entity($"Part {i}", LevelCoordinates.ToStridePosition(piece.Position), LevelCoordinates.ToStrideRotation(piece.Rotation));
      context.LayerEntity.AddChild(parts[i]);
      PieceObjects.Hang(context, doors.Map, pieces[i], doors.AssetOf(pieces[i]), before);
      Assert.Equal(i is 1 or 3 or 4, PieceObjects.Opens(context, doors.Map, pieces[i], doors.AssetOf(pieces[i])));
    }

    // Assert: Who belongs to whom.
    LeafComponent[] leaves = [.. _layer.GetChildren().Select(entity => entity.Get<LeafComponent>()).OfType<LeafComponent>()];
    Assert.Equal([(id, 1), (id, 2)], leaves.Select(leaf => (leaf.Leaf!.OwnerId, leaf.Leaf.Number)));
    Assert.Equal([parts[1], parts[4]], leaves[0].Entity.GetChildren());
    Assert.Equal([parts[3]], leaves[1].Entity.GetChildren());
    Assert.Equal([parts[0], parts[2]], _layer.GetChildren().Where(entity => entity.Get<LeafComponent>() == null));

    // Act: Points 0.3 m from the hinges, toward the other leaf.
    Vector3 inFirst = new(0.3f, 0, 0), inSecond = new(-0.3f, 0, 0);
    Vector3 firstHinge = InLevel(parts[1], Vector3.Zero), secondHinge = InLevel(parts[3], Vector3.Zero);
    Vector3 front = InLevel(parts[1], -Vector3.UnitZ) - firstHinge;
    AssertAt(secondHinge - firstHinge, (InLevel(parts[1], inFirst) - firstHinge) * (0.7f / 0.3f)); // the clear width is 0.7 m
    foreach (LeafComponent leaf in leaves)
    {
      leaf.Leaf!.MoveTo(1.0f);
      leaf.Advance(10.0f);
    }

    // Assert: Hinges stay; both swing to the front of the door (+Y of the library, -Z here), the handle with its leaf.
    AssertAt(firstHinge, InLevel(parts[1], Vector3.Zero));
    AssertAt(firstHinge + front * 0.3f, InLevel(parts[1], inFirst));
    AssertAt(firstHinge + front * 0.3f, InLevel(parts[4], inFirst));
    AssertAt(secondHinge + front * 0.3f, InLevel(parts[3], inSecond));
  }

  /// <summary>Creates a context for the layer that can't draw anything.</summary>
  private RealizerContext Context() => new(() => _layer, () => throw new InvalidOperationException(), () => throw new InvalidOperationException(),
                                           () => throw new InvalidOperationException(), TestCatalogs.Surfaces(),
                                           new Lazy<OpeningPieceIndex>(() => throw new InvalidOperationException()));

  /// <summary>
  /// A moving part of an entity slides in the direction that the entity is turned to, and turns about its pivot. What was in the layer before
  /// stays there. Closed again, it is where it was.
  /// </summary>
  /// <param name="slide">Way along the entity's X.</param>
  /// <param name="angle">Angle about Z.</param>
  /// <param name="pivot">Where its pivot is when open, in the level.</param>
  /// <param name="point">Where a point 0.5 m from the pivot along the part's X is then.</param>
  [Theory]
  [InlineData(0.4f, 0, "1 3.4 1", "1 3.9 1")] // the entity's X is the level's Y
  [InlineData(0, 90, "1 3 1", "0.5 3 1")]
  [InlineData(0.4f, 90, "1 3.4 1", "0.5 3.4 1")]
  public void AddMovingPart_MovesInItsEntitysFrame(float slide, float angle, string pivot, string point)
  {
    // Arrange: An entity turned by 90 degrees, so that its front looks to -X of the level, and a part closed at (1, 3, 1).
    RealizerContext context = Context();
    var piece = new LilPiece
    {
      Position = new NumVector3(1, 3, 1), Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2), Source = new LilPieceSource(EnPieceSource.Entity, null, null, 7),
    };
    Entity body = new("Body"), part = new("Part", LevelCoordinates.ToStridePosition(piece.Position), LevelCoordinates.ToStrideRotation(piece.Rotation));
    context.LayerEntity.AddChild(body);
    int before = context.SpawnedCount;
    context.LayerEntity.AddChild(part);
    Vector3 closed = InLevel(part, new Vector3(0.5f, 0, 0));

    // Act
    PieceObjects.AddMovingPart(context, piece, 2, new ThmMovingPart { Slide = new NumVector3(slide, 0, 0), OpenAngle = angle }, before);
    LeafComponent leaf = Assert.Single(_layer.GetChildren(), entity => entity != body).Get<LeafComponent>();
    AssertAt(closed, InLevel(part, new Vector3(0.5f, 0, 0)));
    leaf.Leaf!.MoveTo(1.0f);
    leaf.Advance(10.0f);

    // Assert
    Assert.Equal((EnPieceSource.Entity, 7, 2), (leaf.Leaf.Owner, leaf.Leaf.OwnerId, leaf.Leaf.Number));
    Assert.Same(leaf.Entity, part.GetParent());
    AssertAt(Parse(pivot), InLevel(part, Vector3.Zero));
    AssertAt(Parse(point), InLevel(part, new Vector3(0.5f, 0, 0)));
    leaf.Leaf.MoveTo(0.0f);
    leaf.Advance(10.0f);
    AssertAt(closed, InLevel(part, new Vector3(0.5f, 0, 0)));

    static Vector3 Parse(string text)
    {
      float[] numbers = [.. text.Split(' ').Select(number => float.Parse(number, System.Globalization.CultureInfo.InvariantCulture))];
      return LevelCoordinates.ToStridePosition(new NumVector3(numbers[0], numbers[1], numbers[2]));
    }
  }

  /// <summary>
  /// A part that can't move, or of which nothing was drawn, gets no entity of its own.
  /// </summary>
  [Fact]
  public void AddMovingPart_NothingToMove_DoesNothing()
  {
    // Arrange
    RealizerContext context = Context();
    var body = new Entity("Body");
    context.LayerEntity.AddChild(body);

    // Act
    PieceObjects.AddMovingPart(context, new LilPiece(), 1, new ThmMovingPart(), spawnedBefore: 0);
    PieceObjects.AddMovingPart(context, new LilPiece(), 1, new ThmMovingPart { OpenAngle = 90 }, spawnedBefore: 1);

    // Assert
    Assert.Same(body, Assert.Single(_layer.GetChildren()));
  }

  /// <summary>
  /// A leaf that rests costs nothing: its entity isn't touched.
  /// </summary>
  [Fact]
  public void Advance_AtRest_LeavesEntityAlone()
  {
    // Arrange: Turned by someone else, to notice it.
    Entity entity = LeafComponent.Create("Leaf", HingedOpenings.Leaf(1, 1, HingedOpenings.Left), Vector3.One, Quaternion.Identity);
    Quaternion other = Quaternion.RotationZ(0.2f);
    entity.Transform.Rotation = other;

    // Act
    entity.Get<LeafComponent>().Advance(1.0f);

    // Assert
    Assert.Equal(other, entity.Transform.Rotation);
  }
}
