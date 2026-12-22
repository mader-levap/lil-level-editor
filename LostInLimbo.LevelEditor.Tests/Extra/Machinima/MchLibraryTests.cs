using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Tests for <see cref="MchLibrary"/> against a temporary folder (one per test, deleted afterwards).
/// </summary>
public sealed class MchLibraryTests : IDisposable
{
  /// <summary>A valid hand-written animation file.</summary>
  private const string ValidJson =
    """{ "name": "Valid", "tracks": [ { "waypoints": [ { "time": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1] } ] } ] }""";

  /// <summary>Temporary library folder of this test.</summary>
  private readonly string _folder = Path.Combine(Path.GetTempPath(), "lil-mch-tests-" + Guid.NewGuid().ToString("N"));

  /// <summary>Deletes the temporary folder.</summary>
  public void Dispose()
  {
    if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
  }

  /// <summary>Writes a file into the library folder.</summary>
  /// <param name="fileName">File name.</param>
  /// <param name="content">File content.</param>
  private void WriteFile(string fileName, string content)
  {
    Directory.CreateDirectory(_folder);
    File.WriteAllText(Path.Combine(_folder, fileName), content);
  }

  /// <summary>A folder that does not exist yet gives an empty library, without errors.</summary>
  [Fact]
  public void Rescan_MissingFolder_IsEmpty()
  {
    // Arrange: Library on a folder that does not exist.
    var library = new MchLibrary(_folder);

    // Act: Scan.
    library.Rescan();

    // Assert: Nothing listed or selected.
    Assert.Empty(library.Entries);
    Assert.Null(library.SelectedEntry);
  }

  /// <summary>Valid and invalid files are listed, sorted by name; invalid ones carry the reason; other files are skipped.</summary>
  [Fact]
  public void Rescan_ListsValidAndInvalidSorted()
  {
    // Arrange: A valid file, a broken one, and a non-JSON file.
    WriteFile("b-valid.json", ValidJson);
    WriteFile("A-broken.json", "{ not json");
    WriteFile("notes.txt", "ignored");
    var library = new MchLibrary(_folder);

    // Act: Scan.
    library.Rescan();

    // Assert: Two entries, case-insensitive order, broken one with an error.
    Assert.Equal(["A-broken.json", "b-valid.json"], library.Entries.Select(entry => entry.FileName));
    Assert.False(library.Entries[0].IsValid);
    Assert.NotNull(library.Entries[0].Error);
    Assert.Equal("A-broken.json", library.Entries[0].DisplayName);
    Assert.True(library.Entries[1].IsValid);
    Assert.Equal("Valid", library.Entries[1].DisplayName);
  }

  /// <summary>Invalid files come first, then valid ones; each group alphabetical by shown name, not by file name.</summary>
  [Fact]
  public void Rescan_SortsByShownName()
  {
    // Arrange: File names in the opposite order of the animation names; an invalid file shows its file name.
    WriteFile("a.json", ValidJson.Replace("\"Valid\"", "\"Zeta\""));
    WriteFile("b.json", ValidJson.Replace("\"Valid\"", "\"alpha\""));
    WriteFile("c.json", ValidJson.Replace("\"Valid\"", "\"Beta\""));
    WriteFile("broken.json", "{ not json");
    WriteFile("Another-broken.json", "{ not json");
    var library = new MchLibrary(_folder);

    // Act: Scan.
    library.Rescan();

    // Assert: Invalid first, then valid; alphabetical by shown name within each, case ignored.
    Assert.Equal(["Another-broken.json", "broken.json", "alpha", "Beta", "Zeta"], library.Entries.Select(entry => entry.DisplayName));
  }

  /// <summary>
  /// A file named only ".json" is not listed, because the library does not accept its name; every listed file can be
  /// deleted (BUG-08).
  /// </summary>
  [Fact]
  public void Rescan_FileNamedOnlyExtension_IsSkipped()
  {
    // Arrange: Such a file beside a valid and a broken one.
    WriteFile(".json", ValidJson);
    WriteFile("clip.json", ValidJson);
    WriteFile("broken.json", "{ not json");
    var library = new MchLibrary(_folder);

    // Act: Scan, then delete everything listed.
    library.Rescan();
    string[] listed = library.Entries.Select(entry => entry.FileName).ToArray();
    bool[] deleted = listed.Select(library.Delete).ToArray();

    // Assert: The odd file was not listed and is still there; the others are gone.
    Assert.Equal(["broken.json", "clip.json"], listed);
    Assert.All(deleted, Assert.True);
    Assert.Empty(library.Entries);
    Assert.True(File.Exists(Path.Combine(_folder, ".json")));
  }

