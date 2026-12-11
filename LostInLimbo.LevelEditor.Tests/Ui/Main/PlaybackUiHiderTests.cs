using LostInLimbo.LevelEditor.Ui.Main;

namespace LostInLimbo.LevelEditor.Tests.Ui.Main;

/// <summary>
/// Headless tests for <see cref="PlaybackUiHider{T}"/>: hiding the UI during machinima playback, except kept elements.
/// </summary>
public sealed class PlaybackUiHiderTests
{
  /// <summary>Fake UI element with a visibility flag.</summary>
  private sealed class FakeElement
  {
    /// <summary>Gets or sets whether the element is visible.</summary>
    public bool Visible { get; set; }
  }

  /// <summary>Hides a set of elements with the fake delegates.</summary>
  /// <param name="hider">Hider.</param>
  /// <param name="elements">Elements.</param>
  /// <param name="kept">Element to keep.</param>
  private static void Hide(PlaybackUiHider<FakeElement> hider, FakeElement[] elements, FakeElement kept) =>
    hider.Hide(elements, e => e.Visible, (e, v) => e.Visible = v, e => ReferenceEquals(e, kept));

  /// <summary>Restores with the fake delegate.</summary>
  /// <param name="hider">Hider.</param>
  private static void Restore(PlaybackUiHider<FakeElement> hider) => hider.Restore((e, v) => e.Visible = v);

  /// <summary>Hide hides the visible elements but not the kept one; restore shows only what was hidden.</summary>
  [Fact]
  public void HideThenRestore_KeepsKeptAndPreviouslyHidden()
  {
    // Arrange: Two visible elements, one already hidden, and a kept (visible) one.
    var toolbar = new FakeElement { Visible = true };
    var panel = new FakeElement { Visible = true };
    var closedPanel = new FakeElement { Visible = false };
    var labels = new FakeElement { Visible = true };
    FakeElement[] elements = [toolbar, panel, closedPanel, labels];
    var hider = new PlaybackUiHider<FakeElement>();

    // Act: Hide.
    Hide(hider, elements, labels);

    // Assert: UI hidden, labels untouched.
    Assert.True(hider.IsHiding);
    Assert.False(toolbar.Visible);
    Assert.False(panel.Visible);
    Assert.False(closedPanel.Visible);
    Assert.True(labels.Visible);

    // Act: The labels are switched off during playback, then playback ends.
    labels.Visible = false;
    Restore(hider);

    // Assert: The hidden UI is back, the closed panel stays closed, the labels keep their own state.
    Assert.False(hider.IsHiding);
    Assert.True(toolbar.Visible);
    Assert.True(panel.Visible);
    Assert.False(closedPanel.Visible);
    Assert.False(labels.Visible);
  }

  /// <summary>A second hide while hiding, and a restore without a hide, change nothing.</summary>
  [Fact]
  public void RepeatedCalls_DoNothing()
  {
    // Arrange: One visible element, hidden once.
    var toolbar = new FakeElement { Visible = true };
    var labels = new FakeElement { Visible = true };
    FakeElement[] elements = [toolbar, labels];
    var hider = new PlaybackUiHider<FakeElement>();
    Restore(hider);
    Assert.True(toolbar.Visible);
    Hide(hider, elements, labels);

    // Act: Hide again (the toolbar now reads as hidden), then restore.
    Hide(hider, elements, labels);
    Restore(hider);

    // Assert: The toolbar is still remembered from the first hide and comes back.
    Assert.True(toolbar.Visible);
    Assert.False(hider.IsHiding);
  }
}
