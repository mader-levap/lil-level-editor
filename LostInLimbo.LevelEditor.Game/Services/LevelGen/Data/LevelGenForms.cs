using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.Settings.Data;

namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// The forms of the level generation panel.
/// </summary>
/// <param name="Values">Values in the forms.</param>
/// <param name="CanChange">
/// Whether the panel shows the forms, so that they can be changed. During a run, also a paused one, it shows the progress instead.
/// </param>
/// <param name="Catalogs">Theme catalogs to choose from.</param>
/// <param name="StartChoices">What the lists of the "Map" part of the Configuration form offer for the picked catalog, theme and subtheme.</param>
public sealed record LevelGenForms(
  DatLevelGenSettings Values, bool CanChange, IReadOnlyList<ThemeCatalogSource> Catalogs, StartFormChoices StartChoices);
