using Stride.Assets.Textures;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// The color of materials with an image. Usually the color of the catalog tints the image. A print lies over that color instead, which is
/// seen where the image is transparent. The editor finds the color by its key, so its place doesn't matter (see BLENDER-NOTES.md).
/// </summary>
public static class ColorMaps
{
  /// <summary>
  /// Makes the color of a material.
  /// </summary>
  /// <param name="texture">Its color image.</param>
  /// <param name="isPrinted">Whether the image is a print.</param>
  /// <returns>Color, white until the editor sets another one.</returns>
  public static IComputeColor Create(Texture texture, bool isPrinted)
  {
    var map = new ComputeTextureColor(texture);
    var color = new ComputeColor(Color4.White);
    // Over lays the second one over the first one.
    return isPrinted ? new ComputeBinaryColor(color, map, BinaryOperator.Over) : new ComputeBinaryColor(map, color, BinaryOperator.Multiply);
  }

  /// <summary>
  /// Makes the import settings of a color image. In a print, colors must not be multiplied by the opacity: the material does that, and
  /// twice would be too dark.
  /// </summary>
  /// <param name="isPrinted">Whether the image is a print.</param>
  /// <returns>Settings.</returns>
  public static ITextureType CreateType(bool isPrinted) => isPrinted ? new ColorTextureType { PremultiplyAlpha = false } : new ColorTextureType();

  /// <summary>
  /// Whether a color is that of a print.
  /// </summary>
  /// <param name="color">Color of a material.</param>
  /// <returns>True when an image lies over a plain color.</returns>
  public static bool IsPrint(IComputeColor? color) => color is ComputeBinaryColor { Operator: BinaryOperator.Over, LeftChild: ComputeColor, RightChild: ComputeTextureColor };

  /// <summary>
  /// Whether an image is imported in the way that a print needs.
  /// </summary>
  /// <param name="type">Settings of its texture.</param>
  /// <returns>True when its colors aren't multiplied by the opacity.</returns>
  public static bool IsRightForPrint(ITextureType? type) => type is ColorTextureType { PremultiplyAlpha: false };
}
