using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Headless tests for the routes about the theme catalog (<see cref="CatalogInspector"/>), asked through
/// <see cref="WorldInspector"/>, with a catalog other than the debug one.
/// </summary>
public sealed class CatalogInspectorTests
{
  #region Fixtures

  /// <summary>Path of the theme with entries of every sort.</summary>
  private const string Theme = TestCatalogs.ThemeKey;

  /// <summary>
  /// Answers a request about a world that has nothing but a catalog.
  /// </summary>
  /// <param name="catalog">Catalog; null for none.</param>
  /// <param name="route">Route.</param>
  /// <param name="query">Query parameters as name, value pairs.</param>
  /// <returns>Answer.</returns>
  private static InspectResponse Ask(ThmCatalog? catalog, string route, params (string Name, string Value)[] query) =>
    new WorldInspector().Handle(
      InspectRequest.Create(route, query.Select(pair => new KeyValuePair<string, string>(pair.Name, pair.Value))),
      new InspectSnapshot(GenerationStatus.Default, new LilWorld { Meta = { Catalog = catalog } }, null, 0));

  /// <summary>
  /// Parses a successful answer.
  /// </summary>
  /// <param name="response">Answer.</param>
  /// <returns>Root element.</returns>
  private static JsonElement Ok(InspectResponse response)
  {
    Assert.True(response.StatusCode == InspectResponse.Ok, response.Json);
    return JsonDocument.Parse(response.Json).RootElement;
  }

  /// <summary>
  /// Checks that a request failed with a status code.
  /// </summary>
  /// <param name="response">Answer.</param>
  /// <param name="statusCode">Expected status code.</param>
  /// <returns>Error message.</returns>
  private static string Fails(InspectResponse response, int statusCode)
  {
    Assert.True(response.StatusCode == statusCode, $"{response.StatusCode}: {response.Json}");
    return JsonDocument.Parse(response.Json).RootElement.GetProperty("error").GetString() ?? "";
  }

  /// <summary>
  /// Looks up an entry of the test catalog.
  /// </summary>
  /// <param name="key">Path.</param>
  /// <returns>Entry.</returns>
  private static JsonElement Entry(string key)
  {
    JsonElement answer = Ok(Ask(TestCatalogs.Themed(), "catalog/entry", ("key", key)));
    Assert.Equal(key, answer.GetProperty("key").GetString());
    return answer.GetProperty("entry");
  }

  #endregion

  #region List

