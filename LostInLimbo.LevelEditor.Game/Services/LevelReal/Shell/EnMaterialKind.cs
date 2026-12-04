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
}
