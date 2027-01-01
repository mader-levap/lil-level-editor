using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.En;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="EntityLook"/>.
/// </summary>
public sealed class EntityLookTests
{
  /// <summary>Reads the look of an asset's piece.</summary>
  private static EntityLook Read(ThmCatalog catalog, string key, int variant = 0, LightData? light = null, int colorSeed = 0)
  {
    Assert.True(EntityLook.TryRead(new LilMap(), catalog, new LilPiece { Variant = variant, ColorSeed = colorSeed }, catalog.Assets.Assets[key], light, out EntityLook? look, out string? problem), problem);
    return look;
  }

  /// <summary>
  /// Every entity of the placeholder catalog can be drawn, and all can be told apart by their colors.
  /// </summary>
  [Fact]
  public void TryRead_PlaceholderCatalog_AllColorsDiffer()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Placeholder();
    string[] keys = [.. catalog.Assets.Assets.Where(pair => pair.Value.Kind == EnThmAssetKind.Entity).Select(pair => pair.Key)];

    // Act
    ILookup<Color, string> byColor = keys.ToLookup(key => Read(catalog, key).Body);

    // Assert
    Assert.NotEmpty(keys);
    Assert.All(byColor, same => Assert.True(same.Count() == 1, $"The same color: {string.Join(", ", same)}."));
  }

  /// <summary>
  /// An entity has the color of its first slot in the piece's look, and a facing tab at 40% of its brightness.
  /// </summary>
  /// <param name="variant">Look: wood, or concrete.</param>
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  public void TryRead_AnyLook_HasItsFirstSlotsColor(int variant)
  {
    // Act
    EntityLook look = Read(TestCatalogs.Surfaces(), TestCatalogs.ChairKey, variant);

    // Assert: Wood is (70, 80, 90), concrete (100, 110, 120).
    Assert.Equal(variant == 0 ? new EntityLook(EnMaterialKind.Standard, new Color(70, 80, 90), new Color(28, 32, 36))
                              : new EntityLook(EnMaterialKind.Standard, new Color(100, 110, 120), new Color(40, 44, 48)), look);
  }

  /// <summary>
  /// A body whose material has a color set has the color of its piece.
  /// </summary>
  [Fact]
  public void TryRead_ColorSet_IsTheColorOfThePiece()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithColorSet(TestCatalogs.Wood);
    int seed = TestCatalogs.SeedFor(catalog, TestCatalogs.Wood, TestCatalogs.SecondColor);

    // Act + Assert
    Assert.Equal(new Color(0x40, 0x50, 0x60), Read(catalog, TestCatalogs.ChairKey, colorSeed: seed).Body);
    Assert.Equal(new Color(0x10, 0x20, 0x30), Read(catalog, TestCatalogs.ChairKey).Body);
  }

  /// <summary>
  /// An entity that gives light glows. It has a facing tab only when it shines in one direction.
  /// </summary>
  /// <param name="key">Lamp.</param>
  /// <param name="hasTab">Whether a tab is expected.</param>
  [Theory]
  [InlineData(TestCatalogs.LampKey, false)]
  [InlineData(TestCatalogs.SpotLampKey, true)]
  public void TryRead_WithLight_GlowsAndHasATabOnlyWithACone(string key, bool hasTab)
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces();
    Assert.True(LightReader.TryRead(new LilPiece(), catalog.Assets.Assets[key], out LightData? light, out string? problem), problem);
    Assert.NotNull(light);

    // Act
    EntityLook look = Read(catalog, key, light: light);

    // Assert
    Assert.Equal(EnMaterialKind.Emissive, look.Kind);
    Assert.True(look.Tab != null == hasTab, hasTab ? "It has no tab." : "It has a tab.");
  }

  /// <summary>
  /// A look the asset lacks is reported.
  /// </summary>
  [Fact]
  public void TryRead_UnknownLook_ReportsProblem()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces();

    // Act + Assert
    Assert.False(EntityLook.TryRead(new LilMap(), catalog, new LilPiece { Variant = 2 }, catalog.Assets.Assets[TestCatalogs.ChairKey], null, out _, out string? problem), "Read.");
    Assert.Contains("look 2", problem);
  }
}
