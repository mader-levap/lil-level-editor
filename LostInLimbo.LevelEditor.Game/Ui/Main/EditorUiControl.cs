using System;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer;

namespace LostInLimbo.LevelEditor.Ui.Main;

/// <summary>
/// <see cref="IEditorUiControl"/> over the parts of the UI. Engine-free.
/// </summary>
public sealed class EditorUiControl : IEditorUiControl
{
  /// <summary>Main menu.</summary>
  private readonly IMainMenu _menu;

  /// <summary>State of the dialog all parts of the UI share.</summary>
  private readonly ConfirmDialogState _dialog;

  /// <summary>Open overlay.</summary>
  private readonly OverlaySwitcher _overlays;

  /// <summary>Machinima playback flag.</summary>
  private readonly MchPlaybackState _machinima;

  /// <summary>Finds the control of the level graph; returns null while it is not shown.</summary>
  private readonly Func<IGraphViewControl?> _findGraphView;

  /// <summary>Gets the path of the map imported last; returns null when there is none.</summary>
  private readonly Func<string?> _lastImportedMap;

  /// <summary>
  /// Creates the control.
  /// </summary>
  /// <param name="menu">Main menu.</param>
  /// <param name="dialog">State of the dialog.</param>
  /// <param name="overlays">Open overlay.</param>
  /// <param name="machinima">Machinima playback flag.</param>
  /// <param name="findGraphView">Finds the control of the level graph; returns null while it is not shown.</param>
  /// <param name="lastImportedMap">Gets the path of the map imported last; returns null when there is none.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public EditorUiControl(IMainMenu menu, ConfirmDialogState dialog, OverlaySwitcher overlays, MchPlaybackState machinima,
                         Func<IGraphViewControl?> findGraphView, Func<string?> lastImportedMap)
  {
    _menu = menu ?? throw new ArgumentNullException(nameof(menu));
    _dialog = dialog ?? throw new ArgumentNullException(nameof(dialog));
    _overlays = overlays ?? throw new ArgumentNullException(nameof(overlays));
    _machinima = machinima ?? throw new ArgumentNullException(nameof(machinima));
    _findGraphView = findGraphView ?? throw new ArgumentNullException(nameof(findGraphView));
    _lastImportedMap = lastImportedMap ?? throw new ArgumentNullException(nameof(lastImportedMap));
  }

  /// <inheritdoc />
  public EditorUiState State => new(_menu.Page.ToString(), ReadDialog(), _overlays.Current.ToString(), _machinima.IsPlaying);

  /// <inheritdoc />
  public string? LastImportedMap => _lastImportedMap();

  /// <inheritdoc />
  public string? AnswerDialog(int id, bool confirm)
  {
    if (!_dialog.IsOpen) return "No dialog is open.";
    if (id != _dialog.Id) return $"Dialog {id} is not open anymore; now it is dialog {_dialog.Id} (\"{_dialog.Title}\"). Read it first.";

    if (confirm) _dialog.Confirm();
    else _dialog.Cancel();
    return null;
  }

  /// <inheritdoc />
  public string? OpenMenu(EnMenuPage page)
  {
    if (_dialog.IsOpen) return $"Dialog {_dialog.Id} (\"{_dialog.Title}\") is open. Answer it first.";
    if (_menu.Page != EnMenuPage.Closed) return $"The main menu is open already, on page {_menu.Page}. Close it first.";

    _menu.Open(page);
    return null;
  }

  /// <inheritdoc />
  public string? CloseMenu()
  {
    if (_menu.Page == EnMenuPage.Closed) return "The main menu is not open.";
    if (_dialog.IsOpen) return $"Dialog {_dialog.Id} (\"{_dialog.Title}\") is open above the menu. Answer it first.";
    if (_menu.IsBusy) return "A map is being imported or exported. Try again in a moment.";

    _menu.Close();
    return null;
  }

  /// <inheritdoc />
  public void ShowOverlay(EnOverlay overlay) => _overlays.Show(overlay);

  /// <inheritdoc />
  public IGraphViewControl? FindGraphView() => _findGraphView();

  /// <summary>
  /// Reads the open dialog.
  /// </summary>
  /// <returns>Dialog; null when none is open.</returns>
  private EditorDialog? ReadDialog() => !_dialog.IsOpen
    ? null
    : new EditorDialog(_dialog.Id, _dialog.Title, DialogMarkup.ToPlainText(_dialog.Message),
                       _dialog.Detail.Length > 0 ? DialogMarkup.ToPlainText(_dialog.Detail) : null, _dialog.ConfirmText, _dialog.HasCancel);
}
