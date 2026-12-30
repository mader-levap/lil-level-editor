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
/// Makes the pictures through which lamps shine.
/// </summary>
public sealed class LightCommand : ICommand
{
  /// <summary>Option: all lamps that need pictures.</summary>
  private const string All = "--all";

  /// <summary>Script that makes a picture.</summary>
  private const string Script = "light.py";

  /// <inheritdoc/>
  public string Name => "light";

  /// <inheritdoc/>
  public string Usage => "<model id> | --all";

  /// <inheritdoc/>
  public string Description => "Makes the pictures of the light that gets through the shade of an exported lamp, unless they are up to date, with their Stride assets.";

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
      ? [.. catalog.Models.Where(model => model.LightPictures.Count > 0 && File.Exists(context.Paths.GlbFile(model.Location)))]
      : [catalog.Model(line.Arguments[0])];
    foreach (CatalogModel model in models)
    {
      if (model.LightPictures.Count == 0)
        throw new AssetGenException($"The model \"{model.Location.Id}\" needs no picture: it is no lamp that shines in all directions with a material that has \"{MaterialLight.ThroughParameter}\" between 0 and 1.");
      string file = context.Paths.GlbFile(model.Location);
      if (!File.Exists(file)) throw new AssetGenException($"{context.Paths.Show(file)} is missing. The command \"export {model.Location.Id}\" creates it.");
      Update(context, model);
    }
    context.Apply(new AssetPlanner(context.Paths).Plan(models, []));
    return context.Show(RepositoryChecks.CheckModels(context.Paths, catalog, models));
  }

  /// <summary>
  /// Makes the pictures of a model that are missing or out of date.
  /// </summary>
  /// <param name="context">What the command works with.</param>
  /// <param name="model">Model, which has to be exported.</param>
  internal static void Update(CommandContext context, CatalogModel model)
  {
    foreach (LightPicture picture in model.LightPictures)
    {
      string target = context.Paths.LightPicture(model.Location, picture.Look).File;
      var job = new LightPictureJob(context.Paths, model.Location, picture);
      if (LightPictureFile.Read(target)?.Stamp == job.Stamp)
      {
        context.Output.WriteLine($"unchanged {context.Paths.Show(target)}");
        continue;
      }
      DirectoryInfo temporary = Directory.CreateTempSubdirectory("lil-assetgen-");
      try
      {
        string json = Path.Combine(temporary.FullName, "light.json"), made = Path.Combine(temporary.FullName, "light.png");
        File.WriteAllText(json, job.Json);
        foreach (string message in context.Blender.Run(null, Path.Combine(context.Paths.ScriptsFolder, Script), context.Paths.GlbFile(model.Location), json, made))
          context.Output.WriteLine(message);
        if (LightPictureFile.Read(made)?.Stamp != job.Stamp) throw new AssetGenException("Blender didn't write the picture.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(made, target, overwrite: true);
      }
      finally
      {
        temporary.Delete(recursive: true);
      }
      context.Output.WriteLine($"made {context.Paths.Show(target)}");
    }
  }
}
