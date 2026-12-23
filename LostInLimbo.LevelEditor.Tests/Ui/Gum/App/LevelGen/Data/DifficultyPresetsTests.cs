using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.LevelGen.Data;

/// <summary>
/// Headless tests for <see cref="DifficultyPresets"/>.
/// </summary>
public sealed class DifficultyPresetsTests
{
  /// <summary>
  /// Verifies that the presets are Very easy 0 / Easy 5 / Medium 10 / Hard 15 / Very hard 20, in
  /// that order.
  /// </summary>
  [Fact]
  public void Presets_MatchTable()
  {
    // Act: Read the table.
    IReadOnlyList<DifficultyPreset> presets = DifficultyPresets.All;

    // Assert: Names and values in display order.
    Assert.Equal(
      [
        new DifficultyPreset("Very easy", 0),
        new DifficultyPreset("Easy", 5),
        new DifficultyPreset("Medium", 10),
        new DifficultyPreset("Hard", 15),
        new DifficultyPreset("Very hard", 20),
      ],
      presets);
  }

  /// <summary>
  /// Verifies that preset values are unique and within the library's allowed range.
  /// </summary>
  [Fact]
  public void Presets_ValuesAreUniqueAndInRange()
  {
    // Act: Collect values.
    int[] values = DifficultyPresets.All.Select(preset => preset.Value).ToArray();

    // Assert: Unique, and each within the range that PropMain allows.
    Assert.Equal(values.Length, values.Distinct().Count());
    Assert.All(values, value => Assert.InRange(value, 0, PropMain.MaxDifficulty));
  }

  /// <summary>
  /// Verifies that the default selection matches the library default difficulty.
  /// </summary>
  [Fact]
  public void DefaultIndex_MatchesLibraryDefaultDifficulty()
  {
    // Act: Read the default preset.
    DifficultyPreset preset = DifficultyPresets.All[DifficultyPresets.DefaultIndex];

    // Assert: Same as PropMain.Default.
    Assert.Equal(PropMain.Default.Difficulty, preset.Value);
  }

  /// <summary>
  /// Verifies that an unknown value maps to the first preset.
  /// </summary>
  [Fact]
  public void FindIndex_UnknownValue_ReturnsZero()
  {
    // Act + Assert: A value with no preset falls back to index 0.
    Assert.Equal(0, DifficultyPresets.FindIndex(37));
  }
}
