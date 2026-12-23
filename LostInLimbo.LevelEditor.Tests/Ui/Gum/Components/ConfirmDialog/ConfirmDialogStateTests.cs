using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.Components.ConfirmDialog;

/// <summary>
/// Headless tests for <see cref="ConfirmDialogState"/>.
/// </summary>
public sealed class ConfirmDialogStateTests
{
  /// <summary>Confirming closes the dialog first, then runs the action exactly once.</summary>
  [Fact]
  public void Confirm_ClosesThenRunsOnce()
  {
    // Arrange: Open dialog whose action records whether the dialog was still open.
    var state = new ConfirmDialogState();
    var openDuringAction = new List<bool>();
    state.Open("Delete", "Sure?", "Delete", () => openDuringAction.Add(state.IsOpen));

    // Act: Confirm twice.
    state.Confirm();
    state.Confirm();

    // Assert: One run, already closed; texts cleared.
    Assert.Equal([false], openDuringAction);
    Assert.False(state.IsOpen);
    Assert.Empty(state.Message);
  }

  /// <summary>Canceling closes the dialog without running the action.</summary>
  [Fact]
  public void Cancel_DoesNotRun()
  {
    // Arrange: Open dialog with a counter.
    var state = new ConfirmDialogState();
    int runs = 0;
    state.Open("Delete", "Sure?", "Delete", () => runs++);

    // Act: Cancel, then confirm (closed: nothing).
    state.Cancel();
    state.Confirm();

    // Assert: Never ran.
    Assert.Equal(0, runs);
    Assert.False(state.IsOpen);
  }

  /// <summary>Opening while open replaces the question; only the newest action runs.</summary>
  [Fact]
  public void Open_WhileOpen_Replaces()
  {
    // Arrange: Two questions.
    var state = new ConfirmDialogState();
    var ran = new List<string>();
    state.Open("First", "One?", "Yes", () => ran.Add("first"));
    state.Open("Second", "Two?", "OK", () => ran.Add("second"));

    // Act: Confirm.
    string shownTitle = state.Title;
    string shownButton = state.ConfirmText;
    state.Confirm();

    // Assert: The second question was shown and run.
    Assert.Equal("Second", shownTitle);
    Assert.Equal("OK", shownButton);
    Assert.Equal(["second"], ran);
  }

  /// <summary>Open, confirm and cancel raise Changed; actions on a closed dialog do not.</summary>
  [Fact]
  public void Changed_RaisedOnOpenAndClose()
  {
    // Arrange: Counter.
    var state = new ConfirmDialogState();
    int changes = 0;
    state.Changed += (_, _) => changes++;

    // Act: Open, cancel, cancel again (closed), open, confirm.
    state.Open("T", "M", "C", () => { });
    state.Cancel();
    state.Cancel();
    state.Open("T", "M", "C", () => { });
    state.Confirm();

    // Assert: Four changes.
    Assert.Equal(4, changes);
  }

  /// <summary>A blank message is rejected.</summary>
  [Fact]
  public void Open_EmptyText_Throws()
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => new ConfirmDialogState().Open("T", " ", "C", () => { }));
  }

  /// <summary>
  /// A notice has only an OK button; confirming closes it; the next question has Cancel again.
  /// </summary>
  [Fact]
  public void OpenNotice_OkOnlyThenQuestionHasCancel()
  {
    // Arrange
    var state = new ConfirmDialogState();

    // Act + Assert: Wide notice.
    state.OpenNotice("Maps", "Something went wrong.", EnDialogWidth.Wide, detail: "  Disk full.  ");
    Assert.True(state.IsOpen);
    Assert.Equal(EnDialogWidth.Wide, state.Width);
    Assert.Equal(EnDialogIcon.Warning, state.Icon);
    Assert.Equal("Disk full.", state.Detail);
    Assert.False(state.HasCancel);
    Assert.Equal(ConfirmDialogState.NoticeConfirmText, state.ConfirmText);
    Assert.Equal("Something went wrong.", state.Message);
    state.Confirm();
    Assert.False(state.IsOpen);
    Assert.Equal(EnDialogWidth.Normal, state.Width);
    Assert.Equal(EnDialogIcon.None, state.Icon);
    Assert.Empty(state.Detail);

    // Act + Assert: Question of normal width, with the information icon and no detail.
    state.Open("Delete", "Sure?", "Delete", () => { });
    Assert.True(state.HasCancel);
    Assert.Equal(EnDialogWidth.Normal, state.Width);
    Assert.Equal(EnDialogIcon.Information, state.Icon);
    Assert.Empty(state.Detail);
  }

  /// <summary>
  /// Markup helpers write Gum's BBCode tags; colors are opaque hex.
  /// </summary>
  [Fact]
  public void DialogMarkup_WritesTags()
  {
    // Act + Assert: Tags around the text; the alpha of the color is left out.
    Assert.Equal("[IsBold=true]C:\\a[/IsBold]", DialogMarkup.Bold("C:\\a"));
    Assert.Equal("[Color=0xB4080D]why[/Color]", DialogMarkup.Colored("why", new UiRgba(0xB4, 0x08, 0x0D, 0x10)));
  }
}