  /// <summary>A file without a name uses its file name without extension.</summary>
  [Fact]
  public void Rescan_FileWithoutName_UsesFileName()
  {
    // Arrange: A valid file without a name member.
    WriteFile("unnamed-clip.json", ValidJson.Replace("\"name\": \"Valid\", ", string.Empty));
    var library = new MchLibrary(_folder);

    // Act: Scan.
    library.Rescan();

    // Assert: Named after the file.
    Assert.Equal("unnamed-clip", Assert.Single(library.Entries).DisplayName);
  }

  /// <summary>Selecting works by file name (any case); unknown names clear the selection; null deselects.</summary>
  [Fact]
  public void Select_KnownUnknownAndNull()
  {
    // Arrange: One valid file and a change counter.
    WriteFile("clip.json", ValidJson);
    var library = new MchLibrary(_folder);
    library.Rescan();
    int changes = 0;
    library.Changed += (_, _) => changes++;

    // Act + Assert: Select by other case; the animation is available.
    Assert.True(library.Select("CLIP.json"));
    Assert.Equal("clip.json", library.SelectedFileName);
    Assert.True(library.TryGetSelected(out MchAnimation? animation));
    Assert.Equal("Valid", animation.Name);

    // Act + Assert: Unknown name clears the selection and reports false.
    Assert.False(library.Select("gone.json"));
    Assert.Null(library.SelectedFileName);
    Assert.False(library.TryGetSelected(out _));

    // Act + Assert: Null is a valid "deselect" (already deselected: no event).
    Assert.True(library.Select(null));
    Assert.Equal(2, changes);
  }

  /// <summary>An invalid file can be selected (to see why, or delete it), but gives no animation to play.</summary>
  [Fact]
  public void Select_InvalidFile_NoAnimation()
  {
    // Arrange: A broken file.
    WriteFile("broken.json", "[]");
    var library = new MchLibrary(_folder);
    library.Rescan();

    // Act: Select it.
    bool selected = library.Select("broken.json");

    // Assert: Selected, but nothing to play.
    Assert.True(selected);
    Assert.NotNull(library.SelectedEntry);
    Assert.False(library.TryGetSelected(out _));
  }

  /// <summary>The selection survives a rescan while its file exists, and is cleared when the file disappears.</summary>
  [Fact]
  public void Rescan_KeepsOrClearsSelection()
  {
    // Arrange: Selected file.
    WriteFile("clip.json", ValidJson);
    var library = new MchLibrary(_folder);
    library.Rescan();
    library.Select("clip.json");

    // Act + Assert: Rescan keeps it.
    library.Rescan();
    Assert.Equal("clip.json", library.SelectedFileName);

    // Act + Assert: File removed outside the editor; rescan clears it.
    File.Delete(Path.Combine(_folder, "clip.json"));
    library.Rescan();
    Assert.Null(library.SelectedFileName);
  }

  /// <summary>Save creates the folder, writes a readable file and lists it; no temporary file is left.</summary>
  [Fact]
  public void Save_WritesAndLists()
  {
    // Arrange: Library on a missing folder and an animation.
    var library = new MchLibrary(_folder);
    var animation = new MchAnimation("Saved",
      [new MchTrack("Camera", MchTarget.MainCamera, [MchWaypoint.FromLookAt(0f, new Vector3(1f, 2f, 3f), Vector3.Zero)])]);

    // Act: Save.
    bool saved = library.Save("saved.json", animation);

    // Assert: Written, listed, valid, nothing else in the folder.
    Assert.True(saved);
    Assert.Equal(["saved.json"], Directory.GetFiles(_folder).Select(Path.GetFileName));
    MchLibraryEntry entry = Assert.Single(library.Entries);
    Assert.Equal("Saved", entry.DisplayName);
  }

  /// <summary>Delete removes the file and clears the selection that pointed at it.</summary>
  [Fact]
  public void Delete_RemovesFileAndSelection()
  {
    // Arrange: Two files, one selected.
    WriteFile("keep.json", ValidJson);
    WriteFile("drop.json", ValidJson);
    var library = new MchLibrary(_folder);
    library.Rescan();
    library.Select("drop.json");

    // Act: Delete the selected file.
    bool deleted = library.Delete("drop.json");

    // Assert: Gone from disk and list; nothing selected.
    Assert.True(deleted);
    Assert.False(File.Exists(Path.Combine(_folder, "drop.json")));
    Assert.Equal(["keep.json"], library.Entries.Select(entry => entry.FileName));
    Assert.Null(library.SelectedFileName);
  }

  /// <summary>Only plain .json file names are accepted for saving and deleting (no folders, no other extensions).</summary>
  /// <param name="fileName">File name.</param>
  [Theory]
  [InlineData("")]
  [InlineData(".json")]
  [InlineData("clip.txt")]
  [InlineData("..\\outside.json")]
  [InlineData("sub/clip.json")]
  [InlineData("bad|name.json")]
  public void ValidateFileName_RejectsUnsafeNames(string fileName)
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => MchLibrary.ValidateFileName(fileName));
  }
}
