using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// How damaged the level was shown: the values of the "Wear and corruption" panel, as in <see cref="LevelWear"/>.
/// </summary>
/// <remarks>
/// A field missing from the file keeps its default. Values are read as they are; those that are wrong are corrected when they are restored.
/// </remarks>
public sealed record DatWearSettings
{
  #region Defaults

  /// <summary>Default instance: every level as damaged as it is (<see cref="LevelWear.Default"/>).</summary>
  public static DatWearSettings Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>Whether wear and corruption followed the level. Then <see cref="Wear"/> and <see cref="Corruption"/> don't count.</summary>
  public bool FromLevel { get; init; } = LevelWear.Default.IsFromLevel;

  /// <summary>Natural ageing, 0 to 1.</summary>
  public float Wear { get; init; } = LevelWear.Default.Wear;

  /// <summary>Corruption, 0 to 1.</summary>
  public float Corruption { get; init; } = LevelWear.Default.Corruption;

  /// <summary>Name of the set that says what corruption looks like. Null, or a name that no set has (any more), restores as the default one.</summary>
  public string? CorruptionSet { get; init; } = LevelWear.Default.CorruptionSet;

  /// <summary>Name of the <see cref="EnDebugUv"/> that says whether a test picture was shown. Null or an unknown name restores as none.</summary>
  public string? DebugUv { get; init; } = LevelWear.Default.DebugUv.ToString();

  /// <summary>How much the damage differs from place to place, 0 to 1.</summary>
  public float Unevenness { get; init; } = LevelWear.Default.Unevenness;

  /// <summary>Factor on the size of the patterns on walls.</summary>
  public float WallPatternScale { get; init; } = LevelWear.Default.WallPatternScale;

  /// <summary>Factor on the size of the patterns on models.</summary>
  public float ModelPatternScale { get; init; } = LevelWear.Default.ModelPatternScale;

  #endregion
}
