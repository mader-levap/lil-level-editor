using System;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;

/// <summary>
/// State of a yes/no confirmation dialog: whether it is open, what it asks, and the action run on confirmation.
/// Engine-free, so the rules are unit-testable; <see cref="GumConfirmDialog"/> draws it.
/// </summary>
/// <remarks>
/// Rules: opening while open replaces the question (the old action is dropped); confirming closes the dialog first and
/// then runs the action once; cancelling closes it without running anything; both do nothing while closed.
/// </remarks>
public sealed class ConfirmDialogState
{
  /// <summary>Action run on confirmation; null while closed.</summary>
  private Action? _onConfirm;

  /// <summary>Raised after the dialog opened or closed.</summary>
  public event EventHandler? Changed;

  /// <summary>Gets whether the dialog is open.</summary>
  public bool IsOpen { get; private set; }

  /// <summary>Gets the dialog title; empty while closed.</summary>
  public string Title { get; private set; } = string.Empty;

  /// <summary>Gets the question; empty while closed.</summary>
  public string Message { get; private set; } = string.Empty;

  /// <summary>Gets the text of the confirming button; empty while closed.</summary>
  public string ConfirmText { get; private set; } = string.Empty;

  /// <summary>
  /// Opens the dialog with a question, replacing an open one.
  /// </summary>
  /// <param name="title">Dialog title.</param>
  /// <param name="message">Question.</param>
  /// <param name="confirmText">Text of the confirming button (for example "Delete").</param>
  /// <param name="onConfirm">Action run once when the user confirms.</param>
  /// <exception cref="ArgumentException">A text is null, empty or whitespace.</exception>
  /// <exception cref="ArgumentNullException"><paramref name="onConfirm"/> is null.</exception>
  public void Open(string title, string message, string confirmText, Action onConfirm)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(title);
    ArgumentException.ThrowIfNullOrWhiteSpace(message);
    ArgumentException.ThrowIfNullOrWhiteSpace(confirmText);
    _onConfirm = onConfirm ?? throw new ArgumentNullException(nameof(onConfirm));

    Title = title;
    Message = message;
    ConfirmText = confirmText;
    IsOpen = true;
    Changed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>
  /// Confirms: closes the dialog, then runs its action. Does nothing while closed.
  /// </summary>
  public void Confirm()
  {
    if (!IsOpen) return;
    Action? action = _onConfirm;
    Close();
    action?.Invoke();
  }

  /// <summary>
  /// Cancels: closes the dialog without running its action. Does nothing while closed.
  /// </summary>
  public void Cancel()
  {
    if (IsOpen) Close();
  }

  /// <summary>
  /// Closes the dialog and forgets its question and action.
  /// </summary>
  private void Close()
  {
    _onConfirm = null;
    Title = string.Empty;
    Message = string.Empty;
    ConfirmText = string.Empty;
    IsOpen = false;
    Changed?.Invoke(this, EventArgs.Empty);
  }
}
