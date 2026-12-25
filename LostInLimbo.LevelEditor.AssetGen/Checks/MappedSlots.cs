using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Slots of a model whose material has images, so that their surfaces have to be laid out on them.
/// </summary>
/// <param name="Textured">Slots with any image.</param>
/// <param name="NormalMapped">Slots with a normal map.</param>
public sealed record MappedSlots(IReadOnlySet<string> Textured, IReadOnlySet<string> NormalMapped);
