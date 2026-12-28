using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;

/// <summary>
/// State of the level generation forms that describes an imported map.
/// </summary>
/// <param name="Settings">State of all forms.</param>
/// <param name="GivesOtherMap">
/// Whether a new run from these forms uses another configuration or theme catalog than the map, although its seed is known:
/// the forms lack the map's difficulty or what it starts with, or the map was not made by this version of the editor and library. False for a
/// map with a time-based seed; the empty seed box already says that every run differs. False as well when no new run is possible.
/// </param>
public sealed record ImportedFormSettings(DatLevelGenSettings Settings, bool GivesOtherMap)
{
  /// <summary>
  /// Finds the form state for the run inputs of a map.
  /// </summary>
  /// <param name="inputs">Run inputs of the imported map; null when it has none.</param>
  /// <param name="mapCatalog">Theme catalog of the imported map; null when it has none.</param>
  /// <param name="source">The theme catalog picked for new runs.</param>
  /// <param name="catalog">
  /// Its content, which a new run uses (<see cref="ILevelGenService.Catalog"/>); null when it could not be loaded.
  /// </param>
  /// <returns>Form state, or null when the map has no properties to show.</returns>
  public static ImportedFormSettings? For(LevelGenRunInputs? inputs, ThmCatalog? mapCatalog, ThemeCatalogSource source, ThmCatalog? catalog)
  {
    if (inputs?.Props is not { } props) return null;

    // What the forms make of the properties: a difficulty without a preset becomes the first one.
    int difficulty = DifficultyPresets.All[DifficultyPresets.FindIndex(props.Difficulty)].Value;
    PropMain shown = LevelGenPropsBuilder.Build(props.TextSeed, difficulty, props.ManyThemes);
    EnGraphBuilder builder = inputs.Config.Graph.GraphBuilder.Builder;
    CnfMapStart mapStart = inputs.Config.Map.Start;
    DatStartFormSettings start = StartForm.Fit(StartForm.Of(mapStart), source, catalog);

    // The library seeds from the clock then, so generating the configuration again would say nothing.
    if (string.IsNullOrWhiteSpace(props.TextSeed)) return new(Settings(UnknownBuilder()), GivesOtherMap: false);

    // No new run is possible, so there is nothing to compare the map with.
    if (catalog == null) return new(Settings(UnknownBuilder()), GivesOtherMap: false);

    // The file does not say whether the builder was forced: it was if the properties alone lead to another one.
    DatLevelGenSettings settings = Settings(LevelGenConfig.Execute(props, catalog).Graph.GraphBuilder.Builder != builder ? builder : null);
    bool canStart = StartForm.TryRead(settings.EffectiveStart, source, out CnfMapStart? newStart, out _);
    CnfLevelGeneration reproduced = (settings.Configuration.ToOverrides() with { Start = newStart }).Apply(LevelGenConfig.Execute(shown, catalog));
    // The form always names the builder; the map may leave it to the library.
    CnfLevelGeneration original = inputs.Config with
    {
      Map = inputs.Config.Map with { Start = mapStart with { Builder = mapStart.Builder ?? StartForm.LibraryBuilder } },
    };
    return new(settings, GivesOtherMap: !canStart || reproduced != original || !CatalogContent.AreEqual(mapCatalog, catalog));

    // Without the map's builder, a single room that uses the graph could not be made again.
    EnGraphBuilder? UnknownBuilder() => mapStart.UseGraph == true ? builder : null;

    // The override is on only when it is needed: a builder was forced, or the map starts with something else than usual.
    DatLevelGenSettings Settings(EnGraphBuilder? forced) => new()
    {
      Properties = shown,
      Configuration = new DatConfigFormSettings { Active = forced != null || !StartsAsUsual(), GraphBuilder = forced },
      Start = start,
    };

    bool StartsAsUsual() =>
      StartForm.TryRead(start, source, out CnfMapStart? own, out _)
      && StartForm.TryRead(DatStartFormSettings.Default, source, out CnfMapStart? usual, out _) && own == usual;
  }
}
