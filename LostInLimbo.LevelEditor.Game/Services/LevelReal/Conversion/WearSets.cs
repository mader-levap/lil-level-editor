using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// All ways in which surfaces are damaged. A material of the catalog says by name how it wears out (<see cref="WearParameter"/>); what
/// that looks like is decided here. Engine-free.
/// </summary>
public static class WearSets
{
  /// <summary>Parameter of a catalog's material that names how it wears out: one of <see cref="Natural"/>. Without it, the material stays new.</summary>
  public const string WearParameter = "wear";

  /// <summary>
  /// Parameter of a catalog's material that says whether corruption follows the texture coordinates of models: true or false. Without it, the way it
  /// wears out decides (<see cref="WearSet.CorruptionFollowsImage"/>).
  /// </summary>
  public const string CorruptionFollowsImageParameter = "corruptionFollowsImage";

  /// <summary>Painted or varnished wood: chips and cracks along the grain down to grey wood, grime.</summary>
  public static readonly WearSet WoodPaint = new("wood_paint", 1.0f)
  {
    BeneathColor = new Color(138, 126, 109),
    LossDepth = 0.0004f, LossStart = 0.15f, LossShare = 0.45f,
    DepositStart = 0.05f, DepositShare = 0.75f, DepositSoftness = 0.6f, DepositOpacity = 0.55f, DepositColor = new Color(58, 48, 34), DepositRoughness = 0.9f,
    AgeTint = new Color(226, 208, 164), AgeRoughness = 0.25f,
  };

  /// <summary>Plaster, painted or with wallpaper: hairline cracks, patches that came off, stains.</summary>
  public static readonly WearSet Plaster = new("plaster", 2.0f)
  {
    BeneathColor = new Color(164, 153, 134),
    LossDepth = 0.002f, LossStart = 0.05f, LossShare = 0.4f,
    DepositStart = 0.05f, DepositShare = 0.7f, DepositSoftness = 0.7f, DepositOpacity = 0.6f, DepositColor = new Color(70, 58, 38), DepositRoughness = 0.95f,
    AgeTint = new Color(222, 208, 172), AgeRoughness = 0.1f,
  };

  /// <summary>Floorboards with varnish, their grain to the right: trodden off down to grey wood, scratches, black water stains.</summary>
  public static readonly WearSet WoodFloor = new("wood_floor", 2.0f)
  {
    BeneathColor = new Color(132, 119, 102),
    LossDepth = 0.0003f, LossStart = 0.05f, LossShare = 0.55f,
    DepositStart = 0.15f, DepositShare = 0.5f, DepositSoftness = 0.35f, DepositOpacity = 0.7f, DepositColor = new Color(34, 27, 20), DepositRoughness = 0.8f,
    AgeTint = new Color(214, 200, 176), AgeRoughness = 0.3f,
  };

  /// <summary>Bricks: faces that burst off, crumbling beneath, damp.</summary>
  public static readonly WearSet Brick = new("brick", 2.0f)
  {
    BeneathColor = new Color(140, 86, 62),
    LossDepth = 0.006f, LossStart = 0.1f, LossShare = 0.4f,
    DepositStart = 0.05f, DepositShare = 0.7f, DepositSoftness = 0.7f, DepositOpacity = 0.6f, DepositColor = new Color(44, 44, 34), DepositRoughness = 0.95f,
    AgeTint = new Color(212, 204, 188), AgeRoughness = 0.05f,
  };

  /// <summary>Concrete and stone: cracks, pieces that broke off down to the pebbles, damp that ran down.</summary>
  public static readonly WearSet Concrete = new("concrete", 2.0f)
  {
    BeneathColor = new Color(134, 123, 110),
    LossDepth = 0.006f, LossStart = 0.05f, LossShare = 0.3f,
    DepositStart = 0.05f, DepositShare = 0.7f, DepositSoftness = 0.6f, DepositOpacity = 0.6f, DepositColor = new Color(50, 46, 38), DepositRoughness = 0.9f,
    AgeTint = new Color(214, 208, 192), AgeRoughness = 0.1f,
  };

  /// <summary>Floors, ceilings and steps of concrete or stone: like <see cref="Concrete"/>, but with stains instead of damp that ran down.</summary>
  public static readonly WearSet ConcreteFlat = Concrete with { Name = "concrete_flat" };

