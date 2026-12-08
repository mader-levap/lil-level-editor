namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu;

/// <summary>
/// What the Esc key does in the current UI state (see <see cref="EscapeKeyRouter"/>).
/// </summary>
public enum EnEscapeAction
{
  /// <summary>Nothing happens.</summary>
  None = 0,

  /// <summary>The open main menu is closed.</summary>
  CloseMenu,

  /// <summary>The open overlay is closed.</summary>
  CloseOverlay,

  /// <summary>The main menu is opened.</summary>
  OpenMenu,
}
