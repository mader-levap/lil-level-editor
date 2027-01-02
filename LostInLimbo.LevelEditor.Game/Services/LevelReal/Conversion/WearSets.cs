using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// The ways in which surfaces are damaged. Natural wear comes from the catalog: a material names one of its wear sets
/// (<see cref="MaterialWearSets"/>, <see cref="ThmAssets.WearSets"/>). Corruption is the same everywhere and decided here, also while there is no level.
/// Engine-free.
/// </summary>
public static class WearSets
{
  /// <summary>
  /// Parameter of a catalog's material that says whether corruption follows the texture coordinates of models: true or false. Without it, the way it
  /// wears out decides (<see cref="WearSet.CorruptionFollowsImage"/>).
  /// </summary>
  public const string CorruptionFollowsImageParameter = "corruptionFollowsImage";

  /// <summary>Holes with wet flesh.</summary>
  public static readonly WearSet Meat = new("meat", 1.5f)
  {
    BeneathColor = new Color(123, 27, 26),
    LossDepth = 0.003f, LossShare = 0.8f,
    DepositShare = 1.1f, DepositSoftness = 0.35f, DepositOpacity = 0.7f, DepositColor = new Color(74, 14, 12), DepositRoughness = 0.35f,
    AgeTint = new Color(226, 184, 176),
  };

  /// <summary>Dark veins that spread under the surface.</summary>
  public static readonly WearSet Veins = new("veins", 1.5f)
  {
    BeneathColor = new Color(38, 19, 39),
    LossDepth = -0.0012f, LossShare = 0.4f,
    DepositShare = 0.8f, DepositSoftness = 0.5f, DepositOpacity = 0.6f, DepositColor = new Color(38, 30, 48), DepositRoughness = 0.5f,
    AgeTint = new Color(204, 206, 214),
  };

  /// <summary>
  /// No damage, but a grid with numbers that covers everything, to find seams (<see cref="EnDebugUv"/>): where it breaks, so does the set that it stands for.
  /// It is drawn in the size of that set. Where the picture repeats, its colors jump but its lines go on; that is no seam. Not in the list.
  /// </summary>
  public static readonly WearSet Debug = new("debug", Veins.SizeMetres)
  {
    BeneathColor = new Color(147, 113, 149), LossShare = 1.0f,
    Picture = "Graphics/Textures/Test/TEX_UV_Grid_Coord",
  };

  /// <summary>Sets for what should not be there, in the order to show them; the first is the default.</summary>
  public static IReadOnlyList<WearSet> Corruptions { get; } = [Meat, Veins];

  /// <summary>
  /// Gets how a material wears out, as the catalog says.
  /// </summary>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <param name="materialKey">Material key; empty for none.</param>
  /// <returns>
  /// Its set; null when it has no natural wear: it can still be corrupted. And what is wrong with the name it gives, or with how it wants
  /// corruption to lie, for the log; null when nothing is.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="materialKey"/> is null.</exception>
  public static (WearSet? Set, string? Problem) Of(ThmCatalog? catalog, string materialKey)
  {
    ArgumentNullException.ThrowIfNull(materialKey);
    if (catalog == null || !catalog.Assets.Materials.TryGetValue(materialKey, out ThmMaterial? material) || MaterialWearSets.SetOf(material) is not { } name)
      return (null, null);

    // The catalog may come from a file and have errors.
    if (!catalog.Assets.WearSets.TryGetValue(name, out ThmWearSet? set))
      return (null, $"material {materialKey}: unknown wear '{name}', it doesn't wear out (known: {string.Join(", ", catalog.Assets.WearSets.Keys)})");
    WearSet known = Read(name, set);
    // The library doesn't check this text.
    if (!material.Params.TryGetValue(CorruptionFollowsImageParameter, out string? follows)) return (known, null);
    return follows switch
    {
      "true" => (known with { CorruptionFollowsImage = true }, null),
      "false" => (known with { CorruptionFollowsImage = false }, null),
      _ => (known, $"material {materialKey}: {CorruptionFollowsImageParameter} is '{follows}' instead of true or false, so it is ignored"),
    };
  }

  /// <summary>
  /// Makes a set that can be drawn from one of a catalog.
  /// </summary>
  /// <param name="name">Its key, which is also the name of the folder with its images.</param>
  /// <param name="set">What the catalog says. In a wrong one, whose errors the library reports, a color that is none becomes <see cref="LevelRealColors.Error"/>.</param>
  /// <returns>The set.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static WearSet Read(string name, ThmWearSet set)
  {
    ArgumentNullException.ThrowIfNull(name);
    ArgumentNullException.ThrowIfNull(set);
    ThmWearLoss loss = set.Loss ?? new ThmWearLoss();
    ThmWearDeposit deposit = set.Deposit ?? new ThmWearDeposit();
    ThmWearAge age = set.Age ?? new ThmWearAge();
    return new WearSet(name, set.Repeat)
    {
      BeneathColor = ColorOf(loss.Color), OwnColor = loss.OwnColor, LossDepth = loss.Depth, LossStart = loss.Start, LossShare = loss.Share,
      DepositStart = deposit.Start, DepositShare = deposit.Share, DepositSoftness = deposit.Softness, DepositOpacity = deposit.Opacity,
      DepositColor = ColorOf(deposit.Color), DepositRoughness = deposit.Roughness,
      AgeTint = ColorOf(age.Color), AgeRoughness = age.Roughness,
      CorruptionFollowsImage = set.CorruptionFollowsImage,
    };

    static Color ColorOf(string text) => MaterialColors.TryParse(text, out Color color) ? color : LevelRealColors.Error;
  }

  /// <summary>
  /// Finds a set for corruption.
  /// </summary>
  /// <param name="name">Name; upper and lower case are the same.</param>
  /// <returns>The set; null when there is none.</returns>
  public static WearSet? FindCorruption(string? name) => Corruptions.FirstOrDefault(set => string.Equals(set.Name, name, StringComparison.OrdinalIgnoreCase));
}