  /// <summary>Tiles and glazed ceramic: a net of hairline cracks, chips down to the clay, limescale.</summary>
  public static readonly WearSet Ceramic = new("ceramic", 1.0f)
  {
    BeneathColor = new Color(175, 157, 132),
    LossDepth = 0.0015f, LossStart = 0.05f, LossShare = 0.25f,
    DepositStart = 0.05f, DepositShare = 0.65f, DepositSoftness = 0.6f, DepositOpacity = 0.65f, DepositColor = new Color(108, 72, 20), DepositRoughness = 0.85f,
    AgeTint = new Color(226, 212, 172), AgeRoughness = 0.3f,
    CorruptionFollowsImage = true,
  };

  /// <summary>Tiles of floors: like <see cref="Ceramic"/>, but dirt lies there instead of running down.</summary>
  public static readonly WearSet CeramicFlat = Ceramic with { Name = "ceramic_flat", DepositColor = new Color(66, 52, 34) };

  /// <summary>Painted or enamelled metal: blisters that burst, rust, brown water that ran down.</summary>
  public static readonly WearSet MetalPaint = new("metal_paint", 1.0f)
  {
    BeneathColor = new Color(96, 51, 27),
    LossDepth = 0.0008f, LossStart = 0.1f, LossShare = 0.45f,
    DepositStart = 0.1f, DepositShare = 0.6f, DepositSoftness = 0.5f, DepositOpacity = 0.8f, DepositColor = new Color(128, 58, 12), DepositRoughness = 0.85f,
    AgeTint = new Color(222, 206, 164), AgeRoughness = 0.25f,
    CorruptionFollowsImage = true,
  };

  /// <summary>Bare metal: dull stains, pits of rust.</summary>
  public static readonly WearSet Metal = new("metal", 1.0f)
  {
    BeneathColor = new Color(91, 48, 26),
    LossDepth = 0.0004f, LossStart = 0.2f, LossShare = 0.4f,
    DepositStart = 0.0f, DepositShare = 0.8f, DepositSoftness = 0.7f, DepositOpacity = 0.7f, DepositColor = new Color(62, 50, 38), DepositRoughness = 0.75f,
    AgeTint = new Color(190, 172, 142), AgeRoughness = 0.3f,
    CorruptionFollowsImage = true,
  };

  /// <summary>
  /// Chrome on brass or steel: rims of dried drops and limescale, small pits, then flakes that come off down to dull metal. Chrome itself never
  /// rusts, so there is little rust. Things of chrome are small and thin; that is why the images repeat after half a meter.
  /// </summary>
  public static readonly WearSet Chrome = new("chrome", 0.5f)
  {
    BeneathColor = new Color(124, 117, 97),
    LossDepth = 0.0002f, LossStart = 0.15f, LossShare = 0.3f,
    DepositStart = 0.0f, DepositShare = 0.65f, DepositSoftness = 0.4f, DepositOpacity = 0.55f, DepositColor = new Color(196, 192, 180), DepositRoughness = 0.8f,
    AgeTint = new Color(222, 216, 202), AgeRoughness = 0.2f,
    CorruptionFollowsImage = true,
  };

  /// <summary>White plastic: scratches, rubbed patches, yellowed and greasy.</summary>
  public static readonly WearSet Plastic = new("plastic", 1.0f)
  {
    BeneathColor = new Color(185, 172, 144),
    LossDepth = 0.0002f, LossStart = 0.05f, LossShare = 0.13f,
    DepositStart = 0.05f, DepositShare = 0.7f, DepositSoftness = 0.7f, DepositOpacity = 0.6f, DepositColor = new Color(88, 62, 18), DepositRoughness = 0.7f,
    AgeTint = new Color(222, 196, 138), AgeRoughness = 0.3f,
    CorruptionFollowsImage = true,
  };

