using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// The part of an image that a material shows: its texture coordinates times <paramref name="Scale"/> plus <paramref name="Offset"/> are
/// those in the image. Engine-free.
/// </summary>
/// <param name="Scale">Factor of each coordinate.</param>
/// <param name="Offset">What is added afterwards.</param>
public readonly record struct TextureArea(Vector2 Scale, Vector2 Offset)
{
  /// <summary>
  /// Finds the area of one picture of a texture set. The picture lies on the model with its lower left corner at 0, 0 of the texture
  /// coordinates of Blender, which are in meters. Stride counts the second one downward from 1, so the lower edge is at 1 there and the upper
  /// one at 1 less the height.
  /// </summary>
  /// <param name="set">The set, as a checked catalog has it.</param>
  /// <param name="rect">Place of the picture in the image of the set.</param>
  /// <returns>The area.</returns>
  public static TextureArea Of(ThmTextureSet set, ThmPixelRect rect)
  {
    var scale = new Vector2(rect.Width / (set.Image.Width * set.Size.X), rect.Height / (set.Image.Height * set.Size.Y));
    return new TextureArea(scale, new Vector2(rect.Left / (float)set.Image.Width, rect.Top / (float)set.Image.Height - (1.0f - set.Size.Y) * scale.Y));
  }
}
