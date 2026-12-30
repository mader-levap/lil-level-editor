using System;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Where Stride has the models and shared materials that a theme catalog names by id. Engine-free.
/// </summary>
/// <remarks>
/// An id is the path of a folder, whose asset is named after its last part: the model <c>props/debug/chair</c> of a catalog whose
/// folder is <c>AdvPlaceholder</c> is <c>Game/AdvPlaceholder/Models/props/debug/chair/chair</c>. The asset tool creates the assets by the same rule
/// (<c>AssetLocation</c> there); neither project refers to the other, so a test keeps them together.
/// </remarks>
public static partial class ModelUrls
{
  /// <summary>Folder with the content of all catalogs.</summary>
  private const string Root = "Game";

  /// <summary>Folder of all models of a catalog.</summary>
  private const string Models = "Models";

  /// <summary>End of the name of a picture of a lamp's light.</summary>
  private const string LightEnding = "_light";

  /// <summary>Folder of all shared materials of a catalog.</summary>
  private const string Materials = "Materials";

  /// <summary>
  /// Gets the URL of a model.
  /// </summary>
  /// <param name="folder">Folder of the catalog (<see cref="LevelGen.Data.ThemeCatalogSource.Folder"/>).</param>
  /// <param name="id">Id, for example <c>props/debug/chair</c>.</param>
  /// <param name="url">URL; null for something that is no id.</param>
  /// <returns>False for something that is no id.</returns>
  public static bool TryGetModel(string folder, string? id, [NotNullWhen(true)] out string? url) => TryGet(folder, Models, id, out url);

  /// <summary>
  /// Gets the URL of a shared material.
  /// </summary>
  /// <param name="folder">Folder of the catalog (<see cref="LevelGen.Data.ThemeCatalogSource.Folder"/>).</param>
  /// <param name="id">Id, for example <c>wood/door</c>.</param>
  /// <param name="url">URL; null for something that is no id.</param>
  /// <returns>False for something that is no id.</returns>
  public static bool TryGetMaterial(string folder, string? id, [NotNullWhen(true)] out string? url) => TryGet(folder, Materials, id, out url);

  /// <summary>
  /// Gets the URL of the picture of a lamp's light. Few models have one.
  /// </summary>
  /// <param name="modelUrl">URL of the lamp's model.</param>
  /// <param name="look">Look of the piece: 0 for the asset itself, from 1 for its variants.</param>
  /// <returns>URL.</returns>
  public static string GetLightPicture(string modelUrl, int look) => look == 0 ? $"{modelUrl}{LightEnding}" : $"{modelUrl}{LightEnding}_{look}";

  /// <summary>
  /// Makes a URL.
  /// </summary>
  /// <param name="folder">Folder of the catalog.</param>
  /// <param name="kind">Folder in it.</param>
  /// <param name="id">Id.</param>
  /// <param name="url">URL; null for something that is no id.</param>
  /// <returns>False for something that is no id.</returns>
  private static bool TryGet(string folder, string kind, string? id, [NotNullWhen(true)] out string? url)
  {
    url = id != null && IdPattern().IsMatch(id) ? $"{Root}/{folder}/{kind}/{id}/{id[(id.LastIndexOf('/') + 1)..]}" : null;
    return url != null;
  }

  /// <summary>Pattern of an id: nothing in it can lead out of the folder.</summary>
  /// <returns>Regular expression.</returns>
  [GeneratedRegex(@"\A[a-z0-9_]+(/[a-z0-9_]+)*\z")]
  private static partial Regex IdPattern();
}
