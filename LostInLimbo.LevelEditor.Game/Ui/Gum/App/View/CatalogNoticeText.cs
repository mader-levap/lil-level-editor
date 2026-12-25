using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Text of the notice shown instead of the level while the picked theme catalog can't be used. Pure logic (no Gum or Stride), so it
/// is unit-testable.
/// </summary>
public static class CatalogNoticeText
{
  /// <summary>Most problems listed; the rest are only counted.</summary>
  public const int MaxListedProblems = 5;

  /// <summary>
  /// Gives the title.
  /// </summary>
  /// <param name="catalog">Name of the catalog.</param>
  /// <returns>Title.</returns>
  public static string Title(string catalog) => $"The theme catalog \"{catalog}\" can't be used";

  /// <summary>
  /// Describes what is wrong, what it means and what to do.
  /// </summary>
  /// <param name="folder">Folder of the catalog's files.</param>
  /// <param name="problems">Problems, one sentence each; at least one.</param>
  /// <param name="hasOthers">Whether there are other catalogs to pick.</param>
  /// <param name="isPaused">Whether a run is paused. The form with the catalog is hidden then.</param>
  /// <returns>Paragraphs, separated by blank lines.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="problems"/> is null.</exception>
  public static string Describe(string folder, IReadOnlyList<string> problems, bool hasOthers, bool isPaused)
  {
    ArgumentNullException.ThrowIfNull(problems);

    var lines = problems.Take(MaxListedProblems).Select(problem => $"- {problem}").ToList();
    int unlisted = problems.Count - MaxListedProblems;
    if (unlisted > 0) lines.Add($"- and {unlisted.ToString(CultureInfo.InvariantCulture)} more");

    string advice = $"Correct the files in {folder} and restart the editor";
    if (hasOthers)
    {
      advice += isPaused
        ? ", or stop the paused run and pick another catalog in the level generation panel"
        : ", or pick another catalog in the level generation panel";
    }
    return $"No level can be generated from it, and none is shown.\n\n{string.Join("\n", lines)}\n\n{advice}.";
  }
}
