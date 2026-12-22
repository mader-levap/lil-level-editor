using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;
using LostInLimbo.LevelEditor.Ui.Main;

namespace LostInLimbo.LevelEditor.Tests.Ui.Main;

/// <summary>
/// Headless tests for <see cref="SettingsIssuesNotice"/>: the message about a settings file with problems.
/// </summary>
public sealed class SettingsIssuesNoticeTests
{
  /// <summary>Issues of a file with two problems.</summary>
  private static readonly SettingsLoadIssues Partial = new(
    @"C:\data\editor-settings.json", @"C:\data\editor-settings.bad.json", AllReset: false, ["maps: first", "ui: second"]);

  /// <summary>
  /// Verifies that the notice can only be closed, warns, names both files and lists every problem.
  /// </summary>
  [Fact]
  public void Show_Partial_NoticeWithFilesAndProblems()
  {
    // Arrange: A closed dialog.
    var dialog = new ConfirmDialogState();

    // Act: Show.
    SettingsIssuesNotice.Show(dialog, Partial);

    // Assert: A warning without Cancel, with everything the user needs.
    Assert.True(dialog.IsOpen);
    Assert.False(dialog.HasCancel);
    Assert.Equal(EnDialogIcon.Warning, dialog.Icon);
    Assert.Contains(DialogMarkup.Bold(@"C:\data\editor-settings.json"), dialog.Message);
    Assert.Contains(DialogMarkup.Bold("editor-settings.bad.json"), dialog.Message);
    Assert.Equal("maps: first\nui: second", dialog.Detail);
  }

  /// <summary>
  /// Verifies that a file of which nothing was read gets a different message.
  /// </summary>
  [Fact]
  public void Show_AllReset_SaysSo()
  {
    // Arrange: Two dialogs.
    var partial = new ConfirmDialogState();
    var all = new ConfirmDialogState();

    // Act: Show both kinds.
    SettingsIssuesNotice.Show(partial, Partial);
    SettingsIssuesNotice.Show(all, Partial with { AllReset = true });

    // Assert: Different texts.
    Assert.Contains("all settings", all.Message);
    Assert.DoesNotContain("all settings", partial.Message);
  }
}
