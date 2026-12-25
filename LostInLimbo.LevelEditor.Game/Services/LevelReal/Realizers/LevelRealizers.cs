using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers;

/// <summary>
/// The realizers the editor offers.
/// </summary>
public static class LevelRealizers
{
  /// <summary>
  /// Creates one of each realizer. To add a realizer, add it here: the view toolbar's list and the settings follow from
  /// its <see cref="ILevelRealizer.Name"/>.
  /// </summary>
  /// <returns>
  /// Realizers in the order the user sees them. For each theme catalog, the first one that draws its levels
  /// (<see cref="ILevelRealizer.Draws"/>) is the default. <see cref="PlaceholderRealizer"/> draws every level, so there always is one;
  /// it comes last, so it is no default for catalogs that have a realizer of their own.
  /// </returns>
  public static IReadOnlyList<ILevelRealizer> CreateAll() =>
  [
    new AdvPlaceholderRealizer(),
    new PlaceholderRealizer(),
  ];
}
