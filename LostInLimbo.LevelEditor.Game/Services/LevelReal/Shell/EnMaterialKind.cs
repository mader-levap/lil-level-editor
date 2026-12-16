namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Kind of a debug material of the level realization.
/// </summary>
public enum EnMaterialKind
{
  /// <summary>Lit, non-metallic colour (walls, slabs, furniture).</summary>
  Standard,

  /// <summary>
  /// Looks unlit: black diffuse plus emissive colour, so lights add nothing visible and the colour stays
  /// readable in a dark room (overlay lines, markers).
  /// </summary>
  Unlit,

  /// <summary>
  /// Translucent glass: glossy colour, alpha-blended (drawn in the Transparent stage). Spawn it with
  /// <c>IsShadowCaster = false</c>.
  /// </summary>
  Glass,

  /// <summary>
  /// Lit colour that also glows: diffuse plus emissive of the same colour (lamp bodies).
  /// </summary>
  Emissive,

  /// <summary>
  /// Translucent and self-lit: black diffuse plus emissive colour like <see cref="Unlit"/>, alpha-blended
  /// (Transparent stage), so overlay volumes stay visible in a dark room without hiding what is behind them
  /// (reservation boxes). Spawn it with <c>IsShadowCaster = false</c>.
  /// </summary>
  OverlayTranslucent,
}
