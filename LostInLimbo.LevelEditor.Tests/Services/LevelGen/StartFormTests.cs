using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Tests for <see cref="StartForm"/>.
/// </summary>
public sealed class StartFormTests
{
  /// <summary>Source of the test catalog.</summary>
  private static readonly ThemeCatalogSource Source = new("one", "One", "One", ["room.bathroom", "room.toilet"]);

  /// <summary>
  /// Two themes in unsorted order, and one that is never drawn. The flats of the town allow two of its three zones, its villas all.
  /// </summary>
  private static readonly ThmCatalog Catalog = ThmCatalog.Create(new ThmAssets { Id = "one" }, new ThmDegeneration(),
  [
    new ThmTheme
    {
      Key = "town", Builder = "any",
      Subthemes = new Dictionary<string, ThmSubtheme> { ["villa"] = new(), ["Flats"] = new() { Zones = ["HALL", "bath"] } },
      Zones = new Dictionary<string, ThmZone> { ["hall"] = new(), ["garden"] = new(), ["bath"] = new() },
    },
    new ThmTheme { Key = "caves", Builder = "any", Zones = new Dictionary<string, ThmZone> { ["hall"] = new() } },
    new ThmTheme { Key = "never", Builder = "any", Weight = 0 },
  ]);

  /// <summary>A state whose lists all have a value the catalog offers.</summary>
  private static readonly DatStartFormSettings Full = new()
  {
    Builder = "room.toilet", Size = " 4 x 7 x 3", Theme = "town", Subtheme = "Flats", Zone = "bath", Tags = "m.washing ,m.grand", Graph = EnStartGraph.Yes,
  };

  /// <summary>
  /// Reads a state that must be readable.
  /// </summary>
  /// <param name="state">State of the form.</param>
  /// <returns>What the map starts with.</returns>
  private static CnfMapStart Read(DatStartFormSettings state)
  {
    Assert.True(StartForm.TryRead(state, Source, out CnfMapStart? start, out string? problem), problem);
    Assert.Null(problem);
    return start;
  }

  #region Reading

  /// <summary>
  /// Every value of the form reaches the start.
  /// </summary>
  [Fact]
  public void TryRead_AllGiven_AllRead() =>
    Assert.Equal(new CnfMapStart
    {
      Builder = "room.toilet", Size = new LilPoint(4, 7, 3), Theme = "town", Subtheme = "Flats", Zone = "bath", Tags = ["m.washing", "m.grand"], UseGraph = true,
    }, Read(Full));

  /// <summary>
  /// What is left alone is left to the library, except the builder: that is the first of the catalog.
  /// </summary>
  [Fact]
  public void TryRead_Default_OnlyNamesTheBuilder() => Assert.Equal(new CnfMapStart { Builder = "room.bathroom" }, Read(DatStartFormSettings.Default));

  /// <summary>
  /// A graph that must not decide is something else than one that is left to the library.
  /// </summary>
  [Fact]
  public void TryRead_GraphNo_IsFalse() => Assert.False(Read(new DatStartFormSettings { Graph = EnStartGraph.No }).UseGraph);

  /// <summary>
  /// A size may be written in several ways; a blank one is none.
  /// </summary>
  /// <param name="text">Text.</param>
  /// <param name="isSize">Whether it stands for 4 x 7 x 3.</param>
  [Theory]
  [InlineData("4 x 7 x 3", true)]
  [InlineData("4x7X3", true)]
  [InlineData(" 4, 7,3 ", true)]
  [InlineData("4 7 3", true)]
  [InlineData("4 \u00d7 7 \u00d7 3", true)]
  [InlineData("", false)]
  [InlineData("  ", false)]
  public void TryRead_Size_Read(string text, bool isSize) =>
    Assert.Equal(isSize ? new LilPoint(4, 7, 3) : null, Read(new DatStartFormSettings { Size = text }).Size);

