using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Checks;
using LostInLimbo.LevelEditor.AssetGen.Glb;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// Exports models from Blender and brings their Stride assets up to date.
/// </summary>
public sealed class ExportCommand : ICommand
{
  /// <summary>Option: all models that have a Blender file.</summary>
  private const string All = "--all";

  /// <summary>Script that exports.</summary>
  private const string Script = "export.py";

  /// <inheritdoc/>
  public string Name => "export";

  /// <inheritdoc/>
  public string Usage => "<model id> | --all";

  /// <inheritdoc/>
  public string Description => "Exports the saved .blend of a model to a .glb if that has no errors, then runs \"light\" for a lamp with a shade, and \"assets\" and \"check\" for it.";

  /// <inheritdoc/>
  public int MinArguments => 0;

  /// <inheritdoc/>
  public int MaxArguments => 1;

  /// <inheritdoc/>
  public IReadOnlyDictionary<string, bool> Options { get; } = new Dictionary<string, bool> { [All] = false };

  /// <inheritdoc/>
  public bool Run(CommandContext context, CommandLine line)
  {
    if (line.Arguments.Count == 1 == line.Has(All)) throw new UsageException($"Give either the id of a model or {All}.");
    AssetCatalog catalog = context.Catalog();
    IReadOnlyList<CatalogModel> models = line.Has(All)
      ? [.. catalog.Models.Where(model => File.Exists(context.Paths.BlendFile(model.Location)))]
      : [catalog.Model(line.Arguments[0])];
    if (models.Count == 0) throw new AssetGenException($"No model of the catalog has a .blend in {context.Paths.Show(context.Paths.ArtRoot)}.");

    var exported = new List<CatalogModel>();
    foreach (CatalogModel model in models)
      if (Export(context, model)) exported.Add(model);
    if (exported.Count == 0) return false;

    // The light of a lamp depends on its shape.
    foreach (CatalogModel model in exported) LightCommand.Update(context, model);
    context.Apply(new AssetPlanner(context.Paths).Plan(exported, catalog.WithNumbers(SharedMaterialsOf(catalog, exported))));
    bool isClean = context.Show(RepositoryChecks.CheckModels(context.Paths, catalog, exported));
    return isClean && exported.Count == models.Count;
  }

  /// <summary>
  /// Exports one model.
  /// </summary>
  /// <param name="context">What the command works with.</param>
  /// <param name="model">Model.</param>
  /// <returns>False when it has errors; then the old file stays.</returns>
  private static bool Export(CommandContext context, CatalogModel model)
  {
    string blend = context.Paths.BlendFile(model.Location), target = context.Paths.GlbFile(model.Location);
    if (!File.Exists(blend)) throw new AssetGenException($"{context.Paths.Show(blend)} is missing. The command \"new {model.Main.Key}\" creates it.");

    DirectoryInfo temporary = Directory.CreateTempSubdirectory("lil-assetgen-");
    try
    {
      string file = Path.Combine(temporary.FullName, Path.GetFileName(target));
      foreach (string message in context.Blender.Run(blend, Path.Combine(context.Paths.ScriptsFolder, Script), file)) context.Output.WriteLine(message);
      if (!File.Exists(file)) throw new AssetGenException($"Blender didn't export {context.Paths.Show(blend)}.");

      IReadOnlyList<Finding> findings = ModelFileChecks.Check(
        context.Paths.Show(target), GlbReader.Read(file), model.Main, RepositoryChecks.FindMappedSlots(context.Paths, model));
      if (findings.Any(finding => finding.IsError))
      {
        context.Output.WriteLine($"not exported: {model.Location.Id}");
        context.Show(findings);
        return false;
      }
      if (File.Exists(target) && File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(file)))
      {
        // Written again, it would only cause a build.
        context.Output.WriteLine($"unchanged {context.Paths.Show(target)}");
        return true;
      }
      Directory.CreateDirectory(Path.GetDirectoryName(target)!);
      File.Copy(file, target, overwrite: true);
      context.Output.WriteLine($"exported {context.Paths.Show(target)}");
      return true;
    }
    finally
    {
      temporary.Delete(recursive: true);
    }
  }

  /// <summary>
  /// Finds the shared materials of models.
  /// </summary>
  /// <param name="catalog">Catalog.</param>
  /// <param name="models">Models.</param>
  /// <returns>Materials.</returns>
  private static IEnumerable<Repo.AssetLocation> SharedMaterialsOf(AssetCatalog catalog, IReadOnlyList<CatalogModel> models)
  {
    HashSet<string?> used = [.. models.SelectMany(model => model.Assets).SelectMany(asset => asset.Slots).Select(slot => slot.Shared)];
    return catalog.SharedMaterials.Select(material => material.Location).Where(material => used.Contains(material.Id));
  }
}
