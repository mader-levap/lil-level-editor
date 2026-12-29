using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="LightReader"/>.
/// </summary>
public sealed class LightReaderTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>A piece at (1, 2, 3), a quarter turn around Z and stretched: its +Y looks along −X.</summary>
  private static readonly LilPiece Turned = new()
  {
    Position = new NumVector3(1, 2, 3), Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2), Scale = new NumVector3(2, 3, 1),
  };

  /// <summary>An asset of the test catalog.</summary>
  private static ThmAsset Asset(string key) => TestCatalogs.Surfaces().Assets.Assets[key];

  /// <summary>Asserts two Stride vectors are equal within <see cref="Tolerance"/>.</summary>
  private static void AssertNear(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"Expected {expected}, got {actual}.");

  /// <summary>
  /// A point light is where its offset, stretched and turned with the piece, says; its brightness is that of a bulb.
  /// </summary>
  [Fact]
  public void TryRead_PointLight_TurnsAndScalesItsOffset()
  {
    // Act
    bool ok = LightReader.TryRead(Turned, Asset(TestCatalogs.LampKey), out LightData? light, out string? problem);

    // Assert: Offset (0.1, 0.2, 1), stretched (0.2, 0.6, 1), turned (−0.6, 0.2, 1). Library (x, y, z) is Stride (x, z, −y).
    Assert.True(ok, problem);
    Assert.NotNull(light);
    AssertNear(new Vector3(0.4f, 4.0f, -2.2f), light.Position);
    Assert.Equal((new Color(255, 214, 170), 4.0f, LightReader.IntensityOfBulb), (light.Color, light.Range, light.Intensity));
    Assert.Null(light.Cone);
  }

  /// <summary>
  /// A spot light shines in its direction, turned with the piece but not stretched, whatever its length.
  /// </summary>
  [Fact]
  public void TryRead_SpotLight_TurnsItsDirection()
  {
    // Act
    bool ok = LightReader.TryRead(Turned, Asset(TestCatalogs.SpotLampKey), out LightData? light, out string? problem);

    // Assert: Along the piece's +Y, which looks along −X; twice a bulb's brightness.
    Assert.True(ok, problem);
    Assert.NotNull(light?.Cone);
    AssertNear(-Vector3.UnitX, light.Cone.Direction);
    Assert.Equal((60.0f, 5.0f, 2 * LightReader.IntensityOfBulb), (light.Cone.Angle, light.Range, light.Intensity));
    Assert.Null(light.Profile);
  }

  /// <summary>
  /// A profile comes with its axis, which is turned with the piece but not stretched. A spot light's is that of its cone.
  /// </summary>
  /// <param name="key">Lamp.</param>
  /// <param name="hasCone">Whether it shines in a cone.</param>
  [Theory]
  [InlineData(TestCatalogs.LampKey, false)]
  [InlineData(TestCatalogs.SpotLampKey, true)]
  public void TryRead_Profile_TurnsItsAxis(string key, bool hasCone)
  {
    // Arrange
    ThmAsset asset = Asset(key);
    float[] values = [1, 0.5f, 0];
    asset = asset with { Light = asset.Light! with { Direction = new NumVector3(0, 2, 0), Profile = values } };

    // Act
    bool ok = LightReader.TryRead(Turned, asset, out LightData? light, out string? problem);

    // Assert: Along the piece's +Y, which looks along −X.
    Assert.True(ok, problem);
    Assert.NotNull(light?.Profile);
    AssertNear(-Vector3.UnitX, light.Profile.Axis);
    Assert.Equal(values, light.Profile.Values);
    Assert.Equal(hasCone ? light.Profile.Axis : null, light.Cone?.Direction);
  }

  /// <summary>
  /// An asset without a light, or with one that lights nothing, has none, which is no problem.
  /// </summary>
  [Fact]
  public void TryRead_NoLight_IsNone()
  {
    // Arrange
    ThmAsset lamp = Asset(TestCatalogs.LampKey);

    foreach (ThmAsset asset in new[] { Asset(TestCatalogs.ChairKey), lamp with { Light = lamp.Light! with { Range = 0 } }, lamp with { Light = lamp.Light! with { Intensity = 0 } } })
    {
      // Act + Assert
      Assert.True(LightReader.TryRead(Turned, asset, out LightData? light, out string? problem), problem);
      Assert.Null(light);
    }
  }

  /// <summary>
  /// A light that makes no sense is reported.
  /// </summary>
  [Fact]
  public void TryRead_Senseless_ReportsProblem()
  {
    // Arrange
    ThmAsset lamp = Asset(TestCatalogs.LampKey);
    ThmLight point = lamp.Light!, spot = Asset(TestCatalogs.SpotLampKey).Light!;

    foreach ((ThmLight light, string expected) in new[]
             {
               (point with { Color = "red" }, "color"), (point with { Range = -1 }, "range"), (point with { Intensity = float.NaN }, "intensity"),
               (point with { Offset = new NumVector3(float.PositiveInfinity, 0, 0) }, "offset"), (point with { Kind = (EnThmLightKind)99 }, "kind"),
               (spot with { Direction = null }, "direction"), (spot with { Direction = NumVector3.Zero }, "direction"),
               (spot with { Angle = null }, "angle"), (spot with { Angle = 0 }, "angle"), (spot with { Angle = 360 }, "angle"),
               (point with { Profile = [1, 0] }, "profile"), (point with { Profile = [1, 0], Direction = NumVector3.Zero }, "profile"),
               (spot with { Profile = [1] }, "profile"), (spot with { Profile = [0, 0] }, "profile"), (spot with { Profile = [1, float.NaN] }, "profile"),
             })
    {
      // Act + Assert
      Assert.False(LightReader.TryRead(Turned, lamp with { Light = light }, out LightData? data, out string? problem), $"Read in spite of its {expected}: {light}.");
      Assert.Contains(expected, problem);
      Assert.Null(data);
    }
  }

  /// <summary>
  /// A light casts shadows, except one inside the box of an asset that isn't an entity: that body blocks light, and would
  /// block all of it. A light on the box's side counts as inside.
  /// </summary>
  /// <param name="key">Asset with a light.</param>
  /// <param name="hasBox">Whether the asset has a box, from (−1, −1, −1) to (1, 1, 1).</param>
  /// <param name="height">Height of the light above the box's middle, meters.</param>
  /// <param name="expected">Whether it casts shadows.</param>
  [Theory]
  [InlineData(TestCatalogs.RampKey, true, 0.0f, false)]
  [InlineData(TestCatalogs.RampKey, true, 1.0f, false)]
  [InlineData(TestCatalogs.RampKey, true, 1.1f, true)]
  [InlineData(TestCatalogs.RampKey, false, 0.0f, true)]
  [InlineData(TestCatalogs.LampKey, true, 0.0f, true)]
  [InlineData(TestCatalogs.SpotLampKey, true, 0.0f, true)]
  [InlineData(TestCatalogs.LampKey, true, 1.1f, true)]
  public void TryRead_LightInsideOrOutsideItsBody_CastsShadowsWhenItGetsOut(string key, bool hasBox, float height, bool expected)
  {
    // Arrange
    ThmAsset asset = Asset(key);
    asset = asset with
    {
      Box = hasBox ? new(new NumVector3(-1, -1, -1), new NumVector3(1, 1, 1)) : null, Light = asset.Light! with { Offset = new NumVector3(0, 0, height) },
    };

    // Act: The piece is moved, turned and stretched, which must not matter.
    Assert.True(LightReader.TryRead(Turned, asset, out LightData? light, out string? problem), problem);

    // Assert
    Assert.NotNull(light);
    Assert.True(expected == light.CastsShadows, $"It casts shadows: {light.CastsShadows}.");
  }

  /// <summary>
  /// The lamps of the placeholder catalog shine as it says and from their bulbs: near the top of a standing lamp, just below one on
  /// the ceiling and just before one on a wall.
  /// </summary>
  /// <param name="key">Lamp.</param>
  /// <param name="fromTop">Height relative to its box's top, meters; NaN for the box's middle.</param>
  /// <param name="fromBottom">Height relative to its box's bottom, meters; NaN when another one counts.</param>
  /// <param name="fromFront">Distance before its box's front, meters; NaN for the box's middle.</param>
  [Theory]
  [InlineData("debug.ent.lamp.standing", -0.1f, float.NaN, float.NaN)]
  [InlineData("debug.ent.lamp.ceiling", float.NaN, -0.05f, float.NaN)]
  [InlineData("debug.ent.lamp.wall", float.NaN, float.NaN, 0.1f)]
  public void TryRead_LampsOfThePlaceholderCatalog_ShineFromTheirBulbs(string key, float fromTop, float fromBottom, float fromFront)
  {
    // Arrange
    ThmAsset asset = TestCatalogs.Placeholder().Assets.Assets[key];
    (NumVector3 min, NumVector3 max) = (asset.Box!.Min, asset.Box.Max);
    NumVector3 expected = (min + max) / 2;
    if (!float.IsNaN(fromTop)) expected.Z = max.Z + fromTop;
    if (!float.IsNaN(fromBottom)) expected.Z = min.Z + fromBottom;
    if (!float.IsNaN(fromFront)) expected.Y = max.Y + fromFront;
    ThmLight source = asset.Light!;
    Color color = MaterialColors.Of(TestCatalogs.WithParams("test.light", (MaterialColors.ColorParameter, source.Color)), "test.light");

    // Act
    Assert.True(LightReader.TryRead(new LilPiece(), asset, out LightData? light, out string? problem), problem);

    // Assert
    Assert.NotNull(light);
    AssertNear(LevelCoordinates.ToStridePosition(expected), light.Position);
    Assert.Equal((color, source.Range, source.Intensity * LightReader.IntensityOfBulb), (light.Color, light.Range, light.Intensity));
    Assert.True(light.CastsShadows, "It casts no shadows.");
  }
}
