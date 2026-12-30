using System;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Whether the parts of models cast shadows, where the catalog wants it otherwise than usual. Usually everything casts one but for two
/// things: what is transparent, as most of it hardly takes any light, and parts of lamps, as their light is inside or close to them.
/// Something transparent that casts one lets a part of the light through (shader <c>SeeThroughShadow</c>). Engine-free.
/// </summary>
public static class MaterialShadow
{
  /// <summary>Parameter of a catalog's material that says whether parts with it cast shadows: true or false.</summary>
  public const string CastsShadowParameter = "castsShadow";

  /// <summary>
  /// Tells whether parts with a material cast shadows, as the catalog says.
  /// </summary>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <param name="materialKey">Material key; empty for none.</param>
  /// <returns>
  /// Whether they do; null when the catalog doesn't say it, so it is as usual. And what is wrong with the value that the material gives,
  /// for the log; null when nothing is. A wrong one counts as none.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="materialKey"/> is null.</exception>
  public static (bool? Casts, string? Problem) Of(ThmCatalog? catalog, string materialKey)
  {
    ArgumentNullException.ThrowIfNull(materialKey);
    if (catalog == null || !catalog.Assets.Materials.TryGetValue(materialKey, out ThmMaterial? material)
        || !material.Params.TryGetValue(CastsShadowParameter, out string? text)) return (null, null);

    // The catalog may come from a file, and the library doesn't check these texts.
    return text switch
    {
      "true" => (true, null),
      "false" => (false, null),
      _ => (null, $"material {materialKey}: {CastsShadowParameter} is '{text}' instead of true or false, so it is ignored"),
    };
  }
}
