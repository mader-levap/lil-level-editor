using System;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Pictures of materials that name a texture set of the catalog, such as labels. Which one a piece shows is decided by the library
/// (<see cref="MaterialTextureSets"/>). Engine-free.
/// </summary>
public static class MaterialPictures
{
  /// <summary>
  /// Gets the part of its image that a material shows on a piece.
  /// </summary>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <param name="materialKey">Material key; empty for none.</param>
  /// <param name="setSeed"><see cref="LostInLimbo.LevelGen.Data.Result.Map.LilPiece.SetSeed"/> of the piece; 0 gives the first picture.</param>
  /// <returns>
  /// The part; null for a material without a texture set, which shows its whole image. And what is wrong with the set, for the log; null when
  /// nothing is. There is no part then either.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="materialKey"/> is null.</exception>
  public static (TextureArea? Area, string? Problem) Of(ThmCatalog? catalog, string materialKey, int setSeed)
  {
    ArgumentNullException.ThrowIfNull(materialKey);
    if (catalog == null || !catalog.Assets.Materials.TryGetValue(materialKey, out ThmMaterial? material) || MaterialTextureSets.SetOf(material) is not { } key) return (null, null);

    if (MaterialTextureSets.TextureOf(catalog.Assets, material, setSeed) is not var (set, texture)) return (null, $"material {materialKey}: the texture set \"{key}\" doesn't exist or is empty");

    // The catalog may come from a file that nobody checked, and these numbers are divided by.
    TextureArea area = set.Image is { Width: > 0, Height: > 0 } ? TextureArea.Of(set, texture.Rect) : default;
    bool isSound = area.Scale is { X: > 0.0f, Y: > 0.0f } && float.IsFinite(area.Scale.X + area.Scale.Y + area.Offset.X + area.Offset.Y);
    return isSound ? (area, null) : (null, $"material {materialKey}: the texture set \"{key}\" has an image or pictures without a size");
  }
}
