using System;
using LostInLimbo.LevelEditor.Ui.Gum.App.View;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.View;

/// <summary>
/// Headless tests for <see cref="ChoiceCycle"/> (toolbar buttons that go through their options).
/// </summary>
public sealed class ChoiceCycleTests
{
  /// <summary>The next option follows the current one, the first follows the last, and an unknown one leads to the first.</summary>
  /// <param name="current">Current option.</param>
  /// <param name="expected">Option expected next.</param>
  [Theory]
  [InlineData("One", "Two")]
  [InlineData("Two", "Three")]
  [InlineData("Three", "One")]
  [InlineData("Unknown", "One")]
  public void Next_SeveralOptions_GoesRound(string current, string expected)
  {
    // Act: Ask for the next option.
    string next = ChoiceCycle.Next(["One", "Two", "Three"], current);

    // Assert: It is the expected one.
    Assert.Equal(expected, next);
  }

  /// <summary>A single option is followed by itself.</summary>
  [Fact]
  public void Next_SingleOption_StaysThere()
  {
    // Act + Assert: The only option comes again.
    Assert.Equal("One", ChoiceCycle.Next(["One"], "One"));
  }

  /// <summary>Without options there is no next one.</summary>
  [Fact]
  public void Next_NoOptions_Throws()
  {
    // Act + Assert: Missing and empty options are refused.
    Assert.Throws<ArgumentNullException>(() => ChoiceCycle.Next(null!, "One"));
    Assert.Throws<ArgumentException>(() => ChoiceCycle.Next([], "One"));
  }

  /// <summary>The option follows its prefix in lower case, but abbreviations keep their capitals.</summary>
  /// <param name="prefix">Prefix.</param>
  /// <param name="option">Option.</param>
  /// <param name="expected">Expected text.</param>
  [Theory]
  [InlineData("Realizer", "Advanced placeholder", "Realizer: advanced placeholder")]
  [InlineData("Scene lighting", "Darkbox", "Scene lighting: darkbox")]
  [InlineData("Realizer", "PBR preview", "Realizer: PBR preview")]
  [InlineData("Realizer", "A", "Realizer: a")]
  [InlineData("Realizer", "", "Realizer: ")]
  public void Describe_GivesPrefixAndOption(string prefix, string option, string expected)
  {
    // Act: Describe the option.
    string text = ChoiceCycle.Describe(prefix, option);

    // Assert: The text is as expected.
    Assert.Equal(expected, text);
  }

  /// <summary>Missing texts are refused.</summary>
  [Fact]
  public void Describe_Null_Throws()
  {
    // Act + Assert: Neither argument may be null.
    Assert.Throws<ArgumentNullException>(() => ChoiceCycle.Describe(null!, "One"));
    Assert.Throws<ArgumentNullException>(() => ChoiceCycle.Describe("Realizer", null!));
  }
}
