namespace LostInLimbo.LevelEditor.Ui.Gum.Common;

/// <summary>
/// Shared flag telling whether a modal UI (for example the main menu) is open. While it is,
/// everything outside the modal UI ignores input: gameplay keyboard (<c>GameInput</c>), the camera
/// and editor hotkeys. Gum UI behind the modal is blocked by Gum itself (its <c>ModalRoot</c>).
/// </summary>
/// <remarks>Plain and engine-free; one instance is registered as a game service.</remarks>
public sealed class UiModalState
{
  /// <summary>Whether a modal UI is open. Set by the modal UI when it opens and closes.</summary>
  public bool IsOpen { get; set; }
}