  /// <summary>
  /// Nothing is guessed: a text that is no size, a size the library refuses, and tags that are none give a reason.
  /// </summary>
  /// <param name="size">Size as typed.</param>
  /// <param name="tags">Tags as typed.</param>
  /// <param name="reason">Part of the reason.</param>
  [Theory]
  [InlineData("4 x 7", "", "\"4 x 7\"")]
  [InlineData("4 x 7 x 3 x 1", "", "4 x 7 x 3, or")]
  [InlineData("4.5 x 7 x 3", "", "whole numbers")]
  [InlineData("big", "", "\"big\"")]
  [InlineData("x", "", "\"x\"")]
  [InlineData("4 x 0 x 3", "", "Start size must be from 1")]
  [InlineData("4 x -7 x 3", "", "Start size must be from 1")]
  [InlineData("99999999999 x 7 x 3", "", "whole numbers")]
  [InlineData("", "washing", "'washing'")]
  [InlineData("", "m.grand, m.grand", "listed twice")]
  public void TryRead_Unusable_GivesReason(string size, string tags, string reason)
  {
    // Act
    bool isRead = StartForm.TryRead(new DatStartFormSettings { Size = size, Tags = tags }, Source, out CnfMapStart? start, out string? problem);

    // Assert: One line, without what .NET appends.
    Assert.False(isRead);
    Assert.Null(start);
    Assert.NotNull(problem);
    Assert.Contains(reason, problem);
    Assert.DoesNotContain("Parameter", problem);
    Assert.DoesNotContain('\n', problem);
  }

  #endregion

  #region Lists

  /// <summary>
  /// Without a theme, only builders and themes are offered. A theme that is never drawn is left out.
  /// </summary>
  [Fact]
  public void ChoicesOf_NoTheme_NoSubthemesAndZones()
  {
    // Act
    StartFormChoices choices = StartForm.ChoicesOf(DatStartFormSettings.Default, Source, Catalog);

    // Assert: Builders in their own order, themes sorted.
    Assert.Equal(["room.bathroom", "room.toilet"], choices.Builders);
    Assert.Equal(["caves", "town"], choices.Themes);
    Assert.Empty(choices.Subthemes);
    Assert.Empty(choices.Zones);
  }

  /// <summary>
  /// A theme offers its own subthemes and zones; a subtheme limits the zones to those it allows, unless it allows all.
  /// </summary>
  /// <param name="subtheme">Picked subtheme.</param>
  /// <param name="zones">Zones offered.</param>
  [Theory]
  [InlineData("", "bath", "garden", "hall")]
  [InlineData("villa", "bath", "garden", "hall")]
  [InlineData("Flats", "bath", "hall")]
  public void ChoicesOf_Theme_ItsSubthemesAndAllowedZones(string subtheme, params string[] zones)
  {
    // Act
    StartFormChoices choices = StartForm.ChoicesOf(new DatStartFormSettings { Theme = "town", Subtheme = subtheme }, Source, Catalog);

    // Assert
    Assert.Equal(["Flats", "villa"], choices.Subthemes);
    Assert.Equal(zones, choices.Zones);
  }

  /// <summary>
  /// What the catalog offers stays, written as in the catalog.
  /// </summary>
  [Fact]
  public void Fit_Offered_Stays() =>
    Assert.Equal(Full, StartForm.Fit(Full with { Builder = "ROOM.toilet", Theme = "Town", Subtheme = "flats", Zone = "BATH" }, Source, Catalog));

  /// <summary>
  /// What the catalog lacks goes back to automatic, with what depends on it. Size, tags and graph stay as typed.
  /// </summary>
  [Fact]
  public void Fit_Lacking_BackToAutomatic()
  {
    // Act + Assert: Another builder list and another theme: its hall is not that of the town, but has the same key.
    var other = new ThemeCatalogSource("two", "Two", "Two", ["placeholder"]);
    Assert.Equal(Full with { Builder = "", Theme = "", Subtheme = "", Zone = "" }, StartForm.Fit(Full with { Theme = "sewers" }, other, Catalog));
    Assert.Equal(Full with { Theme = "caves", Subtheme = "", Zone = "hall" }, StartForm.Fit(Full with { Theme = "caves", Zone = "hall" }, Source, Catalog));
    Assert.Equal(Full with { Theme = "caves", Subtheme = "", Zone = "" }, StartForm.Fit(Full with { Theme = "caves" }, Source, Catalog));

    // Act + Assert: The subtheme doesn't allow the zone.
    Assert.Equal(Full with { Zone = "" }, StartForm.Fit(Full with { Zone = "garden" }, Source, Catalog));

    // Act + Assert: Never drawn.
    Assert.Equal("", StartForm.Fit(Full with { Theme = "never" }, Source, Catalog).Theme);
  }

