namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Whose place on the surfaces a test picture shows, a grid with numbers (<see cref="WearSets.Debug"/>). The names are saved.
/// </summary>
public enum EnDebugUv
{
  /// <summary>No test picture: wear and corruption are shown. The default.</summary>
  None,
  /// <summary>The picture lies as wear does, on everything that can wear out.</summary>
  Wear,
  /// <summary>The picture lies as corruption does, on everything that can be corrupted.</summary>
  Corruption,
}
