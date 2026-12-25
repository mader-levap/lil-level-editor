using System;
using System.Collections.Generic;
using System.Linq;
using Gum.Forms.Controls;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Dropdown with exactly one choice (realizers): looks like the open list of a combo box, one row per option with the
/// current one filled.
/// </summary>
/// <remarks>
/// It does not close itself: whoever gets the pick decides (see <see cref="GumViewToolbar"/>).
/// </remarks>
public sealed class GumChoiceListPanel : GumDropDownPanel
{
  /// <summary>Width of the list, in pixels.</summary>
  private const float ListWidth = 220;

  /// <summary>Gives the options, from top to bottom.</summary>
  private readonly Func<IReadOnlyList<string>> _getOptions;

  /// <summary>Options in the list, from top to bottom; empty until first opened.</summary>
  private IReadOnlyList<string> _options = [];

  /// <summary>Gives the current option.</summary>
  private readonly Func<string> _current;

  /// <summary>Called with the option the user clicked, also when it is the current one.</summary>
  private readonly Action<string> _picked;

  /// <summary>List of the options; null until built.</summary>
  private ListBox? _list;

  /// <summary>Row that was the current option when last looked at; -1 for none.</summary>
  private int _shownIndex = -1;

  /// <summary>
  /// Creates the panel. Call <see cref="GumDropDownPanel.Build"/> to create its visuals.
  /// </summary>
  /// <param name="options">Gives the options, from top to bottom; asked every frame while the dropdown is open.</param>
  /// <param name="current">Gives the current option; asked every frame while the dropdown is open.</param>
  /// <param name="picked">Called with the option the user clicked, also when it is the current one.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public GumChoiceListPanel(Func<IReadOnlyList<string>> options, Func<string> current, Action<string> picked)
  {
    _getOptions = options ?? throw new ArgumentNullException(nameof(options));
    _current = current ?? throw new ArgumentNullException(nameof(current));
    _picked = picked ?? throw new ArgumentNullException(nameof(picked));
  }

  /// <inheritdoc />
  protected override GraphicalUiElement CreateRoot()
  {
    _list = GumUiFactory.CreateDropDownList(ListWidth);
    // Not SelectionChanged: Gum raises that when a row is pressed, and also when the selection is set from code.
    _list.ItemClicked += (_, _) => OnItemClicked();
    return _list.Visual;
  }

  /// <inheritdoc />
  protected override void OnOpened()
  {
    if (_list == null) return;

    ShowOptions();
    // Set on every opening: pressing a row and letting go elsewhere selects it in the list without picking it.
    _shownIndex = IndexOfCurrent();
    _list.SelectedIndex = _shownIndex;
    GumUiFactory.PrepareShownDropDownList(_list);
  }

  /// <inheritdoc />
  public override void Refresh()
  {
    bool hasNewOptions = ShowOptions();
    // Only when the option changed elsewhere: a row the user is pressing right now is selected already, but not picked yet.
    int current = IndexOfCurrent();
    if (_list == null || (current == _shownIndex && !hasNewOptions)) return;
    _shownIndex = current;
    _list.SelectedIndex = current;
  }

  /// <inheritdoc />
  protected override void OnClosed()
  {
    if (_list != null) _list.IsFocused = false; // a focused list would take the keyboard from the camera
  }

  /// <summary>
  /// Fills the list with the options when they changed.
  /// </summary>
  /// <returns>True when they did.</returns>
  private bool ShowOptions()
  {
    IReadOnlyList<string> options = _getOptions();
    if (_list == null || options.SequenceEqual(_options)) return false;
    _options = options;
    _list.Items.Clear();
    foreach (string option in options) _list.Items.Add(option);
    return true;
  }

  /// <summary>
  /// Finds the row of the current option.
  /// </summary>
  /// <returns>Index of the row; -1 (nothing selected) when the current option is not in the list.</returns>
  private int IndexOfCurrent()
  {
    string current = _current();
    for (int i = 0; i < _options.Count; i++)
    {
      if (_options[i] == current) return i;
    }
    return -1;
  }

  /// <summary>Reports the clicked row; Gum has selected it already.</summary>
  private void OnItemClicked()
  {
    int index = _list?.SelectedIndex ?? -1;
    if (index >= 0 && index < _options.Count) _picked(_options[index]);
  }
}
