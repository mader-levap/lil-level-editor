using LostInLimbo.LevelEditor.Ui.Gum.App.View;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.View;

/// <summary>
/// Tests for <see cref="CatalogNoticeText"/>.
/// </summary>
public sealed class CatalogNoticeTextTests
{
  /// <summary>
  /// The title names the catalog.
  /// </summary>
  [Fact]
  public void Title_NamesCatalog() => Assert.Equal("The theme catalog \"Production\" can't be used", CatalogNoticeText.Title("Production"));

  /// <summary>
  /// Problems are listed up to a limit; how many are left out is told.
  /// </summary>
  /// <param name="count">Number of problems.</param>
  /// <param name="lines">Expected number of list items.</param>
  /// <param name="last">Expected last one.</param>
  [Theory]
  [InlineData(1, 1, "- P1.")]
  [InlineData(5, 5, "- P5.")]
  [InlineData(6, 6, "- and 1 more")]
  [InlineData(20, 6, "- and 15 more")]
  public void Describe_ListsFirstProblems(int count, int lines, string last)
  {
    // Arrange
    string[] problems = Enumerable.Range(1, count).Select(number => $"P{number}.").ToArray();

    // Act
    string[] items = CatalogNoticeText.Describe("Folder", problems, false, false).Split('\n').Where(line => line.StartsWith('-')).ToArray();

    // Assert
    Assert.Equal(lines, items.Length);
    Assert.Equal("- P1.", items[0]);
    Assert.Equal(last, items[^1]);
  }

  /// <summary>
  /// The advice names the folder, and other catalogs only when there are some. A paused run has to be stopped before, as the form is
  /// hidden.
  /// </summary>
  /// <param name="hasOthers">Whether there are other catalogs.</param>
  /// <param name="isPaused">Whether a run is paused.</param>
  /// <param name="expected">Expected last paragraph.</param>
  [Theory]
  [InlineData(false, false, "Correct the files in Folder and restart the editor.")]
  [InlineData(false, true, "Correct the files in Folder and restart the editor.")]
  [InlineData(true, false, "Correct the files in Folder and restart the editor, or pick another catalog in the level generation panel.")]
  [InlineData(true, true, "Correct the files in Folder and restart the editor, or stop the paused run and pick another catalog in the level generation panel.")]
  public void Describe_TellsWhatToDo(bool hasOthers, bool isPaused, string expected) =>
    Assert.Equal(expected, CatalogNoticeText.Describe("Folder", ["P."], hasOthers, isPaused).Split("\n\n")[^1]);
}
