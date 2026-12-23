namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Images a pattern is made of. File names and what stands in for a missing one: <see cref="PatternMaps"/>.
/// </summary>
public enum EnPatternMap
{
  /// <summary>Grey image that is multiplied by the finish's colour (sRGB).</summary>
  Color,

  /// <summary>Directions the surface faces: red to the right, green up, blue towards the viewer.</summary>
  Normal,

  /// <summary>Roughness, 0 (mirror) to 1 (matt).</summary>
  Roughness,

  /// <summary>Share of the ambient light that reaches the surface, 0 to 1.</summary>
  Occlusion,

  /// <summary>Strength of reflection, 0 to 1 for 0 to 8 %. Metals ignore it.</summary>
  Specular,

  /// <summary>Metalness, 0 to 1. Optional: without it, nothing is metal.</summary>
  Metalness,
}
