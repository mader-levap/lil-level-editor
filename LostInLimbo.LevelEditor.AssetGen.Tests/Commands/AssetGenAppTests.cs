using LostInLimbo.LevelEditor.AssetGen.Blender;
using LostInLimbo.LevelEditor.AssetGen.Commands;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Commands;

/// <summary>
/// Tests of the commands, with a made-up Blender.
/// </summary>
public sealed class AssetGenAppTests : IDisposable
{
  /// <summary>Repository.</summary>
  private readonly TestRepo _repo = new();

  /// <summary>What the last command wrote.</summary>
  private string _output = "";

  /// <inheritdoc/>
  public void Dispose() => _repo.Dispose();

  /// <summary>
  /// Runs a command that must not need Blender.
  /// </summary>
  /// <param name="words">Command.</param>
  /// <returns>Exit code.</returns>
  private int Run(params string[] words) => Run(new FakeBlender(_ => throw new InvalidOperationException("Blender must not run.")), words);

  /// <summary>
  /// Runs a command.
  /// </summary>
  /// <param name="blender">Blender.</param>
  /// <param name="words">Command.</param>
  /// <returns>Exit code.</returns>
  private int Run(FakeBlender blender, params string[] words)
  {
    using var output = new StringWriter();
    int code = new AssetGenApp(blender, output, _repo.Paths.Assets, () => false).Run(words);
    _output = output.ToString();
    return code;
  }

