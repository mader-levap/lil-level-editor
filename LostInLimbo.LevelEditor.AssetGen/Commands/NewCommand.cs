using System.Collections.Generic;
using System.IO;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Repo;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// Creates the Blender file of a model, with guides and the materials of its slots.
/// </summary>
public sealed class NewCommand : ICommand
{
  /// <summary>Script that draws the guides.</summary>
  private const string Script = "guides.py";

  /// <inheritdoc/>
  public string Name => "new";

  /// <inheritdoc/>
  public string Usage => "<asset key>";

  /// <inheritdoc/>
  public string Description => "Creates the .blend of an asset's model in Art/, with guides and the materials of its slots.";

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
    AssetBrief brief = catalog.Brief(line.Arguments[0]);
    if (brief.Model == null) throw new AssetGenException($"{brief.Key} names no model. Set \"model\" in {context.Paths.Show(context.Paths.CatalogFile(catalog.Theme, catalog.FileOfAsset(brief.Key)))} first.");
    if (brief.Bounds == null) throw new AssetGenException($"{brief.Key} can't have a model: {string.Join(" ", brief.Notes)}");
    var location = new AssetLocation(catalog.Theme, EnAssetGroup.Models, brief.Model);
    string file = context.Paths.BlendFile(location);
    if (File.Exists(file)) throw new AssetGenException($"{context.Paths.Show(file)} exists already. It isn't overwritten.");

    DirectoryInfo temporary = Directory.CreateTempSubdirectory("lil-assetgen-");
    try
    {
      string json = Path.Combine(temporary.FullName, "brief.json");
      File.WriteAllText(json, BriefJson.Write(brief));
      Directory.CreateDirectory(Path.GetDirectoryName(file)!);
      foreach (string message in context.Blender.Run(null, Path.Combine(context.Paths.ScriptsFolder, Script), json, file)) context.Output.WriteLine(message);
    }
    finally
    {
      temporary.Delete(recursive: true);
    }
    if (!File.Exists(file)) throw new AssetGenException($"Blender didn't write {context.Paths.Show(file)}.");
    context.Output.WriteLine($"created {context.Paths.Show(file)}");
    return true;
  }
}
