using System;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Where Stride has the models and shared materials that the placeholder catalog names by id. Engine-free.
/// </summary>
/// <remarks>
/// An id is the path of a folder, whose asset is named after its last part: the model <c>props/debug/chair</c> is
/// <c>Game/AdvPlaceholder/Models/props/debug/chair/chair</c>. The asset tool creates the assets by the same rule
/// (<c>AssetLocation</c> there); neither project refers to the other, so a test keeps them together.
/// </remarks>
public static partial class ModelUrls
{
  /// <summary>Beginning of all models.</summary>
  private const string Models = "Game/AdvPlaceholder/Models/";

  /// <summary>Beginning of all shared materials.</summary>
  private const string Materials = "Game/AdvPlaceholder/Materials/";

  /// <summary>
  /// Gets the URL of a model.
  /// </summary>
  /// <param name="id">Id, for example <c>props/debug/chair</c>.</param>
  /// <param name="url">URL; null for something that is no id.</param>
  /// <returns>False for something that is no id.</returns>
  public static bool TryGetModel(string? id, [NotNullWhen(true)] out string? url) => TryGet(Models, id, out url);

  /// <summary>
  /// Gets the URL of a shared material.
  /// </summary>
  /// <param name="id">Id, for example <c>wood/door</c>.</param>
  /// <param name="url">URL; null for something that is no id.</param>
  /// <returns>False for something that is no id.</returns>
  public static bool TryGetMaterial(string? id, [NotNullWhen(true)] out string? url) => TryGet(Materials, id, out url);

  /// <summary>
  /// Makes a URL.
  /// </summary>
  /// <param name="prefix">Its beginning.</param>
  /// <param name="id">Id.</param>
  /// <param name="url">URL; null for something that is no id.</param>
  /// <returns>False for something that is no id.</returns>
  private static bool TryGet(string prefix, string? id, [NotNullWhen(true)] out string? url)
  {
    url = id != null && IdPattern().IsMatch(id) ? $"{prefix}{id}/{id[(id.LastIndexOf('/') + 1)..]}" : null;
    return url != null;
  }

  /// <summary>Pattern of an id: nothing in it can lead out of the folder.</summary>
  /// <returns>Regular expression.</returns>
  [GeneratedRegex(@"\A[a-z0-9_]+(/[a-z0-9_]+)*\z")]
  private static partial Regex IdPattern();
}
