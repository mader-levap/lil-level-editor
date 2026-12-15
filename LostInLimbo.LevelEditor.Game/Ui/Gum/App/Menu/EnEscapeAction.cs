namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu;

/// <summary>
/// What the Esc key does in the current UI state (see <see cref="EscapeKeyRouter"/>).
/// </summary>
public enum EnEscapeAction
{
  /// <summary>Nothing happens.</summary>
  None = 0,

  /// <summary>The open main menu goes back one level: an open sub-panel (Options) is cancelled, otherwise the menu closes.</summary>
  MenuBack,

  /// <summary>The open overlay is closed.</summary>
  CloseOverlay,

  /// <summary>The main menu is opened.</summary>
  OpenMenu,

  /// <summary>The playing machinima is stopped (the UI is hidden meanwhile, so nothing else reacts).</summary>
  StopMachinima,

  /// <summary>The open confirmation dialog is cancelled.</summary>
  CancelDialog,

  /// <summary>The open toolbar dropdown (debug overlay parts) is closed.</summary>
  CloseDropDown,
}
