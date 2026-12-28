using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.App.View;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using Stride.Input;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.View;

/// <summary>
/// Headless tests for <see cref="HeightSliderModel"/> and <see cref="HeightSliderKeys"/>.
/// </summary>
public sealed class HeightSliderModelTests
{
  /// <summary>Overlay without visuals.</summary>
  private sealed class FakeOverlay : IOverlayView
  {
    /// <inheritdoc />
    public void SetVisible(bool visible)
    {
    }
  }

  /// <summary>Fake level: cells from −2 to 3.</summary>
  private readonly FakeLevelRealService _level = new() { Heights = new LevelHeights(-2, 3) };

  /// <summary>Overlays.</summary>
  private readonly OverlaySwitcher _overlays = new();

  /// <summary>Menu and dialogs.</summary>
  private readonly UiModalState _modals = new();

  /// <summary>Playback.</summary>
  private readonly MchPlaybackState _machinima = new();

  /// <summary>Model under test.</summary>
  private readonly HeightSliderModel _slider;

  /// <summary>Creates the model.</summary>
  public HeightSliderModelTests()
  {
    _overlays.Register(EnOverlay.LevelInfo, new FakeOverlay());
    _slider = new HeightSliderModel(_level, _overlays, _modals, _machinima);
  }

  /// <summary>
  /// The positions are the limits of the level and "All" above them; the limit of the level isn't "All".
  /// </summary>
  [Fact]
  public void Positions_LimitsAndAll()
  {
    // Act + Assert
    Assert.Equal((-1, 4, 4), (_slider.Minimum, _slider.Maximum, _slider.Value));
    Assert.Equal(["All", "3", "0", "-1"], new[] { 4, 3, 0, -1 }.Select(_slider.TextOf));
  }

  /// <summary>
  /// Moving sets the limit of the level, "All" removes it, and beyond the ends lie the ends.
  /// </summary>
  /// <param name="position">Position.</param>
  /// <param name="limit">Limit after that.</param>
  [Theory]
  [InlineData(3, 3)]
  [InlineData(-1, -1)]
  [InlineData(-9, -1)]
  [InlineData(4, null)]
  [InlineData(9, null)]
  public void MoveTo_SetsLimit(int position, int? limit)
  {
    // Arrange
    _level.HeightLimit = 1;

    // Act
    _slider.MoveTo(position);

    // Assert
    Assert.Equal(limit, _level.HeightLimit);
    Assert.Equal(limit ?? 4, _slider.Value);
  }

  /// <summary>
  /// A number chosen for another level stays until the slider is really moved: it is not enough to click where it is.
  /// </summary>
  /// <param name="chosen">Chosen number, which this level doesn't have.</param>
  /// <param name="shown">Position shown.</param>
  /// <param name="next">Position to move to.</param>
  [Theory]
  [InlineData(8, 4, 3)]
  [InlineData(-7, -1, 0)]
  public void MoveTo_WhereItIs_KeepsNumber(int chosen, int shown, int next)
  {
    // Arrange
    _level.HeightLimit = chosen;
    Assert.Equal(shown, _slider.Value);

    // Act + Assert: Not moved.
    _slider.MoveTo(shown);
    Assert.Equal(chosen, _level.HeightLimit);

    // Act + Assert: Moved.
    _slider.MoveTo(next);
    Assert.Equal(next, _level.HeightLimit);
  }

  /// <summary>
  /// The slider is there only with a level and nothing over it. While it isn't, moving it does nothing, and the limit stays.
  /// </summary>
  /// <param name="what">What lies over the level.</param>
  [Theory]
  [InlineData("no level")]
  [InlineData("overlay")]
  [InlineData("modal")]
  [InlineData("machinima")]
  public void IsVisible_OnlyWithFreeLevel(string what)
  {
    // Arrange
    _level.HeightLimit = 2;
    Assert.True(_slider.IsVisible);

    // Act
    switch (what)
    {
      case "no level": _level.Heights = null; break;
      case "overlay": _overlays.Show(EnOverlay.LevelInfo); break;
      case "modal": _modals.Set(this, true); break;
      default: _machinima.SetPlaying(true); break;
    }
    _slider.MoveTo(1);
    Press(Keys.Home);

    // Assert
    Assert.False(_slider.IsVisible);
    Assert.Equal(2, _level.HeightLimit);
  }

  /// <summary>Presses a key, together with others that are held.</summary>
  private void Press(Keys key, bool isCaptured = false, params Keys[] held) =>
    HeightSliderKeys.Update(new GameInput(() => true, down => down == key || held.Contains(down), () => isCaptured), pressed => pressed == key, _slider);

  /// <summary>
  /// Each key moves the slider; at the ends it stays.
  /// </summary>
  /// <param name="key">Key.</param>
  /// <param name="before">Limit before.</param>
  /// <param name="after">Limit after.</param>
  [Theory]
  [InlineData(Keys.PageUp, 1, 2)]
  [InlineData(Keys.PageUp, 3, null)]
  [InlineData(Keys.PageUp, null, null)]
  [InlineData(Keys.PageDown, null, 3)]
  [InlineData(Keys.PageDown, 1, 0)]
  [InlineData(Keys.PageDown, -1, -1)]
  [InlineData(Keys.Home, 0, null)]
  [InlineData(Keys.End, null, -1)]
  [InlineData(Keys.Up, 1, 1)]
  public void Keys_MoveSlider(Keys key, int? before, int? after)
  {
    // Arrange
    _level.HeightLimit = before;

    // Act
    Press(key);

    // Assert
    Assert.Equal(after, _level.HeightLimit);
  }

  /// <summary>
  /// While typing, and with Ctrl or Alt, the keys belong to something else. A key that is only held does nothing more.
  /// </summary>
  [Fact]
  public void Keys_CapturedOrShortcut_DoNothing()
  {
    // Arrange
    _level.HeightLimit = 1;

    // Act
    Press(Keys.PageUp, isCaptured: true);
    Press(Keys.PageUp, held: Keys.LeftCtrl);
    Press(Keys.PageUp, held: Keys.RightAlt);
    HeightSliderKeys.Update(new GameInput(() => true, _ => true, () => false), _ => false, _slider);

    // Assert
    Assert.Equal(1, _level.HeightLimit);
  }
}
