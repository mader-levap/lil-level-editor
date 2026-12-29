namespace LostInLimbo.LevelEditor.Services.Lighting;

/// <summary>
/// What surrounds and lights the level in the 3D view, in the order the user goes through them. The names are shown and saved.
/// </summary>
public enum EnSceneLighting
{
  /// <summary>Sky, sky light and sun, and an exposure that adapts. The default.</summary>
  Daylight,
  /// <summary>Dark void: only the level's own lights, with a fixed exposure.</summary>
  Darkbox,
  /// <summary>Like <see cref="Darkbox"/>, but under a bloody red sky, whose weak light tints the level red.</summary>
  Bloodbox,
}
