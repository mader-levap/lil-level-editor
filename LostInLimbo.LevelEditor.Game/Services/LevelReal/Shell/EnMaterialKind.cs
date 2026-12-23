namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Kind of a debug material of the level realization.
/// </summary>
public enum EnMaterialKind
{
  /// <summary>Lit, non-metallic color (walls, slabs, furniture).</summary>
  Standard,

  /// <summary>
  /// Looks unlit: black diffuse plus emissive color, so lights add nothing visible and the color stays
  /// readable in a dark room (overlay lines, markers).
  /// </summary>
  Unlit,

  /// <summary>
  /// Translucent glass: glossy color, alpha-blended (drawn in the Transparent stage). Spawn it with
  /// <c>IsShadowCaster = false</c>.
  /// </summary>
  Glass,

  /// <summary>
  /// Lit color that also glows: diffuse plus emissive of the same color (lamp bodies).
  /// </summary>
  Emissive,

  /// <summary>
  /// Translucent and self-lit: black diffuse plus emissive color like <see cref="Unlit"/>, alpha-blended
  /// (Transparent stage), so overlay volumes stay visible in a dark room without hiding what is behind them
  /// (reservation boxes). Spawn it with <c>IsShadowCaster = false</c>.
  /// </summary>
  OverlayTranslucent,
}
