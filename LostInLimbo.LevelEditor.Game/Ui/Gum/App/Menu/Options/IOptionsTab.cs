using Gum.Forms.Controls;
using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

/// <summary>
/// One tab of the Options panel. Each tab edits its own section of <see cref="DatOptions"/>; the
/// edits stay in its controls until the panel applies them.
/// </summary>
/// <remarks>To add a tab, implement this interface and add the tab to <c>GumOptionsPanel</c>'s tab list.</remarks>
public interface IOptionsTab
{
  /// <summary>Text of the tab header.</summary>
  string Header { get; }

  /// <summary>
  /// Creates the tab content. Called once, when the panel is built.
  /// </summary>
  /// <returns>Content shown in the tab page.</returns>
  FrameworkElement Build();

  /// <summary>
  /// Shows the given options in the tab's controls.
  /// </summary>
  /// <param name="options">Options to show.</param>
  void Load(DatOptions options);

  /// <summary>
  /// Writes what the tab's controls show into a copy of the given options.
  /// </summary>
  /// <param name="options">Options to start from.</param>
  /// <returns><paramref name="options"/> with this tab's section replaced.</returns>
  DatOptions Store(DatOptions options);

  /// <summary>
  /// Releases keyboard focus and closes popups held by the tab's controls (the panel is being hidden).
  /// </summary>
  void ReleaseInput();
}
