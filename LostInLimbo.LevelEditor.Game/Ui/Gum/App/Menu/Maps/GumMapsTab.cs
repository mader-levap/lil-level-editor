using System;
using System.Collections.Generic;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Maps;

/// <summary>
/// Content of one tab of the Maps panel: directory box, directory view, file name box, action and Cancel buttons. Each
/// tab has its own controls (a Gum visual has one parent), both showing the shared <see cref="MapsPanelModel"/>.
/// </summary>
/// <remarks>
/// The directory box is committed on Enter and when it loses focus. Gum 2026.12 raises no event for that, so
/// <see cref="Update"/> watches the focus. Clicking the action button commits pending text first, whatever order Gum
/// reports the blur and the click in.
/// </remarks>
public sealed class GumMapsTab
{
  /// <summary>
  /// Intended width of the tab content, in pixels; sizes the tab control. The controls themselves stretch to the page,
  /// so the page's real width (the tab control's content area is inset) decides the layout.
  /// </summary>
  public const float ContentWidth = 696;

  /// <summary>Width of the row labels, in pixels.</summary>
  private const float LabelWidth = 90;

  /// <summary>Width of each button, in pixels.</summary>
  private const float ButtonWidth = 110;

  /// <summary>Spacing between rows and between controls of a row, in pixels.</summary>
  private const float Spacing = 8;

  /// <summary>Panel state.</summary>
  private readonly MapsPanelModel _model;

  /// <summary>Which tab this is.</summary>
  private readonly EnMapsTab _tab;

  /// <summary>Closes the panel (Cancel button).</summary>
  private readonly Action _cancel;

  /// <summary>Directory box; null until built.</summary>
  private TextBox? _directoryBox;

  /// <summary>Directory view; null until built.</summary>
  private ListBox? _list;

  /// <summary>File name box; null until built.</summary>
  private TextBox? _nameBox;

  /// <summary>Import or Export button; null until built.</summary>
  private Button? _actionButton;

  /// <summary>Cancel button; null until built.</summary>
  private Button? _cancelButton;

  /// <summary>Model version shown; -1 forces a sync.</summary>
  private int _shownVersion = -1;

  /// <summary>Rows shown in the view (the model's at the last sync).</summary>
  private IReadOnlyList<MapsEntry> _shownEntries = [];

  /// <summary>
  /// Whether code is taking focus from the directory box (Enter, hiding); its <c>LostFocus</c> must then not commit.
  /// </summary>
  private bool _unfocusingByCode;

  /// <summary>Row clicked and not yet acted on (acted on in <see cref="Update"/>, outside Gum's event); -1 when none.</summary>
  private int _clickedRow = -1;

  /// <summary>Whether text is being set from code (its change events must not reach the model).</summary>
  private bool _syncing;

  /// <summary>
  /// Creates the tab. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="model">Panel state.</param>
  /// <param name="tab">Which tab this is.</param>
  /// <param name="cancel">Closes the panel.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public GumMapsTab(MapsPanelModel model, EnMapsTab tab, Action cancel)
  {
    _model = model ?? throw new ArgumentNullException(nameof(model));
    _tab = tab;
    _cancel = cancel ?? throw new ArgumentNullException(nameof(cancel));
  }

  /// <summary>Gets the header text.</summary>
  public string Header => _tab.ToString();

  /// <summary>
  /// Creates the tab content.
  /// </summary>
  /// <returns>Content.</returns>
  /// <exception cref="InvalidOperationException">The tab was already built.</exception>
  public StackPanel Build()
  {
    if (_list != null) throw new InvalidOperationException("Maps tab was already built.");

    // Every row fills the stack's width, and the list takes the height the other rows leave; the stack's size is set
    // by the panel (page size minus padding).
    var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = Spacing };

    _directoryBox = new TextBox { Placeholder = "Directory" };
    _directoryBox.EditCommitted += (_, _) => CommitDirectory(byFocusLoss: false);
    _directoryBox.LostFocus += (_, _) => OnDirectoryBoxLostFocus();
    stack.AddChild(CreateStretchedFormRow("Directory:", _directoryBox));

