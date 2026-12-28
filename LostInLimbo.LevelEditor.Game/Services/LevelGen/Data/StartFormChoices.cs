using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// What the lists of the "Map" part of the Configuration form offer, without the entry that leaves the choice to the library.
/// </summary>
/// <param name="Builders">Names of the map builders; the first is the default.</param>
/// <param name="Themes">Keys of the themes.</param>
/// <param name="Subthemes">Keys of the subthemes of the picked theme; empty without a theme.</param>
/// <param name="Zones">Keys of the zones that the picked theme and subtheme allow; empty without a theme.</param>
public sealed record StartFormChoices(
  IReadOnlyList<string> Builders, IReadOnlyList<string> Themes, IReadOnlyList<string> Subthemes, IReadOnlyList<string> Zones);
