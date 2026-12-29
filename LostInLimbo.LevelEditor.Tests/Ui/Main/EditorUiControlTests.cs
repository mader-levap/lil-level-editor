using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;
using LostInLimbo.LevelEditor.Tests.Extra.Inspect;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer;
using LostInLimbo.LevelEditor.Ui.Main;

namespace LostInLimbo.LevelEditor.Tests.Ui.Main;

/// <summary>
/// Headless tests for <see cref="EditorUiControl"/>.
/// </summary>
public sealed class EditorUiControlTests
{
  /// <summary>Scriptable main menu.</summary>
  private sealed class FakeMenu : IMainMenu
  {
    /// <inheritdoc />
    public EnMenuPage Page { get; set; }

    /// <inheritdoc />
    public bool IsBusy { get; set; }

    /// <inheritdoc />
    public void Open(EnMenuPage page) => Page = page;

    /// <inheritdoc />
    public void Close() => Page = EnMenuPage.Closed;
  }

  /// <summary>Overlay without content.</summary>
  private sealed class FakeOverlay : IOverlayView
  {
    /// <summary>Whether it is shown.</summary>
    public bool IsVisible { get; private set; }

    /// <inheritdoc />
    public void SetVisible(bool visible) => IsVisible = visible;
  }

  /// <summary>Main menu.</summary>
  private readonly FakeMenu _menu = new();

  /// <summary>Overlays.</summary>
  private readonly OverlaySwitcher _overlays = new();

  /// <summary>Dialog.</summary>
  private readonly ConfirmDialogState _dialog = new();

  /// <summary>Playback flag.</summary>
  private readonly MchPlaybackState _machinima = new();

  /// <summary>Level graph; null while it is not shown.</summary>
  private IGraphViewControl? _graphView;

  /// <summary>Path of the map imported last; null when there is none.</summary>
  private string? _lastImportedMap;

  /// <summary>Control under test.</summary>
  private readonly EditorUiControl _ui;

  /// <summary>
  /// Creates the control.
  /// </summary>
  public EditorUiControlTests()
  {
    _ui = new EditorUiControl(_menu, _dialog, _overlays, _machinima, () => _graphView, () => _lastImportedMap);
  }

  /// <summary>
  /// The map imported last is read anew each time, because it changes with every import.
  /// </summary>
  [Fact]
  public void LastImportedMap_FollowsImports()
  {
    // Act + Assert
    Assert.Null(_ui.LastImportedMap);
    _lastImportedMap = @"C:\maps\a.lilmap";
    Assert.Equal(@"C:\maps\a.lilmap", _ui.LastImportedMap);
  }

  /// <summary>
  /// With nothing open, the state says so: menu closed, no dialog, no overlay, no machinima playing.
  /// </summary>
  [Fact]
  public void State_NothingOpen()
  {
    // Act + Assert: Everything closed.
    Assert.Equal(new EditorUiState("Closed", null, "None", false), _ui.State);
  }

  /// <summary>
  /// The state tells the open menu page, whether a machinima plays, and the dialog, whose texts come without markup.
  /// </summary>
  [Fact]
  public void State_ReadsDialogWithoutMarkup()
  {
    // Arrange: A notice over the Options panel, with bold and colored text.
    _menu.Page = EnMenuPage.Options;
    _machinima.SetPlaying(true);
    _dialog.OpenNotice("Maps", $"The file\n{DialogMarkup.Bold(@"C:\[a]\b.lilmap")}\nis gone.",
                       detail: DialogMarkup.Colored("why", new UiRgba(0xB4, 0x08, 0x0D, 0xFF)));

    // Act
    EditorUiState state = _ui.State;

    // Assert: Brackets of the path are no markup.
    Assert.Equal("Options", state.Menu);
    Assert.True(state.MachinimaPlaying);
    Assert.Equal(new EditorDialog(1, "Maps", "The file\nC:\\[a]\\b.lilmap\nis gone.", "why", "OK", false), state.Dialog);
  }

  /// <summary>
  /// Answering presses the confirm or cancel button, which closes the dialog. A closed dialog can't be answered.
  /// </summary>
  /// <param name="confirm">Whether to confirm instead of cancel.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void AnswerDialog_PressesTheButton(bool confirm)
  {
    // Arrange
    int done = 0;
    _dialog.Open("Delete", "Sure?", "Delete", () => done++);

    // Act + Assert: Closed; the action runs only when confirmed.
    Assert.Null(_ui.AnswerDialog(_dialog.Id, confirm));
    Assert.False(_dialog.IsOpen);
    Assert.Equal(confirm ? 1 : 0, done);

    // Act + Assert: Nothing left to answer.
    Assert.NotNull(_ui.AnswerDialog(_dialog.Id, confirm));
  }

