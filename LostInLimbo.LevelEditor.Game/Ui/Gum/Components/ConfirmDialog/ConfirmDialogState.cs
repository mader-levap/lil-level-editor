using System;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;

/// <summary>
/// State of a yes/no confirmation dialog: whether it is open, what it asks, and the action run on confirmation. It can
/// also show a notice, which has only an OK button. Messages may hold Gum BBCode tags (see <see cref="DialogMarkup"/>).
/// Engine-free, so the rules are unit-testable; <see cref="GumConfirmDialog"/> draws it.
/// </summary>
/// <remarks>
/// Rules: opening while open replaces the question (the old action is dropped); confirming closes the dialog first and
/// then runs the action once; cancelling closes it without running anything; both do nothing while closed.
/// </remarks>
public sealed class ConfirmDialogState
{
  /// <summary>Text of a notice's only button.</summary>
  public const string NoticeConfirmText = "OK";

  /// <summary>Action run on confirmation; null while closed.</summary>
  private Action? _onConfirm;

  /// <summary>Raised after the dialog opened or closed.</summary>
  public event EventHandler? Changed;

  /// <summary>Gets whether the dialog is open.</summary>
  public bool IsOpen { get; private set; }

  /// <summary>Gets the number of the dialog opened last; every opening has its own, so callers can tell dialogs apart.</summary>
  public int Id { get; private set; }

  /// <summary>Gets the dialog title; empty while closed.</summary>
  public string Title { get; private set; } = string.Empty;

  /// <summary>Gets the question; empty while closed.</summary>
  public string Message { get; private set; } = string.Empty;

  /// <summary>Gets the text of the confirming button; empty while closed.</summary>
  public string ConfirmText { get; private set; } = string.Empty;

  /// <summary>Gets whether the dialog offers to cancel: true for a question, false for a notice and while closed.</summary>
  public bool HasCancel { get; private set; }

  /// <summary>Gets the width of the message; normal while closed.</summary>
  public EnDialogWidth Width { get; private set; }

  /// <summary>Gets the icon before the title; none while closed.</summary>
  public EnDialogIcon Icon { get; private set; }

  /// <summary>Gets the detail shown after the message (for example the reason of a failure); empty when none.</summary>
  public string Detail { get; private set; } = string.Empty;

  /// <summary>
  /// Opens the dialog with a question, replacing an open one.
  /// </summary>
  /// <param name="title">Dialog title.</param>
  /// <param name="message">Question.</param>
  /// <param name="confirmText">Text of the confirming button (for example "Delete").</param>
  /// <param name="onConfirm">Action run once when the user confirms.</param>
  /// <param name="width">Width of the message.</param>
  /// <param name="icon">Icon before the title; questions inform by default.</param>
  /// <param name="detail">Detail shown after the message; null or blank for none.</param>
  /// <exception cref="ArgumentException">A text is null, empty or whitespace.</exception>
  /// <exception cref="ArgumentNullException"><paramref name="onConfirm"/> is null.</exception>
  public void Open(string title, string message, string confirmText, Action onConfirm,
                   EnDialogWidth width = EnDialogWidth.Normal, EnDialogIcon icon = EnDialogIcon.Information,
                   string? detail = null) =>
    Show(title, message, confirmText, onConfirm, hasCancel: true, width, icon, detail);

  /// <summary>
  /// Opens the dialog with a notice the user can only close, replacing an open dialog.
  /// </summary>
  /// <param name="title">Dialog title.</param>
  /// <param name="message">Notice.</param>
  /// <param name="width">Width of the message.</param>
  /// <param name="icon">Icon before the title; notices warn by default.</param>
  /// <param name="detail">Detail shown after the message; null or blank for none.</param>
  /// <exception cref="ArgumentException">A text is null, empty or whitespace.</exception>
  public void OpenNotice(string title, string message, EnDialogWidth width = EnDialogWidth.Normal,
                         EnDialogIcon icon = EnDialogIcon.Warning, string? detail = null) =>
    Show(title, message, NoticeConfirmText, () => { }, hasCancel: false, width, icon, detail);

  /// <summary>
  /// Opens the dialog.
  /// </summary>
  /// <param name="title">Dialog title.</param>
  /// <param name="message">Question or notice.</param>
  /// <param name="confirmText">Text of the confirming button.</param>
  /// <param name="onConfirm">Action run once when the user confirms.</param>
  /// <param name="hasCancel">Whether the dialog offers to cancel.</param>
  /// <param name="width">Width of the message.</param>
  /// <param name="icon">Icon before the title.</param>
  /// <param name="detail">Detail shown after the message; null or blank for none.</param>
  private void Show(string title, string message, string confirmText, Action onConfirm, bool hasCancel, EnDialogWidth width,
                    EnDialogIcon icon, string? detail)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(title);
    ArgumentException.ThrowIfNullOrWhiteSpace(message);
    ArgumentException.ThrowIfNullOrWhiteSpace(confirmText);
    _onConfirm = onConfirm ?? throw new ArgumentNullException(nameof(onConfirm));

    Id++;
    Title = title;
    Message = message;
    ConfirmText = confirmText;
    HasCancel = hasCancel;
    Width = width;
    Icon = icon;
    Detail = detail?.Trim() ?? string.Empty;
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
    HasCancel = false;
    Width = EnDialogWidth.Normal;
    Icon = EnDialogIcon.None;
    Detail = string.Empty;
    IsOpen = false;
    Changed?.Invoke(this, EventArgs.Empty);
  }
}
