using System.Globalization;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.LevelGen.Helpers;

/// <summary>
/// Headless tests for <see cref="LevelGenTimeFormat"/>.
/// </summary>
public sealed class LevelGenTimeFormatTests
{
  /// <summary>
  /// Durations print as whole milliseconds, rounded.
  /// </summary>
  /// <param name="ticks">Duration in ticks (100 ns).</param>
  /// <param name="expected">Expected text.</param>
  [Theory]
  [InlineData(0L, "0 ms")]
  [InlineData(12_340_000L, "1234 ms")]
  [InlineData(15_000L, "2 ms")]
  [InlineData(14_000L, "1 ms")]
  [InlineData(123_456_789_000L, "12345679 ms")]
  public void Milliseconds_WholeRounded(long ticks, string expected)
  {
    // Act + Assert: Rounded, halves up.
    Assert.Equal(expected, LevelGenTimeFormat.Milliseconds(TimeSpan.FromTicks(ticks)));
  }

  /// <summary>
  /// The text does not depend on the current culture (no group separators).
  /// </summary>
  [Fact]
  public void Milliseconds_IgnoresCurrentCulture()
  {
    // Arrange: A culture with group and decimal separators that differ from the invariant ones.
    CultureInfo previous = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
    try
    {
      // Act
      string text = LevelGenTimeFormat.Milliseconds(TimeSpan.FromSeconds(12.5));

      // Assert: No group separator.
      Assert.Equal("12500 ms", text);
    }
    finally
    {
      CultureInfo.CurrentCulture = previous;
    }
  }
}
