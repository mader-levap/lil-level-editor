using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Headless tests for <see cref="LevelEntities"/>: entities and components work without a graphics device, so a model without
/// buffers stands in for the shared one, and <see cref="FakeInstances"/> for the instances.
/// </summary>
public sealed class LevelEntitiesTests
{
  /// <summary>Two rectangles: a wall part and a floor strip.</summary>
  private static readonly LevelRectangle[] Rectangles =
  [
    new(new Vector3(1, 2, 3), Vector3.UnitX, 1.0f, 0.5f),
    new(new Vector3(-4, 0, 6), Vector3.UnitY, 0.2f, 1.0f),
  ];

  /// <summary>A model with one mesh and one material slot, without buffers.</summary>
  private static Model FakeModel()
  {
    var model = new Model();
    model.Meshes.Add(new Mesh { MaterialIndex = 0 });
    model.Materials.Add(new MaterialInstance());
    return model;
  }

  /// <summary>
  /// A group is one entity under its parent, with the shared model, its own material and the given instances.
  /// </summary>
  [Fact]
  public void SpawnRectangles_MakesOneEntityWithItsModelAndInstances()
  {
    // Arrange
    var parent = new Entity("Chunk");
    Model model = FakeModel();
    var material = new Material();
    var instances = new FakeInstances();
    BoundingBox bounds = BoundingBox.Empty;

    // Act
    Entity group = LevelEntities.SpawnRectangles(parent, "Walls", model, Rectangles, instances, material, ref bounds);

    // Assert: The entity.
    Assert.Same(group.Transform, Assert.Single(parent.Transform.Children));
    Assert.Equal("Walls", group.Name);
    // Assert: Its model; the shared one keeps its empty material slot.
    var component = group.Get<ModelComponent>();
    Assert.Same(model, component.Model);
    Assert.Same(material, component.Materials[0]);
    Assert.Null(model.Materials[0].Material);
    // Assert: Its instances, still in use.
    Assert.Same(instances, group.Get<InstancingComponent>().Type);
    Assert.Equal(0, instances.DisposeCount);
  }

  /// <summary>
  /// The bounds grow by every rectangle and keep what they held before.
  /// </summary>
  [Fact]
  public void SpawnRectangles_GrowsBoundsByAllRectangles()
  {
    // Arrange: Something spawned before, far below.
    var before = new BoundingBox(new Vector3(0, -9, 0), new Vector3(1, -8, 1));
    BoundingBox bounds = before;

    // Act
    LevelEntities.SpawnRectangles(new Entity("Chunk"), "Walls", FakeModel(), Rectangles, new FakeInstances(), new Material(), ref bounds);

    // Assert: In x from the floor strip to the wall, in y from what was there to the wall's top, in z to the strip's end.
    BoundingBox expected = Rectangles.Aggregate(before, (box, rectangle) => BoundingBox.Merge(box, rectangle.Bounds));
    Assert.Equal(expected, bounds);
    Assert.Equal(new Vector3(-4.1f, -9, 0), bounds.Minimum);
    Assert.Equal(new Vector3(1, 2.25f, 6.5f), bounds.Maximum);
  }

  /// <summary>
  /// A group without rectangles is refused, and neither the parent nor the bounds change.
  /// </summary>
  [Fact]
  public void SpawnRectangles_None_Throws()
  {
    // Arrange
    var parent = new Entity("Chunk");
    BoundingBox bounds = BoundingBox.Empty;

    // Act + Assert: Refused, with nothing changed.
    Assert.Throws<ArgumentException>(() => LevelEntities.SpawnRectangles(parent, "Walls", FakeModel(), [], new FakeInstances(), new Material(), ref bounds));
    Assert.Empty(parent.Transform.Children);
    Assert.Equal(BoundingBox.Empty, bounds);
  }

  /// <summary>
  /// Every group at or below the entity is freed; groups beside it and instances that own nothing are left alone.
  /// </summary>
  [Fact]
  public void ReleaseInstances_FreesTheWholeSubtreeOnly()
  {
    // Arrange: Space > chunk > two groups, one of them under a plain entity; a group on the space itself, one that owns
    // nothing, and one in another space.
    FakeInstances own = new(), first = new(), nested = new(), other = new();
    static Entity Group(IInstancing instances) => new("Group") { new InstancingComponent { Type = instances } };
    Entity space = Group(own), chunk = new("Chunk"), plain = new("Plain"), otherSpace = new("Other");
    space.AddChild(chunk);
    chunk.AddChild(Group(first));
    chunk.AddChild(Group(new InstancingUserArray()));
    chunk.AddChild(plain);
    plain.AddChild(Group(nested));
    otherSpace.AddChild(Group(other));

    // Act
    LevelEntities.ReleaseInstances(space);

    // Assert: The space's own groups are freed once, the other space's isn't.
    Assert.Equal([1, 1, 1, 0], new[] { own, first, nested, other }.Select(instances => instances.DisposeCount));
  }
}
