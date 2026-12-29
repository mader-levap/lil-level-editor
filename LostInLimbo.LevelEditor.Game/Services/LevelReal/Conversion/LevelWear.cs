using System;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// How damaged the level is shown. A choice of the user for now: levels don't bring such numbers yet.
/// </summary>
/// <param name="Wear">Natural ageing, 0 (new) to 1.</param>
/// <param name="Corruption">What should not be there, 0 (none) to 1.</param>
/// <param name="CorruptionSet">What corruption looks like: name of one of <see cref="WearSets.Corruptions"/>.</param>
public sealed record LevelWear(float Wear, float Corruption, string CorruptionSet)
{
  /// <summary>Lowest and highest <see cref="WallPatternScale"/> and <see cref="ModelPatternScale"/>.</summary>
  public const float MinPatternScale = 0.5f, MaxPatternScale = 4.0f;

  /// <summary>
  /// Factor on the size of the images on walls, floors and other surfaces whose images follow the world position. Above 1 they repeat
  /// less often, but the damage gets larger and blurrier too.
  /// </summary>
  public float WallPatternScale { get; init; } = 2.0f;

  /// <summary>The same for models. They are too small to show repeats, so larger patterns only make them look more alike.</summary>
  public float ModelPatternScale { get; init; } = 1.0f;

  /// <summary>
  /// How much the damage differs from place to place, 0 (the same everywhere) to 1. On average there is as much of it.
  /// </summary>
  public float Unevenness { get; init; } = 0.7f;

  /// <summary>No damage.</summary>
  public static readonly LevelWear None = new(0.0f, 0.0f, WearSets.Corruptions[0].Name);

  /// <summary>
  /// Tells what is wrong with the values.
  /// </summary>
  /// <returns>The problem; null when there is none.</returns>
  public string? Problem()
  {
    if (!IsShare(Wear)) return FormattableString.Invariant($"Wear must be a number from 0 to 1, not {Wear}.");
    if (!IsShare(Corruption)) return FormattableString.Invariant($"Corruption must be a number from 0 to 1, not {Corruption}.");
    if (!IsShare(Unevenness)) return FormattableString.Invariant($"Unevenness must be a number from 0 to 1, not {Unevenness}.");
    foreach (float scale in new[] { WallPatternScale, ModelPatternScale })
    {
      if (scale is not (>= MinPatternScale and <= MaxPatternScale))
        return FormattableString.Invariant($"A pattern scale must be a number from {MinPatternScale} to {MaxPatternScale}, not {scale}.");
    }
    return WearSets.FindCorruption(CorruptionSet) == null ? $"There is no corruption \"{CorruptionSet}\"." : null;
  }

  /// <summary>Whether a number is from 0 to 1.</summary>
  private static bool IsShare(float value) => value is >= 0.0f and <= 1.0f;
}
