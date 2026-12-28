using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Slots of a model whose material has images, so that their surfaces have to be laid out on them.
/// </summary>
/// <param name="Textured">Slots with any image.</param>
/// <param name="NormalMapped">Slots with a normal map.</param>
public sealed record MappedSlots(IReadOnlySet<string> Textured, IReadOnlySet<string> NormalMapped)
{
  /// <summary>Color images by slot, without those that can't be read. A slot has several when looks or assets give it other shared materials.</summary>
  public IReadOnlyDictionary<string, IReadOnlyList<ColorImage>> ColorImages { get; init; } = new Dictionary<string, IReadOnlyList<ColorImage>>();
}
