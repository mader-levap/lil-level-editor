using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Tests for <see cref="DoorLeafRectangles"/>: panels and handles of doors' leaves of any size and place, reached through
/// <see cref="ShapeRectangles"/> as in the realizer. Everything is looked at in the piece's own frame.
/// </summary>
public sealed class DoorLeafRectanglesTests
{
  /// <summary>Lengths that rounding may add, meters.</summary>
  private const float Slack = DrawnRectangle.Slack;

  /// <summary>Material of the test leaves.</summary>
  private const string Material = TestCatalogs.Wood;

  /// <summary>Surface of their faces.</summary>
  private static readonly string Panel = SurfacePatterns.PanelOf(Material);

  /// <summary>
  /// Leaves: extent along X, Y and Z, and the number of panels beside and above each other. The first two are those of an ordinary
  /// door, hinged at either end.
  /// </summary>
  public static TheoryData<float, float, float, float, float, float, int, int> Leaves => new()
  {
    { 0.0f, 0.8f, -0.035f, 0.005f, 0.0f, 1.785f, 1, 2 },
    { -0.8f, 0.0f, -0.035f, 0.005f, 0.0f, 1.785f, 1, 2 },
    { 0.01f, 1.71f, -0.3f, -0.26f, 0.02f, 2.52f, 2, 3 },
    { 0.0f, 1.0f, 0.0f, 0.002f, -1.0f, 1.0f, 1, 2 },
    { 0.0f, 0.2f, 0.0f, 0.04f, 0.0f, 0.5f, 1, 1 },
  };

  /// <summary>A leaf's shape.</summary>
  private static PieceShape Leaf(NumVector3 min, NumVector3 max) => new([new ShapeBox(Material, min, max)], Glass: null, IsDoorLeaf: true);

  /// <summary>The handles' rectangles of a leaf: on the front, and on the back.</summary>
  private static (DrawnRectangle[] Front, DrawnRectangle[] Back) HandlesOf(NumVector3 min, NumVector3 max)
  {
    DrawnRectangle[] handles = DrawnRectangle.Of(Leaf(min, max), EnDimension.Y).Where(rectangle => rectangle.SurfaceKey == SurfacePatterns.HandleKey).ToArray();
    float middle = (min.Y + max.Y) / 2;
    return (handles.Where(rectangle => rectangle.Max.Y > middle).ToArray(), handles.Where(rectangle => rectangle.Max.Y < middle).ToArray());
  }

  /// <summary>Asserts that rectangles span a box.</summary>
  private static void AssertSpan(NumVector3 min, NumVector3 max, IEnumerable<DrawnRectangle> actual, string what)
  {
    NumVector3 from = actual.Select(rectangle => rectangle.Min).Aggregate(NumVector3.Min), to = actual.Select(rectangle => rectangle.Max).Aggregate(NumVector3.Max);
    Assert.True(NumVector3.Distance(min, from) < Slack && NumVector3.Distance(max, to) < Slack, $"{what} spans {from} to {to} instead of {min} to {max}.");
  }

