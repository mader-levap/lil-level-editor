using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Assets.Textures;
using Stride.Core.Mathematics;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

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

  /// <summary>
  /// Makes the relief of an even surface that can be damaged. Only materials with a relief know which way the image lies on the surface,
  /// and the shader for damage needs that: without it, it can't be compiled, and the editor stops as soon as it draws the material.
  /// </summary>
  /// <returns>Part of a material.</returns>
  public static MaterialNormalMapFeature CreateFlat() => new(new ComputeColor(new Color4(0f, 0f, 1f, 1f))) { ScaleAndBias = false };

  /// <summary>
  /// Whether a relief comes from an image, or anything else that isn't the same everywhere.
  /// </summary>
  /// <param name="surface">Relief of a material.</param>
  /// <returns>True when it does.</returns>
  public static bool HasMap(IMaterialSurfaceFeature? surface) => surface is MaterialNormalMapFeature { NormalMap: not (null or ComputeColor) };

  /// <summary>
  /// Whether a material lacks the relief that it needs to be damaged.
  /// </summary>
  /// <param name="attributes">Parts of the material.</param>
  /// <returns>True when the editor couldn't draw it.</returns>
  public static bool IsMissing(MaterialAttributes attributes) => attributes is { Emissive: WearFeature or GlowingWearFeature, Surface: not MaterialNormalMapFeature };
}
