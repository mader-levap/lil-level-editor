using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Headless tests for <see cref="LevelEntities.SpawnRectangles"/>: entities and components work without a graphics device,
/// so a model without buffers stands in for the shared one.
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
  /// A group is one entity under its parent, with the shared model, its own material and one instance per rectangle.
  /// </summary>
  [Fact]
  public void SpawnRectangles_MakesOneEntityWithAnInstancePerRectangle()
  {
    // Arrange
    var parent = new Entity("Chunk");
    Model model = FakeModel();
    var material = new Material();
    BoundingBox bounds = BoundingBox.Empty;

    // Act
    Entity group = LevelEntities.SpawnRectangles(parent, "Walls", model, Rectangles, material, ref bounds);

    // Assert: The entity.
    Assert.Same(group.Transform, Assert.Single(parent.Transform.Children));
    Assert.Equal("Walls", group.Name);
    // Assert: Its model; the shared one keeps its empty material slot.
    var component = group.Get<ModelComponent>();
    Assert.Same(model, component.Model);
    Assert.Same(material, component.Materials[0]);
    Assert.Null(model.Materials[0].Material);
    // Assert: Its instances, placed in the world whatever the entity's own transform.
    var instances = Assert.IsType<InstancingUserArray>(group.Get<InstancingComponent>().Type);
    Assert.Equal(ModelTransformUsage.Ignore, instances.ModelTransformUsage);
    Assert.Equal(Rectangles.Length, instances.InstanceCount);
    Assert.Equal(Rectangles.Select(rectangle => rectangle.ToMatrix()), instances.WorldMatrices);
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
    LevelEntities.SpawnRectangles(new Entity("Chunk"), "Walls", FakeModel(), Rectangles, new Material(), ref bounds);

    // Assert: x from the floor strip to the wall, y from what was there to the wall's top, z to the strip's end.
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

    // Act + Assert
    Assert.Throws<ArgumentException>(() => LevelEntities.SpawnRectangles(parent, "Walls", FakeModel(), [], new Material(), ref bounds));
    Assert.Empty(parent.Transform.Children);
    Assert.Equal(BoundingBox.Empty, bounds);
  }
}
