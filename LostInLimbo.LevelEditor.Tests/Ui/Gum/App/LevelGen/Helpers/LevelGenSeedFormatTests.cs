using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.LevelGen.Helpers;

/// <summary>
/// Headless tests for <see cref="LevelGenSeedFormat"/>.
/// </summary>
public sealed class LevelGenSeedFormatTests
{
  /// <summary>
  /// A seed is quoted as entered (spaces kept); null quotes as empty.
  /// </summary>
  /// <param name="seed">Seed text.</param>
  /// <param name="expected">Expected text.</param>
  [Theory]
  [InlineData("abc", "\"abc\"")]
  [InlineData(" a b ", "\" a b \"")]
  [InlineData("", "\"\"")]
  [InlineData(null, "\"\"")]
  public void Quote_QuotesAsEntered(string? seed, string expected)
  {
    // Act + Assert: In quotes, otherwise unchanged.
    Assert.Equal(expected, LevelGenSeedFormat.Quote(seed));
  }

  /// <summary>
  /// A text seed is quoted; an empty, blank or missing one also notes that the current time is used.
  /// </summary>
  /// <param name="seed">Seed text.</param>
  /// <param name="expected">Expected text.</param>
  [Theory]
  [InlineData("abc", "\"abc\"")]
  [InlineData(" ", "\" \" (current time)")]
  [InlineData("", "\"\" (current time)")]
  [InlineData(null, "\"\" (current time)")]
  public void TextSeed_BlankNotesCurrentTime(string? seed, string expected)
  {
    // Act + Assert: In quotes; the note only for a blank seed.
    Assert.Equal(expected, LevelGenSeedFormat.TextSeed(seed));
  }
}
