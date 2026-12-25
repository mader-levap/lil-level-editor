using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Repo;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// Makes a picture of an exported model.
/// </summary>
public sealed class LookCommand : ICommand
{
  /// <summary>Option: file that gets the picture.</summary>
  private const string Out = "--out";

  /// <summary>Script that renders.</summary>
  private const string Script = "look.py";

  /// <inheritdoc/>
  public string Name => "look";

  /// <inheritdoc/>
  public string Usage => "<model id> [--out <file.png>]";

  /// <inheritdoc/>
  public string Description => "Renders the exported model from four sides into one picture, next to its .blend or where --out says.";

  /// <inheritdoc/>
  public int MinArguments => 1;

  /// <inheritdoc/>
  public int MaxArguments => 1;

  /// <inheritdoc/>
  public IReadOnlyDictionary<string, bool> Options { get; } = new Dictionary<string, bool> { [Out] = true };

  /// <inheritdoc/>
  public bool Run(CommandContext context, CommandLine line)
  {
    CatalogModel model = context.Catalog().Model(line.Arguments[0]);
    string file = context.Paths.GlbFile(model.Location);
    if (!File.Exists(file)) throw new AssetGenException($"{context.Paths.Show(file)} is missing. The command \"export {model.Location.Id}\" creates it.");
    // Blender adds the extension itself if it is another one, and the picture would be elsewhere than said.
    string picture = Path.GetFullPath(line.Value(Out) ?? context.Paths.LookPicture(model.Location));
    if (Path.GetExtension(picture) != ".png") throw new UsageException($"{Out} needs a file that ends with .png.");

    DirectoryInfo temporary = Directory.CreateTempSubdirectory("lil-assetgen-");
    try
    {
      string json = Path.Combine(temporary.FullName, "brief.json"), rendered = Path.Combine(temporary.FullName, "look.png");
      File.WriteAllText(json, BriefJson.Write(model.Main, ImagesOf(context.Paths, model)));
      foreach (string message in context.Blender.Run(null, Path.Combine(context.Paths.ScriptsFolder, Script), file, json, rendered)) context.Output.WriteLine(message);
      if (!File.Exists(rendered)) throw new AssetGenException("Blender didn't write the picture.");
      Directory.CreateDirectory(Path.GetDirectoryName(picture)!);
      File.Copy(rendered, picture, overwrite: true);
    }
    finally
    {
      temporary.Delete(recursive: true);
    }
    context.Output.WriteLine($"picture: {picture}");
    context.Output.WriteLine("Top: from the front (+Y) and from the back. Bottom: from the side (+X), with the front on the right, and from below.");
    return true;
  }

  /// <summary>
  /// Finds the color images of a model's slots.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <param name="model">Model.</param>
  /// <returns>Images that exist.</returns>
  private static IEnumerable<SlotImage> ImagesOf(RepoPaths paths, CatalogModel model) =>
    from slot in model.Main.Slots
    let place = paths.MaterialOf(model.Location, slot.Name, slot.Shared)
    where place != null && File.Exists(place.Color.File)
    select new SlotImage(slot.Name, place.Color.File, place.IsShared);
}
