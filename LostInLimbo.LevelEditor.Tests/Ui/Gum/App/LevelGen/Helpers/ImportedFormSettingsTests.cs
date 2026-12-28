using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.LevelGen.Helpers;

/// <summary>
/// Tests for <see cref="ImportedFormSettings"/>.
/// </summary>
public sealed class ImportedFormSettingsTests
{
  /// <summary>Catalog of new runs, and of the maps unless a test says otherwise.</summary>
  private static readonly ThmCatalog Catalog = TestCatalogs.Placeholder();

  /// <summary>Where it comes from.</summary>
  private static readonly ThemeCatalogSource Source = ThemeCatalogs.Find(ThemeCatalogs.PlaceholderId)!;

  /// <summary>
  /// Inputs of a run started from the forms.
  /// </summary>
  /// <param name="props">Properties.</param>
  /// <param name="forced">Forced graph builder; null for none.</param>
  /// <returns>Run inputs.</returns>
  private static LevelGenRunInputs Inputs(PropMain props, EnGraphBuilder? forced = null) =>
    new(props, new LevelGenConfigOverrides(forced).Apply(LevelGenConfig.Execute(props, Catalog)));

  /// <summary>
  /// Form state for run inputs that have one.
  /// </summary>
  /// <param name="inputs">Run inputs.</param>
  /// <returns>Form state.</returns>
  private static ImportedFormSettings For(LevelGenRunInputs inputs)
  {
    ImportedFormSettings? form = ImportedFormSettings.For(inputs, Catalog, Source, Catalog);
    Assert.NotNull(form);
    return form;
  }

  /// <summary>
  /// Whatever was started from the forms (any preset, seed and builder) is described by the found form state: a run
  /// from it uses exactly the map's configuration. The override is on only when the builder was really forced.
  /// </summary>
  [Fact]
  public void For_RunFromForms_ReproducesConfig()
  {
    EnGraphBuilder?[] builders = [null, .. Enum.GetValues<EnGraphBuilder>().Select(builder => (EnGraphBuilder?)builder)];
    foreach (DifficultyPreset preset in DifficultyPresets.All)
    {
      foreach (string seed in new[] { "mordor", "1", " x " })
      {
        foreach (EnGraphBuilder? forced in builders)
        {
          // Arrange
          PropMain props = PropMain.Default with { TextSeed = seed, Difficulty = preset.Value, ManyThemes = preset.Value % 2 == 0 };
          EnGraphBuilder generated = LevelGenConfig.Execute(props, Catalog).Graph.GraphBuilder.Builder;
          LevelGenRunInputs inputs = Inputs(props, forced);

          // Act
          ImportedFormSettings form = For(inputs);

          // Assert: Same properties; the override only when needed; a run from the forms has the same inputs.
          string name = $"{preset.Name}, seed '{seed}', forced {forced}";
          Assert.True(form.Settings.Properties == props, $"{name}: {form.Settings.Properties}");
          Assert.True(form.Settings.Configuration.Active == (forced != null && forced != generated), $"{name}: {form.Settings.Configuration}");
          Assert.True(form.Settings.Configuration.GraphBuilder == (forced == generated ? null : forced), $"{name}: {form.Settings.Configuration}");
          Assert.False(form.GivesOtherMap, name);
          Assert.Equal(inputs, Inputs(form.Settings.Properties, form.Settings.Configuration.ToOverrides().GraphBuilder));
        }
      }
    }
  }

  /// <summary>
  /// A time-based seed can't be repeated: the seed stays empty and the override off, also when the builder was forced, and nothing is
  /// reported. Only a map that uses the graph shows its builder, since a single room can't be made again without it.
  /// </summary>
  /// <param name="seed">Blank seed.</param>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("  ")]
  public void For_BlankSeed_BuilderOnlyWhenTheMapNeedsIt(string? seed)
  {
    foreach (EnGraphBuilder forced in Enum.GetValues<EnGraphBuilder>())
    {
      // Act
      ImportedFormSettings form = For(Inputs(PropMain.Default with { TextSeed = seed }, forced));

      ImportedFormSettings withGraph = For(WithStart(Inputs(PropMain.Default with { TextSeed = seed }, forced), new CnfMapStart { UseGraph = true }));

      // Assert: Seed as in the map, nothing reported.
      Assert.Equal(seed, form.Settings.Properties.TextSeed);
      Assert.Equal(DatConfigFormSettings.Default, form.Settings.Configuration);
      Assert.Equal(new DatConfigFormSettings { Active = true, GraphBuilder = forced }, withGraph.Settings.Configuration);
      Assert.False(form.GivesOtherMap || withGraph.GivesOtherMap);
    }
  }

  /// <summary>
  /// A difficulty without a preset shows the first preset, as the form does, and is reported.
  /// </summary>
  [Fact]
  public void For_DifficultyWithoutPreset_FirstPresetAndReported()
  {
    // Act
    ImportedFormSettings form = For(Inputs(PropMain.Default with { TextSeed = "mordor", Difficulty = 7 }));

    // Assert: The first preset, and another map reported.
    Assert.Equal(PropMain.Default with { TextSeed = "mordor", Difficulty = DifficultyPresets.All[0].Value }, form.Settings.Properties);
    Assert.False(form.Settings.Configuration.Active);
    Assert.True(form.GivesOtherMap);
  }

