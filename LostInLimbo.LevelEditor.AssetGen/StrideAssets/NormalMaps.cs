using Stride.Assets.Textures;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// How Stride has to import normal maps for models.
/// </summary>
/// <remarks>
/// Our normal maps have green up, as Blender makes them. Stride's default (<c>InvertY</c> on) is meant for them, but it relies on a mark in
/// the model for surfaces that are mirrored on the image, and the model import of Stride 4.4.4 loses that mark. So the default turns
/// grooves into ridges on ordinary surfaces. Without <c>InvertY</c> they are right, and only mirrored surfaces are wrong, which
/// <see cref="Checks.ModelFileChecks"/> refuses. Measured, see "Normal maps" in <c>BLENDER-NOTES.md</c>.
/// Later versions of Stride keep the mark. Measure again after an update, then change <see cref="InvertY"/> and drop the check.
/// </remarks>
public static class NormalMaps
{
  /// <summary>Whether Stride turns green around during the import.</summary>
  private const bool InvertY = false;

  /// <summary>
  /// Makes the import settings.
  /// </summary>
  /// <returns>Settings.</returns>
  public static ITextureType CreateType() => new NormapMapTextureType { InvertY = InvertY };

  /// <summary>
  /// Whether a texture has these settings.
  /// </summary>
  /// <param name="type">Settings of a texture.</param>
  /// <returns>True when it has.</returns>
  public static bool IsRight(ITextureType? type) => type is NormapMapTextureType { InvertY: InvertY };
}
