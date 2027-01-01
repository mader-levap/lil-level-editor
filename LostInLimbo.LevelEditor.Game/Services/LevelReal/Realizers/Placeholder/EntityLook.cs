using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Colors of an entity: that of the first material of its asset, and a darker one for its facing tab. Engine-free.
/// </summary>
/// <param name="Kind">Kind of the body's material: glowing for an entity that gives light.</param>
/// <param name="Body">Color of the body.</param>
/// <param name="Tab">
/// Color of the facing tab. Null without one, for a lamp that shines in all directions: its front matters little, and lens flares
/// would repeat the tab as a dark hole.
/// </param>
public sealed record EntityLook(EnMaterialKind Kind, Color Body, Color? Tab)
{
  /// <summary>Brightness of a facing tab relative to its entity's color.</summary>
  public const float TabBrightness = 0.4f;

  /// <summary>
  /// Reads the look of an entity's piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="catalog">Catalog of its world.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="light">The light it gives; null when it gives none.</param>
  /// <param name="look">The look when readable; otherwise null.</param>
  /// <param name="problem">Why it can't be read; otherwise null.</param>
  /// <returns>True when the look was read.</returns>
  /// <exception cref="ArgumentNullException">A reference argument is null.</exception>
  public static bool TryRead(LilMap map, ThmCatalog catalog, LilPiece piece, ThmAsset asset, LightData? light, [NotNullWhen(true)] out EntityLook? look,
                             [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(catalog);
    look = null;
    if (!SlotMaterials.TryResolveFirst(map, piece, asset, out string? material, out problem)) return false;
    Color body = MaterialColors.Of(catalog, material, piece.ColorSeed);
    look = new EntityLook(light != null ? EnMaterialKind.Emissive : EnMaterialKind.Standard, body,
                          light is { Cone: null } ? null : MaterialColors.Scaled(body, TabBrightness));
    return true;
  }
}
