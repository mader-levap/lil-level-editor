using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// Creates missing Stride assets and adjusts the slots of models. Images of patterns and wear sets belong to no catalog, so they are always included.
/// </summary>
public sealed class AssetsCommand : ICommand
{
  /// <summary>Option: only list the changes.</summary>
  private const string DryRun = "--dry-run";

  /// <inheritdoc/>
  public string Name => "assets";

  /// <inheritdoc/>
  public string Usage => "[--dry-run]";

  /// <inheritdoc/>
  public string Description => "Creates missing Stride assets, adjusts slots and RootAssets; --dry-run only lists the changes.";

  /// <inheritdoc/>
  public int MinArguments => 0;

  /// <inheritdoc/>
  public int MaxArguments => 0;

  /// <inheritdoc/>
  public IReadOnlyDictionary<string, bool> Options { get; } = new Dictionary<string, bool> { [DryRun] = false };

  /// <inheritdoc/>
  public bool Run(CommandContext context, CommandLine line)
  {
    var planner = new AssetPlanner(context.Paths);
    int count = 0;
    // One catalog after the other: each may add lines to the same package file.
    foreach (AssetCatalog catalog in context.Catalogs())
    {
      IReadOnlyList<AssetChange> changes = planner.Plan(catalog.Models, catalog.WithNumbers(catalog.SharedMaterials.Select(material => material.Location)));
      context.Apply(changes, line.Has(DryRun));
      count += changes.Count;
    }
    IReadOnlyList<AssetChange> surfaces = planner.PlanSurfaces();
    context.Apply(surfaces, line.Has(DryRun));
    count += surfaces.Count;
    if (count == 0) context.Output.WriteLine("nothing to change");
    return true;
  }
}
