using System;
using System.Globalization;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Colors of materials, for every realizer that draws them as colored surfaces. Engine-free: the shell turns colors into
/// materials.
/// </summary>
/// <remarks>
/// Besides the materials of a catalog, <see cref="CustomPrefix"/> followed by a <c>#rrggbb</c> color gives any color (used by
/// the library's picture tool, so its maps look like its pictures).
/// </remarks>
public static class MaterialColors
{
  /// <summary>Parameter of a catalog's material that holds its color, <c>#rrggbb</c>.</summary>
  public const string ColorParameter = "color";

  /// <summary>
  /// Start of a custom material key: followed by exactly <c>#rrggbb</c> (hex digits in either case), for example
  /// <c>debug.fin.custom.#c3cad3</c>. Anything else after it is an unknown material.
  /// </summary>
  public const string CustomPrefix = "debug.fin.custom.";

  /// <summary>Color of a surface without a material, and of a material without a color: gray.</summary>
  public static readonly Color None = new(128, 128, 128);

  /// <summary>Length of a color, <c>#rrggbb</c>.</summary>
  private const int ColorLength = 7;

  /// <summary>Hex digits per color channel.</summary>
  private const int HexDigitsPerChannel = 2;

  /// <summary>
  /// Gets the color of a material.
  /// </summary>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <param name="materialKey">Material key; empty for none.</param>
  /// <returns>
  /// The material's color, that of a custom key, or <see cref="None"/>; <see cref="LevelRealColors.Error"/> for an unknown
  /// material and for a color that is none.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="materialKey"/> is null.</exception>
  public static Color Of(ThmCatalog? catalog, string materialKey)
  {
    ArgumentNullException.ThrowIfNull(materialKey);
    if (materialKey.Length == 0) return None;

    string text;
    if (catalog != null && catalog.Assets.Materials.TryGetValue(materialKey, out ThmMaterial? material))
    {
      if (!material.Params.TryGetValue(ColorParameter, out string? parameter)) return None;
      text = parameter;
    }
    else if (materialKey.StartsWith(CustomPrefix, StringComparison.Ordinal))
    {
      text = materialKey[CustomPrefix.Length..];
    }
    else
    {
      return LevelRealColors.Error;
    }
    return TryParse(text, out Color color) ? color : LevelRealColors.Error;
  }

  /// <summary>
  /// Makes a color brighter or darker.
  /// </summary>
  /// <param name="color">The color.</param>
  /// <param name="factor">Factor of each channel, at least 0; a channel stops at its maximum.</param>
  /// <returns>The other color; alpha is kept.</returns>
  public static Color Scaled(Color color, float factor)
  {
    return new Color(Channel(color.R), Channel(color.G), Channel(color.B), color.A);

    byte Channel(byte value) => (byte)Math.Min(byte.MaxValue, MathF.Round(value * factor));
  }

  /// <summary>
  /// Reads a color.
  /// </summary>
  /// <param name="text">Exactly <c>#rrggbb</c>, hex digits in either case.</param>
  /// <param name="color">The opaque color; default when the text is not such a color.</param>
  /// <returns>True for a valid color.</returns>
  internal static bool TryParse(string? text, out Color color)
  {
    color = default;
    if (text == null || text.Length != ColorLength || text[0] != '#') return false;
    for (int index = 1; index < text.Length; index++)
    {
      if (!char.IsAsciiHexDigit(text[index])) return false;
    }

    color = new Color(Channel(text, 1), Channel(text, 1 + HexDigitsPerChannel), Channel(text, 1 + 2 * HexDigitsPerChannel));
    return true;
  }

  /// <summary>
  /// One channel of a checked color.
  /// </summary>
  /// <param name="text">The text; its digits are known to be hex.</param>
  /// <param name="start">Index of the channel's first digit.</param>
  /// <returns>The channel.</returns>
  private static byte Channel(string text, int start) =>
    byte.Parse(text.AsSpan(start, HexDigitsPerChannel), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
}
