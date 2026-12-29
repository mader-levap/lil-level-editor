using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// Creates the first version of a shared material.
/// </summary>
public sealed class MaterialCommand : ICommand
{
  /// <inheritdoc/>
  public string Name => "material";

  /// <inheritdoc/>
  public string Usage => "<material id>";

  /// <inheritdoc/>
  public string Description => "Creates a shared material that the editor can tint, with the texture <name>_color.png if there is one; transparent if the catalog gives it an opacity.";

  /// <inheritdoc/>
  public int MinArguments => 1;

  /// <inheritdoc/>
  public int MaxArguments => 1;

  /// <inheritdoc/>
  public IReadOnlyDictionary<string, bool> Options { get; } = new Dictionary<string, bool>();

  /// <inheritdoc/>
  public bool Run(CommandContext context, CommandLine line)
  {
    AssetCatalog catalog = context.Catalog();
    var material = new AssetLocation(catalog.Theme, EnAssetGroup.Materials, line.Arguments[0]);
    var planner = new AssetPlanner(context.Paths);
    context.Apply(planner.PlanMaterial(material, catalog.NumbersOf(material)));
    if (catalog.SharedMaterials.Any(entry => entry.Location == material)) context.Apply(planner.Plan([], catalog.WithNumbers([material])));
    else context.Output.WriteLine($"No material of the catalog names it yet: set the parameter \"{AssetCatalog.SharedMaterialParameter}\" to \"{material.Id}\", then run \"assets\".");
    return true;
  }
}
