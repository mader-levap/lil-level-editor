using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Blender;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Checks;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// What a command works with.
/// </summary>
/// <param name="paths">Repository.</param>
/// <param name="theme">Folder of the picked theme catalog; null when none was picked.</param>
/// <param name="blender">Blender.</param>
/// <param name="output">Gets what the user should see.</param>
/// <param name="isGameStudioOpen">Tells whether Game Studio is running.</param>
public sealed class CommandContext(RepoPaths paths, string? theme, IBlender blender, TextWriter output, Func<bool> isGameStudioOpen)
{
  /// <summary>Repository.</summary>
  public RepoPaths Paths { get; } = paths;

  /// <summary>Blender.</summary>
  public IBlender Blender { get; } = blender;

  /// <summary>Gets what the user should see.</summary>
  public TextWriter Output { get; } = output;

  /// <summary>
  /// Reads the picked catalog.
  /// </summary>
  /// <returns>Catalog.</returns>
  /// <exception cref="AssetGenException">It isn't clear which one, or it can't be read.</exception>
  public AssetCatalog Catalog()
  {
    IReadOnlyList<AssetCatalog> catalogs = Catalogs();
    if (catalogs.Count == 1) return catalogs[0];
    throw new AssetGenException($"There are several catalogs. Pick one with {CommandLine.Catalog}: {string.Join(", ", catalogs.Select(catalog => catalog.Theme))}.");
  }

  /// <summary>
  /// Reads the picked catalog, or all of them.
  /// </summary>
  /// <returns>Catalogs; at least one.</returns>
  /// <exception cref="AssetGenException">There is none, or one can't be read.</exception>
  public IReadOnlyList<AssetCatalog> Catalogs()
  {
    if (theme != null) return [AssetCatalog.Read(Paths, theme)];
    IReadOnlyList<string> themes = Paths.Themes();
    if (themes.Count == 0) throw new AssetGenException($"There is no theme catalog in {Paths.Show(Paths.ResourcesRoot)}.");
    return [.. themes.Select(name => AssetCatalog.Read(Paths, name))];
  }

  /// <summary>
  /// Writes changes of Stride assets, or only lists them.
  /// </summary>
  /// <param name="changes">Changes.</param>
  /// <param name="isDryRun">Whether to list them only.</param>
  public void Apply(IReadOnlyList<AssetChange> changes, bool isDryRun = false)
  {
    ArgumentNullException.ThrowIfNull(changes);
    foreach (AssetChange change in changes) Output.WriteLine($"{(isDryRun ? "would change" : "changed")} {Paths.Show(change.File)}: {change.What}");
    if (isDryRun || changes.Count == 0) return;
    AssetPlanner.Apply(changes);
    if (isGameStudioOpen())
      Output.WriteLine("warning: Game Studio is open. It may overwrite these files when it saves; reload the project there first.");
  }

  /// <summary>
  /// Shows the result of checks.
  /// </summary>
  /// <param name="report">Report.</param>
  /// <returns>False when there are errors.</returns>
  public bool Show(CheckReport report)
  {
    ArgumentNullException.ThrowIfNull(report);
    foreach (string model in report.Models) Output.WriteLine(model);
    Show(report.Findings);
    return !report.HasErrors;
  }

  /// <summary>
  /// Shows findings, errors first, and how many there are.
  /// </summary>
  /// <param name="findings">Findings.</param>
  public void Show(IReadOnlyList<Finding> findings)
  {
    ArgumentNullException.ThrowIfNull(findings);
    foreach (Finding finding in findings.OrderByDescending(finding => finding.IsError)) Output.WriteLine(finding);
    int errors = findings.Count(finding => finding.IsError);
    Output.WriteLine($"{errors} error(s), {findings.Count - errors} warning(s)");
  }
}
