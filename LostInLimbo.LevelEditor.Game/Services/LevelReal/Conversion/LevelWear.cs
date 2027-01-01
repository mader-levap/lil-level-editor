using System;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// How damaged the level is shown: with the level's own numbers (<see cref="LevelDamage"/>) or with those that the user chose.
/// </summary>
/// <param name="Wear">Natural ageing, 0 (new) to 1.</param>
/// <param name="Corruption">What should not be there, 0 (none) to 1.</param>
/// <param name="CorruptionSet">What corruption looks like: name of one of <see cref="WearSets.Corruptions"/>.</param>
public sealed record LevelWear(float Wear, float Corruption, string CorruptionSet)
{
  /// <summary>Lowest and highest <see cref="WallPatternScale"/> and <see cref="ModelPatternScale"/>.</summary>
  public const float MinPatternScale = 0.5f, MaxPatternScale = 4.0f;

  /// <summary>
  /// Whether <see cref="Wear"/> and <see cref="Corruption"/> are those of the level and follow each new one. Otherwise they stay as
  /// they are for all levels.
  /// </summary>
  public bool IsFromLevel { get; init; }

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

  /// <summary>
  /// Whether a test picture is shown instead of all damage, and whose place on the surfaces it shows. The other values are kept meanwhile.
  /// </summary>
  public EnDebugUv DebugUv { get; init; }

  /// <summary>No damage, whatever the level brings.</summary>
  public static readonly LevelWear None = new(0.0f, 0.0f, WearSets.Corruptions[0].Name);

  /// <summary>What the editor starts with: every level as damaged as it is.</summary>
  public static readonly LevelWear Default = None with { IsFromLevel = true };

  /// <summary>
  /// Gives the values for a level.
  /// </summary>
  /// <param name="world">World of the level; null without one.</param>
  /// <returns>With the level's own numbers if they are to follow it (<see cref="IsFromLevel"/>), otherwise unchanged.</returns>
  public LevelWear For(LilWorld? world)
  {
    if (!IsFromLevel) return this;
    LevelDamage damage = LevelDamage.Of(world);
    return this with { Wear = damage.Wear, Corruption = damage.Corruption };
  }

  /// <summary>
  /// Gives the values to draw with. They differ only for a test picture (<see cref="DebugUv"/>): it is there at full strength and everywhere, whatever
  /// the numbers say, and nothing else is. Without unevenness, walls don't lay their images anew from place to place either.
  /// </summary>
  /// <returns>The values.</returns>
  public LevelWear Drawn() => DebugUv switch
  {
    EnDebugUv.Wear => this with { Wear = 1.0f, Corruption = 0.0f, Unevenness = 0.0f },
    EnDebugUv.Corruption => this with { Wear = 0.0f, Corruption = 1.0f, Unevenness = 0.0f },
    _ => this,
  };

  /// <summary>
  /// Gives the set to draw the wear of a material with.
  /// </summary>
  /// <param name="wear">How the material wears out; null when it doesn't.</param>
  /// <returns>That set, or the test picture in its size; null when the material doesn't wear out.</returns>
  public WearSet? DrawnWear(WearSet? wear) => DebugUv == EnDebugUv.Wear && wear != null ? PictureFor(wear) : wear;

  /// <summary>
  /// Gives the set to draw corruption with.
  /// </summary>
  /// <returns>That of <see cref="CorruptionSet"/>, or the test picture in its size; null when there is no such set.</returns>
  public WearSet? DrawnCorruption()
  {
    WearSet? corruption = WearSets.FindCorruption(CorruptionSet);
    return DebugUv == EnDebugUv.Corruption && corruption != null ? PictureFor(corruption) : corruption;
  }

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
    if (!Enum.IsDefined(DebugUv)) return $"There is no debug UV \"{DebugUv}\".";
    return WearSets.FindCorruption(CorruptionSet) == null ? $"There is no corruption \"{CorruptionSet}\"." : null;
  }

  /// <summary>The test picture in place of a set: as large as its images, so that both lie alike.</summary>
  private static WearSet PictureFor(WearSet set) => WearSets.Debug with { SizeMetres = set.SizeMetres };

  /// <summary>Whether a number is from 0 to 1.</summary>
  private static bool IsShare(float value) => value is >= 0.0f and <= 1.0f;
}
