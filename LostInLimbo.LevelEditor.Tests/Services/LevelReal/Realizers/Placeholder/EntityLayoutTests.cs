using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="EntityLayout"/>.
/// </summary>
public sealed class EntityLayoutTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Entity pivot used by the tests, library frame.</summary>
  private static readonly NumVector3 Pivot = new(1.0f, 2.0f, 0.0f);

  /// <summary>Quarter turn about library Z: local +Y (facing) turns to library −X.</summary>
  private static readonly NumQuaternion QuarterTurn = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f);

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

  /// <summary>Asserts two library vectors are equal within <see cref="Tolerance"/>.</summary>
  private static void AssertNear(NumVector3 expected, NumVector3 actual)
    => Assert.True(NumVector3.Distance(expected, actual) < Tolerance, $"Expected {expected}, got {actual}.");

  /// <summary>A table: 1.6 × 0.8 × 0.75 m, pivot at the bottom center.</summary>
  private static EntityPieceData Table => new(1, "debug.ent.table", new NumVector3(-0.8f, -0.4f, 0.0f), new NumVector3(0.8f, 0.4f, 0.75f), []);

  /// <summary>
  /// The body spans the type box around the pivot, also when turned.
  /// </summary>
  [Fact]
  public void Layout_Body_SpansTypeBox()
  {
    // Act
    EntityVisual straight = EntityLayout.Layout(Pivot, NumQuaternion.Identity, Table);
    EntityVisual turned = EntityLayout.Layout(Pivot, QuarterTurn, Table);

    // Assert: Unturned box as given; turned box swaps the X and Y extents.
    (NumVector3 min, NumVector3 max) = Bounds(straight.Body);
    AssertNear(Pivot + Table.BoxMin, min);
    AssertNear(Pivot + Table.BoxMax, max);
    (min, max) = Bounds(turned.Body);
    AssertNear(Pivot + new NumVector3(-0.4f, -0.8f, 0.0f), min);
    AssertNear(Pivot + new NumVector3(0.4f, 0.8f, 0.75f), max);
  }

  /// <summary>
  /// The facing tab sits on the +Y face: 30% of its width and height, centered, 3 cm deep; it follows a turn.
  /// </summary>
  [Fact]
  public void Layout_FacingTab_OnFacingFace()
  {
    // Act
    EntityVisual straight = EntityLayout.Layout(Pivot, NumQuaternion.Identity, Table);
    EntityVisual turned = EntityLayout.Layout(Pivot, QuarterTurn, Table);

    // Assert: Unturned tab out of the +Y face.
    float halfWidth = 1.6f * EntityLayout.FacingTabFraction / 2.0f;
    float halfHeight = 0.75f * EntityLayout.FacingTabFraction / 2.0f;
    Assert.NotNull(straight.FacingTab);
    (NumVector3 min, NumVector3 max) = Bounds(straight.FacingTab);
    AssertNear(Pivot + new NumVector3(-halfWidth, 0.4f, 0.375f - halfHeight), min);
    AssertNear(Pivot + new NumVector3(halfWidth, 0.4f + EntityLayout.FacingTabDepth, 0.375f + halfHeight), max);

    // Assert: Turned tab out of the −X face.
    Assert.NotNull(turned.FacingTab);
    (min, max) = Bounds(turned.FacingTab);
    Assert.Equal(Pivot.X - 0.4f - EntityLayout.FacingTabDepth, min.X, Tolerance);
    Assert.Equal(Pivot.X - 0.4f, max.X, Tolerance);
  }

  /// <summary>
  /// Things that lie flat have no tab.
  /// </summary>
  /// <param name="height">Height, meters.</param>
  /// <param name="hasTab">Whether a tab is expected.</param>
  [Theory]
  [InlineData(0.01f, false)]
  [InlineData(0.019f, false)]
  [InlineData(0.02f, true)]
  public void Layout_FlatEntity_HasNoTab(float height, bool hasTab)
  {
    // Arrange
    var carpet = new EntityPieceData(1, "test.carpet", new NumVector3(-1, -1, 0), new NumVector3(1, 1, height), []);

    // Act + Assert
    Assert.True(EntityLayout.Layout(Pivot, NumQuaternion.Identity, carpet).FacingTab != null == hasTab, $"{height} m high: {(hasTab ? "no tab" : "a tab")}.");
  }
}
