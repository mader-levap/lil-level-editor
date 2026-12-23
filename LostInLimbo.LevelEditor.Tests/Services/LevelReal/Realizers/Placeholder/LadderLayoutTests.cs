using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="LadderLayout"/>.
/// </summary>
public sealed class LadderLayoutTests
{
  /// <summary>Tolerance for float comparisons, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>The placeholder's ladder: 0.45 m wide, 0.15 m deep, 3 m high.</summary>
  private static readonly NumVector3 Scale = new(0.45f, 0.15f, 3);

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
  /// Unturned, two rails run the full height, off the wall by the stand-off, their outer faces the ladder's width
  /// apart.
  /// </summary>
  [Fact]
  public void Layout_Unturned_TwoFullHeightRailsOffTheWall()
  {
    // Act
    LadderParts ladder = LadderLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale);

    // Assert: −X rail, then +X rail; both from the floor to the height, StandOff..StandOff + RailSize from the wall.
    Assert.True(ladder.Rails.Count == 2, $"{ladder.Rails.Count} rails.");
    (NumVector3 leftMin, NumVector3 leftMax) = Bounds(ladder.Rails[0]);
    (NumVector3 rightMin, NumVector3 rightMax) = Bounds(ladder.Rails[1]);
    Assert.True(Near(leftMin.X, -Scale.X / 2) && Near(rightMax.X, Scale.X / 2), $"Rails span X {leftMin.X}..{rightMax.X}.");
    Assert.True(Near(leftMax.X - leftMin.X, LadderLayout.RailSize) && Near(rightMax.X - rightMin.X, LadderLayout.RailSize), "Rail width is off.");
    foreach ((NumVector3 min, NumVector3 max) in new[] { (leftMin, leftMax), (rightMin, rightMax) })
    {
      Assert.True(Near(min.Z, 0.0f) && Near(max.Z, Scale.Z), $"Rail Z {min.Z}..{max.Z}.");
      Assert.True(Near(min.Y, LadderLayout.StandOff) && Near(max.Y, LadderLayout.StandOff + LadderLayout.RailSize), $"Rail Y {min.Y}..{max.Y}.");
    }
  }

  /// <summary>
  /// Rungs sit at every multiple of the spacing below the top, between the rails and inside their depth.
  /// </summary>
  /// <param name="height">Ladder height, meters.</param>
  /// <param name="expected">Expected rung count.</param>
  [Theory]
  [InlineData(3.0f, 9)]
  [InlineData(3.1f, 10)]
  [InlineData(0.2f, 0)]
  public void Layout_RungsEverySpacingBelowTheTop(float height, int expected)
  {
    // Act
    LadderParts ladder = LadderLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale with { Z = height });

    // Assert: The count, each rung's center height, and every rung between the rails within their depth.
    Assert.True(ladder.Rungs.Count == expected, $"Height {height}: {ladder.Rungs.Count} rungs, expected {expected}.");
    float inner = Scale.X / 2 - LadderLayout.RailSize;
    for (int index = 0; index < ladder.Rungs.Count; index++)
    {
      (NumVector3 min, NumVector3 max) = Bounds(ladder.Rungs[index]);
      Assert.True(Near((min.Z + max.Z) / 2, (index + 1) * LadderLayout.RungSpacing) && max.Z <= height + Tolerance, $"Rung {index} Z {min.Z}..{max.Z}.");
      Assert.True(Near(min.X, -inner) && Near(max.X, inner), $"Rung {index} X {min.X}..{max.X}.");
      Assert.True(min.Y >= LadderLayout.StandOff - Tolerance && max.Y <= LadderLayout.StandOff + LadderLayout.RailSize + Tolerance, $"Rung {index} Y {min.Y}..{max.Y}.");
    }
  }

  /// <summary>
  /// The scale's X is the ladder's width; a turned ladder stands off its wall along its turned +Y.
  /// </summary>
  [Fact]
  public void Layout_ScaledAndTurned_FollowsScaleAndRotation()
  {
    // Arrange: 0.9 m wide, turned so local +Y points to +X (a ladder on a −X wall), at a pivot.
    var pivot = new NumVector3(4.075f, 2.5f, 0.1f);
    NumQuaternion rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, -MathF.PI / 2);

    // Act
    LadderParts ladder = LadderLayout.Layout(pivot, rotation, Scale with { X = 0.9f });

    // Assert: Rails off the wall along +X; their outer faces 0.9 m apart, along Y.
    (NumVector3 aMin, NumVector3 aMax) = Bounds(ladder.Rails[0]);
    (NumVector3 bMin, NumVector3 bMax) = Bounds(ladder.Rails[1]);
    Assert.True(Near(aMin.X, pivot.X + LadderLayout.StandOff) && Near(aMax.X, pivot.X + LadderLayout.StandOff + LadderLayout.RailSize), $"Rail X {aMin.X}..{aMax.X}.");
    float span = MathF.Max(aMax.Y, bMax.Y) - MathF.Min(aMin.Y, bMin.Y);
    Assert.True(Near(span, 0.9f), $"Rails span {span} m across.");
    Assert.True(Near(aMin.Z, pivot.Z) && Near(aMax.Z, pivot.Z + Scale.Z), $"Rail Z {aMin.Z}..{aMax.Z}.");
  }

  /// <summary>
  /// A ladder with room to spare keeps its rails' size and stand-off (so one that fills its cell is drawn at the wall),
  /// and in one too small for them everything shrinks to stay inside its width and depth.
  /// </summary>
  /// <param name="width">Ladder width, meters.</param>
  /// <param name="depth">Ladder depth, meters.</param>
  /// <param name="railWidth">Expected rail width, meters.</param>
  /// <param name="front">Expected distance from the wall to the rails, meters.</param>
  /// <param name="back">Expected distance from the wall to the rails' far side, meters.</param>
  [Theory]
  [InlineData(1.0f, 1.0f, 0.05f, 0.1f, 0.15f)]
  [InlineData(0.45f, 0.06f, 0.05f, 0.04f, 0.06f)]
  [InlineData(0.09f, 0.15f, 0.03f, 0.1f, 0.15f)]
  [InlineData(0.09f, 0.03f, 0.03f, 0.02f, 0.03f)]
  public void Layout_AnySize_StaysInsideItsWidthAndDepth(float width, float depth, float railWidth, float front, float back)
  {
    // Act
    LadderParts ladder = LadderLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, new NumVector3(width, depth, 3));

    // Assert: The rails' outer faces are the width apart, each at its size and distance from the wall.
    (NumVector3 leftMin, NumVector3 leftMax) = Bounds(ladder.Rails[0]);
    (NumVector3 rightMin, NumVector3 rightMax) = Bounds(ladder.Rails[1]);
    Assert.True(Near(leftMin.X, -width / 2) && Near(rightMax.X, width / 2), $"Rails span X {leftMin.X}..{rightMax.X}.");
    Assert.True(Near(leftMax.X - leftMin.X, railWidth) && Near(rightMax.X - rightMin.X, railWidth), $"Rails are {leftMax.X - leftMin.X} and {rightMax.X - rightMin.X} m wide.");
    Assert.True(Near(leftMin.Y, front) && Near(leftMax.Y, back), $"Rail Y {leftMin.Y}..{leftMax.Y}.");

    // Assert: The rungs lie between the rails, within their depth, and have a size.
    Assert.NotEmpty(ladder.Rungs);
    foreach (LevelBox rung in ladder.Rungs)
    {
      (NumVector3 min, NumVector3 max) = Bounds(rung);
      Assert.True(Near(min.X, leftMax.X) && Near(max.X, rightMin.X) && max.X > min.X, $"Rung X {min.X}..{max.X}.");
      Assert.True(min.Y >= front - Tolerance && max.Y <= back + Tolerance && max.Y > min.Y, $"Rung Y {min.Y}..{max.Y}.");
    }
  }

  /// <summary>
  /// A scale component that is not positive and finite is refused.
  /// </summary>
  [Fact]
  public void Layout_BadScale_Throws()
  {
    // Act + Assert: Refused.
    Assert.Throws<ArgumentOutOfRangeException>(() => LadderLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale with { Z = 0.0f }));
    Assert.Throws<ArgumentOutOfRangeException>(() => LadderLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale with { X = float.NaN }));
  }
}
