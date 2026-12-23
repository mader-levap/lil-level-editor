using LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Menu.Options;

/// <summary>
/// Tests for <see cref="FpsCapText"/>.
/// </summary>
public sealed class FpsCapTextTests
{
  /// <summary>Zero is named, other caps show their number.</summary>
  [Theory]
  [InlineData(0, "No cap")]
  [InlineData(30, "30 fps")]
  [InlineData(144, "144 fps")]
  public void Label_Cap_ShowsNumberOrNoCap(int cap, string expected)
  {
    // Act and assert: Expected text.
    Assert.Equal(expected, FpsCapText.Label(cap));
  }
}
