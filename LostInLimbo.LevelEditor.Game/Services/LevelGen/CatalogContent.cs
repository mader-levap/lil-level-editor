using System;
using System.Linq;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// Compares theme catalogs by content: the library's <see cref="ThmCatalog"/> only compares by reference.
/// </summary>
public static class CatalogContent
{
  /// <summary>
  /// Whether two catalogs hold the same data, so the same configuration gives the same level with either.
  /// </summary>
  /// <param name="first">A catalog; null for none.</param>
  /// <param name="second">Another one; null for none.</param>
  /// <returns>True for equal content and for two nulls.</returns>
  /// <remarks>
  /// Compares the JSON of their parts, which a catalog keeps in key order, so the order they were built in doesn't matter.
  /// Descriptions are left out: they are notes for people, and no level depends on them.
  /// Takes milliseconds: not for every frame.
  /// </remarks>
  public static bool AreEqual(ThmCatalog? first, ThmCatalog? second)
  {
    if (ReferenceEquals(first, second)) return true;
    if (first == null || second == null) return false;
    return first.Themes.Keys.SequenceEqual(second.Themes.Keys, StringComparer.Ordinal)
           && LevelGenSerializer.SerializeDegeneration(first.Degeneration) == LevelGenSerializer.SerializeDegeneration(second.Degeneration)
           && first.Themes.Values.Select(JsonOf).SequenceEqual(second.Themes.Values.Select(JsonOf))
           && JsonOf(first.Assets) == JsonOf(second.Assets);
  }

  /// <summary>JSON of a theme without its description.</summary>
  private static string JsonOf(ThmTheme theme) => LevelGenSerializer.SerializeTheme(theme with { Description = string.Empty });

  /// <summary>JSON of the shared tables without any descriptions.</summary>
  private static string JsonOf(ThmAssets assets) => LevelGenSerializer.SerializeAssets(assets with
  {
    Description = null,
    Materials = assets.Materials.ToDictionary(pair => pair.Key, pair => pair.Value with { Description = null }),
    Assets = assets.Assets.ToDictionary(pair => pair.Key, pair => pair.Value with { Description = null }),
  });
}
