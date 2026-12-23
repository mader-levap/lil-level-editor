using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="SpawnMarkerLayout"/>.
/// </summary>
public sealed class SpawnMarkerLayoutTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>The spawn's type box: 0.6 × 0.6 × 1.8 m, pivot at the bottom center.</summary>
  private static readonly EntityPieceData Spawn = new(1, "debug.ent.spawn.start", new NumVector3(-0.3f, -0.3f, 0.0f), new NumVector3(0.3f, 0.3f, 1.8f), []);

  /// <summary>Asserts two Stride vectors are equal within <see cref="Tolerance"/>.</summary>
  private static void AssertNear(Vector3 expected, Vector3 actual)
    => Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"Expected {expected}, got {actual}.");

  /// <summary>
  /// The capsule fills the type box: centered in it, scaled to width × height / 2 × depth (unit capsule is 2 tall).
  /// </summary>
  [Fact]
  public void Layout_CapsuleFillsBox()
  {
    // Act
    SpawnMarkerParts parts = SpawnMarkerLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, Spawn);

    // Assert: Center at half height; Stride scale (0.6, 0.9, 0.6).
    AssertNear(new Vector3(0.0f, 0.9f, 0.0f), parts.Capsule.Center);
    AssertNear(new Vector3(0.6f, 0.9f, 0.6f), parts.Capsule.Scale);
  }

  /// <summary>
  /// The arrow points along the entity's facing and its tip reaches past the +Y face, also when turned.
  /// </summary>
  [Theory]
  [InlineData(0.0f)]
  [InlineData(90.0f)]
  [InlineData(180.0f)]
  public void Layout_ArrowAlongFacing(float yawDegrees)
  {
    // Arrange
    NumQuaternion rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathUtil.DegreesToRadians(yawDegrees));
    NumVector3 libraryFacing = NumVector3.Transform(NumVector3.UnitY, rotation);
    var facing = new Vector3(libraryFacing.X, libraryFacing.Z, -libraryFacing.Y);

    // Act
    SpawnMarkerParts parts = SpawnMarkerLayout.Layout(NumVector3.Zero, rotation, Spawn);

    // Assert: Shaft and head axes (their Stride +Y) along the facing; tip 0.3 m past the +Y face.
    AssertNear(facing, Vector3.Transform(Vector3.UnitY, parts.ArrowShaft.Rotation));
    AssertNear(facing, Vector3.Transform(Vector3.UnitY, parts.ArrowHead.Rotation));
    Vector3 tip = parts.ArrowHead.Center + facing * (SpawnMarkerLayout.ArrowHeadLength / 2.0f);
    float reach = Vector3.Dot(tip - new Vector3(0.0f, tip.Y, 0.0f), facing);
    Assert.Equal(0.3f + SpawnMarkerLayout.ArrowReach, reach, Tolerance);
    Assert.Equal(1.8f * SpawnMarkerLayout.ArrowHeightFraction, tip.Y, Tolerance);
  }
}
