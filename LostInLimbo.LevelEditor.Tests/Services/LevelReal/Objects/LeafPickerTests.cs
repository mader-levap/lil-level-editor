using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;

/// <summary>
/// Tests for <see cref="LeafPicker"/>.
/// </summary>
public sealed class LeafPickerTests
{
  /// <summary>Makes a leaf 0.8 m wide and 2 m high, whose hinge is at its left end.</summary>
  /// <param name="id">Id of its door.</param>
  /// <param name="hinge">Place of the hinge.</param>
  private static LeafComponent MakeLeaf(int id, Vector3 hinge)
  {
    Entity entity = LeafComponent.Create("Leaf", HingedOpenings.Leaf(id, 1, HingedOpenings.Left), hinge, Quaternion.Identity);
    entity.AddChild(new Entity("Part") { new ModelComponent(new Model { BoundingBox = new BoundingBox(new Vector3(0, 0, -0.02f), new Vector3(0.8f, 2, 0.02f)) }) });
    return entity.Get<LeafComponent>();
  }

  /// <summary>
  /// The closest leaf on the line is found, in its place while open as well.
  /// </summary>
  [Fact]
  public void FindFirst_TakesClosest_WhereItStandsNow()
  {
    // Arrange: One behind the other, 5 and 7 m away.
    LeafComponent near = MakeLeaf(1, new Vector3(0, 0, -5)), far = MakeLeaf(2, new Vector3(0, 0, -7));
    Vector3 start = new(0.5f, 1, 0), end = new(0.5f, 1, -100);
    Leaf? Find() => LeafPicker.FindFirst(start, end, [far, near], () => []);

    // Act + Assert
    Assert.Same(near.Leaf, Find());
    near.Leaf!.MoveTo(1.0f);
    near.Advance(10.0f);
    Assert.Same(far.Leaf, Find());
    Assert.Null(LeafPicker.FindFirst(start, new Vector3(0.5f, 50, -100), [far, near], () => throw new InvalidOperationException("Nobody needs walls.")));
  }

  /// <summary>
  /// A wall in front hides a leaf; one behind it, or that it all but touches, doesn't.
  /// </summary>
  /// <param name="z">Middle of a wall 0.2 m thick; the leaf is at -5.</param>
  /// <param name="isFound">Whether the leaf is found.</param>
  [Theory]
  [InlineData(-3.0f, false)]
  [InlineData(-4.98f, false)]
  [InlineData(-5.05f, true)]
  [InlineData(-6.0f, true)]
  public void FindFirst_WallInFront_HidesIt(float z, bool isFound)
  {
    // Arrange
    LeafComponent leaf = MakeLeaf(1, new Vector3(0, 0, -5));
    var wall = new LevelBox(new Vector3(0, 1, z), Quaternion.Identity, new Vector3(4, 3, 0.2f));

    // Act
    Leaf? found = LeafPicker.FindFirst(new Vector3(0.5f, 1, 0), new Vector3(0.5f, 1, -100), [leaf], () => [wall]);

    // Assert
    Assert.Equal(isFound ? leaf.Leaf : null, found);
  }

  /// <summary>
  /// The line of sight goes through the point: the middle is straight ahead, the borders lie half a field of view away from it.
  /// </summary>
  [Fact]
  public void EndOfSight_FollowsThePoint()
  {
    // Arrange: 90 degrees high, twice as wide as high, looking along -X from (1, 2, 3).
    var lens = new ViewLens(MathF.PI / 2, 2.0f, 0.1f);
    Vector3 from = new(1, 2, 3);
    Quaternion rotation = Quaternion.RotationY(MathF.PI / 2);
    Vector3 To(float x, float y) => Vector3.Normalize(LeafPicker.EndOfSight(new Vector2(x, y), lens, from, rotation) - from);

    // Act + Assert
    AssertSame(-Vector3.UnitX, To(0.5f, 0.5f));
    AssertSame(Vector3.Normalize(new Vector3(-1, 1, 0)), To(0.5f, 0.0f));
    AssertSame(Vector3.Normalize(new Vector3(-1, 0, -2)), To(1.0f, 0.5f));

    static void AssertSame(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-5f, $"Expected {expected}, got {actual}.");
  }
}
