using System.Collections.Generic;
using System.Globalization;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// What the catalog says about the light of a lamp that shines onto a material from inside the lamp.
/// </summary>
/// <param name="Through">Share of the light that gets through, 0 to 1; null when the catalog doesn't say it, so that none does.</param>
/// <param name="Blur">How soft its picture in the light is: angle, in degrees, by which each point of it is spread.</param>
/// <param name="CastsShadow">Whether the editor lets it cast a real shadow. The picture must not have it a second time.</param>
public sealed record MaterialLight(float? Through, float Blur, bool CastsShadow)
{
  /// <summary>Parameter of a material with the share of light that gets through. 1 is for the glass of the bulb itself.</summary>
  public const string ThroughParameter = "lightThrough";

  /// <summary>Parameter of a material that says how soft it is in the picture of the light, in degrees.</summary>
  public const string BlurParameter = "lightBlur";

  /// <summary>Parameter of a material that says whether it casts shadows. The editor reads it, in <c>MaterialShadow</c>.</summary>
  public const string CastsShadowParameter = "castsShadow";

  /// <summary>Blur when the catalog doesn't say it, degrees: something small and opaque becomes a soft, dark spot.</summary>
  public const float DefaultBlur = 4f;

  /// <summary>Largest blur, degrees. Nothing of a picture is left then.</summary>
  private const float MaxBlur = 45f;

  /// <summary>What holds for a material that says nothing: it is opaque.</summary>
  public static MaterialLight None { get; } = new(null, DefaultBlur, false);

  /// <summary>Whether it changes the light in a way that is worth a picture: some light gets through, but not all.</summary>
  public bool IsShade => Through is > 0f and < 1f;

  /// <summary>
  /// Reads what a material says.
  /// </summary>
  /// <param name="material">Material of the catalog.</param>
  /// <returns>What holds for it, with the usual value where one is missing or wrong; and what is wrong.</returns>
  internal static (MaterialLight Light, IReadOnlyList<string> Problems) Read(ThmMaterial material)
  {
    var problems = new List<string>();
    float? through = Number(ThroughParameter, 1f), blur = Number(BlurParameter, MaxBlur);
    return (new MaterialLight(through, blur ?? DefaultBlur, material.Params.GetValueOrDefault(CastsShadowParameter) == "true"), problems);

    float? Number(string parameter, float max)
    {
      if (!material.Params.TryGetValue(parameter, out string? text)) return null;
      if (float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float number) && number >= 0f && number <= max) return number;
      problems.Add(string.Create(CultureInfo.InvariantCulture, $"the {parameter} \"{text}\" is no number from 0 to {max}."));
      return null;
    }
  }
}
