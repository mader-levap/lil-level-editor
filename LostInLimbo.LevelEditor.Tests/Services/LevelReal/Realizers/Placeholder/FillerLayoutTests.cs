using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="FillerLayout"/>.
/// </summary>
public sealed class FillerLayoutTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>
  /// The filler box spans from its pivot (minimum corner) to pivot + scale on every library axis.
  /// </summary>
  [Fact]
  public void Layout_SpansFromMinCornerBySize()
  {
    // Arrange: A thin, tall filler (0.1 × 0.2 × 3 m).
    var pivot = new NumVector3(1.9f, -0.1f, 0.0f);
    var scale = new NumVector3(0.1f, 0.2f, 3.0f);

    // Act
    LevelBox box = FillerLayout.Layout(pivot, NumQuaternion.Identity, scale);

    // Assert: World bounds, converted back to the library frame (x, y, z) = Stride (x, −z, y).
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    Assert.Equal(pivot.X, bounds.Minimum.X, Tolerance);
    Assert.Equal(pivot.X + scale.X, bounds.Maximum.X, Tolerance);
    Assert.Equal(pivot.Y, -bounds.Maximum.Z, Tolerance);
    Assert.Equal(pivot.Y + scale.Y, -bounds.Minimum.Z, Tolerance);
    Assert.Equal(pivot.Z, bounds.Minimum.Y, Tolerance);
    Assert.Equal(pivot.Z + scale.Z, bounds.Maximum.Y, Tolerance);
  }
}