  /// <summary>
  /// Small things of plastic that is colored all the way through, such as bottles: dull, pale scratches and scuffs in a lighter tone of their own color,
  /// dust, dried drips. They are small; that is why the images repeat after half a meter.
  /// </summary>
  public static readonly WearSet PlasticColored = new("plastic_colored", 0.5f)
  {
    BeneathColor = new Color(213, 213, 209), OwnColor = 0.8f,
    LossDepth = 0.0001f, LossStart = 0.05f, LossShare = 0.2f,
    DepositStart = 0.0f, DepositShare = 0.8f, DepositSoftness = 0.9f, DepositOpacity = 0.65f, DepositColor = new Color(116, 101, 78), DepositRoughness = 0.9f,
    AgeTint = new Color(222, 218, 206), AgeRoughness = 0.35f,
    CorruptionFollowsImage = true,
  };

  /// <summary>
  /// Bars of soap, which don't crack: round, shallow hollows washed out by water, with opened bubbles, in a duller tone of their own color; yellowed, a
  /// film of dried suds and dirt. What is beneath is as dark as old soap with that film. Nothing large has it; that is why the images repeat after a
  /// quarter of a meter and have only 512 x 512 pixels.
  /// </summary>
  public static readonly WearSet Soap = new("soap", 0.25f)
  {
    BeneathColor = new Color(153, 142, 117), OwnColor = 0.68f,
    LossDepth = 0.0001f, LossStart = 0.05f, LossShare = 0.42f,
    DepositStart = 0.0f, DepositShare = 0.7f, DepositSoftness = 0.9f, DepositOpacity = 0.45f, DepositColor = new Color(122, 108, 86), DepositRoughness = 0.85f,
    AgeTint = new Color(248, 242, 226), AgeRoughness = 0.35f,
    CorruptionFollowsImage = true,
  };

  /// <summary>Linoleum: cracks that tear open, pieces gone down to the felt, scuffs.</summary>
  public static readonly WearSet Lino = new("lino", 1.5f)
  {
    BeneathColor = new Color(87, 71, 54),
    LossDepth = 0.002f, LossStart = 0.1f, LossShare = 0.35f,
    DepositStart = 0.05f, DepositShare = 0.7f, DepositSoftness = 0.6f, DepositOpacity = 0.6f, DepositColor = new Color(50, 36, 22), DepositRoughness = 0.8f,
    AgeTint = new Color(214, 198, 158), AgeRoughness = 0.25f,
  };

  /// <summary>Cloth and carpet: worn thin down to the threads, stains with dark rims.</summary>
  public static readonly WearSet Cloth = new("cloth", 1.0f)
  {
    BeneathColor = new Color(107, 95, 78),
    LossDepth = 0.0006f, LossStart = 0.15f, LossShare = 0.4f,
    DepositStart = 0.05f, DepositShare = 0.6f, DepositSoftness = 0.5f, DepositOpacity = 0.6f, DepositColor = new Color(84, 52, 16), DepositRoughness = 1.0f,
    AgeTint = new Color(212, 198, 168), AgeRoughness = 0.0f,
    CorruptionFollowsImage = true,
  };

  /// <summary>
  /// Soft paper: soon yellowed, brown rims that damp left, rusty specks, then torn patches that show the next layer. Things of paper are
  /// small; that is why the images repeat after half a meter.
  /// </summary>
  public static readonly WearSet Paper = new("paper", 0.5f)
  {
    BeneathColor = new Color(203, 187, 153),
    LossDepth = 0.0003f, LossStart = 0.3f, LossShare = 0.4f,
    DepositStart = 0.0f, DepositShare = 0.6f, DepositSoftness = 0.25f, DepositOpacity = 0.6f, DepositColor = new Color(142, 88, 22), DepositRoughness = 1.0f,
    AgeTint = new Color(222, 202, 152), AgeRoughness = 0.0f,
    CorruptionFollowsImage = true,
  };

  /// <summary>
  /// Cardboard: dark patches of damp with mould, its smooth top layer peels off in strips down to rough, fuzzy pulp. Its images repeat after
  /// half a meter, like those of paper.
  /// </summary>
  public static readonly WearSet Cardboard = new("cardboard", 0.5f)
  {
    BeneathColor = new Color(144, 118, 84),
    LossDepth = 0.0004f, LossStart = 0.2f, LossShare = 0.3f,
    DepositStart = 0.05f, DepositShare = 0.6f, DepositSoftness = 0.5f, DepositOpacity = 0.65f, DepositColor = new Color(58, 44, 28), DepositRoughness = 1.0f,
    AgeTint = new Color(206, 192, 164), AgeRoughness = 0.0f,
    CorruptionFollowsImage = true,
  };