  /// <summary>
  /// Both faces are made of equal panels, each one rectangle, which fill the face without overlapping. The narrow sides have the
  /// plain material.
  /// </summary>
  [Theory]
  [MemberData(nameof(Leaves))]
  public void Faces_AreFilledWithEqualPanels(float minX, float maxX, float minY, float maxY, float minZ, float maxZ, int columns, int rows)
  {
    foreach (EnDimension axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
      foreach (bool isTowardPlus in new[] { false, true })
      {
        // Act
        (NumVector3 min, NumVector3 max) = (new(minX, minY, minZ), new(maxX, maxY, maxZ));
        DrawnRectangle[] drawn = DrawnRectangle.Of(Leaf(min, max), axis, isTowardPlus);

        // Assert: On each face as many panels as wanted, all of one size, side by side.
        foreach ((float face, NumVector3 normal) in new[] { (minY, -NumVector3.UnitY), (maxY, NumVector3.UnitY) })
        {
          DrawnRectangle[] panels = drawn.Where(rectangle => rectangle.SurfaceKey == Panel && rectangle.Normal == normal && MathF.Abs(rectangle.Min.Y - face) < Slack / 2).ToArray();
          Assert.Equal(columns * rows, panels.Length);
          var size = new NumVector3((maxX - minX) / columns, 0, (maxZ - minZ) / rows);
          Assert.All(panels, panel => Assert.True(NumVector3.Distance(size, panel.Max - panel.Min) < Slack, $"{panel} isn't {size} large."));
          Assert.DoesNotContain(panels, panel => panels.Any(other => other != panel && panel.IsOver(other)));
          AssertSpan(min with { Y = face }, max with { Y = face }, panels, "The face");
        }

        // Assert: The other four sides.
        DrawnRectangle[] edges = drawn.Where(rectangle => rectangle.SurfaceKey == Material).ToArray();
        Assert.Equal([-NumVector3.UnitX, -NumVector3.UnitZ, NumVector3.UnitZ, NumVector3.UnitX], edges.Select(edge => edge.Normal).Distinct().OrderBy(normal => normal.X).ThenBy(normal => normal.Z));
        AssertSpan(min, max, edges, "What is around the faces");
      }
  }

  /// <summary>
  /// Behind every joint between two panels lies another surface of the leaf, close below, so no pixels shine through.
  /// </summary>
  [Theory]
  [MemberData(nameof(Leaves))]
  public void Joints_HaveAStripBehind(float minX, float maxX, float minY, float maxY, float minZ, float maxZ, int columns, int rows)
  {
    // Act
    DrawnRectangle[] panels = DrawnRectangle.Of(Leaf(new(minX, minY, minZ), new(maxX, maxY, maxZ)), EnDimension.Y).Where(rectangle => rectangle.SurfaceKey == Panel).ToArray();

    // Assert: Behind spots along each joint, and everything lies in the leaf.
    const int steps = 20;
    for (int step = 0; step < steps; step++)
    {
      float x = minX + (maxX - minX) * (step + 0.5f) / steps, z = minZ + (maxZ - minZ) * (step + 0.5f) / steps;
      for (int joint = 1; joint < columns; joint++) AssertBehind(minX + (maxX - minX) * joint / columns, z);
      for (int joint = 1; joint < rows; joint++) AssertBehind(x, minZ + (maxZ - minZ) * joint / rows);
    }
    Assert.All(panels, panel => Assert.True(panel.Min.Y >= minY - Slack && panel.Max.Y <= maxY + Slack, $"{panel} is outside of the leaf."));

    void AssertBehind(float x, float z)
    {
      foreach ((float face, float inward) in new[] { (minY, 1.0f), (maxY, -1.0f) })
        Assert.True(panels.Any(panel => panel.Normal.Y == -inward && (panel.Min.Y - face) * inward is > Slack and <= ShapeRectangles.JointStep + Slack
                                        && panel.Holds(new NumVector3(x, panel.Min.Y, z))), $"Nothing behind the joint at {x}, {z}.");
    }
  }

  /// <summary>
  /// An ordinary leaf has a handle on each face, 1 m above its lower edge and near the edge opposite the hinges, wherever these
  /// are. The lever points to the hinges.
  /// </summary>
  /// <param name="hinge">Position of the hinges; the pivot is at 0.</param>
  /// <param name="toHinge">Direction from the handle to the hinges.</param>
  [Theory]
  [InlineData(0.0f, -1.0f)]
  [InlineData(0.0f, 1.0f)]
  [InlineData(0.02f, -1.0f)]
  [InlineData(-0.02f, 1.0f)]
  public void Handles_AreOppositeTheHinges(float hinge, float toHinge)
  {
    // Arrange
    const float width = 0.8f, bottom = 0.05f;
    float free = hinge - toHinge * width;
    NumVector3 min = new(MathF.Min(hinge, free), -0.035f, bottom), max = new(MathF.Max(hinge, free), 0.005f, bottom + 1.785f);

    // Act
    (DrawnRectangle[] front, DrawnRectangle[] back) = HandlesOf(min, max);

    // Assert: The whole handle; its outermost side is the lever.
    float outer = free + toHinge * 0.055f, inner = free + toHinge * 0.175f, middle = bottom + 1.0f;
    (float from, float to) = (MathF.Min(outer, inner), MathF.Max(outer, inner));
    AssertSpan(new(from, 0.005f, middle - 0.015f), new(to, 0.065f, middle + 0.015f), front, "The front handle");
    AssertSpan(new(from, -0.095f, middle - 0.015f), new(to, -0.035f, middle + 0.015f), back, "The back handle");
    AssertSpan(new(from, 0.045f, middle - 0.0125f), new(to, 0.065f, middle + 0.0125f), front.Where(rectangle => rectangle.Max.Y > 0.045f + Slack), "The front lever");
    // Assert: The neck is at the edge, not at the end of the lever near the hinges.
    (float neckFrom, float neckTo) = (MathF.Min(outer, outer + toHinge * 0.03f), MathF.Max(outer, outer + toHinge * 0.03f));
    AssertSpan(new(neckFrom, 0.005f, middle - 0.015f), new(neckTo, 0.045f, middle + 0.015f), front.Where(rectangle => rectangle.Min.Y < 0.045f - Slack), "The front neck");
    // Assert: Closed on all sides but the neck's end in the leaf, on both faces.
    Assert.Equal((11, 11), (front.Length, back.Length));
    Assert.DoesNotContain(front, rectangle => rectangle.Normal == -NumVector3.UnitY && rectangle.Min.Y < 0.005f + Slack);
    Assert.DoesNotContain(back, rectangle => rectangle.Normal == NumVector3.UnitY && rectangle.Max.Y > -0.035f - Slack);
  }

  /// <summary>
  /// A leaf too low for a handle 1 m up has it in the middle of its height.
  /// </summary>
  [Theory]
  [InlineData(1.2f, 1.0f)]
  [InlineData(1.05f, 0.525f)]
  [InlineData(0.6f, 0.3f)]
  public void Handles_OfLowLeaves_AreInTheMiddle(float height, float expected)
  {
    // Act
    (DrawnRectangle[] front, _) = HandlesOf(NumVector3.Zero, new NumVector3(0.8f, 0.04f, height));

    // Assert
    Assert.Equal(expected, (front.Min(rectangle => rectangle.Min.Z) + front.Max(rectangle => rectangle.Max.Z)) / 2, Slack);
  }

  /// <summary>
  /// A leaf too narrow or too low for a handle gets none.
  /// </summary>
  [Theory]
  [InlineData(0.2f, 1.785f, false)]
  [InlineData(0.24f, 1.785f, true)]
  [InlineData(0.8f, 0.2f, false)]
  [InlineData(0.8f, 0.25f, true)]
  public void Handles_OnlyWhereTheyFit(float width, float height, bool isExpected)
  {
    // Act
    (DrawnRectangle[] front, DrawnRectangle[] back) = HandlesOf(NumVector3.Zero, new NumVector3(width, 0.04f, height));

    // Assert: Both or none.
    Assert.Equal((isExpected, isExpected), (front.Length > 0, back.Length > 0));
  }

  /// <summary>
  /// A leaf that isn't aligned with the axes is refused, and nothing is added.
  /// </summary>
  [Fact]
  public void TryAdd_Turned_AddsNothing()
  {
    // Arrange
    var rectangles = new ChunkRectangles();
    var piece = new LilPiece { Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f), Scale = NumVector3.One };

    // Act
    bool isAdded = DoorLeafRectangles.TryAdd(rectangles, piece, Leaf(NumVector3.Zero, new NumVector3(0.8f, 0.04f, 1.8f)), null);

    // Assert: Refused, with nothing added.
    Assert.False(isAdded, "A turned leaf can't be made of rectangles.");
    Assert.Empty(rectangles.BySurface);
  }

  /// <summary>
  /// Any other shape is an error of the caller.
  /// </summary>
  [Fact]
  public void TryAdd_NoLeaf_Throws()
  {
    // Arrange
    PieceShape leaf = Leaf(NumVector3.Zero, new NumVector3(0.8f, 0.04f, 1.8f));

    // Act + Assert: Not marked as a leaf, and more than one box.
    foreach (PieceShape other in new[] { leaf with { IsDoorLeaf = false }, leaf with { Boxes = [leaf.Boxes[0], leaf.Boxes[0]] } })
      Assert.Throws<ArgumentException>(() => DoorLeafRectangles.TryAdd(new ChunkRectangles(), new LilPiece { Scale = NumVector3.One }, other, null));
  }
}
