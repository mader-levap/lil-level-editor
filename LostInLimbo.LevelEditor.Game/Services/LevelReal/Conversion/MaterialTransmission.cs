using System;
using System.Globalization;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Whether a lamp shines through a material: the cloth or glass of its shade. The asset tool makes pictures from the exact numbers; the editor
/// only has to know which part of a lamp dims the light when it gets dirty. Engine-free.
/// </summary>
public static class MaterialTransmission
{
  /// <summary>Parameter of a catalog's material: the share of light that gets through, 0 to 1. The asset tool reads the same.</summary>
  public const string ThroughParameter = "lightThrough";

  /// <summary>
  /// Tells whether a material lets light through.
  /// </summary>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <param name="materialKey">Material key; empty for none.</param>
  /// <returns>True when the catalog gives it a share above 0. Without one, or with something that is no number, it is opaque.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="materialKey"/> is null.</exception>
  public static bool LetsLightThrough(ThmCatalog? catalog, string materialKey)
  {
    ArgumentNullException.ThrowIfNull(materialKey);
    return catalog != null && catalog.Assets.Materials.TryGetValue(materialKey, out ThmMaterial? material)
      && material.Params.TryGetValue(ThroughParameter, out string? text)
      && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float share) && share > 0.0f;
  }
}
