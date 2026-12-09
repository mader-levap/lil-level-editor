using LostInLimbo.LevelEditor.Extra.Machinima.Animations;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for <see cref="MchAnimationCatalog"/> and <see cref="MchWaypointCodeFormatter"/>.
/// </summary>
public sealed class MchAnimationCatalogTests
{
  /// <summary>Every hardcoded animation builds without throwing (its data passes validation).</summary>
  [Fact]
  public void Build_AllAnimations_AreValid()
  {
    foreach (EnMchAnimationId id in Enum.GetValues<EnMchAnimationId>())
    {
      // Act: Build.
      MchAnimation animation = MchAnimationCatalog.Build(id);

      // Assert: Has motion.
      Assert.NotEmpty(animation.Tracks);
      Assert.True(animation.DurationSeconds > 0f);
    }
  }

  /// <summary>The selected animation builds.</summary>
  [Fact]
  public void BuildSelected_Builds()
  {
    // Act: Build the selected one.
    MchAnimation animation = MchAnimationCatalog.BuildSelected();

    // Assert: Built.
    Assert.NotNull(animation);
  }

  /// <summary>
  /// The logged waypoint line round-trips: yaw/pitch/roll printed from a rotation rebuild the same rotation through
  /// <see cref="MchWaypoint.FromYawPitchRoll"/>.
  /// </summary>
  [Fact]
  public void Formatter_YawPitchRoll_RoundTrips()
  {
    // Arrange: A rotation with all three angles.
    Quaternion rotation = Quaternion.RotationYawPitchRoll(
      MathUtil.DegreesToRadians(35f), MathUtil.DegreesToRadians(-20f), MathUtil.DegreesToRadians(8f));

    // Act: Format.
    string line = MchWaypointCodeFormatter.Format(new Vector3(1.5f, -2f, 10.25f), rotation);

    // Assert: Position and angles are printed as C# floats.
    Assert.Equal("MchWaypoint.FromYawPitchRoll(0f, new Vector3(1.50f, -2.00f, 10.25f), 35.00f, -20.00f, 8.00f),", line);
  }

  /// <summary>
  /// Tiny negative values that round to zero print as "0.00f", not "-0.00f".
  /// </summary>
  [Fact]
  public void Formatter_TinyNegative_NoNegativeZero()
  {
    // Arrange: A tiny negative position component and a tiny negative yaw.
    Quaternion rotation = Quaternion.RotationYawPitchRoll(MathUtil.DegreesToRadians(-0.001f), 0f, 0f);

    // Act
    string line = MchWaypointCodeFormatter.Format(new Vector3(-0.001f, 0f, -0.004f), rotation);

    // Assert: No negative zero anywhere.
    Assert.DoesNotContain("-0.00f", line);
    Assert.Equal("MchWaypoint.FromYawPitchRoll(0f, new Vector3(0.00f, 0.00f, 0.00f), 0.00f, 0.00f, 0.00f),", line);
  }
}
