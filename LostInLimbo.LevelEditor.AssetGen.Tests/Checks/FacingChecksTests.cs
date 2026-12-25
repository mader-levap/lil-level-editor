using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Checks;
using LostInLimbo.LevelEditor.AssetGen.Glb;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Checks;

/// <summary>
/// Tests of <see cref="FacingChecks"/> with boxes made of single sides.
/// </summary>
public class FacingChecksTests
{
  /// <summary>Directions of the sides of a box.</summary>
  private static readonly Vector3[] Sides = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];

  /// <summary>
  /// One side of a box of 1 m at the origin.
  /// </summary>
  /// <param name="direction">Direction of the side.</param>
  /// <param name="isFlipped">Whether it shows its back, with the normal turned as well, as Blender does it.</param>
  /// <param name="isNormalWrong">Whether the normal points to the back.</param>
  /// <param name="material">Material.</param>
  /// <param name="offset">Where the box is.</param>
  /// <returns>Side.</returns>
  private static GlbSurface Side(Vector3 direction, bool isFlipped = false, bool isNormalWrong = false, string material = "body", Vector3 offset = default)
  {
    Vector3 first = new(MathF.Abs(direction.Y), MathF.Abs(direction.Z), MathF.Abs(direction.X)), second = Vector3.Cross(direction, first);
    Vector3[] points = [.. new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(corner => offset + (direction + first * corner.Item1 + second * corner.Item2) / 2f)];
    Vector3 normal = isFlipped != isNormalWrong ? -direction : direction;
    return new GlbSurface("part", material, points, [normal, normal, normal, normal], [], isFlipped ? [2, 1, 0, 3, 2, 0] : [0, 1, 2, 0, 2, 3]);
  }

  /// <summary>
  /// Checks sides together.
  /// </summary>
  /// <param name="sides">Sides.</param>
  /// <returns>Findings.</returns>
  private static IReadOnlyList<Finding> Check(params IEnumerable<GlbSurface> sides) => FacingChecks.Check("test.glb", new GlbModel([.. sides], []));

  /// <summary>
  /// Checks that there is one finding.
  /// </summary>
  /// <param name="isError">Whether it is an error.</param>
  /// <param name="text">Part of its message.</param>
  /// <param name="findings">Findings.</param>
  private static void AssertSingle(bool isError, string text, IReadOnlyList<Finding> findings)
  {
    Finding finding = Assert.Single(findings);
    Assert.Equal(isError, finding.IsError);
    Assert.Contains(text, finding.Message);
  }

  /// <summary>Shapes that are right: closed, open, flat, with several materials, and boxes that touch.</summary>
  [Fact]
  public void Good_HasNoFindings()
  {
    // Act, Assert
    Assert.Empty(Check(Sides.Select(side => Side(side))));
    Assert.Empty(Check(Sides[..5].Select(side => Side(side))));
    Assert.Empty(Check(Side(Vector3.UnitY)));
    Assert.Empty(Check(Sides.Select((side, i) => Side(side, material: $"slot{i % 2}"))));
    Assert.Empty(Check(Sides.Select(side => Side(side)).Concat(Sides.Select(side => Side(side, offset: Vector3.UnitZ)))));
  }

  /// <summary>One flipped side, with its normal: an error in a closed box, a warning in an open one.</summary>
  [Fact]
  public void FlippedFace_IsFound()
  {
    // Act, Assert
    AssertSingle(true, "from [-0.5, -0.5, -0.5] to [0.5, 0.5, 0.5] has flipped faces", Check(Sides.Select((side, i) => Side(side, isFlipped: i == 2))));
    AssertSingle(false, "has flipped faces", Check(Sides[..5].Select((side, i) => Side(side, isFlipped: i == 2))));
  }

  /// <summary>A flipped side is also found when it has another material.</summary>
  [Fact]
  public void FlippedFace_WithOtherMaterial_IsFound() =>
    AssertSingle(true, "has flipped faces", Check(Sides.Select((side, i) => Side(side, isFlipped: i == 2, material: i == 2 ? "front" : "body"))));

  /// <summary>A box that is inside out, closed and open, also next to a good one.</summary>
  [Fact]
  public void InsideOut_IsFound()
  {
    // Act, Assert
    AssertSingle(true, "is inside out", Check(Sides.Select(side => Side(side, isFlipped: true))));
    AssertSingle(false, "is inside out", Check(Sides[..5].Select(side => Side(side, isFlipped: true))));
    AssertSingle(true, "from [2.5", Check(Sides.Select(side => Side(side)).Concat(Sides.Select(side => Side(side, isFlipped: true, offset: new(3f, 0f, 0f))))));
  }

  /// <summary>Normals that point to the back of right faces.</summary>
  [Fact]
  public void WrongNormals_AreFound() =>
    AssertSingle(true, "2 triangle(s) whose normals point to their back", Check(Sides.Select((side, i) => Side(side, isNormalWrong: i == 0))));
}
