using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="LevelDamage"/>.
/// </summary>
public sealed class LevelDamageTests
{
  /// <summary>Makes a world with a catalog whose corruption goes from 60 to 200.</summary>
  private static LilWorld World(float wear, float degeneration)
  {
    var data = new ThmDegeneration { StartCorruption = 60.0f, FullCorruption = 200.0f };
    var world = new LilWorld { Map = new LilMap { Wear = wear, Degeneration = degeneration } };
    world.Meta.Catalog = ThmCatalog.Create(new ThmAssets { Id = "test" }, data, []);
    return world;
  }

  /// <summary>
  /// Wear is the map's, corruption comes from its degeneration and the range of its catalog. Broken numbers count as none, each for
  /// itself.
  /// </summary>
  /// <param name="wear">Wear of the map.</param>
  /// <param name="degeneration">Degeneration of the map.</param>
  /// <param name="expectedWear">Expected wear.</param>
  /// <param name="expectedCorruption">Expected corruption.</param>
  [Theory]
  [InlineData(0.0f, 0.0f, 0.0f, 0.0f)]
  [InlineData(0.4f, 60.0f, 0.4f, 0.0f)]
  [InlineData(0.4f, 130.0f, 0.4f, 0.5f)]
  [InlineData(1.0f, 500.0f, 1.0f, 1.0f)]
  [InlineData(-0.1f, 130.0f, 0.0f, 0.5f)]
  [InlineData(1.1f, 130.0f, 0.0f, 0.5f)]
  [InlineData(float.NaN, 130.0f, 0.0f, 0.5f)]
  [InlineData(0.4f, -1.0f, 0.4f, 0.0f)]
  [InlineData(0.4f, float.NaN, 0.4f, 0.0f)]
  [InlineData(0.4f, float.PositiveInfinity, 0.4f, 0.0f)]
  public void Of_ReadsMap(float wear, float degeneration, float expectedWear, float expectedCorruption)
  {
    // Act + Assert
    Assert.Equal(new LevelDamage(expectedWear, expectedCorruption), LevelDamage.Of(World(wear, degeneration)));
  }

  /// <summary>
  /// Without a world there is no damage, and without a catalog no corruption.
  /// </summary>
  [Fact]
  public void Of_MissingParts_NoDamage()
  {
    // Arrange
    LilWorld world = World(0.4f, 200.0f);
    world.Meta.Catalog = null;

    // Act + Assert
    Assert.Equal(default, LevelDamage.Of(null));
    Assert.Equal(new LevelDamage(0.4f, 0.0f), LevelDamage.Of(world));
  }
}
