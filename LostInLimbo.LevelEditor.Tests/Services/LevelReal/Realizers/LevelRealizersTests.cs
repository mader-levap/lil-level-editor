using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using Stride.Core;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers;

/// <summary>
/// Tests for <see cref="LevelRealizers"/>.
/// </summary>
public sealed class LevelRealizersTests
{
  /// <summary>
  /// The advanced placeholder is the default, so it comes first.
  /// </summary>
  [Fact]
  public void CreateAll_FirstIsAdvancedPlaceholder()
  {
    // Act + Assert: The advanced placeholder.
    Assert.IsType<AdvPlaceholderRealizer>(LevelRealizers.CreateAll()[0]);
  }

  /// <summary>
  /// The service takes the list: it refuses blank and repeated names.
  /// </summary>
  [Fact]
  public void CreateAll_AcceptedByService()
  {
    // Act + Assert: No exception.
    using var service = new LevelRealService(new ServiceRegistry());
  }

  /// <summary>
  /// Levels of the editor's own catalogs can be drawn by both placeholders; those of an unknown catalog, or of none, as plain boxes.
  /// </summary>
  /// <param name="catalogId">Id of the catalog; empty for none.</param>
  /// <param name="names">Names of the realizers that draw it.</param>
  [Theory]
  [InlineData(ThemeCatalogs.PlaceholderId, "Advanced placeholder", "Placeholder")]
  [InlineData(ThemeCatalogs.HomeId, "Advanced placeholder", "Placeholder")]
  [InlineData("PlaceHolder", "Advanced placeholder", "Placeholder")]
  [InlineData("unknown", "Placeholder")]
  [InlineData("", "Placeholder")]
  public void Draws_FollowsCatalog(string catalogId, params string[] names) =>
    Assert.Equal(names, LevelRealizers.CreateAll().Where(realizer => realizer.Draws(catalogId)).Select(realizer => realizer.Name));

  /// <summary>
  /// Every catalog of the editor has a realizer.
  /// </summary>
  [Fact]
  public void Draws_EveryOwnCatalog() =>
    Assert.All(ThemeCatalogs.All, source => Assert.Contains(LevelRealizers.CreateAll(), realizer => realizer.Draws(source.Id)));
}
