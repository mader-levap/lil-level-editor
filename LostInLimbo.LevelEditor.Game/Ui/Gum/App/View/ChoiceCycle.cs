using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Logic of a toolbar button that goes through its options click by click and tells the current one in its tooltip. Pure logic
/// (no Gum or Stride), so it is unit-testable.
/// </summary>
public static class ChoiceCycle
{
  /// <summary>
  /// Finds the option after the current one; after the last comes the first.
  /// </summary>
  /// <param name="options">Options, in the order to go through them; at least one.</param>
  /// <param name="current">Current option.</param>
  /// <returns>Next option; the first one when <paramref name="current"/> is not among the options.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="options"/> is empty.</exception>
  public static string Next(IReadOnlyList<string> options, string current)
  {
    ArgumentNullException.ThrowIfNull(options);
    if (options.Count == 0) throw new ArgumentException("There must be at least one option.", nameof(options));

    for (int i = 0; i < options.Count; i++)
    {
      if (options[i] == current) return options[(i + 1) % options.Count];
    }
    return options[0];
  }

  /// <summary>
  /// Describes the current option, for example "Realizer: advanced placeholder". The option goes on in lower case, unless it starts
  /// with an abbreviation (two capitals).
  /// </summary>
  /// <param name="prefix">What the options are for.</param>
  /// <param name="option">Current option.</param>
  /// <returns>Text for the tooltip.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static string Describe(string prefix, string option)
  {
    ArgumentNullException.ThrowIfNull(prefix);
    ArgumentNullException.ThrowIfNull(option);
    bool isAbbreviation = option.Length > 1 && char.IsUpper(option[1]);
    string shown = option.Length == 0 || isAbbreviation ? option : char.ToLowerInvariant(option[0]) + option[1..];
    return $"{prefix}: {shown}";
  }
}
