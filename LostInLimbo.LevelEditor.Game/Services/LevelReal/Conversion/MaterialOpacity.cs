using System;
using System.Globalization;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// How transparent materials are, for what is drawn without a Stride material: panes on simple shapes, and slots of a model whose
/// shared material is missing. Engine-free.
/// </summary>
public static class MaterialOpacity
{
  /// <summary>Parameter of a catalog's material with its opacity, 0 to 1. A material that has it is transparent. The asset tool reads it too.</summary>
  public const string OpacityParameter = "opacity";

  /// <summary>Opacity of glass whose material doesn't say it, or says it wrong.</summary>
  public const float Default = 0.3f;

  /// <summary>
  /// Gets the opacity of a material, as the catalog says.
  /// </summary>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <param name="materialKey">Material key; empty for none.</param>
  /// <returns>
  /// Its opacity, 0 (invisible) to 1; null when it doesn't have one, so it is opaque. And what is wrong with the value it gives, for the
  /// log; null when nothing is. A wrong one becomes <see cref="Default"/>.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="materialKey"/> is null.</exception>
  public static (float? Opacity, string? Problem) Of(ThmCatalog? catalog, string materialKey)
  {
    ArgumentNullException.ThrowIfNull(materialKey);
    if (catalog == null || !catalog.Assets.Materials.TryGetValue(materialKey, out ThmMaterial? material) || !material.Params.TryGetValue(OpacityParameter, out string? text))
      return (null, null);

    // The catalog may come from a file, and the library doesn't check these texts.
    if (float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float opacity) && opacity is >= 0.0f and <= 1.0f) return (opacity, null);
    return (Default, FormattableString.Invariant($"material {materialKey}: the opacity '{text}' is no number from 0 to 1, {Default} is used"));
  }
}
