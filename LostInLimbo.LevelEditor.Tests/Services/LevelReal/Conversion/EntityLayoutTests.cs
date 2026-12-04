using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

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

  /// <summary>Asserts two Stride vectors are equal within <see cref="Tolerance"/>.</summary>
  private static void AssertNear(Vector3 expected, Vector3 actual)
    => Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"Expected {expected}, got {actual}.");

  /// <summary>A table: 1.6 × 0.8 × 0.75 m, pivot at the bottom centre.</summary>
  private static EntityPieceData Table => new(1, "debug.ent.table", new NumVector3(-0.8f, -0.4f, 0.0f), new NumVector3(0.8f, 0.4f, 0.75f));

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
  /// The facing tab sits on the +Y face: 30% of its width and height, centred, 3 cm deep; it follows a turn.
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
  /// The carpet has no tab and no light; furniture has no light.
  /// </summary>
  [Fact]
  public void Layout_Carpet_NoTabNoLight()
  {
    // Arrange
    var carpet = new EntityPieceData(1, "debug.ent.carpet", new NumVector3(-1, -1, 0), new NumVector3(1, 1, 0.01f));

    // Act
    EntityVisual visual = EntityLayout.Layout(Pivot, NumQuaternion.Identity, carpet);

    // Assert: Body only.
    Assert.Null(visual.FacingTab);
    Assert.Null(visual.Light);
    Assert.Null(EntityLayout.Layout(Pivot, NumQuaternion.Identity, Table).Light);
  }

  /// <summary>
  /// A standing lamp's point light sits near the top of its box; a ceiling lamp's just under its box.
  /// </summary>
  [Fact]
  public void Layout_PointLamps_LightPositions()
  {
    // Arrange
    var standing = new EntityPieceData(1, "debug.ent.lamp.standing", new NumVector3(-0.2f, -0.2f, 0.0f), new NumVector3(0.2f, 0.2f, 1.7f));
    var ceiling = new EntityPieceData(2, "debug.ent.lamp.ceiling", new NumVector3(-0.25f, -0.25f, -0.4f), new NumVector3(0.25f, 0.25f, 0.0f));
    var ceilingPivot = new NumVector3(1.0f, 2.0f, 3.0f);

    // Act
    LightPlacement? standingLight = EntityLayout.Layout(Pivot, NumQuaternion.Identity, standing).Light;
    LightPlacement? ceilingLight = EntityLayout.Layout(ceilingPivot, NumQuaternion.Identity, ceiling).Light;

    // Assert: Point lights at the expected Stride positions (library (x, y, z) → Stride (x, z, −y)).
    Assert.NotNull(standingLight);
    Assert.Equal(EnLightKind.Point, standingLight.Kind);
    AssertNear(new Vector3(1.0f, 1.7f - EntityLayout.StandingLightDrop, -2.0f), standingLight.Position);
    Assert.NotNull(ceilingLight);
    Assert.Equal(EnLightKind.Point, ceilingLight.Kind);
    AssertNear(new Vector3(1.0f, 3.0f - 0.4f - EntityLayout.CeilingLightDrop, -2.0f), ceilingLight.Position);
  }

  /// <summary>
  /// A wall lamp's spot light sits on its +Y face and shines along its facing, also when facing library −Y
  /// (the spot's own −Z then points opposite to Stride −Z).
  /// </summary>
  [Theory]
  [InlineData(90.0f)]
  [InlineData(180.0f)]
  [InlineData(0.0f)]
  public void Layout_WallLamp_SpotAlongFacing(float yawDegrees)
  {
    // Arrange
    var wallLamp = new EntityPieceData(1, "debug.ent.lamp.wall", new NumVector3(-0.15f, -0.2f, -0.15f), new NumVector3(0.15f, 0.0f, 0.15f));
    NumQuaternion rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathUtil.DegreesToRadians(yawDegrees));

    // Act
    LightPlacement? light = EntityLayout.Layout(Pivot, rotation, wallLamp).Light;

    // Assert: Spot at the +Y face centre (the pivot here), shining along the entity's +Y in Stride.
    Assert.NotNull(light);
    Assert.Equal(EnLightKind.Spot, light.Kind);
    AssertNear(new Vector3(Pivot.X, Pivot.Z, -Pivot.Y), light.Position);
    NumVector3 facing = NumVector3.Transform(NumVector3.UnitY, rotation);
    var expected = new Vector3(facing.X, facing.Z, -facing.Y);
    AssertNear(expected, Vector3.Transform(-Vector3.UnitZ, light.Rotation));
  }
}
