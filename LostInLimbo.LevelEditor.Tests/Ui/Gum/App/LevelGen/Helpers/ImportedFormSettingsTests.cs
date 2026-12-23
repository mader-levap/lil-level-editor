using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.LevelGen.Helpers;

/// <summary>
/// Tests for <see cref="ImportedFormSettings"/>.
/// </summary>
public sealed class ImportedFormSettingsTests
{
  /// <summary>
  /// Inputs of a run started from the forms.
  /// </summary>
  /// <param name="props">Properties.</param>
  /// <param name="forced">Forced graph builder; null for none.</param>
  /// <returns>Run inputs.</returns>
  private static LevelGenRunInputs Inputs(PropMain props, EnGraphBuilder? forced = null) =>
    new(props, new LevelGenConfigOverrides(forced).Apply(LevelGenConfig.Execute(props)));

  /// <summary>
  /// Form state for run inputs that have one.
  /// </summary>
  /// <param name="inputs">Run inputs.</param>
  /// <returns>Form state.</returns>
  private static ImportedFormSettings For(LevelGenRunInputs inputs)
  {
    ImportedFormSettings? form = ImportedFormSettings.For(inputs);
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
          EnGraphBuilder generated = LevelGenConfig.Execute(props).Graph.GraphBuilder.Builder;
          LevelGenRunInputs inputs = Inputs(props, forced);

          // Act
          ImportedFormSettings form = For(inputs);

          // Assert: Same properties; the override only when needed; a run from the forms has the same inputs.
          string name = $"{preset.Name}, seed '{seed}', forced {forced}";
          Assert.True(form.Settings.Properties == props, $"{name}: {form.Settings.Properties}");
          Assert.True(form.Settings.Configuration.Active == (forced != null && forced != generated), $"{name}: {form.Settings.Configuration}");
          Assert.True(form.Settings.Configuration.GraphBuilder == (forced ?? generated), $"{name}: {form.Settings.Configuration}");
          Assert.False(form.GivesOtherMap, name);
          Assert.Equal(inputs, Inputs(form.Settings.Properties, form.Settings.Configuration.ToOverrides().GraphBuilder));
        }
      }
    }
  }

  /// <summary>
  /// A time-based seed can't be repeated: the seed stays empty and the override off, also when the builder was forced,
  /// and nothing is reported.
  /// </summary>
  /// <param name="seed">Blank seed.</param>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("  ")]
  public void For_BlankSeed_OverrideOffWithMapBuilder(string? seed)
  {
    foreach (EnGraphBuilder forced in Enum.GetValues<EnGraphBuilder>())
    {
      // Act
      ImportedFormSettings form = For(Inputs(PropMain.Default with { TextSeed = seed }, forced));

      // Assert: Seed as in the map, the map's builder without the override, nothing reported.
      Assert.Equal(seed, form.Settings.Properties.TextSeed);
      Assert.Equal(new DatConfigFormSettings { Active = false, GraphBuilder = forced }, form.Settings.Configuration);
      Assert.False(form.GivesOtherMap);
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
  /// Without properties there is nothing to show.
  /// </summary>
  [Fact]
  public void For_NoProps_Null()
  {
    // Act + Assert: Null for no inputs and for inputs without properties.
    Assert.Null(ImportedFormSettings.For(null));
    Assert.Null(ImportedFormSettings.For(new LevelGenRunInputs(null, CnfLevelGeneration.Default)));
  }
}
