using System;
using System.IO;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;

namespace LostInLimbo.LevelEditor.Ui.Main;

/// <summary>
/// Notice shown at startup when the settings file could not be read completely. Engine-free.
/// </summary>
public static class SettingsIssuesNotice
{
  /// <summary>Title of the notice.</summary>
  public const string Title = "Settings";

  /// <summary>
  /// Opens the notice.
  /// </summary>
  /// <param name="dialog">Dialog to show it in; wide, because the notice holds a full path.</param>
  /// <param name="issues">What went wrong.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void Show(ConfirmDialogState dialog, SettingsLoadIssues issues)
  {
    ArgumentNullException.ThrowIfNull(dialog);
    ArgumentNullException.ThrowIfNull(issues);

    string file = DialogMarkup.Bold(issues.FilePath);
    string backup = DialogMarkup.Bold(Path.GetFileName(issues.BackupPath));
    string whatHappened = issues.AllReset
      ? $"The settings file could not be read, so defaults are used for all settings:\n{file}"
      : $"Some settings could not be used as saved and were set to defaults or corrected:\n{file}";
    dialog.OpenNotice(
      Title,
      $"{whatHappened}\n\nThe old file will be kept as {backup} when the settings are saved next, at the latest when the editor closes.",
      EnDialogWidth.Wide,
      detail: string.Join("\n", issues.Problems));
  }
}
