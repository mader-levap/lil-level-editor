using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using Stride.Core.Mathematics;
using Stride.Engine;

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
    Assert.Equal([(id, 1), (id, 2)], leaves.Select(leaf => (leaf.Leaf!.OpeningId, leaf.Leaf.Number)));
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

  /// <summary>
  /// A leaf that rests costs nothing: its entity isn't touched.
  /// </summary>
  [Fact]
  public void Advance_AtRest_LeavesEntityAlone()
  {
    // Arrange: Turned by someone else, to notice it.
    Entity entity = LeafComponent.Create("Leaf", new Leaf(1, 1, HingedOpenings.Left), Vector3.One, Quaternion.Identity);
    Quaternion other = Quaternion.RotationZ(0.2f);
    entity.Transform.Rotation = other;

    // Act
    entity.Get<LeafComponent>().Advance(1.0f);

    // Assert
    Assert.Equal(other, entity.Transform.Rotation);
  }
}
