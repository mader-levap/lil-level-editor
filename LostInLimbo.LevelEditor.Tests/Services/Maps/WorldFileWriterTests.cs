using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Tests.Services.Maps;

/// <summary>
/// Headless tests for <see cref="WorldFileWriter"/>, on a temporary folder deleted afterwards.
/// </summary>
public sealed class WorldFileWriterTests : IDisposable
{
  /// <summary>Temporary folder of this test instance.</summary>
  private readonly string _folder = Path.Combine(Path.GetTempPath(), "lil-writer-tests-" + Guid.NewGuid().ToString("N"));

  /// <summary>Target file, with other content at the start of each test.</summary>
  private readonly string _path;

  /// <summary>Creates the folder and an existing target file.</summary>
  public WorldFileWriterTests()
  {
    Directory.CreateDirectory(_folder);
    _path = Path.Combine(_folder, "world.lilmap");
    File.WriteAllText(_path, "my text");
  }

  /// <summary>Deletes the temporary folder.</summary>
  public void Dispose() => Directory.Delete(_folder, recursive: true);

  /// <summary>
  /// Verifies that the target is replaced, its size is returned and no temporary file is left.
  /// </summary>
  [Fact]
  public void Write_ReplacesFileAndReturnsSize()
  {
    // Act: Write a world.
    long size = WorldFileWriter.Write(_path, new LilWorld { Meta = { Props = PropMain.Default with { TextSeed = "mordor" } } });

    // Assert: Size, content, and nothing else in the folder.
    Assert.Equal(new FileInfo(_path).Length, size);
    using (FileStream stream = File.OpenRead(_path)) Assert.Equal("mordor", LevelGenWorldSerializer.Read(stream).Meta.Props?.TextSeed);
    Assert.Equal([_path], Directory.GetFiles(_folder));
  }

  /// <summary>
  /// Verifies that an existing file stays when it must not be replaced.
  /// </summary>
  [Fact]
  public void Write_WithoutOverwrite_OldFileKept()
  {
    // Act + Assert: Throws.
    Assert.Throws<IOException>(() => WorldFileWriter.Write(_path, new LilWorld(), overwrite: false));

    // Assert: Old content, nothing else in the folder.
    Assert.Equal("my text", File.ReadAllText(_path));
    Assert.Equal([_path], Directory.GetFiles(_folder));
  }

  /// <summary>
  /// Verifies that a write that fails half-way keeps the old file and leaves no temporary file.
  /// </summary>
  [Fact]
  public void Write_Fails_OldFileKept()
  {
    // Arrange: A world that cannot be written.
    var world = new LilWorld();
    world.Graph.Nodes.Add(null!); // broken on purpose

    // Act + Assert: Throws.
    Assert.ThrowsAny<Exception>(() => WorldFileWriter.Write(_path, world));

    // Assert: Old content, nothing else in the folder.
    Assert.Equal("my text", File.ReadAllText(_path));
    Assert.Equal([_path], Directory.GetFiles(_folder));
  }
}
