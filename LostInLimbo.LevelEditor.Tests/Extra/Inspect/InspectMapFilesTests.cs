using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.Maps.Data;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectMapFiles"/> with a fake file system.
/// </summary>
public sealed class InspectMapFilesTests
{
  /// <summary>Folder the tests list.</summary>
  private const string Folder = @"C:\my maps";

  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Folders asked for, in order; null for the editor's own.</summary>
  private readonly List<string?> _listed = [];

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler over a folder with two subfolders and two maps.
  /// </summary>
  public InspectMapFilesTests()
  {
    _editor.ListMaps = folder =>
    {
      _listed.Add(folder);
      return new MapDirectoryListing(folder ?? Folder, @"C:\", ["new", "old"], ["a.lilmap", "b.lilmap"]);
    };
    _actions = new InspectActions(new InspectMapFiles(_editor.Gate, _editor.Host));
  }

  /// <summary>
  /// Sends a request that must succeed.
  /// </summary>
  /// <param name="parameters">Parameters.</param>
  /// <returns>Answer.</returns>
  private async Task<JsonElement> List(params (string, string)[] parameters)
  {
    InspectResponse answer = await _editor.Send(_actions, "map-files", parameters);
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    return JsonDocument.Parse(answer.Json).RootElement;
  }

  /// <summary>
  /// Without a folder, the editor's own map folder is listed.
  /// </summary>
  [Fact]
  public async Task NoFolder_ListsTheEditorsOwn()
  {
    // Act
    JsonElement json = await List();

    // Assert: Folders first; paths can be given to an import, or back to this route.
    Assert.Equal([null], _listed);
    Assert.Equal((Folder, @"C:\"), (json.GetProperty("folder").GetString(), json.GetProperty("parent").GetString()));
    JsonElement[] items = json.GetProperty("entries").GetProperty("items").EnumerateArray().ToArray();
    Assert.Equal(["new", "old", "a.lilmap", "b.lilmap"], items.Select(item => item.GetProperty("name").GetString()));
    Assert.Equal([true, true, false, false], items.Select(item => item.GetProperty("isFolder").GetBoolean()));
    Assert.Equal(@"C:\my maps\a.lilmap", items[2].GetProperty("path").GetString());
  }

  /// <summary>
  /// The map that is loaded at the next start is told, also from another folder; without one there is no member.
  /// </summary>
  [Fact]
  public async Task LastImported_ToldWhenThereIsOne()
  {
    // Act
    JsonElement none = await List();
    _editor.Ui.LastImportedMap = @"D:\other\last.lilmap";
    JsonElement one = await List();

    // Assert
    Assert.False(none.TryGetProperty("lastImported", out _));
    Assert.Equal(@"D:\other\last.lilmap", one.GetProperty("lastImported").GetString());
  }

  /// <summary>
  /// A given folder is listed in pages.
  /// </summary>
  [Fact]
  public async Task Folder_ListedInPages()
  {
    // Act
    JsonElement json = await List(("folder", @"D:\other"), ("offset", "1"), ("limit", "2"));

    // Assert: One page over folders and files together.
    Assert.Equal([@"D:\other"], _listed);
    JsonElement entries = json.GetProperty("entries");
    Assert.Equal((4, 1, 2), (entries.GetProperty("total").GetInt32(), entries.GetProperty("offset").GetInt32(), entries.GetProperty("count").GetInt32()));
    Assert.Equal(["old", "a.lilmap"], entries.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()));
  }

  /// <summary>
  /// A folder must be an absolute path.
  /// </summary>
  [Theory]
  [InlineData("maps")]
  [InlineData(@"\maps")]
  [InlineData("")]
  public async Task Folder_NotAbsolute_IsBadRequest(string folder)
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "map-files", ("folder", folder));

    // Assert: Not taken for the editor's own folder either.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Empty(_listed);
  }

  /// <summary>
  /// Offset and limit must be valid, and an empty value is not a missing one.
  /// </summary>
  [Theory]
  [InlineData("limit", "")]
  [InlineData("limit", "0")]
  [InlineData("offset", "-1")]
  public async Task Page_BadValue_IsBadRequest(string name, string value)
  {
    // Act + Assert: Empty is not taken for "not given".
    Assert.Equal(InspectResponse.BadRequest, (await _editor.Send(_actions, "map-files", (name, value))).StatusCode);
  }

  /// <summary>Failures of listing a folder.</summary>
  public static TheoryData<Exception> Failures => new(new DirectoryNotFoundException("Gone."), new UnauthorizedAccessException("Gone."));

  /// <summary>
  /// When a folder cannot be listed, the caller learns why.
  /// </summary>
  [Theory]
  [MemberData(nameof(Failures))]
  public async Task Folder_CannotBeListed_SaysWhy(Exception failure)
  {
    // Arrange
    _editor.ListMaps = _ => throw failure;

    // Act
    InspectResponse answer = await _editor.Send(_actions, "map-files", ("folder", Folder));

    // Assert: Refused with the message of the failure.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Contains("Gone.", answer.Json);
  }
}
