using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectExport"/>, on a temporary folder deleted afterward.
/// </summary>
public sealed class InspectExportTests : IDisposable
{
  /// <summary>Content of the file an export would replace.</summary>
  private const string OldContent = "my text";

  /// <summary>Temporary folder.</summary>
  private readonly string _folder = Directory.CreateTempSubdirectory("lil-export-tests-").FullName;

  /// <summary>Generation state; has a world.</summary>
  private readonly FakeLevelGenService _levelGen = new()
  {
    CurrentWorld = new LilWorld { Meta = { Props = PropMain.Default with { TextSeed = "mordor" } } },
  };

  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler; it writes real files.
  /// </summary>
  public InspectExportTests()
  {
    _actions = new InspectActions(new InspectExport(_editor.Gate, () => InspectSnapshot.Take(_levelGen, null), _editor.Host));
  }

  /// <inheritdoc />
  public void Dispose() => Directory.Delete(_folder, recursive: true);

  /// <summary>
  /// Exports.
  /// </summary>
  /// <param name="parameters">Parameters.</param>
  /// <returns>Answer.</returns>
  private Task<InspectResponse> Export(params (string Name, string Value)[] parameters) => _editor.Send(_actions, "export", parameters);

  /// <summary>
  /// An export writes a map file and adds the extension when it is missing.
  /// </summary>
  [Theory]
  [InlineData("a", "a.lilmap")]
  [InlineData("a.lilmap", "a.lilmap")]
  [InlineData("a.txt", "a.txt.lilmap")]
  public async Task NewFile_WrittenAndReported(string given, string expected)
  {
    // Act
    InspectResponse answer = await Export(("path", Path.Combine(_folder, given)));

    // Assert: A readable map file with the extension the Maps panel lists; path and size are in the answer.
    string path = Path.Combine(_folder, expected);
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    JsonElement json = JsonDocument.Parse(answer.Json).RootElement;
    Assert.Equal(path, json.GetProperty("path").GetString());
    Assert.Equal(new FileInfo(path).Length, json.GetProperty("bytes").GetInt64());
    Assert.Equal([path], Directory.GetFiles(_folder));
    using (FileStream stream = File.OpenRead(path)) Assert.Equal("mordor", LevelGenWorldSerializer.Read(stream).Meta.Props?.TextSeed);

    // Assert: The user is told.
    Assert.Equal([path], _editor.LevelGen.Exports);
  }

  /// <summary>
  /// Once the file is written, the export has succeeded, even if the user cannot be told in the status log.
  /// </summary>
  [Fact]
  public async Task GameThreadHangsAfterwards_StillAnswersWithTheFile()
  {
    // Arrange: One frame to read the world, none to write to the status log.
    string path = Path.Combine(_folder, "a.lilmap");
    var actions = new InspectActions(new InspectExport(
      new InspectGate(_editor.Queue, _editor.Host, TimeSpan.FromMilliseconds(100)), () => InspectSnapshot.Take(_levelGen, null), _editor.Host));
    Task<InspectResponse> request = actions.HandleAsync(
      InspectRequest.Create("export", [new KeyValuePair<string, string>("path", path)]), CancellationToken.None);

    // Act
    _editor.Queue.Pump();
    InspectResponse answer = await request;

    // Assert: The file is there, so it is no failure.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.True(File.Exists(path));
  }

  /// <summary>
  /// An existing file is replaced only when the request says so.
  /// </summary>
  [Fact]
  public async Task ExistingFile_ReplacedOnlyOnRequest()
  {
    // Arrange: A file the caller names without its extension.
    string path = Path.Combine(_folder, "a.lilmap");
    File.WriteAllText(path, OldContent);

    // Act + Assert: Refused and kept; the message tells what to do.
    InspectResponse refused = await Export(("path", Path.Combine(_folder, "a")));
    Assert.Equal(InspectResponse.Conflict, refused.StatusCode);
    Assert.Contains("overwrite", refused.Json);
    Assert.Equal(OldContent, File.ReadAllText(path));
    Assert.Empty(_editor.LevelGen.Exports);

    // Act + Assert: Replaced when asked.
    InspectResponse written = await Export(("path", path), ("overwrite", "true"));
    Assert.True(written.StatusCode == InspectResponse.Ok, written.Json);
    Assert.NotEqual(OldContent, File.ReadAllText(path));
  }

  /// <summary>
  /// A file that another program creates after the check is not replaced either.
  /// </summary>
  [Fact]
  public async Task FileAppearsMeanwhile_Kept()
  {
    // Arrange: Another program writes the file right after the check.
    string path = Path.Combine(_folder, "a.lilmap");
    _editor.WriteMap = (file, world, overwrite) =>
    {
      File.WriteAllText(file, OldContent);
      return WorldFileWriter.Write(file, world, overwrite);
    };

    // Act
    InspectResponse answer = await Export(("path", path));

    // Assert: Refused, the other program's file is kept, and nothing is reported.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Equal(OldContent, File.ReadAllText(path));
    Assert.Empty(_editor.LevelGen.Exports);
  }

  /// <summary>
  /// Only an absolute path of a possible file name is accepted.
  /// </summary>
  [Theory]
  [InlineData("a.lilmap")]
  [InlineData(@"C:\")]
  [InlineData(@"C:\maps\")]
  [InlineData(@"C:\maps\con.lilmap")]
  [InlineData(@"C:\maps\a:b")]
  [InlineData(null)]
  public async Task UnusablePath_IsBadRequest(string? path)
  {
    // Act: Relative, without a name, a reserved or invalid name, or missing.
    InspectResponse answer = await Export(path == null ? [] : [("path", path)]);

    // Assert: Refused, nothing reported.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Empty(_editor.LevelGen.Exports);
  }

  /// <summary>
  /// The folder must exist; it isn't created.
  /// </summary>
  [Fact]
  public async Task MissingFolder_IsBadRequestAndNotReported()
  {
    // Act
    InspectResponse answer = await Export(("path", Path.Combine(_folder, "none", "a.lilmap")));

    // Assert: Refused, nothing reported.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Empty(_editor.LevelGen.Exports);
  }

  /// <summary>
  /// Without a world there is nothing to export.
  /// </summary>
  [Fact]
  public async Task NoWorld_IsConflict()
  {
    // Arrange
    _levelGen.CurrentWorld = null;

    // Act + Assert: A conflict, and no file.
    Assert.Equal(InspectResponse.Conflict, (await Export(("path", Path.Combine(_folder, "a")))).StatusCode);
    Assert.Empty(Directory.GetFiles(_folder));
  }
}
