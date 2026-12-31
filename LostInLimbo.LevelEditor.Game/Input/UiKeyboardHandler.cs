using System;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu;
using LostInLimbo.LevelEditor.Ui.Gum.App.View;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;
using Stride.Input;

namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// Editor-wide keyboard shortcuts of the Gum UI: Esc (see <see cref="EscapeKeyRouter"/>), Enter in the confirmation
/// dialog, F5 (quick generate), Ctrl+D (debug overlay) those of the height slider (see <see cref="HeightSliderKeys"/>) and F
/// (opens doors, windows and moving parts of furniture, see <see cref="LeafKey"/>).
/// </summary>
/// <remarks>
/// Created by <c>UiMain</c> once the Gum UI is built and updated by it every frame, before the panels' own updates.
/// Some keys are read raw (not gated by keyboard capture), others through <see cref="GameInput"/>; each check says why.
/// </remarks>
public sealed class UiKeyboardHandler
{
  /// <summary>Key that generates one map with the next seed (see <see cref="GumLevelGenPanel.QuickGenerate"/>).</summary>
  private const Keys QuickGenerateKey = Keys.F5;

  /// <summary>Key that, with Ctrl (and without Alt), toggles the 3D debug overlay (see <see cref="GumViewToolbar.ToggleDebugOverlay"/>).</summary>
  private const Keys DebugOverlayKey = Keys.D;

  /// <summary>Key that leaves whatever is open, or opens the main menu when nothing is (see <see cref="EscapeKeyRouter"/>).</summary>
  private const Keys EscapeKey = Keys.Escape;

  /// <summary>Key that confirms the open confirmation dialog.</summary>
  private const Keys ConfirmKey = Keys.Enter;

  /// <summary>Stride input: raw key reads.</summary>
  private readonly InputManager _input;

  /// <summary>Capture-gated keyboard reads.</summary>
  private readonly GameInput _gameInput;

  /// <summary>Keeps at most one overlay visible.</summary>
  private readonly OverlaySwitcher _overlaySwitcher;

  /// <summary>Modal main menu.</summary>
  private readonly GumMainMenu _mainMenu;

  /// <summary>Modal confirmation dialog.</summary>
  private readonly GumConfirmDialog _confirmDialog;

  /// <summary>Level generation overlay (quick generate).</summary>
  private readonly GumLevelGenPanel _levelGenPanel;

  /// <summary>View toolbar (debug overlay toggle and its dropdown).</summary>
  private readonly GumViewToolbar _viewToolbar;

  /// <summary>Height slider.</summary>
  private readonly HeightSliderModel _heightSlider;

  /// <summary>Machinima playback flag.</summary>
  private readonly MchPlaybackState _machinima;

  /// <summary>What draws the level.</summary>
  private readonly ILevelRealService _levelReal;

