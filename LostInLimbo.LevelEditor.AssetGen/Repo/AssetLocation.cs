using System;
using System.Text.RegularExpressions;

namespace LostInLimbo.LevelEditor.AssetGen.Repo;

/// <summary>
/// A model or shared material, by its id. The id is the path of its folder, and its files are named after the last part:
/// <c>props/home/tv_crt</c> has the files <c>props/home/tv_crt/tv_crt.*</c>.
/// </summary>
public sealed partial record AssetLocation
{
  /// <summary>Between the parts of an id, a relative folder and a URL.</summary>
  public const char Separator = '/';

  /// <summary>Folder with everything the game draws, in the art, resource and asset folders alike.</summary>
  private const string GameFolder = "Game";

  /// <summary>What the URLs of all assets of the level begin with.</summary>
  public const string RootUrl = "Game/";

  /// <summary>
  /// Creates a location.
  /// </summary>
  /// <param name="theme">Folder of the theme catalog, for example <c>AdvPlaceholder</c>.</param>
  /// <param name="group">Models or materials.</param>
  /// <param name="id">Id, for example <c>props/home/tv_crt</c>.</param>
  /// <exception cref="AssetGenException"><paramref name="id"/> isn't written like an id.</exception>
  public AssetLocation(string theme, EnAssetGroup group, string id)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(theme);
    ArgumentNullException.ThrowIfNull(id);
    if (!IsId(id))
      throw new AssetGenException($"\"{id}\" is no id. It has parts of small letters, digits and \"_\", separated by \"/\", for example props/home/tv_crt.");
    Theme = theme;
    Group = group;
    Id = id;
  }

  /// <summary>Folder of the theme catalog.</summary>
  public string Theme { get; }

  /// <summary>Models or materials.</summary>
  public EnAssetGroup Group { get; }

  /// <summary>Id.</summary>
  public string Id { get; }

  /// <summary>Last part of the id: the name of its files.</summary>
  public string Name => Id[(Id.LastIndexOf(Separator) + 1)..];

  /// <summary>Folder below <c>Art/</c> and <c>Resources/Game/</c>.</summary>
  public string RelativeFolder => $"{Theme}{Separator}{Group}{Separator}{Id}";

  /// <summary>URL of the model or material itself, as Stride loads it.</summary>
  public string Url => UrlOf(Name);

  /// <summary>
  /// URL of an asset in the folder.
  /// </summary>
  /// <param name="asset">Name of the asset, without extension.</param>
  /// <returns>URL.</returns>
  public string UrlOf(string asset) => $"{UrlPrefix(Theme, Group)}{Id}{Separator}{asset}";

  /// <summary>
  /// Beginning of the URLs of all models or all materials.
  /// </summary>
  /// <param name="theme">Folder of the theme catalog.</param>
  /// <param name="group">Models or materials.</param>
  /// <returns>Beginning, with the separator at its end.</returns>
  public static string UrlPrefix(string theme, EnAssetGroup group) => $"{GameFolder}{Separator}{theme}{Separator}{group}{Separator}";

  /// <summary>
  /// Whether a text is written like an id. Only small letters, so that ids that differ in case can't mean the same folder,
  /// and nothing that leads out of the folder.
  /// </summary>
  /// <param name="id">Text.</param>
  /// <returns>True when it is.</returns>
  public static bool IsId(string? id) => id != null && IdPattern().IsMatch(id);

  /// <summary>Pattern of an id.</summary>
  /// <returns>Regular expression.</returns>
  [GeneratedRegex(@"\A[a-z0-9_]+(/[a-z0-9_]+)*\z")]
  private static partial Regex IdPattern();
}
