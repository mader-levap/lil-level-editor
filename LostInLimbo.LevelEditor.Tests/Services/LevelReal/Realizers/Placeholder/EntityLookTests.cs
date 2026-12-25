using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="EntityLook"/>.
/// </summary>
public sealed class EntityLookTests
{
  /// <summary>Reads the look of an asset's piece.</summary>
  private static EntityLook Read(ThmCatalog catalog, string key, int variant = 0, LightData? light = null)
  {
    Assert.True(EntityLook.TryRead(new LilMap(), catalog, new LilPiece { Variant = variant }, catalog.Assets.Assets[key], light, out EntityLook? look, out string? problem), problem);
    return look;
  }

  /// <summary>
  /// The entities of the debug catalog can be told apart by their colors.
  /// </summary>
  /// <param name="key">Entity.</param>
  /// <param name="red">Expected red.</param>
  /// <param name="green">Expected green.</param>
  /// <param name="blue">Expected blue.</param>
  [Theory]
  [InlineData("debug.ent.spawn.start", 60, 220, 60)]
  [InlineData("debug.ent.lamp.standing", 255, 210, 120)]
  [InlineData("debug.ent.lamp.ceiling", 255, 210, 120)]
  [InlineData("debug.ent.lamp.wall", 255, 210, 120)]
  [InlineData("debug.ent.chair", 240, 140, 40)]
  [InlineData("debug.ent.table", 150, 100, 55)]
  [InlineData("debug.ent.wardrobe", 80, 50, 28)]
  [InlineData("debug.ent.carpet", 140, 20, 30)]
  [InlineData("debug.ent.painting", 50, 90, 200)]
  [InlineData("debug.ent.wallclock", 240, 240, 240)]
  [InlineData("debug.ent.bookcase", 220, 200, 160)]
  [InlineData("debug.ent.book", 0, 150, 140)]
  [InlineData("debug.ent.vase", 180, 160, 230)]
  [InlineData("debug.ent.picture", 120, 40, 160)]
  public void TryRead_DebugCatalog_HasTheirColors(string key, byte red, byte green, byte blue)
  {
    // Act + Assert
    Assert.Equal(new Color(red, green, blue), Read(DebugThemeCatalog.Create(), key).Body);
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
