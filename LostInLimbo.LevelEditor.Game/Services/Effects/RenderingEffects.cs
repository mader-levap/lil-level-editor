namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Which effects the 3D view is drawn with. Engine-free.
/// </summary>
public sealed record RenderingEffects
{
  /// <summary>Every effect on (the default).</summary>
  public static RenderingEffects Default { get; } = new();

  /// <summary>
  /// Whether corners and narrow gaps are darkened, found from the image's depth (screen-space ambient occlusion). Independent
  /// of the ambient occlusion images of patterns.
  /// </summary>
  public bool ScreenSpaceAmbientOcclusion { get; init; } = true;

  /// <summary>
  /// Whether bright things leave faint, blurry reflections across the image, as in the lens of a real camera.
  /// </summary>
  public bool LensFlare { get; init; } = true;

  /// <summary>
  /// Whether the lamps nearest to the camera get room for their shadows first, and those farther away smaller shadow maps. Otherwise
  /// the room goes by the order of the lamps in the level. Always on after a start: it isn't saved and has no checkbox, and only the world
  /// inspection switches it.
  /// </summary>
  public bool NearLampShadowsFirst { get; init; } = true;

  /// <summary>
  /// Whether lamps shine as the light profiles in the theme catalog say, and through the pictures of their shades. Otherwise they are equally bright in all directions or in
  /// their cone. Always on after a start, as <see cref="NearLampShadowsFirst"/>.
  /// </summary>
  public bool LightProfiles { get; init; } = true;

  /// <summary>
  /// Whether the sky's light and its reflections come into rooms through windows and doors only. Otherwise they reach everything.
  /// </summary>
  public bool SkyLightProbe { get; init; } = true;
}
