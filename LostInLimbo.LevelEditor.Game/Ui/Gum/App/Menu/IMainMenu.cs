namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu;

/// <summary>
/// Page the main menu shows.
/// </summary>
public enum EnMenuPage
{
  /// <summary>The menu is closed.</summary>
  Closed,

  /// <summary>The menu's own buttons.</summary>
  Main,

  /// <summary>Options panel.</summary>
  Options,

  /// <summary>Maps panel.</summary>
  Maps,
}

/// <summary>
/// The main menu as other parts of the editor see it.
/// </summary>
public interface IMainMenu
{
  /// <summary>Gets the page shown.</summary>
  EnMenuPage Page { get; }

  /// <summary>Gets whether a map is being imported or exported; the menu must stay open until it is done.</summary>
  bool IsBusy { get; }

  /// <summary>
  /// Opens the menu on a page. Does nothing when it is open already.
  /// </summary>
  /// <param name="page">Page; not <see cref="EnMenuPage.Closed"/>.</param>
  /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="page"/> is <see cref="EnMenuPage.Closed"/>.</exception>
  void Open(EnMenuPage page);

  /// <summary>
  /// Closes the menu and its panels. Does nothing when it is closed.
  /// </summary>
  void Close();
}
