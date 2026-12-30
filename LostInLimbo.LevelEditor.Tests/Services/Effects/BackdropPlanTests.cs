using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.Effects;

namespace LostInLimbo.LevelEditor.Tests.Services.Effects;

/// <summary>
/// Tests for <see cref="BackdropPlan"/>.
/// </summary>
public sealed class BackdropPlanTests
{
  /// <summary>
  /// The images are made for the first pane, and again for panes that have something new behind them.
  /// </summary>
  /// <param name="things">
  /// Things, the farthest first, each with a letter for its place on the screen: a capital one is a frosted pane, a small one something else.
  /// </param>
  /// <param name="expected">Indices of the panes before which images are made.</param>
  [Theory]
  [InlineData("", "")]
  [InlineData("aab", "")]
  [InlineData("A", "0")]
  [InlineData("aaA", "2")]
  [InlineData("Aaa", "0")]
  [InlineData("AB", "0")]
  [InlineData("AA", "0 1")]
  [InlineData("AaA", "0 2")]
  [InlineData("ABab", "0")]
  [InlineData("AbA", "0 2")]
  [InlineData("AbB", "0 2")]
  [InlineData("AbC", "0")]
  [InlineData("aABbCcB", "1 6")]
  public void Fill_FindsPanesWithSomethingNewBehind(string things, string expected)
  {
    // Arrange: The list has something from an earlier call.
    var moments = new List<int> { 7 };

    // Act
    BackdropPlan.Fill(things.Select(Thing).ToArray(), moments);

    // Assert
    Assert.Equal(expected, string.Join(' ', moments));
  }

  /// <summary>
  /// With too many panes behind each other, the first and the nearest ones are left.
  /// </summary>
  [Fact]
  public void Fill_TooManyPanes_KeepsFirstAndNearest()
  {
    // Arrange
    int count = BackdropPlan.MaxCount + 3;
    var moments = new List<int>();

    // Act
    BackdropPlan.Fill(Enumerable.Repeat(Thing('A'), count).ToArray(), moments);

    // Assert
    Assert.Equal([0, .. Enumerable.Range(count - BackdropPlan.MaxCount + 1, BackdropPlan.MaxCount - 1)], moments);
  }

  /// <summary>
  /// A missing list is refused.
  /// </summary>
  [Fact]
  public void Fill_WithoutList_Throws()
  {
    // Act, Assert
    Assert.Throws<ArgumentNullException>(() => BackdropPlan.Fill([], null!));
  }

  /// <summary>
  /// Makes a thing from a letter. Things with different letters are far enough apart.
  /// </summary>
  /// <param name="letter">The letter: a capital one for a frosted pane.</param>
  /// <returns>The thing.</returns>
  private static TransparentThing Thing(char letter)
  {
    float left = char.ToLowerInvariant(letter) - 'a';
    return new TransparentThing(char.IsUpper(letter), new ScreenArea(left, 0f, left + 0.5f, 0.5f));
  }
}