  /// <summary>
  /// While the files of a catalog are wrong nothing can be offered, but the picked values are not lost.
  /// </summary>
  [Fact]
  public void NoCatalog_OffersOnlyBuildersAndKeepsValues()
  {
    // Act + Assert
    Assert.Equal(Full, StartForm.Fit(Full, Source, null));
    StartFormChoices choices = StartForm.ChoicesOf(Full, Source, null);
    Assert.Equal(Source.Builders, choices.Builders);
    Assert.Empty(choices.Themes);
    Assert.Empty(choices.Subthemes);
    Assert.Empty(choices.Zones);
  }

  #endregion

  #region Tools

  /// <summary>
  /// Tells what is wrong with values for the full form.
  /// </summary>
  private static string? ProblemOf(LevelGenStartInputs inputs, DatStartFormSettings? state = null, ThmCatalog? catalog = null) =>
    StartForm.FindProblem(inputs, inputs.ApplyTo(state ?? Full), Source, catalog ?? Catalog);

  /// <summary>
  /// Values the form offers are fine, and so is setting them back. A new theme brings its own zones.
  /// </summary>
  [Fact]
  public void FindProblem_Offered_None()
  {
    // Act + Assert
    Assert.Null(ProblemOf(LevelGenStartInputs.None));
    Assert.Null(ProblemOf(new LevelGenStartInputs("room.bathroom", "1 x 1 x 1", "TOWN", "villa", "garden", "f.bathroom", EnStartGraph.No)));
    Assert.Null(ProblemOf(new LevelGenStartInputs("", "", "", "", "", "")));
    Assert.Null(ProblemOf(new LevelGenStartInputs(Theme: "caves", Zone: "hall")));
  }

  /// <summary>
  /// A value the form doesn't offer is told, with those it does.
  /// </summary>
  [Fact]
  public void FindProblem_NotOffered_Told()
  {
    // Act + Assert: By list.
    Assert.Contains("only room.bathroom, room.toilet", ProblemOf(new LevelGenStartInputs(Builder: "placeholder")));
    Assert.Contains("only caves, town", ProblemOf(new LevelGenStartInputs(Theme: "sewers")));
    Assert.Contains("only Flats, villa", ProblemOf(new LevelGenStartInputs(Subtheme: "cottages")));
    Assert.Contains("\"garden\", only bath, hall", ProblemOf(new LevelGenStartInputs(Zone: "garden")));

    // Act + Assert: Nothing to choose from.
    Assert.Contains("no start theme is picked", ProblemOf(new LevelGenStartInputs(Zone: "hall"), DatStartFormSettings.Default));
    Assert.Contains("none at all", ProblemOf(new LevelGenStartInputs(Theme: "caves", Subtheme: "villa")));

    // Act + Assert: Texts.
    Assert.Contains("can't be read", ProblemOf(new LevelGenStartInputs(Size: "big")));
    Assert.Contains("'washing'", ProblemOf(new LevelGenStartInputs(Tags: "washing")));
  }

  /// <summary>
  /// A wrong text of the user doesn't keep a tool from changing something else.
  /// </summary>
  [Fact]
  public void FindProblem_OtherTextWrong_None() => Assert.Null(ProblemOf(new LevelGenStartInputs(Tags: "m.grand"), Full with { Size = "big" }));

  #endregion

  /// <summary>
  /// The form shows what a map started with, and reads the same from it.
  /// </summary>
  [Fact]
  public void Of_ThenRead_SameStart()
  {
    foreach (bool? useGraph in new bool?[] { null, true, false })
    {
      // Arrange
      CnfMapStart start = Read(Full) with { UseGraph = useGraph };

      // Act
      DatStartFormSettings state = StartForm.Of(start);

      // Assert
      Assert.Equal("4 x 7 x 3", state.Size);
      Assert.Equal(start, Read(state));
    }
  }

  /// <summary>
  /// A map that names no builder was made with the library's default one.
  /// </summary>
  [Fact]
  public void Of_NoBuilder_IsTheLibrarysDefault() =>
    Assert.Equal(new DatStartFormSettings { Builder = StartForm.LibraryBuilder }, StartForm.Of(CnfMapStart.Default));
}
