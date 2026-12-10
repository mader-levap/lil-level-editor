using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Ui.Gum.App.Machinima;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Machinima;

/// <summary>
/// Headless tests for <see cref="MchLibraryPanelModel"/> (texts and actions of the Machinima panel).
/// </summary>
public sealed class MchLibraryPanelModelTests
{
  /// <summary>Builds an animation with one track ending at the given time.</summary>
  /// <param name="name">Name.</param>
  /// <param name="endSeconds">Time of the last waypoint.</param>
  /// <param name="loop">Whether it loops.</param>
  /// <param name="preRoll">Pre-roll in seconds.</param>
  /// <param name="postRoll">Post-roll in seconds.</param>
  /// <returns>Animation with two waypoints.</returns>
  private static MchAnimation Animation(string name, float endSeconds, bool loop = false, float preRoll = 1.5f, float postRoll = 1.5f) =>
    new(name,
      [new MchTrack("Camera", MchTarget.MainCamera,
        [new MchWaypoint(0f, Vector3.Zero, Quaternion.Identity), new MchWaypoint(endSeconds, Vector3.UnitX, Quaternion.Identity)])],
      preRoll, postRoll, loop);

  /// <summary>Valid entries show name, length and the loop flag; invalid ones the file name and a mark.</summary>
  [Fact]
  public void RowText_ValidLoopingAndInvalid()
  {
    // Arrange: A plain, a looping and an invalid entry.
    var plain = new MchLibraryEntry("a.json", Animation("Fly-in", 8.5f), null);
    var looping = new MchLibraryEntry("b.json", Animation("Circle", 20f, loop: true), null);
    var invalid = new MchLibraryEntry("broken.json", null, "Bad JSON.");

    // Act + Assert: Row texts.
    Assert.Equal("Fly-in  ·  8.5 s", MchLibraryPanelModel.RowText(plain));
    Assert.Equal("Circle  ·  20 s  ·  loop", MchLibraryPanelModel.RowText(looping));
    Assert.Equal("broken.json  ·  invalid file", MchLibraryPanelModel.RowText(invalid));
  }

  /// <summary>Details of a valid entry: file, length with holds (no post-roll when looping), tracks; no problem line.</summary>
  [Fact]
  public void Details_Valid()
  {
    // Arrange: A plain and a looping entry.
    var plain = new MchLibraryEntry("a.json", Animation("Fly-in", 8f, preRoll: 2f, postRoll: 1f), null);
    var looping = new MchLibraryEntry("b.json", Animation("Circle", 20f, loop: true), null);

    // Act: Details.
    MchEntryDetails? plainDetails = MchLibraryPanelModel.Details(plain);
    MchEntryDetails? loopingDetails = MchLibraryPanelModel.Details(looping);

    // Assert: Lines.
    Assert.Equal(new MchEntryDetails("a.json", "8 s (+2 s pre-roll, +1 s post-roll)", "1 track, 2 waypoints", null), plainDetails);
    Assert.Equal("20 s, loops (+1.5 s pre-roll)", loopingDetails?.Length);
  }

  /// <summary>The description is passed on as written (lines kept); an empty one gives no description line.</summary>
  [Fact]
  public void Details_Description()
  {
    // Arrange: A described and an undescribed entry.
    MchAnimation animation = Animation("Fly-in", 8f);
    var described = new MchLibraryEntry("a.json", animation with { Description = "One\nTwo" }, null);
    var plain = new MchLibraryEntry("b.json", animation, null);

    // Act: Details.
    string? describedText = MchLibraryPanelModel.Details(described)?.Description;
    string? plainText = MchLibraryPanelModel.Details(plain)?.Description;

    // Assert: Lines kept; nothing for an empty description.
    Assert.Equal("One\nTwo", describedText);
    Assert.Null(plainText);
  }

  /// <summary>Details of an invalid entry show only the file and the problem; nothing selected gives no details.</summary>
  [Fact]
  public void Details_InvalidAndNone()
  {
    // Act + Assert: Invalid entry and no selection.
    Assert.Equal(new MchEntryDetails("broken.json", null, null, "Bad JSON."),
      MchLibraryPanelModel.Details(new MchLibraryEntry("broken.json", null, "Bad JSON.")));
    Assert.Null(MchLibraryPanelModel.Details(null));
  }

  /// <summary>Play needs a valid selection; delete needs any selection.</summary>
  [Fact]
  public void Actions_FollowSelection()
  {
    // Act + Assert: Nothing, valid and invalid selections.
    Assert.Equal(new MchPanelActions(false, false), MchLibraryPanelModel.Actions(null));
    Assert.Equal(new MchPanelActions(true, true),
      MchLibraryPanelModel.Actions(new MchLibraryEntry("a.json", Animation("A", 1f), null)));
    Assert.Equal(new MchPanelActions(false, true),
      MchLibraryPanelModel.Actions(new MchLibraryEntry("b.json", null, "Bad.")));
  }

  /// <summary>The delete question names the animation and its file.</summary>
  [Fact]
  public void DeleteMessage_NamesAnimationAndFile()
  {
    // Act: Messages for a valid and an invalid entry.
    string valid = MchLibraryPanelModel.DeleteMessage(new MchLibraryEntry("a.json", Animation("Fly-in", 1f), null));
    string invalid = MchLibraryPanelModel.DeleteMessage(new MchLibraryEntry("b.json", null, "Bad."));

    // Assert: Names present.
    Assert.Contains("\"Fly-in\" (a.json)", valid);
    Assert.Contains("\"b.json\"", invalid);
  }

  /// <summary>Long paths keep their last folders; short ones stay whole.</summary>
  [Fact]
  public void ShortenPath_KeepsLastSegments()
  {
    // Arrange: A long and a short path.
    string sep = Path.DirectorySeparatorChar.ToString();
    string longPath = string.Join(sep, "C:", "Users", "me", "AppData", "Local", "LostInLimbo", "LevelEditor", "Machinima");
    string shortPath = string.Join(sep, "LevelEditor", "Machinima");

    // Act + Assert: Shortened and kept.
    Assert.Equal("…" + sep + string.Join(sep, "LostInLimbo", "LevelEditor", "Machinima"), MchLibraryPanelModel.ShortenPath(longPath, 3));
    Assert.Equal(shortPath, MchLibraryPanelModel.ShortenPath(shortPath, 3));
  }
}