  /// <summary>
  /// Every kind lists all its entries in key order, by the paths that lead to them.
  /// </summary>
  [Theory]
  [InlineData("assets")]
  [InlineData("materials")]
  [InlineData("boundaryTypes")]
  [InlineData("colorSets")]
  [InlineData("textureSets")]
  [InlineData("wearSets")]
  [InlineData("themes")]
  public void Entries_ListAllInOrderWithWorkingPaths(string kind)
  {
    // Arrange: What the catalog holds of the kind.
    ThmCatalog catalog = TestCatalogs.Themed();
    string[] expected = (kind switch
    {
      "assets" => catalog.Assets.Assets.Keys.Select(key => $"assets/{key}"),
      "materials" => catalog.Assets.Materials.Keys.Select(key => $"materials/{key}"),
      "boundaryTypes" => catalog.Assets.BoundaryTypes.Keys.Select(key => $"boundaryTypes/{key}"),
      "colorSets" => catalog.Assets.ColorSets.Keys.Select(key => $"colorSets/{key}"),
      "textureSets" => catalog.Assets.TextureSets.Keys.Select(key => $"textureSets/{key}"),
      "wearSets" => catalog.Assets.WearSets.Keys.Select(key => $"wearSets/{key}"),
      _ => catalog.Themes.Keys,
    }).Order(StringComparer.Ordinal).ToArray();

    // Act
    JsonElement page = Ok(Ask(catalog, "catalog/entries", ("kind", kind)));

    // Assert: The same paths, and each leads to an entry.
    string[] keys = page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("key").GetString()!).ToArray();
    Assert.Equal(expected.Length, page.GetProperty("total").GetInt32());
    Assert.Equal(expected, keys);
    Assert.All(keys, key => Entry(key));
  }

  /// <summary>
  /// The short form tells the kind of an asset or boundary type, tags and the name of a theme, and leaves out the rest.
  /// </summary>
  [Fact]
  public void Entries_ShortForm()
  {
    // Act + Assert: One entry of each kind, in full.
    Assert.Equal($$"""{"key":"assets/{{TestCatalogs.ChairKey}}","kind":"Entity","tags":["{{TestCatalogs.EveryTag}}"]}""", Item("assets", $"assets/{TestCatalogs.ChairKey}"));
    Assert.Equal($$"""{"key":"assets/{{TestCatalogs.LampKey}}","kind":"Entity"}""", Item("assets", $"assets/{TestCatalogs.LampKey}"));
    Assert.Equal($$"""{"key":"materials/{{TestCatalogs.Wood}}","tags":["{{TestCatalogs.EveryTag}}"]}""", Item("materials", $"materials/{TestCatalogs.Wood}"));
    Assert.Equal($$"""{"key":"boundaryTypes/{{TestCatalogs.WallKey}}","kind":"Wall"}""", Item("boundaryTypes", $"boundaryTypes/{TestCatalogs.WallKey}"));
    Assert.Equal($$"""{"key":"{{Theme}}","name":"Cottage"}""", Item("themes", Theme));

    static string Item(string kind, string key) => Ok(Ask(TestCatalogs.Themed(), "catalog/entries", ("kind", kind))).GetProperty("items")
      .EnumerateArray().Single(item => item.GetProperty("key").GetString() == key).GetRawText();
  }

  /// <summary>
  /// Lists are paged as those of map objects, and kinds may be spelled as there.
  /// </summary>
  [Fact]
  public void Entries_PagedAndAnySpelling()
  {
    // Act: The second theme, and the boundary types with a hyphen.
    JsonElement second = Ok(Ask(TestCatalogs.Themed(), "catalog/entries", ("kind", "themes"), ("offset", "1"), ("limit", "1")));
    JsonElement types = Ok(Ask(TestCatalogs.Themed(), "catalog/entries", ("kind", "Boundary-Types")));

    // Assert: One item of two; the boundary type is found.
    Assert.Equal(2, second.GetProperty("total").GetInt32());
    Assert.Equal(1, second.GetProperty("count").GetInt32());
    Assert.Equal(Theme, second.GetProperty("items")[0].GetProperty("key").GetString());
    Assert.Equal(1, types.GetProperty("total").GetInt32());
    Assert.Contains("limit", Fails(Ask(TestCatalogs.Themed(), "catalog/entries", ("kind", "themes"), ("limit", "1001")), InspectResponse.BadRequest));
  }

  /// <summary>
  /// A missing or unknown kind is refused, and the answer names the possible ones.
  /// </summary>
  [Fact]
  public void Entries_MissingOrUnknownKind_Refused()
  {
    // Act + Assert
    Assert.Contains("boundaryTypes", Fails(Ask(TestCatalogs.Themed(), "catalog/entries"), InspectResponse.BadRequest));
    Assert.Contains("boundaryTypes", Fails(Ask(TestCatalogs.Themed(), "catalog/entries", ("kind", "zones")), InspectResponse.BadRequest));
  }

  #endregion

  #region Entry

  /// <summary>
  /// An entry comes in the library's format: keys as spelled in the catalog, vectors as lists, unset fields left out.
  /// </summary>
  [Fact]
  public void Entry_Asset_InCatalogFormat()
  {
    // Act
    JsonElement door = Entry($"assets/{TestCatalogs.DoorKey}");
    JsonElement lamp = Entry($"assets/{TestCatalogs.LampKey}");
    JsonElement theme = Entry(Theme);

    // Assert: Enums by name, a two-dimensional anchor, no light on a door; keys with underscores and capitals unchanged.
    Assert.Equal("Opening", door.GetProperty("kind").GetString());
    Assert.Equal("[1,0]", door.GetProperty("components")[3].GetProperty("anchor").GetRawText());
    Assert.False(door.TryGetProperty("light", out _), $"Door: {door.GetRawText()}");
    Assert.Equal("[0.1,0.2,1]", lamp.GetProperty("light").GetProperty("offset").GetRawText());
    Assert.True(theme.GetProperty("zones").TryGetProperty("bath_room", out _), $"Theme: {theme.GetRawText()}");
    Assert.Equal(TestCatalogs.Concrete, theme.GetProperty("defaults").GetProperty("finishes").GetProperty("Floor").GetString());
  }

  /// <summary>
  /// Paths lead to every sort of entry, and into entries.
  /// </summary>
  [Theory]
  [InlineData("materials/test.mat.floor.wood", "params/color", "\"#46505A\"")]
  [InlineData("boundaryTypes/test.wall", "kind", "\"Wall\"")]
  [InlineData("colorSets/test.set", "1/weight", "3")]
  [InlineData("textureSets/test.label", "textures/1/rect/0", "100")]
  [InlineData("wearSets/cloth", "loss/share", "0.4")]
  [InlineData("degeneration", "materials/0/minDegeneration", "0.5")]
  [InlineData("degeneration/assets/1", "minDegeneration", "0.75")]
  [InlineData("cottage", "name", "\"Cottage\"")]
  [InlineData("cottage/zones/bath_room", "name", "\"Bathroom\"")]
  [InlineData("cottage/subthemes/old_mill", "name", "\"Old mill\"")]
  [InlineData("cottage/knobs/kitchen", "default", "\"new\"")]
  [InlineData("cottage/knobs/kitchen/old", "weight", "3")]
  [InlineData("cottage/knobs/kitchen/values/old", "weight", "3")]
  [InlineData("cottage/assets/0", "keys/0", "\"test.lamp\"")]
  [InlineData("cottage/defaults", "finishes/Floor", "\"test.mat.concrete\"")]
  public void Entry_PathsLeadToEverySort(string key, string field, string expected)
  {
    // Act: The entry, and one of its fields by a longer path.
    JsonElement entry = Entry(key);
    JsonElement value = Entry($"{key}/{field}");

    // Assert: The field has the value, by the path and inside the entry.
    JsonElement inside = field.Split('/').Aggregate(entry, (node, part) =>
      node.ValueKind == JsonValueKind.Array ? node[int.Parse(part)] : node.GetProperty(part));
    Assert.Equal(expected, value.GetRawText());
    Assert.Equal(expected, inside.GetRawText());
  }

  /// <summary>
  /// The general description has a path of its own; those of assets and materials are in their entries.
  /// </summary>
  [Fact]
  public void Entry_Descriptions_AreFound()
  {
    // Arrange: A general description and one of a material.
    ThmCatalog plain = TestCatalogs.Themed();
    ThmAssets described = plain.Assets with
    {
      Description = "Low poly.",
      Materials = new Dictionary<string, ThmMaterial>(plain.Assets.Materials) { [TestCatalogs.Wood] = plain.Assets.Materials[TestCatalogs.Wood] with { Description = "Oak." } },
    };
    ThmCatalog catalog = ThmCatalog.Create(described, plain.Degeneration, plain.Themes.Values);

    // Act
    JsonElement general = Ok(Ask(catalog, "catalog/entry", ("key", "description")));
    JsonElement material = Ok(Ask(catalog, "catalog/entry", ("key", $"materials/{TestCatalogs.Wood}")));

    // Assert: Both are there. A catalog without a general one says so.
    Assert.Equal("Low poly.", general.GetProperty("entry").GetString());
    Assert.Equal("Oak.", material.GetProperty("entry").GetProperty("description").GetString());
    Assert.Contains("no general description", Fails(Ask(plain, "catalog/entry", ("key", "description")), InspectResponse.NotFound));
  }

  /// <summary>
  /// A path that leads nowhere is not found, and the answer names the part that is missing.
  /// </summary>
  [Theory]
  [InlineData("assets/nothing", "'assets' has no 'nothing'")]
  [InlineData("cottage/zones/cellar", "'cottage/zones' has no 'cellar'")]
  [InlineData("cottage/knobs/kitchen/blue", "'cottage/knobs/kitchen' has no 'blue'")]
  [InlineData("cottage/assets/2", "'cottage/assets' has no '2'")]
  [InlineData("cottage/assets/-1", "'cottage/assets' has no '-1'")]
  [InlineData("cottage/name/more", "'cottage/name' has no 'more'")]
  [InlineData("attic/zones/bath_room", "'attic' has no 'zones'")]
  [InlineData("castle", "no theme 'castle'")]
  [InlineData("cott", "no theme 'cott'")]
  [InlineData("test.door", "Did you mean 'assets/test.door'?")]
  [InlineData("test.mat.concrete", "Did you mean 'materials/test.mat.concrete'?")]
  [InlineData("test.wall", "Did you mean 'boundaryTypes/test.wall'?")]
  [InlineData("test.set", "Did you mean 'colorSets/test.set'?")]
  [InlineData("test.label", "Did you mean 'textureSets/test.label'?")]
  [InlineData("cloth", "Did you mean 'wearSets/cloth'?")]
  public void Entry_Unknown_NotFound(string key, string message)
  {
    // Act + Assert
    Assert.Contains(message, Fails(Ask(TestCatalogs.Themed(), "catalog/entry", ("key", key)), InspectResponse.NotFound));
  }

  /// <summary>
  /// Keys are found in any mix of upper and lower case, as in the library.
  /// </summary>
  [Fact]
  public void Entry_InAnotherSpelling_IsTheSame()
  {
    // Act + Assert: Upper and lower case make no difference in the key of an asset and in that of a theme.
    Assert.Equal(Entry($"assets/{TestCatalogs.DoorKey}").GetRawText(), Entry($"assets/{TestCatalogs.DoorKey.ToUpperInvariant()}").GetRawText());
    Assert.Equal(Entry($"{Theme}/defaults").GetRawText(), Entry($"{Theme.ToUpperInvariant()}/defaults").GetRawText());
  }

  /// <summary>
  /// A whole table is too much for one answer: it is refused with a hint to the list. So is a missing key.
  /// </summary>
  [Fact]
  public void Entry_WholeTableOrNoKey_Refused()
  {
    // Act + Assert
    foreach (string table in new[] { "assets", "materials", "boundaryTypes", "colorSets", "textureSets", "wearSets" })
      Assert.Contains("catalog/entries", Fails(Ask(TestCatalogs.Themed(), "catalog/entry", ("key", table)), InspectResponse.BadRequest));
    Assert.Contains("'key' is required", Fails(Ask(TestCatalogs.Themed(), "catalog/entry"), InspectResponse.BadRequest));
  }

  /// <summary>
  /// A world made by hand has no catalog, which is a conflict and not an unknown entry.
  /// </summary>
  [Fact]
  public void WorldWithoutCatalog_IsConflict()
  {
    // Act + Assert: Both routes.
    Assert.Contains("no theme catalog", Fails(Ask(null, "catalog/entries", ("kind", "assets")), InspectResponse.Conflict));
    Assert.Contains("no theme catalog", Fails(Ask(null, "catalog/entry", ("key", "degeneration")), InspectResponse.Conflict));
  }

  /// <summary>
  /// Whatever part of a catalog an issue is about, its key can be looked up as it is.
  /// </summary>
  [Fact]
  public void Entry_KeysOfIssues_AreFound()
  {
    // Arrange: A catalog with an error in entries of every sort: a tag used everywhere, a default, a thickness, a zone with a
    // slash in its key, and a theme without a key.
    ThmCatalog broken = TestCatalogs.Broken(TestCatalogs.Themed(),
      (TestCatalogs.EveryTag, TestCatalogs.EveryTag.Replace('.', '-')),
      ("\"Floor\":\"test.mat.concrete\"", "\"Floor\":\"test.mat.concretX\""),
      ("\"thickness\":0.25", "\"thickness\":-0.2"),
      ("\"bath_room\":", "\"bath/room\":"),
      ("\"key\":\"attic\",\"name\":\"", "\"key\":\"\",\"name\":\"attic"));

    // Act: The keys of all issues with one.
    string[] keys = ThemeCatalogValidation.Validate(broken).Errors.SelectMany(issue => issue.Subjects)
      .Where(subject => subject.Kind == EnIssueSubjectKind.Catalog).Select(subject => subject.Key!).Distinct().ToArray();

    // Assert: Every sort of entry is among them, and each leads to an entry.
    string[] expected =
    [
      $"assets/{TestCatalogs.ChairKey}", $"materials/{TestCatalogs.Wood}", $"boundaryTypes/{TestCatalogs.WallKey}", "degeneration", "degeneration/assets/1",
      "degeneration/materials/0", Theme, $"{Theme}/assets/1", $"{Theme}/materials/0", $"{Theme}/defaults", $"{Theme}/zones/bath/room",
      $"{Theme}/subthemes/old_mill", $"{Theme}/knobs/kitchen/old", "(no key)",
    ];
    Assert.Empty(expected.Except(keys));
    Assert.All(keys, key => Ok(Ask(broken, "catalog/entry", ("key", key))));
  }

  #endregion
}