  /// <summary>
  /// Creates the handler.
  /// </summary>
  /// <param name="input">Stride input: raw key reads.</param>
  /// <param name="gameInput">Capture-gated keyboard reads.</param>
  /// <param name="overlaySwitcher">Keeps at most one overlay visible.</param>
  /// <param name="mainMenu">Modal main menu.</param>
  /// <param name="confirmDialog">Modal confirmation dialog.</param>
  /// <param name="levelGenPanel">Level generation overlay.</param>
  /// <param name="viewToolbar">View toolbar.</param>
  /// <param name="heightSlider">Height slider.</param>
  /// <param name="machinima">Machinima playback flag.</param>
  /// <param name="levelReal">What draws the level.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public UiKeyboardHandler(InputManager input, GameInput gameInput, OverlaySwitcher overlaySwitcher, GumMainMenu mainMenu,
                           GumConfirmDialog confirmDialog, GumLevelGenPanel levelGenPanel, GumViewToolbar viewToolbar,
                           HeightSliderModel heightSlider, MchPlaybackState machinima, ILevelRealService levelReal)
  {
    _input = input ?? throw new ArgumentNullException(nameof(input));
    _gameInput = gameInput ?? throw new ArgumentNullException(nameof(gameInput));
    _overlaySwitcher = overlaySwitcher ?? throw new ArgumentNullException(nameof(overlaySwitcher));
    _mainMenu = mainMenu ?? throw new ArgumentNullException(nameof(mainMenu));
    _confirmDialog = confirmDialog ?? throw new ArgumentNullException(nameof(confirmDialog));
    _levelGenPanel = levelGenPanel ?? throw new ArgumentNullException(nameof(levelGenPanel));
    _viewToolbar = viewToolbar ?? throw new ArgumentNullException(nameof(viewToolbar));
    _heightSlider = heightSlider ?? throw new ArgumentNullException(nameof(heightSlider));
    _machinima = machinima ?? throw new ArgumentNullException(nameof(machinima));
    _levelReal = levelReal ?? throw new ArgumentNullException(nameof(levelReal));
  }

  /// <summary>
  /// Checks the shortcut keys and runs what they do. Call once per frame, before the panels' updates.
  /// </summary>
  public void Update()
  {
    // Raw key, not gated by keyboard capture: Esc closes the open overlay even while one of its
    // text boxes or dropdowns has the keyboard (hiding an overlay releases its focus and popups).
    // Before F5, so a menu opened this frame already blocks it. During machinima playback it stops the playback.
    if (_input.IsKeyPressed(EscapeKey)) HandleEscapeKey();

    // Raw key: Enter confirms the open confirmation dialog (it holds no text box that could want the key).
    if (_input.IsKeyPressed(ConfirmKey) && _confirmDialog.IsOpen) _confirmDialog.Confirm();

    // Raw key, not gated by keyboard capture: F5 types nothing, and the capture would also
    // block it while the pointer is over the level graph. Before the panels' Update, so the
    // new run is polled this frame already. Ignored while the main menu or the confirmation dialog is open, and
    // during machinima playback: regenerating would move the level out from under the camera path.
    if (_input.IsKeyPressed(QuickGenerateKey) && !_mainMenu.IsOpen && !_confirmDialog.IsOpen && !_machinima.IsPlaying)
      _levelGenPanel.QuickGenerate();

    // Ctrl+D toggles the 3D debug overlay. Read through GameInput, so it is ignored while typing in a text box, while a
    // modal (menu, dialog) is open, or while the pointer is over an element that uses keys (the level graph pans on D).
    // Ctrl+Alt+D is not taken: on some keyboard layouts Ctrl+Alt is AltGr, which types characters.
    if (_input.IsKeyPressed(DebugOverlayKey) && _gameInput.IsKeyDown(DebugOverlayKey)
        && _gameInput.IsCtrlDown() && !_gameInput.IsAltDown())
      _viewToolbar.ToggleDebugOverlay();

    HeightSliderKeys.Update(_gameInput, _input.IsKeyPressed, _heightSlider);

    // Not during machinima playback: a clip shows the level as it was when it began.
    if (!_machinima.IsPlaying)
      LeafKey.Update(_gameInput, _input.IsKeyPressed, _input.IsMousePositionLocked ? null : _input.MousePosition, GumFocus.IsPointerOverUi(), _levelReal);
  }

  /// <summary>
  /// Handles an Esc press: stops a playing machinima, else cancels the confirmation dialog, else goes back one level in
  /// the main menu, else closes the open toolbar dropdown, else closes the open overlay, else opens the main menu.
  /// </summary>
  private void HandleEscapeKey()
  {
    EnEscapeAction action = EscapeKeyRouter.Decide(
      _mainMenu.IsOpen, _overlaySwitcher.Current != EnOverlay.None, _machinima.IsPlaying,
      _confirmDialog.IsOpen, _viewToolbar.IsDropDownOpen);
    switch (action)
    {
      case EnEscapeAction.StopMachinima: _machinima.RequestStop(); break;
      case EnEscapeAction.CancelDialog: _confirmDialog.Cancel(); break;
      case EnEscapeAction.MenuBack: _mainMenu.Back(); break;
      case EnEscapeAction.CloseDropDown: _viewToolbar.CloseDropDown(); break;
      case EnEscapeAction.CloseOverlay: _overlaySwitcher.CloseCurrent(); break;
      case EnEscapeAction.OpenMenu: _mainMenu.Open(); break;
    }
  }
}
