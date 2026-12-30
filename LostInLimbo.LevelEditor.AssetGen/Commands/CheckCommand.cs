using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Checks;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// Checks whether catalog, exported files and Stride assets fit together.
/// </summary>
public sealed class CheckCommand : ICommand
{
  /// <inheritdoc/>
  public string Name => "check";

  /// <inheritdoc/>
  public string Usage => "";

  /// <inheritdoc/>
  public string Description => "Checks whether catalog, exported models and Stride assets fit together. Changes nothing.";

  /// <inheritdoc/>
  public int MinArguments => 0;

  /// <inheritdoc/>
  public int MaxArguments => 0;

  /// <inheritdoc/>
  public IReadOnlyDictionary<string, bool> Options { get; } = new Dictionary<string, bool>();

  /// <inheritdoc/>
  public bool Run(CommandContext context, CommandLine line)
  {
    CheckReport[] reports = [.. context.Catalogs().Select(catalog => RepositoryChecks.CheckAll(context.Paths, catalog))];
    // Problems of the package file show up with every catalog.
    return context.Show(new CheckReport(
      [.. reports.SelectMany(report => report.Findings).Concat(SurfaceChecks.CheckAll(context.Paths)).Distinct()],
      [.. reports.SelectMany(report => report.Models)]));
  }
}
