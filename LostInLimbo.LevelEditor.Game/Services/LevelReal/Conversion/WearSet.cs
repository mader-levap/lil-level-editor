using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// A way in which surfaces are damaged: three seamless images (see <see cref="Shell.WearTextures"/>) and the numbers that go with them.
/// How strong the damage is comes from <see cref="LevelWear"/>. "Share" is how much of the surface is affected at full strength.
/// </summary>
/// <param name="Name">Name, also of the folder with its images.</param>
/// <param name="SizeMetres">Edge length of one repeat of the images, meters.</param>
public sealed record WearSet(string Name, float SizeMetres)
{
  /// <summary>How deep the surface is lost, meters; below 0 it stands out instead.</summary>
  public float LossDepth { get; init; }

  /// <summary>Strength from which on something is lost, 0 to 1.</summary>
  public float LossStart { get; init; }

  /// <summary>Share that is lost at full strength, 0 to 1.</summary>
  public float LossShare { get; init; }

  /// <summary>
  /// Average color (sRGB) of what is beneath. It is drawn with an image; this is for calculating with it (<see cref="ShadeLight"/>). A test
  /// compares both.
  /// </summary>
  public required Color BeneathColor { get; init; }

  /// <summary>
  /// How much of what is beneath has the color of the surface itself, 0 to 1: for what is colored all the way through, where a scratch is only paler. At 0
  /// it has only the color of the image. Transparent materials don't know it (<c>GlassWearFeature</c>).
  /// </summary>
  public float OwnColor { get; init; }

  /// <summary>Strength from which on something settles on the surface, 0 to 1.</summary>
  public float DepositStart { get; init; }

  /// <summary>Share that is covered at full strength, 0 to 1.</summary>
  public float DepositShare { get; init; }

  /// <summary>How soft the edges of what settles are, above 0: 0.01 for sharp ones, 1 for a mere tinge.</summary>
  public float DepositSoftness { get; init; } = 0.3f;

  /// <summary>How much what settles hides the surface, 0 to 1.</summary>
  public float DepositOpacity { get; init; }

  /// <summary>Color (sRGB) of what settles.</summary>
  public Color DepositColor { get; init; } = Color.Black;

  /// <summary>Roughness of what settles, 0 to 1.</summary>
  public float DepositRoughness { get; init; } = 1.0f;

  /// <summary>Color (sRGB) that the surface itself is multiplied by at full strength.</summary>
  public Color AgeTint { get; init; } = Color.White;

  /// <summary>How much rougher the surface itself gets at full strength.</summary>
  public float AgeRoughness { get; init; }

  /// <summary>
  /// Whether corruption follows the texture coordinates of models that wear out in this way, as the wear itself does. For what is cast,
  /// turned, bent or sewn, and so often round. Otherwise it is laid on from six sides, which shows as breaks on round things, but runs on over parts
  /// whose texture coordinates have different directions, like boards. Walls and floors don't use it. A material can have it otherwise
  /// (<see cref="WearSets.CorruptionFollowsImageParameter"/>).
  /// </summary>
  public bool CorruptionFollowsImage { get; init; }

  /// <summary>
  /// URL of the texture asset of a picture that this set shows instead of damage: opaque, flat and everywhere (<see cref="LevelWear.DebugUv"/>). Such
  /// a set has no images of its own. Null for all others.
  /// </summary>
  public string? Picture { get; init; }
}
