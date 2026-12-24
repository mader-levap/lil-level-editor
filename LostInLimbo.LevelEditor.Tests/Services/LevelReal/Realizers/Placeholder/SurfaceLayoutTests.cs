using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="PanelLayout"/> and <see cref="HalfPanelLayout"/>, with the library's rotations on all planes.
/// </summary>
public sealed class SurfaceLayoutTests
{
  /// <summary>Slack for rounding, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Pivot of the test pieces.</summary>
  private static readonly NumVector3 Pivot = new(2, -3, 4.5f);

  /// <summary>Asserts that a box spans two local corners of a piece at <see cref="Pivot"/>.</summary>
  private static void AssertSpans(NumQuaternion rotation, NumVector3 localFrom, NumVector3 localTo, LevelBox box)
  {
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    NumVector3 a = LevelCoordinates.ToLevelPosition(bounds.Minimum), b = LevelCoordinates.ToLevelPosition(bounds.Maximum);
    NumVector3 from = Pivot + NumVector3.Transform(localFrom, rotation), to = Pivot + NumVector3.Transform(localTo, rotation);
    Assert.True((NumVector3.Min(a, b) - NumVector3.Min(from, to)).Length() < Tolerance, $"From {NumVector3.Min(a, b)}, not {NumVector3.Min(from, to)}.");
    Assert.True((NumVector3.Max(a, b) - NumVector3.Max(from, to)).Length() < Tolerance, $"To {NumVector3.Max(a, b)}, not {NumVector3.Max(from, to)}.");
  }

  /// <summary>
  /// A panel's halves meet on the plane of its face; the back one lies at local −Y. Its size is its scale.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  public void Panel_HalvesMeetOnThePlane(EnDimension axis)
  {
    // Arrange
    NumQuaternion rotation = PanelMap.PanelRotation(axis);

    // Act
    PanelBoxes boxes = PanelLayout.Layout(Pivot, rotation, new NumVector3(1, 0.3f, 2));

    // Assert
    AssertSpans(rotation, new NumVector3(0, -0.15f, 0), new NumVector3(1, 0, 2), boxes.Back);
    AssertSpans(rotation, NumVector3.Zero, new NumVector3(1, 0.15f, 2), boxes.Front);
  }

  /// <summary>
  /// A half panel's box lies behind its surface, seen from the side it shows itself to, and stands out as far as asked. The
  /// scale across the surface makes no difference.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X, false)]
  [InlineData(EnDimension.X, true)]
  [InlineData(EnDimension.Y, false)]
  [InlineData(EnDimension.Y, true)]
  [InlineData(EnDimension.Z, false)]
  [InlineData(EnDimension.Z, true)]
  public void HalfPanel_LiesBehindItsSurface(EnDimension axis, bool isTowardPlus)
  {
    // Arrange
    NumQuaternion rotation = PanelMap.HalfPanelRotation(axis, isTowardPlus);
    foreach (float standOut in new[] { 0.0f, HalfPanelLayout.StandOut })
    {
      // Act
      LevelBox box = HalfPanelLayout.Layout(Pivot, rotation, new NumVector3(1.5f, 7, 0.25f), standOut);

      // Assert
      AssertSpans(rotation, new NumVector3(0, -HalfPanelLayout.Depth, 0), new NumVector3(1.5f, standOut, 0.25f), box);
    }
  }
}
