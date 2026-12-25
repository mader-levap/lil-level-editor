using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// Outcome of loading the theme catalog: the catalog, or why there is none.
/// </summary>
public sealed class LoadedCatalog
{
  /// <summary>
  /// Creates an outcome.
  /// </summary>
  /// <param name="catalog">The catalog; null when there is none.</param>
  /// <param name="problems">Why there is none; empty when there is one.</param>
  /// <param name="warnings">What is suspicious but doesn't prevent its use.</param>
  private LoadedCatalog(ThmCatalog? catalog, IReadOnlyList<string> problems, IReadOnlyList<string> warnings)
  {
    Catalog = catalog;
    Problems = problems;
    Warnings = warnings;
  }

  /// <summary>The catalog; null exactly when there are <see cref="Problems"/>.</summary>
  public ThmCatalog? Catalog { get; }

  /// <summary>Everything that prevents the use of the catalog, one sentence each; empty when it can be used.</summary>
  public IReadOnlyList<string> Problems { get; }

  /// <summary>What is suspicious but doesn't prevent the use of the catalog, one sentence each.</summary>
  public IReadOnlyList<string> Warnings { get; }

  /// <summary>
  /// A catalog that can be used.
  /// </summary>
  /// <param name="catalog">The catalog.</param>
  /// <param name="warnings">What is suspicious about it; null for nothing.</param>
  /// <returns>Outcome.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="catalog"/> is null.</exception>
  public static LoadedCatalog Usable(ThmCatalog catalog, IEnumerable<string>? warnings = null)
  {
    ArgumentNullException.ThrowIfNull(catalog);
    return new LoadedCatalog(catalog, [], warnings?.ToArray() ?? []);
  }

  /// <summary>
  /// No catalog.
  /// </summary>
  /// <param name="problems">Why; at least one.</param>
  /// <param name="warnings">What else is suspicious; null for nothing.</param>
  /// <returns>Outcome.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="problems"/> is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="problems"/> is empty.</exception>
  public static LoadedCatalog Unusable(IEnumerable<string> problems, IEnumerable<string>? warnings = null)
  {
    ArgumentNullException.ThrowIfNull(problems);
    string[] reasons = problems.ToArray();
    if (reasons.Length == 0) throw new ArgumentException("A catalog that can't be used needs a reason.", nameof(problems));
    return new LoadedCatalog(null, reasons, warnings?.ToArray() ?? []);
  }
}