  /// <summary>Mirrors: black spots where the silver is gone, dust.</summary>
  public static readonly WearSet Mirror = new("mirror", 1.0f)
  {
    BeneathColor = new Color(33, 26, 21),
    LossDepth = 0.0f, LossStart = 0.05f, LossShare = 0.45f,
    DepositStart = 0.05f, DepositShare = 0.8f, DepositSoftness = 0.9f, DepositOpacity = 0.45f, DepositColor = new Color(128, 118, 102), DepositRoughness = 0.9f,
    AgeTint = new Color(214, 206, 186), AgeRoughness = 0.25f,
  };

  /// <summary>Transparent glass: dust, smears, dried drops, streaks, fine scratches.</summary>
  public static readonly WearSet Glass = new("glass", 1.0f)
  {
    BeneathColor = new Color(209, 213, 213),
    LossDepth = 0.0f, LossStart = 0.15f, LossShare = 0.011f,
    DepositStart = 0.0f, DepositShare = 1.0f, DepositSoftness = 1.0f, DepositOpacity = 0.85f, DepositColor = new Color(120, 108, 88), DepositRoughness = 0.9f,
    AgeRoughness = 0.05f,
  };

  /// <summary>Roofs: cushions of moss, dark lichen.</summary>
  public static readonly WearSet Roof = new("roof", 2.0f)
  {
    BeneathColor = new Color(69, 69, 38),
    LossDepth = -0.006f, LossStart = 0.1f, LossShare = 0.45f,
    DepositStart = 0.05f, DepositShare = 0.6f, DepositSoftness = 0.5f, DepositOpacity = 0.55f, DepositColor = new Color(40, 40, 30), DepositRoughness = 0.95f,
    AgeTint = new Color(204, 200, 184), AgeRoughness = 0.05f,
  };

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
  /// It is drawn in the size of that set. Where the picture repeats, its colors jump but its lines go on; that is no seam. In none of the lists.
  /// </summary>
  public static readonly WearSet Debug = new("debug", Veins.SizeMetres)
  {
    BeneathColor = new Color(147, 113, 149), LossShare = 1.0f,
    Picture = "Graphics/Textures/Test/TEX_UV_Grid_Coord",
  };

  /// <summary>Sets for natural wear, which materials can name.</summary>
  public static IReadOnlyList<WearSet> Natural { get; } =
    [WoodPaint, WoodFloor, Plaster, Brick, Concrete, ConcreteFlat, Ceramic, CeramicFlat, MetalPaint, Metal, Chrome, Plastic, PlasticColored, Soap, Lino, Cloth, Paper, Cardboard, Mirror, Glass, Roof];

  /// <summary>Sets for what should not be there, in the order to show them; the first is the default.</summary>
  public static IReadOnlyList<WearSet> Corruptions { get; } = [Meat, Veins];

  /// <summary>All sets of damage.</summary>
  public static IReadOnlyList<WearSet> All { get; } = [.. Natural, .. Corruptions];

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
    if (catalog == null || !catalog.Assets.Materials.TryGetValue(materialKey, out ThmMaterial? material) || !material.Params.TryGetValue(WearParameter, out string? name))
      return (null, null);

    // The catalog may come from a file, and the library doesn't check these texts.
    if (Natural.FirstOrDefault(set => set.Name == name) is not { } known)
      return (null, $"material {materialKey}: unknown wear '{name}', it doesn't wear out (known: {string.Join(", ", Natural.Select(set => set.Name))})");
    if (!material.Params.TryGetValue(CorruptionFollowsImageParameter, out string? follows)) return (known, null);
    return follows switch
    {
      "true" => (known with { CorruptionFollowsImage = true }, null),
      "false" => (known with { CorruptionFollowsImage = false }, null),
      _ => (known, $"material {materialKey}: {CorruptionFollowsImageParameter} is '{follows}' instead of true or false, so it is ignored"),
    };
  }

  /// <summary>
  /// Finds a set for corruption.
  /// </summary>
  /// <param name="name">Name; upper and lower case are the same.</param>
  /// <returns>The set; null when there is none.</returns>
  public static WearSet? FindCorruption(string? name) => Corruptions.FirstOrDefault(set => string.Equals(set.Name, name, StringComparison.OrdinalIgnoreCase));
}
