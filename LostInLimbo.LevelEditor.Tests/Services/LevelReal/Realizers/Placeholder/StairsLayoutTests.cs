using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="StairsLayout"/>.
/// </summary>
public sealed class StairsLayoutTests
{
  /// <summary>Tolerance for float comparisons, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>The placeholder's staircase: 1 wide, 5 long, a 3 m rise.</summary>
  private static readonly NumVector3 Scale = new(1, 5, 3);

  /// <summary>
  /// Library-frame bounds of a Stride box.
  /// </summary>
  private static (NumVector3 Min, NumVector3 Max) Bounds(LevelBox box)
  {
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    // Library (x, y, z) = Stride (x, −z, y), so the Stride z extremes swap.
    return (new NumVector3(bounds.Minimum.X, -bounds.Maximum.Z, bounds.Minimum.Y),
            new NumVector3(bounds.Maximum.X, -bounds.Minimum.Z, bounds.Maximum.Y));
  }

  /// <summary>Whether two floats are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(float a, float b) => MathF.Abs(a - b) <= Tolerance;

  /// <summary>
  /// The step count is the rise over the highest riser, rounded up: the library's rule.
  /// </summary>
  [Theory]
  [InlineData(3.0f, 17)]
  [InlineData(4.0f, 23)]
  [InlineData(1.8f, 10)]
  [InlineData(0.01f, 1)]
  public void StepCount_IsCeilOfRiseOverMaxRiser(float rise, int expected)
  {
    // Act + Assert: The library's count.
    Assert.True(StairsLayout.StepCount(rise) == expected, $"Rise {rise}: {StairsLayout.StepCount(rise)} steps, expected {expected}.");
  }

  /// <summary>
  /// A rise or a scale that is not positive and finite is refused.
  /// </summary>
  [Fact]
  public void StepCountAndLayout_BadSizes_Throw()
  {
    // Act + Assert: Refused.
    Assert.Throws<ArgumentOutOfRangeException>(() => StairsLayout.StepCount(0.0f));
    Assert.Throws<ArgumentOutOfRangeException>(() => StairsLayout.StepCount(float.NaN));
    Assert.Throws<ArgumentOutOfRangeException>(() => StairsLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale with { X = 0.0f }));
    Assert.Throws<ArgumentOutOfRangeException>(() => StairsLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale with { Y = -1.0f }));
  }

  /// <summary>
  /// Stairs narrowed beside a wall are as wide as their scale says, centered on the pivot.
  /// </summary>
  /// <param name="width">Stairs width, meters.</param>
  [Theory]
  [InlineData(0.75f)]
  [InlineData(0.925f)]
  public void Layout_NarrowedStairs_HaveTheirWidth(float width)
  {
    // Act: The pivot in the middle of the width, off the wall.
    StairsParts stairs = StairsLayout.Layout(new NumVector3(1.0f - width / 2, 0, 0), NumQuaternion.Identity, Scale with { X = width });

    // Assert: Every step ends at the cell's edge and starts its width before it.
    foreach (LevelBox step in stairs.Steps)
    {
      (NumVector3 min, NumVector3 max) = Bounds(step);
      Assert.True(Near(min.X, 1.0f - width) && Near(max.X, 1.0f), $"Step spans X {min.X}..{max.X}.");
    }
  }

  /// <summary>
  /// Unturned, the steps stand on the floor, tile the length from the pivot without gaps or overlap, rise one riser
  /// each, span the width around the pivot, and the last one ends the top step drop below the rise at the far end.
  /// </summary>
  [Fact]
  public void Layout_Unturned_StepsTileTheBoxUpToTheRise()
  {
    // Arrange: A pivot off the origin.
    var pivot = new NumVector3(2.5f, 1.0f, 0.1f);

    // Act
    StairsParts stairs = StairsLayout.Layout(pivot, NumQuaternion.Identity, Scale);

    // Assert: 17 steps, each tiling its share of the length and reaching its own height.
    int count = StairsLayout.StepCount(Scale.Z);
    Assert.True(stairs.Steps.Count == count, $"{stairs.Steps.Count} steps, expected {count}.");
    for (int index = 0; index < count; index++)
    {
      (NumVector3 min, NumVector3 max) = Bounds(stairs.Steps[index]);
      Assert.True(Near(min.X, pivot.X - 0.5f) && Near(max.X, pivot.X + 0.5f), $"Step {index} spans X {min.X}..{max.X}.");
      Assert.True(Near(min.Y, pivot.Y + index * Scale.Y / count) && Near(max.Y, pivot.Y + (index + 1) * Scale.Y / count),
        $"Step {index} spans Y {min.Y}..{max.Y}.");
      float drop = index == count - 1 ? StairsLayout.TopStepDrop : 0.0f;
      Assert.True(Near(min.Z, pivot.Z) && Near(max.Z, pivot.Z + (index + 1) * Scale.Z / count - drop), $"Step {index} spans Z {min.Z}..{max.Z}.");
    }
    (NumVector3 _, NumVector3 top) = Bounds(stairs.Steps[^1]);
    Assert.True(Near(top.Y, pivot.Y + Scale.Y) && Near(top.Z, pivot.Z + Scale.Z - StairsLayout.TopStepDrop), $"The last step ends at {top}.");
  }

  /// <summary>
  /// The last step ends a hair below the rise, so it does not z-fight with the upper floor where the stairs clip into
  /// it, yet stays above the step before it, however small the rise.
  /// </summary>
  [Theory]
  [InlineData(3.0f)]
  [InlineData(0.01f)]
  [InlineData(0.001f)]
  public void Layout_LastStep_EndsJustBelowTheRise(float rise)
  {
    // Act
    StairsParts stairs = StairsLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale with { Z = rise });

    // Assert: Below the rise by at most 5 mm, and still a step of its own.
    float top = Bounds(stairs.Steps[^1]).Max.Z;
    float previousTop = stairs.Steps.Count > 1 ? Bounds(stairs.Steps[^2]).Max.Z : 0.0f;
    Assert.True(top < rise && rise - top <= 0.005f, $"Rise {rise}: the last step ends at {top}.");
    Assert.True(top > previousTop, $"Rise {rise}: the last step ends at {top}, the one before at {previousTop}.");
  }

  /// <summary>
  /// A staircase turned to climb toward +X (yaw −90°) puts its steps along +X, rising that way.
  /// </summary>
  [Fact]
  public void Layout_HeadingEast_ClimbsAlongPlusX()
  {
    // Arrange: Yaw −90° turns local +Y to +X.
    NumQuaternion rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, -MathF.PI / 2);

    // Act
    StairsParts stairs = StairsLayout.Layout(NumVector3.Zero, rotation, Scale);

    // Assert: The first step starts at X 0, within Y ±0.5; the last ends at X 5, just below the full rise.
    (NumVector3 firstMin, NumVector3 firstMax) = Bounds(stairs.Steps[0]);
    (NumVector3 lastMin, NumVector3 lastMax) = Bounds(stairs.Steps[^1]);
    Assert.True(Near(firstMin.X, 0.0f) && firstMax.X < lastMin.X, $"First step X {firstMin.X}..{firstMax.X}, last from {lastMin.X}.");
    Assert.True(Near(lastMax.X, Scale.Y) && Near(lastMax.Z, Scale.Z - StairsLayout.TopStepDrop), $"Last step ends at {lastMax}.");
    Assert.True(Near(firstMin.Y, -0.5f) && Near(firstMax.Y, 0.5f), $"First step Y {firstMin.Y}..{firstMax.Y}.");
  }
}
