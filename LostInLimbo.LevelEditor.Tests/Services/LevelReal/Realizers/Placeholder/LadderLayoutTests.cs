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
  /// <summary>Tolerance for float comparisons, metres.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>The placeholder's ladder: one cell across, 3 m high.</summary>
  private static readonly NumVector3 Scale = new(1, 1, 3);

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
    Assert.True(Near(leftMin.X, -LadderLayout.Width / 2) && Near(rightMax.X, LadderLayout.Width / 2), $"Rails span X {leftMin.X}..{rightMax.X}.");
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
  /// <param name="height">Ladder height, metres.</param>
  /// <param name="expected">Expected rung count.</param>
  [Theory]
  [InlineData(3.0f, 9)]
  [InlineData(3.1f, 10)]
  [InlineData(0.2f, 0)]
  public void Layout_RungsEverySpacingBelowTheTop(float height, int expected)
  {
    // Act
    LadderParts ladder = LadderLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale with { Z = height });

    // Assert: The count, each rung's centre height, and every rung between the rails within their depth.
    Assert.True(ladder.Rungs.Count == expected, $"Height {height}: {ladder.Rungs.Count} rungs, expected {expected}.");
    float inner = LadderLayout.Width / 2 - LadderLayout.RailSize;
    for (int index = 0; index < ladder.Rungs.Count; index++)
    {
      (NumVector3 min, NumVector3 max) = Bounds(ladder.Rungs[index]);
      Assert.True(Near((min.Z + max.Z) / 2, (index + 1) * LadderLayout.RungSpacing) && max.Z <= height + Tolerance, $"Rung {index} Z {min.Z}..{max.Z}.");
      Assert.True(Near(min.X, -inner) && Near(max.X, inner), $"Rung {index} X {min.X}..{max.X}.");
      Assert.True(min.Y >= LadderLayout.StandOff - Tolerance && max.Y <= LadderLayout.StandOff + LadderLayout.RailSize + Tolerance, $"Rung {index} Y {min.Y}..{max.Y}.");
    }
  }

  /// <summary>
  /// The scale's X widens the ladder; a turned ladder stands off its wall along its turned +Y.
  /// </summary>
  [Fact]
  public void Layout_ScaledAndTurned_FollowsScaleAndRotation()
  {
    // Arrange: Twice as wide, turned so local +Y points to +X (a ladder on a −X wall), at a pivot.
    var pivot = new NumVector3(4.075f, 2.5f, 0.1f);
    NumQuaternion rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, -MathF.PI / 2);

    // Act
    LadderParts ladder = LadderLayout.Layout(pivot, rotation, Scale with { X = 2.0f });

    // Assert: Rails off the wall along +X; their outer faces twice the width apart, along Y.
    (NumVector3 aMin, NumVector3 aMax) = Bounds(ladder.Rails[0]);
    (NumVector3 bMin, NumVector3 bMax) = Bounds(ladder.Rails[1]);
    Assert.True(Near(aMin.X, pivot.X + LadderLayout.StandOff) && Near(aMax.X, pivot.X + LadderLayout.StandOff + LadderLayout.RailSize), $"Rail X {aMin.X}..{aMax.X}.");
    float span = MathF.Max(aMax.Y, bMax.Y) - MathF.Min(aMin.Y, bMin.Y);
    Assert.True(Near(span, 2 * LadderLayout.Width), $"Rails span {span} m across.");
    Assert.True(Near(aMin.Z, pivot.Z) && Near(aMax.Z, pivot.Z + Scale.Z), $"Rail Z {aMin.Z}..{aMax.Z}.");
  }

  /// <summary>
  /// A scale component that is not positive and finite is refused.
  /// </summary>
  [Fact]
  public void Layout_BadScale_Throws()
  {
    // Act + Assert
    Assert.Throws<ArgumentOutOfRangeException>(() => LadderLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale with { Z = 0.0f }));
    Assert.Throws<ArgumentOutOfRangeException>(() => LadderLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Scale with { X = float.NaN }));
  }
}
