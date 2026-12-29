using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// How damaged a level is by its own data. One value for the whole level: what single areas set is not looked at.
/// </summary>
/// <param name="Wear">Natural ageing, 0 (new) to 1.</param>
/// <param name="Corruption">What should not be there, 0 (none) to 1.</param>
public readonly record struct LevelDamage(float Wear, float Corruption)
{
  /// <summary>
  /// Reads the damage of a level.
  /// </summary>
  /// <param name="world">World; may be broken, since imported levels are shown with validation errors, too. Null without a level.</param>
  /// <returns>The damage; 0 for what is missing or broken.</returns>
  public static LevelDamage Of(LilWorld? world)
  {
    if (world?.Map is not { } map) return default;
    float corruption = world.Meta?.Catalog is { } catalog && float.IsFinite(map.Degeneration) && map.Degeneration >= 0.0f
      ? SurfaceCorruption.At(catalog.Degeneration, map.Degeneration)
      : 0.0f;
    return new LevelDamage(ShareOrNone(map.Wear), ShareOrNone(corruption));
  }

  /// <summary>Gives a number from 0 to 1 back, and 0 for any other.</summary>
  private static float ShareOrNone(float value) => value is >= 0.0f and <= 1.0f ? value : 0.0f;
}
