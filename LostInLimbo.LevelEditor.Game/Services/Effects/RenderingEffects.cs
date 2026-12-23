namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Which effects are applied to the finished image of the 3D view. Engine-free.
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
}