    _list = new ListBox
    {
      Width = 0,
      WidthUnits = DimensionUnitType.RelativeToParent,
      Height = 1, // the height the directory and name rows leave
      HeightUnits = DimensionUnitType.Ratio,
    };
    if (_list.Visual is ListBoxVisual { VerticalScrollBarInstance.FormsControl: ScrollBar scrollBar })
      GumScrollBarSizing.ApplyThickness(scrollBar);
    _list.ItemClicked += (_, _) => OnRowClicked();
    stack.AddChild(_list);

    _nameBox = new TextBox { IsReadOnly = _tab == EnMapsTab.Import };
    _nameBox.TextChanged += (_, _) => OnNameChanged();
    var bottom = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Spacing };
    StretchWidth(bottom);
    StackPanel nameRow = CreateStretchedFormRow("File name:", _nameBox);
    nameRow.Width = 1; // takes what the buttons leave
    nameRow.WidthUnits = DimensionUnitType.Ratio;
    nameRow.Anchor(Anchor.CenterVertically); // the buttons are taller: center the row between them
    bottom.AddChild(nameRow);
    _actionButton = CreateButton(Header, OnActionClicked);
    _actionButton.Anchor(Anchor.CenterVertically);
    bottom.AddChild(_actionButton);
    _cancelButton = CreateButton("Cancel", _cancel);
    _cancelButton.Anchor(Anchor.CenterVertically);
    bottom.AddChild(_cancelButton);
    stack.AddChild(bottom);

    return stack;
  }

  /// <summary>
  /// Creates a form row that fills its parent's width: the label keeps <see cref="LabelWidth"/>, the control takes the rest.
  /// </summary>
  /// <param name="labelText">Label text.</param>
  /// <param name="control">Control after the label.</param>
  /// <returns>Row.</returns>
  private static StackPanel CreateStretchedFormRow(string labelText, FrameworkElement control)
  {
    StackPanel row = GumUiFactory.CreateFormRow(labelText, control, LabelWidth);
    StretchWidth(row);
    control.Width = 1; // the space the label leaves
    control.WidthUnits = DimensionUnitType.Ratio;
    return row;
  }

  /// <summary>
  /// Makes an element exactly as wide as its parent.
  /// </summary>
  /// <param name="element">Element.</param>
  private static void StretchWidth(FrameworkElement element)
  {
    element.Width = 0;
    element.WidthUnits = DimensionUnitType.RelativeToParent;
  }

  /// <summary>
  /// Follows the model: acts on a clicked row, shows changes and enables the buttons. Call every frame while this tab is
  /// shown.
  /// </summary>
  public void Update()
  {
    if (_directoryBox == null) return;

    if (_clickedRow >= 0)
    {
      int row = _clickedRow;
      _clickedRow = -1;
      _model.Activate(row);
    }

    if (_shownVersion != _model.Version) Sync();
    SetEnabled(_actionButton, _model.CanAct);
    SetEnabled(_cancelButton, !_model.IsBusy);
  }

  /// <summary>
  /// Shows the model again at the next update (the tab is being shown).
  /// </summary>
  public void Invalidate() => _shownVersion = -1;

  /// <summary>
  /// Releases keyboard focus (the panel is being hidden). The model is closed first, so this commits nothing.
  /// </summary>
  public void ReleaseInput()
  {
    UnfocusDirectoryBox();
    if (_nameBox != null) _nameBox.IsFocused = false;
    if (_list != null) _list.IsFocused = false;
    _clickedRow = -1;
  }

  /// <summary>
  /// Commits the directory box when the user leaves it (clicking elsewhere). Focus taken by code commits nothing.
  /// </summary>
  private void OnDirectoryBoxLostFocus()
  {
    if (!_unfocusingByCode) CommitDirectory(byFocusLoss: true);
  }

  /// <summary>
  /// Takes focus from the directory box without committing it.
  /// </summary>
  private void UnfocusDirectoryBox()
  {
    if (_directoryBox is not { IsFocused: true }) return;
    _unfocusingByCode = true;
    try
    {
      _directoryBox.IsFocused = false;
    }
    finally
    {
      _unfocusingByCode = false;
    }
  }

  /// <summary>
  /// Commits the directory box, then shows the directory in use at once. The box then matches the model, so a second
  /// commit of the same leave (the box's <c>LostFocus</c> and the action button's click, in either order) changes nothing.
  /// </summary>
  /// <param name="byFocusLoss">Whether the box was left (see <see cref="MapsPanelModel.CommitDirectory"/>).</param>
  private void CommitDirectory(bool byFocusLoss)
  {
    if (_directoryBox == null) return;
    _model.CommitDirectory(_directoryBox.Text, byFocusLoss);
    if (!byFocusLoss) UnfocusDirectoryBox(); // Enter ends typing
    SetDirectoryText(_model.Directory ?? string.Empty);
  }

  /// <summary>
  /// Puts text into the directory box without it counting as typing.
  /// </summary>
  /// <param name="text">Text.</param>
  private void SetDirectoryText(string text)
  {
    if (_directoryBox == null || _directoryBox.Text == text) return;
    _syncing = true;
    try
    {
      _directoryBox.Text = text;
    }
    finally
    {
      _syncing = false;
    }
  }

  /// <summary>
  /// Notes a clicked row; it is acted on in the next update, because acting rebuilds the rows Gum is still handling.
  /// </summary>
  private void OnRowClicked()
  {
    if (_list == null) return;
    _clickedRow = _list.SelectedIndex;
    _list.IsFocused = false; // a focused list would take the keyboard
  }

  /// <summary>
  /// Forwards the typed export name.
  /// </summary>
  private void OnNameChanged()
  {
    if (_syncing || _tab != EnMapsTab.Export || _nameBox == null) return;
    _model.ExportName = _nameBox.Text ?? string.Empty;
  }

  /// <summary>
  /// Runs the tab's action, after committing a directory still being typed.
  /// </summary>
  private void OnActionClicked()
  {
    if (_directoryBox != null && !string.Equals(_directoryBox.Text, _model.Directory, StringComparison.Ordinal))
      CommitDirectory(byFocusLoss: true);
    if (_tab == EnMapsTab.Import) _model.Import();
    else _model.Export();
  }

  /// <summary>
  /// Shows the model: directory, rows, marked row and file name.
  /// </summary>
  private void Sync()
  {
    if (_list == null || _directoryBox == null || _nameBox == null) return;
    _shownVersion = _model.Version;
    _syncing = true;
    try
    {
      if (!_directoryBox.IsFocused) _directoryBox.Text = _model.Directory ?? string.Empty;

      if (!ReferenceEquals(_shownEntries, _model.Entries))
      {
        _shownEntries = _model.Entries;
        _list.Items.Clear();
        foreach (MapsEntry entry in _shownEntries) _list.Items.Add(entry.Text);
        for (int i = 0; i < _shownEntries.Count && i < _list.ListBoxItems.Count; i++)
        {
          if (_shownEntries[i].Kind != EnMapsEntryKind.File && _list.ListBoxItems[i].Visual is ListBoxItemVisual itemVisual)
            itemVisual.ForegroundColor = EditorTheme.ToSkColor(EditorTheme.Palette.TextMuted);
        }
      }

      string? marked = _model.MarkedFile;
      int markedIndex = -1;
      for (int i = 0; i < _shownEntries.Count; i++)
      {
        if (_shownEntries[i].Kind == EnMapsEntryKind.File
            && string.Equals(_shownEntries[i].Name, marked, StringComparison.OrdinalIgnoreCase)) markedIndex = i;
      }
      if (_list.SelectedIndex != markedIndex) _list.SelectedIndex = markedIndex;

      string name = _tab == EnMapsTab.Import
        ? (_model.SelectedFile == null ? string.Empty : Services.Maps.MapFileName.WithoutExtension(_model.SelectedFile))
        : _model.ExportName;
      if (!_nameBox.IsFocused && _nameBox.Text != name) _nameBox.Text = name;
    }
    finally
    {
      _syncing = false;
    }
  }

  /// <summary>
  /// Sets a button's enabled state when it differs.
  /// </summary>
  /// <param name="button">Button; null does nothing.</param>
  /// <param name="enabled">Enabled state.</param>
  private static void SetEnabled(Button? button, bool enabled)
  {
    if (button != null && button.IsEnabled != enabled) button.IsEnabled = enabled;
  }

  /// <summary>
  /// Creates a button with a fixed width.
  /// </summary>
  /// <param name="text">Button text.</param>
  /// <param name="onClick">Action run on click.</param>
  /// <returns>Button.</returns>
  private static Button CreateButton(string text, Action onClick)
  {
    var button = new Button { Text = text, Width = ButtonWidth, WidthUnits = DimensionUnitType.Absolute };
    button.Click += (_, _) => onClick();
    return button;
  }
}
