using System.Collections.Generic;
using System.IO;
using LostInLimbo.LevelEditor.AssetGen.Catalog;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// Shows what the catalog says about the model of an asset.
/// </summary>
public sealed class BriefCommand : ICommand
{
  /// <summary>Option: file that gets the brief as JSON.</summary>
  private const string Json = "--json";

  /// <inheritdoc/>
  public string Name => "brief";

  /// <inheritdoc/>
  public string Usage => "<asset key> [--json <file>]";

  /// <inheritdoc/>
  public string Description => "Shows all the catalog says about the model of an asset; --json writes it for the Blender scripts.";

  /// <inheritdoc/>
  public int MinArguments => 1;

  /// <inheritdoc/>
  public int MaxArguments => 1;

  /// <inheritdoc/>
  public IReadOnlyDictionary<string, bool> Options { get; } = new Dictionary<string, bool> { [Json] = true };

  /// <inheritdoc/>
  public bool Run(CommandContext context, CommandLine line)
  {
    AssetBrief brief = context.Catalog().Brief(line.Arguments[0]);
    foreach (string text in BriefText.Lines(brief)) context.Output.WriteLine(text);
    if (line.Value(Json) is not { } file) return true;
    File.WriteAllText(file, BriefJson.Write(brief));
    context.Output.WriteLine($"written to {Path.GetFullPath(file)}");
    return true;
  }
}