  /// <summary>
  /// A dialog that was replaced after it was read isn't answered, so an answer never goes to another question.
  /// </summary>
  [Fact]
  public void AnswerDialog_ReplacedMeanwhile_Refused()
  {
    // Arrange: The dialog read, then another one with the same title.
    int done = 0;
    _dialog.Open("Overwrite map", "a?", "Overwrite", () => done++);
    int id = _ui.State.Dialog?.Id ?? 0;
    _dialog.Open("Overwrite map", "b?", "Overwrite", () => done++);

    // Act
    string? refusal = _ui.AnswerDialog(id, confirm: true);

    // Assert: Refused; the new dialog stays open and nothing ran.
    Assert.NotNull(refusal);
    Assert.True(_dialog.IsOpen);
    Assert.Equal(0, done);
  }

  /// <summary>
  /// Showing an overlay replaces the open one, and None closes it. Asking for the open one again keeps it open.
  /// </summary>
  [Fact]
  public void ShowOverlay_ReplacesTheOpenOne()
  {
    // Arrange
    var levelGen = new FakeOverlay();
    var levelInfo = new FakeOverlay();
    _overlays.Register(EnOverlay.LevelGen, levelGen);
    _overlays.Register(EnOverlay.LevelInfo, levelInfo);
    _overlays.Show(EnOverlay.LevelGen);

    // Act + Assert: The other one instead; asking again does not close it, unlike its button.
    _ui.ShowOverlay(EnOverlay.LevelInfo);
    _ui.ShowOverlay(EnOverlay.LevelInfo);
    Assert.Equal((false, true), (levelGen.IsVisible, levelInfo.IsVisible));
    Assert.Equal("LevelInfo", _ui.State.Overlay);

    // Act + Assert: None closes it.
    _ui.ShowOverlay(EnOverlay.None);
    Assert.False(levelInfo.IsVisible);
    Assert.Equal("None", _ui.State.Overlay);
  }

  /// <summary>
  /// The graph is looked up on every call, because its overlay comes and goes.
  /// </summary>
  [Fact]
  public void FindGraphView_AskedEachTime()
  {
    // Act + Assert: The overlay comes and goes.
    Assert.Null(_ui.FindGraphView());
    _graphView = new FakeGraphView();
    Assert.Same(_graphView, _ui.FindGraphView());
  }

  /// <summary>
  /// The menu opens only while neither a dialog nor the menu itself is open.
  /// </summary>
  [Fact]
  public void OpenMenu_OnlyWhenNothingIsOpen()
  {
    // Act + Assert: A dialog without menu.
    _dialog.OpenNotice("Settings", "Hm.");
    Assert.Contains("Answer it first", _ui.OpenMenu(EnMenuPage.Maps));
    Assert.Equal(EnMenuPage.Closed, _menu.Page);

    // Act + Assert: Free.
    _dialog.Confirm();
    Assert.Null(_ui.OpenMenu(EnMenuPage.Maps));
    Assert.Equal(EnMenuPage.Maps, _menu.Page);

    // Act + Assert: Open already; the page stays.
    Assert.Contains("Maps", _ui.OpenMenu(EnMenuPage.Options));
    Assert.Equal(EnMenuPage.Maps, _menu.Page);
  }

  /// <summary>
  /// The menu closes only when it is open, not busy with a map, and not covered by a dialog.
  /// </summary>
  [Fact]
  public void CloseMenu_OnlyWhenNothingKeepsItOpen()
  {
    // Act + Assert: Closed already.
    Assert.Contains("not open", _ui.CloseMenu());

    // Act + Assert: A map is being written.
    _menu.Page = EnMenuPage.Maps;
    _menu.IsBusy = true;
    Assert.Contains("imported or exported", _ui.CloseMenu());
    Assert.Equal(EnMenuPage.Maps, _menu.Page);

    // Act + Assert: A dialog is above it.
    _menu.IsBusy = false;
    _dialog.OpenNotice("Maps", "Hm.");
    Assert.Contains("Answer it first", _ui.CloseMenu());
    Assert.Equal(EnMenuPage.Maps, _menu.Page);

    // Act + Assert: Free.
    _dialog.Confirm();
    Assert.Null(_ui.CloseMenu());
    Assert.Equal(EnMenuPage.Closed, _menu.Page);
  }
}
