using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer;

namespace LostInLimbo.LevelEditor.Ui.Main;

/// <summary>
/// What of the UI is open.
/// </summary>
/// <param name="Menu">Page of the main menu: Closed, Main, Options or Maps.</param>
/// <param name="Dialog">Open dialog, which is above everything else; null when there is none.</param>
/// <param name="Overlay">Open overlay: None, LevelGen, LevelInfo or Machinima.</param>
/// <param name="MachinimaPlaying">Whether a machinima plays (the UI is hidden meanwhile).</param>
public sealed record EditorUiState(string Menu, EditorDialog? Dialog, string Overlay, bool MachinimaPlaying)
{
  /// <summary>
  /// Tells whether something is open that keeps the user, and so tools, from changing anything else.
  /// </summary>
  /// <returns>True for an open menu or dialog and for a playing machinima; overlays don't block.</returns>
  public bool BlocksChanges() => Menu != nameof(EnMenuPage.Closed) || Dialog != null || MachinimaPlaying;
}

/// <summary>
/// An open dialog.
/// </summary>
/// <param name="Id">Number that no other dialog of this session has.</param>
/// <param name="Title">Title.</param>
/// <param name="Message">Message, without markup.</param>
/// <param name="Detail">Detail below the message; null when there is none.</param>
/// <param name="ConfirmText">Text of the confirming button.</param>
/// <param name="CanCancel">Whether it has a cancel button too; a notice has only the confirming one.</param>
public sealed record EditorDialog(int Id, string Title, string Message, string? Detail, string ConfirmText, bool CanCancel);

/// <summary>
/// Operates the main menu, dialogs and overlays the way the user does, for callers that are not the UI (world inspection). Registered
/// as a service while the UI exists. Game thread only.
/// </summary>
public interface IEditorUiControl
{
  /// <summary>Gets what is open.</summary>
  EditorUiState State { get; }

  /// <summary>Gets the full path of the map imported last, which is loaded at the next start; null when there is none.</summary>
  string? LastImportedMap { get; }

  /// <summary>
  /// Presses a button of the open dialog.
  /// </summary>
  /// <param name="id">Dialog meant (<see cref="EditorDialog.Id"/>).</param>
  /// <param name="confirm">True for the confirming button, false for cancel (also closes a notice, like Esc).</param>
  /// <returns>Why it was refused: no dialog is open, or another one. Null when it was done.</returns>
  string? AnswerDialog(int id, bool confirm);

  /// <summary>
  /// Opens the main menu on a page.
  /// </summary>
  /// <param name="page">Page; not <see cref="EnMenuPage.Closed"/>.</param>
  /// <returns>Why it was refused: the menu or a dialog is open already. Null when it was done.</returns>
  string? OpenMenu(EnMenuPage page);

  /// <summary>
  /// Closes the main menu with all its panels; options that were not applied are dropped.
  /// </summary>
  /// <returns>Why it was refused: it is not open, a dialog is above it, or a map is being read or written. Null when it was done.</returns>
  string? CloseMenu();

  /// <summary>
  /// Shows an overlay instead of the open one. Unlike its button, it does not close an overlay that is open already.
  /// </summary>
  /// <param name="overlay">Overlay; <see cref="EnOverlay.None"/> closes the open one.</param>
  void ShowOverlay(EnOverlay overlay);

  /// <summary>
  /// Finds the control of the level graph.
  /// </summary>
  /// <returns>Control; null while the level information overlay is not shown.</returns>
  IGraphViewControl? FindGraphView();
}