  /// <summary>Wrong calls are refused with the help, and change nothing.</summary>
  /// <param name="command">Command, separated by spaces.</param>
  [Theory]
  [InlineData("")]
  [InlineData("nonsense")]
  [InlineData("brief")]
  [InlineData("brief a b")]
  [InlineData("brief test.chair --json")]
  [InlineData("check --dry-run")]
  [InlineData("assets --dryrun")]
  [InlineData("assets --dry-run --dry-run")]
  [InlineData("export")]
  [InlineData("export props/chair --all")]
  [InlineData("look")]
  [InlineData("check --root")]
  public void WrongCalls_AreRefused(string command)
  {
    // Arrange
    IReadOnlyDictionary<string, string> before = _repo.Snapshot();

    // Act
    int code = Run(command.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    // Assert
    Assert.Equal(AssetGenApp.WrongUsage, code);
    Assert.StartsWith("error: ", _output);
    Assert.Contains("Commands:", _output);
    Assert.Equal(before, _repo.Snapshot());
  }

  /// <summary>The help lists every command.</summary>
  [Fact]
  public void Help_ListsCommands()
  {
    // Act, Assert
    Assert.Equal(AssetGenApp.Success, Run("help"));
    Assert.All(AssetGenApp.Commands, command => Assert.Contains($"  {command.Name}", _output));
  }

  /// <summary>Unknown names are errors, not wrong calls.</summary>
  [Theory]
  [InlineData("brief unknown")]
  [InlineData("new unknown")]
  [InlineData("export unknown")]
  [InlineData("export ../chair")]
  [InlineData("look unknown")]
  [InlineData("look props/chair")]
  [InlineData("material ../wood")]
  [InlineData("check --catalog Missing")]
  [InlineData("check --root missing")]
  public void UnknownNames_AreErrors(string command) => Assert.Equal(AssetGenApp.Failure, Run(command.Split(' ')));

  /// <summary>With several catalogs, commands about one asset need to know which.</summary>
  [Fact]
  public void SeveralCatalogs_NeedPick()
  {
    // Arrange
    TestRepo.Write(_repo.Paths.CatalogFile("Zweiter"), File.ReadAllBytes(_repo.Paths.CatalogFile(TestCatalogs.Theme)));

    // Act, Assert
    Assert.Equal(AssetGenApp.Failure, Run("brief", TestCatalogs.Chair));
    Assert.Contains("Test, Zweiter", _output);
    Assert.Equal(AssetGenApp.Success, Run("brief", TestCatalogs.Chair, "--catalog", "Zweiter"));
    Assert.Equal(AssetGenApp.Success, Run("check"));
  }

  /// <summary>The script gets the numbers and the path; an existing file is never overwritten.</summary>
  [Fact]
  public void New_CreatesFileOnce()
  {
    // Arrange
    string? json = null;
    var blender = new FakeBlender(call =>
    {
      json = File.ReadAllText(call.Arguments[0]);
      File.WriteAllText(call.Arguments[1], "blend");
    });

    // Act
    int code = Run(blender, "new", TestCatalogs.Chair);

    // Assert
    Assert.Equal(AssetGenApp.Success, code);
    Assert.Contains("\"name\": \"body\"", json);
    Assert.Equal("blend", File.ReadAllText(_repo.Paths.BlendFile(TestRepo.Chair)));
    Assert.EndsWith("guides.py", Assert.Single(blender.Calls).Script);

    // Act, Assert: Again.
    Assert.Equal(AssetGenApp.Failure, Run("new", TestCatalogs.Chair));
    Assert.Equal("blend", File.ReadAllText(_repo.Paths.BlendFile(TestRepo.Chair)));
  }

  /// <summary>Without a model in the catalog there is no place for the file.</summary>
  [Fact]
  public void New_WithoutModel_IsRefused()
  {
    // Arrange
    _repo.SetCatalog(TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body") with { Model = null })));

    // Act, Assert
    Assert.Equal(AssetGenApp.Failure, Run("new", TestCatalogs.Chair));
    Assert.Contains("names no model", _output);
  }

  /// <summary>Export writes the model and its assets; a second one changes nothing; one with errors leaves the old file.</summary>
  /// <param name="which">Argument of the command.</param>
  [Theory]
  [InlineData(TestCatalogs.ChairModel)]
  [InlineData("--all")]
  public void Export_ReplacesOnlyByGoodModel(string which)
  {
    // Arrange
    TestRepo.Write(_repo.Paths.BlendFile(TestRepo.Chair), []);
    var good = new FakeBlender(call => File.WriteAllBytes(call.Arguments[0], TestRepo.ChairFile("body")));
    var wrong = new FakeBlender(call => File.WriteAllBytes(call.Arguments[0], TestRepo.ChairFile("wrong")));

    // Act, Assert: First export.
    Assert.Equal(AssetGenApp.Success, Run(good, "export", which));
    Assert.Equal(_repo.Paths.BlendFile(TestRepo.Chair), Assert.Single(good.Calls).BlendFile);
    Assert.True(File.Exists(_repo.Paths.AssetFile(TestRepo.Chair)));
    Assert.Equal(AssetGenApp.Success, Run("check"));
    IReadOnlyDictionary<string, string> exported = _repo.Snapshot();

    // Act, Assert: The same again.
    Assert.Equal(AssetGenApp.Success, Run(good, "export", which));
    Assert.Contains("unchanged", _output);
    Assert.Equal(exported, _repo.Snapshot());

    // Act, Assert: With an error.
    Assert.Equal(AssetGenApp.Failure, Run(wrong, "export", which));
    Assert.Contains("not exported", _output);
    Assert.Equal(exported, _repo.Snapshot());
  }

  /// <summary>Without a Blender file nothing happens.</summary>
  [Theory]
  [InlineData(TestCatalogs.ChairModel)]
  [InlineData("--all")]
  public void Export_WithoutBlendFile_IsRefused(string which) => Assert.Equal(AssetGenApp.Failure, Run("export", which));

  /// <summary>The picture goes next to the Blender file, or where the user says; the repository's own files stay as they are.</summary>
  [Fact]
  public void Look_WritesPicture()
  {
    // Arrange
    _repo.ExportChair("body");
    var blender = new FakeBlender(call =>
    {
      Assert.Contains("\"color\": \"#5A3C23\"", File.ReadAllText(call.Arguments[1]));
      File.WriteAllText(call.Arguments[2], "picture");
    });
    string other = Path.Combine(_repo.Paths.Root, "other", "chair.png");

    // Act, Assert
    Assert.Equal(AssetGenApp.Success, Run(blender, "look", TestCatalogs.ChairModel));
    Assert.Equal("picture", File.ReadAllText(_repo.Paths.LookPicture(TestRepo.Chair)));
    Assert.Equal(_repo.Paths.GlbFile(TestRepo.Chair), blender.Calls[0].Arguments[0]);
    Assert.Equal(AssetGenApp.Success, Run(blender, "look", TestCatalogs.ChairModel, "--out", other));
    Assert.Equal("picture", File.ReadAllText(other));
    Assert.Equal(AssetGenApp.WrongUsage, Run("look", TestCatalogs.ChairModel, "--out", "chair.jpg"));
  }

  /// <summary>The script gets the images of the slots: the model's own as it is, a shared one to be tinted.</summary>
  [Fact]
  public void Look_ShowsTextures()
  {
    // Arrange
    _repo.ExportChair("body");
    TestRepo.Write(_repo.Paths.OwnMaterial(TestRepo.Chair, "body")!.Color.File, [0]);
    TestRepo.Write(_repo.Paths.SharedMaterial(TestRepo.Wood).Color.File, [0]);
    string brief = "";
    var blender = new FakeBlender(call =>
    {
      brief = File.ReadAllText(call.Arguments[1]);
      File.WriteAllText(call.Arguments[2], "picture");
    });

    // Act, Assert: Its own.
    Assert.Equal(AssetGenApp.Success, Run(blender, "look", TestCatalogs.ChairModel));
    Assert.Contains("chair_body_color.png", brief);
    Assert.Contains("\"isTinted\": false", brief);

    // Act, Assert: Shared.
    _repo.SetCatalog(TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))));
    Assert.Equal(AssetGenApp.Success, Run(blender, "look", TestCatalogs.ChairModel));
    Assert.Contains("plain_color.png", brief);
    Assert.Contains("\"isTinted\": true", brief);
  }

  /// <summary>A dry run lists the changes and writes nothing.</summary>
  [Fact]
  public void Assets_DryRun_WritesNothing()
  {
    // Arrange
    _repo.ExportChair("body");
    IReadOnlyDictionary<string, string> before = _repo.Snapshot();

    // Act, Assert
    Assert.Equal(AssetGenApp.Success, Run("assets", "--dry-run"));
    Assert.Contains("would change", _output);
    Assert.Equal(before, _repo.Snapshot());
    Assert.Equal(AssetGenApp.Failure, Run("check"));

    // Act, Assert: For real.
    Assert.Equal(AssetGenApp.Success, Run("assets"));
    Assert.Equal(AssetGenApp.Success, Run("check"));
    Assert.Equal(AssetGenApp.Success, Run("assets"));
    Assert.Contains("nothing to change", _output);
  }

  /// <summary>A material that the catalog names is complete after the command.</summary>
  [Fact]
  public void Material_IsComplete()
  {
    // Arrange
    _repo.SetCatalog(TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body") with { Model = null })));

    // Act, Assert
    Assert.Equal(AssetGenApp.Success, Run("material", TestCatalogs.Wood));
    Assert.Equal(AssetGenApp.Success, Run("check"));
    Assert.Equal(AssetGenApp.Failure, Run("material", TestCatalogs.Wood));
  }

  /// <summary>
  /// Blender that does what the test says.
  /// </summary>
  /// <param name="run">Does it.</param>
  private sealed class FakeBlender(Action<BlenderCall> run) : IBlender
  {
    /// <summary>Calls so far.</summary>
    public List<BlenderCall> Calls { get; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<string> Run(string? blendFile, string script, params IReadOnlyList<string> arguments)
    {
      var call = new BlenderCall(blendFile, script, arguments);
      Calls.Add(call);
      run(call);
      return [];
    }
  }

  /// <summary>
  /// A call of Blender.
  /// </summary>
  /// <param name="BlendFile">File to open.</param>
  /// <param name="Script">Script.</param>
  /// <param name="Arguments">Arguments of the script.</param>
  private sealed record BlenderCall(string? BlendFile, string Script, IReadOnlyList<string> Arguments);
}
