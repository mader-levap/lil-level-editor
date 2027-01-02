using System.Collections.Generic;
using System.Globalization;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// What the catalog says about a material in numbers and switches, because no image can say it.
/// </summary>
/// <param name="Opacity">How little shows through, 0 to 1; null for an opaque material. The editor reads it too, in <c>MaterialOpacity</c>.</param>
/// <param name="Roughness">Roughness of an even surface that has no image for it, 0 (mirror) to 1; null when it doesn't say.</param>
/// <param name="Frost">How much what is behind it is blurred, 0 to 1; null when it isn't. Only transparent materials have it.</param>
/// <param name="Glow">How strongly it glows in its own color, 0 to 1; null when it doesn't. What is frosted can't have it.</param>
/// <param name="Metal">Metalness of an even surface that has no image for it, 0 to 1; null when it doesn't say.</param>
/// <param name="Repeat">How many meters its images cover along each side, up to 1; null for 1 m. Smaller for fine things: the same pixels show more.</param>
/// <param name="IsPrinted">Whether its color image is a print that lies over its color, which is seen where the image is transparent. Otherwise the color tints the image.</param>
public sealed record MaterialNumbers(float? Opacity, float? Roughness, float? Frost = null, float? Glow = null, float? Metal = null, float? Repeat = null, bool IsPrinted = false)
{
  /// <summary>Parameter of a material with its opacity. A material that has it is transparent.</summary>
  public const string OpacityParameter = "opacity";

  /// <summary>Parameter of a material with its roughness.</summary>
  public const string RoughnessParameter = "roughness";

  /// <summary>Parameter of a transparent material that says how much it blurs what is behind it.</summary>
  public const string FrostParameter = "frost";

  /// <summary>Parameter of a material that says how strongly it glows in its own color. Not together with <see cref="FrostParameter"/>.</summary>
  public const string GlowParameter = "glow";

  /// <summary>Parameter of a material with its metalness.</summary>
  public const string MetalParameter = "metal";

  /// <summary>Parameter of a material that says how many meters its images cover along each side.</summary>
  public const string RepeatParameter = "repeat";

  /// <summary>Parameter of a material that says whether its color image is a print over its color: true or false. Not together with <see cref="OpacityParameter"/> or <see cref="GlowParameter"/>.</summary>
  public const string PrintedParameter = "printed";

  /// <summary>Numbers of an opaque material that says nothing.</summary>
  public static MaterialNumbers None { get; } = new(null, null);

  /// <summary>Whether something shows through.</summary>
  public bool IsTransparent => Opacity != null;

  /// <summary>
  /// Reads the numbers of a material.
  /// </summary>
  /// <param name="material">Material of the catalog.</param>
  /// <returns>Numbers, null where one is missing or wrong; and what is wrong.</returns>
  internal static (MaterialNumbers Numbers, IReadOnlyList<string> Problems) Read(ThmMaterial material)
  {
    var problems = new List<string>();
    var numbers = new MaterialNumbers(Number(OpacityParameter), Number(RoughnessParameter), Number(FrostParameter), Number(GlowParameter), Number(MetalParameter), Number(RepeatParameter), IsTrue(PrintedParameter));
    if (numbers.Frost != null && !material.Params.ContainsKey(OpacityParameter))
      problems.Add($"it has {FrostParameter} but no {OpacityParameter}. Nothing shows through it that could be blurred.");
    if (numbers is { Glow: not null, Frost: not null })
      problems.Add($"it has both {GlowParameter} and {FrostParameter}. A Stride material has only one place for them.");
    if (numbers.IsPrinted && (numbers.Opacity != null || numbers.Glow != null))
      problems.Add($"it is {PrintedParameter} and has {(numbers.Opacity != null ? OpacityParameter : GlowParameter)}. Only the color of something opaque can show through a print, and a print can't glow.");
    if (numbers.Repeat == 0f)
    {
      problems.Add($"the {RepeatParameter} is 0. Its images have to cover something.");
      numbers = numbers with { Repeat = null };
    }
    return (numbers, problems);

    float? Number(string parameter)
    {
      if (!material.Params.TryGetValue(parameter, out string? text)) return null;
      if (float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float number) && number is >= 0f and <= 1f) return number;
      problems.Add($"the {parameter} \"{text}\" is no number from 0 to 1.");
      return null;
    }

    bool IsTrue(string parameter)
    {
      if (!material.Params.TryGetValue(parameter, out string? text)) return false;
      if (text is not ("true" or "false")) problems.Add($"{parameter} is \"{text}\" instead of true or false.");
      return text == "true";
    }
  }
}
