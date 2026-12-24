using System;
using System.Linq;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Theme;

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
  /// Takes milliseconds: not for every frame.
  /// </remarks>
  public static bool AreEqual(ThmCatalog? first, ThmCatalog? second)
  {
    if (ReferenceEquals(first, second)) return true;
    if (first == null || second == null) return false;
    return first.Themes.Keys.SequenceEqual(second.Themes.Keys, StringComparer.Ordinal)
           && LevelGenSerializer.SerializeDegeneration(first.Degeneration) == LevelGenSerializer.SerializeDegeneration(second.Degeneration)
           && first.Themes.Values.Select(LevelGenSerializer.SerializeTheme).SequenceEqual(second.Themes.Values.Select(LevelGenSerializer.SerializeTheme))
           && LevelGenSerializer.SerializeAssets(first.Assets) == LevelGenSerializer.SerializeAssets(second.Assets);
  }
}
