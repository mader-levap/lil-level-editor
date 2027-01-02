using System;
using System.Globalization;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Colors of materials, for every realizer that draws them as colored surfaces. A material may name a color set of the catalog instead
/// of a color; which color of it a piece gets is decided by the library (<see cref="MaterialColorSets"/>). Engine-free: the shell turns
/// colors into materials.
/// </summary>
public static class MaterialColors
{
  /// <summary>Parameter of a catalog's material that holds its color, <c>#rrggbb</c>, or the key of a color set.</summary>
  public const string ColorParameter = MaterialColorSets.ColorParameter;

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
  /// <param name="setSeed">
  /// <see cref="LostInLimbo.LevelGen.Data.Result.Map.LilPiece.SetSeed"/> of the piece, which picks the color when the material has a color set; 0, for what
  /// belongs to no piece, gives the first one.
  /// </param>
  /// <returns>
  /// The material's color, or <see cref="None"/>; <see cref="LevelRealColors.Error"/> for an unknown
  /// material or color set, and for a color that is none.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="materialKey"/> is null.</exception>
  public static Color Of(ThmCatalog? catalog, string materialKey, int setSeed = 0)
  {
    ArgumentNullException.ThrowIfNull(materialKey);
    if (materialKey.Length == 0) return None;

    if (catalog == null || !catalog.Assets.Materials.TryGetValue(materialKey, out ThmMaterial? material)) return LevelRealColors.Error;
    if (!material.Params.ContainsKey(ColorParameter)) return None;
    return TryParse(MaterialColorSets.ColorOf(catalog.Assets, material, setSeed), out Color color) ? color : LevelRealColors.Error;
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