  /// <summary>
  /// A configuration the properties don't produce (another library version, or a tool that changed it) is reported.
  /// </summary>
  [Fact]
  public void For_ConfigNotFromProps_Reported()
  {
    // Arrange
    LevelGenRunInputs inputs = Inputs(PropMain.Default with { TextSeed = "mordor" });
    CnfLevelGeneration config = inputs.Config with { Graph = inputs.Config.Graph with { Size = inputs.Config.Graph.Size + 1 } };

    // Act
    ImportedFormSettings form = For(inputs with { Config = config });

    // Assert: Properties as in the map, and another map reported.
    Assert.Equal(inputs.Props, form.Settings.Properties);
    Assert.False(form.Settings.Configuration.Active);
    Assert.True(form.GivesOtherMap);
  }

  /// <summary>
  /// A new run uses the editor's catalog, so a map with another one or none is reported; the forms are filled as usual.
  /// Whether the map's catalog is the same object doesn't matter: one read from a file never is.
  /// </summary>
  [Fact]
  public void For_MapCatalogDiffers_Reported()
  {
    // Arrange
    LevelGenRunInputs inputs = Inputs(PropMain.Default with { TextSeed = "mordor" });
    (string Name, ThmCatalog? MapCatalog, bool GivesOtherMap)[] cases =
      [("equal", TestCatalogs.Placeholder(), false), ("other", TestCatalogs.WithExtraMaterial(), true), ("none", null, true)];

    foreach ((string name, ThmCatalog? mapCatalog, bool givesOtherMap) in cases)
    {
      // Act
      ImportedFormSettings? form = ImportedFormSettings.For(inputs, mapCatalog, Source, Catalog);

      // Assert
      Assert.NotNull(form);
      Assert.Equal(inputs.Props, form.Settings.Properties);
      Assert.True(form.GivesOtherMap == givesOtherMap, name);
    }
  }

  /// <summary>
  /// Without a catalog for new runs the forms still show the map's properties, and nothing is compared.
  /// </summary>
  [Fact]
  public void For_NoCatalogForNewRuns_ShowsProperties()
  {
    // Arrange: No preset has difficulty 7, which would be reported otherwise.
    LevelGenRunInputs inputs = Inputs(PropMain.Default with { TextSeed = "mordor", Difficulty = 7 });

    // Act
    ImportedFormSettings? form = ImportedFormSettings.For(inputs, Catalog, Source, null);

    // Assert
    Assert.NotNull(form);
    Assert.Equal("mordor", form.Settings.Properties.TextSeed);
    Assert.False(form.Settings.Configuration.Active);
    Assert.Null(form.Settings.Configuration.GraphBuilder);
    Assert.False(form.GivesOtherMap);
  }

  /// <summary>
  /// The map's start is in the form, and a run from it starts the same way, also when the map leaves the builder to the library.
  /// The override is on only for a start that differs from the usual one. Nothing is reported.
  /// </summary>
  /// <param name="seed">Seed; blank for a time-based one.</param>
  [Theory]
  [InlineData("mordor")]
  [InlineData("")]
  public void For_Start_GivesTheSameStartBack(string seed)
  {
    // Arrange
    string theme = Catalog.Themes.Keys.Single();
    CnfMapStart[] starts =
    [
      CnfMapStart.Default,
      new() { Builder = StartForm.LibraryBuilder },
      new() { Size = new LilPoint(4, 7, 3), Tags = ["m.washing", "m.grand"] },
      new() { Builder = StartForm.LibraryBuilder, Theme = theme, Zone = Catalog.Themes[theme].Zones.Keys.First(), UseGraph = false },
    ];

    foreach (CnfMapStart start in starts)
    {
      // Act
      ImportedFormSettings form = For(WithStart(Inputs(PropMain.Default with { TextSeed = seed }), start));

      // Assert
      bool usual = start with { Builder = null } == CnfMapStart.Default;
      Assert.True(form.Settings.Configuration == new DatConfigFormSettings { Active = !usual }, $"{start}: {form.Settings.Configuration}");
      Assert.True(StartForm.TryRead(form.Settings.EffectiveStart, Source, out CnfMapStart? read, out string? problem), problem);
      Assert.Equal(start with { Builder = StartForm.LibraryBuilder }, read);
      Assert.False(form.GivesOtherMap, $"{start}");
    }
  }

  /// <summary>
  /// A start the picked catalog lacks can't be shown, so a new run gives another map, which is reported.
  /// </summary>
  [Fact]
  public void For_StartNotOffered_Reported()
  {
    // Arrange
    LevelGenRunInputs inputs = Inputs(PropMain.Default with { TextSeed = "mordor" });

    foreach (CnfMapStart start in new CnfMapStart[] { new() { Builder = "room.toilet" }, new() { Theme = "sewers", Zone = "pipe" } })
    {
      // Act
      ImportedFormSettings form = For(WithStart(inputs, start));

      // Assert: Back to automatic.
      Assert.Equal((string.Empty, string.Empty), (form.Settings.Start.Theme, form.Settings.Start.Zone));
      Assert.True(form.GivesOtherMap, $"{start}");
    }
  }

  /// <summary>
  /// Run inputs with another start.
  /// </summary>
  /// <param name="inputs">Run inputs.</param>
  /// <param name="start">What the map starts with.</param>
  /// <returns>New run inputs.</returns>
  private static LevelGenRunInputs WithStart(LevelGenRunInputs inputs, CnfMapStart start) =>
    inputs with { Config = inputs.Config with { Map = inputs.Config.Map with { Start = start } } };

  /// <summary>
  /// Without properties there is nothing to show.
  /// </summary>
  [Fact]
  public void For_NoProps_Null()
  {
    // Act + Assert: Null for no inputs and for inputs without properties.
    Assert.Null(ImportedFormSettings.For(null, Catalog, Source, Catalog));
    Assert.Null(ImportedFormSettings.For(new LevelGenRunInputs(null, CnfLevelGeneration.Default), Catalog, Source, Catalog));
  }
}
