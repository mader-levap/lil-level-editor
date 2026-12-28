using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Config.Graph;

namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// State of the Configuration form: whether its overrides are active and the graph builder picked. What the map starts with, which
/// is in the same form, is in <see cref="DatStartFormSettings"/>.
/// </summary>
/// <remarks>
/// Values are kept while the form is inactive, so the user's last picks come back.
/// </remarks>
public sealed record DatConfigFormSettings
{
  #region Defaults

  /// <summary>Default instance (inactive, builder left to the library).</summary>
  public static DatConfigFormSettings Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>Whether the overrides are applied.</summary>
  public bool Active { get; init; } = false;

  /// <summary>Graph builder picked in the form; null leaves the choice to the library.</summary>
  public EnGraphBuilder? GraphBuilder { get; init; }

  #endregion

  #region Helpers

  /// <summary>
  /// Overrides these settings stand for, without what the map starts with (<see cref="DatLevelGenSettings.EffectiveStart"/>).
  /// </summary>
  /// <returns>The picked values while active; <see cref="LevelGenConfigOverrides.None"/> otherwise.</returns>
  public LevelGenConfigOverrides ToOverrides() =>
    Active ? new LevelGenConfigOverrides(GraphBuilder: GraphBuilder) : LevelGenConfigOverrides.None;

  #endregion
}
