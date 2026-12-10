using System;
using System.Collections.Generic;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.App.View;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Machinima;

/// <summary>
/// Gum Machinima overlay: a card next to the editor toolbar listing the animation files of the machinima library, with
/// details of the selected one and actions to play, delete (after confirmation) and rescan.
/// </summary>
/// <remarks>
/// <para>
/// The selection is the library's (<see cref="MchLibrary.SelectedFileName"/>): F12 plays it, and it is saved with the
/// settings. Clicking the selected row again deselects it. The list follows <see cref="MchLibrary.Changed"/>; texts and
/// enabled states come from
/// <see cref="MchLibraryPanelModel"/>. Showing the overlay rescans the folder, so files added meanwhile appear.
/// </para>
/// <para>
/// The list never keeps keyboard focus: Gum would treat a focused list as list navigation and take the keyboard from
/// the camera (see <see cref="GumFocus"/>).
/// </para>
/// </remarks>
public sealed class GumMachinimaPanel : IOverlayView, IDisposable
{
  /// <summary>Title of the card.</summary>
  private const string Title = "Machinima";

  /// <summary>Distance of the card from the window edge and the view toolbar, in pixels (as the level generation panel).</summary>
  private const float Margin = 5;

  /// <summary>Gap between the editor toolbar and the card, in pixels (as the level generation panel).</summary>
  private const float ToolbarGap = 10;

  /// <summary>Padding inside the card, in pixels.</summary>
  private const float PanelPadding = 10;

  /// <summary>Vertical spacing between the card's parts, in pixels.</summary>
  private const float ItemSpacing = 8;

  /// <summary>Width of the whole card, padding included, in pixels.</summary>
  private const float PanelWidth = 520;

  /// <summary>Width of the card's content (the card without its padding), in pixels.</summary>
  private const float ContentWidth = PanelWidth - 2 * PanelPadding;

  /// <summary>Height of the animation list, in pixels.</summary>
  private const float ListHeight = 220;

  /// <summary>Width of the detail labels, in pixels.</summary>
  private const float DetailLabelWidth = 110;

  /// <summary>Horizontal spacing between the action buttons, in pixels.</summary>
  private const float ButtonSpacing = 6;

  /// <summary>Width of each action button, in pixels.</summary>
  private const float ButtonWidth = 100;

  /// <summary>Trailing folders of the library path shown in the folder line.</summary>
  private const int ShownPathSegments = 3;

  /// <summary>Animation files and selection.</summary>
  private readonly MchLibrary _library;

  /// <summary>Playback requests (Play button).</summary>
  private readonly MchPlaybackState _playback;

  /// <summary>Confirmation asked before deleting.</summary>
  private readonly GumConfirmDialog _confirmDialog;

  /// <summary>Entries currently in the list (the library's list at the last sync).</summary>
  private IReadOnlyList<MchLibraryEntry> _shownEntries = [];

  /// <summary>Whether the list selection is being set from code (its change must not reach the library again).</summary>
  private bool _syncing;

  /// <summary>Whether the user changed the list selection since the last press on a row (set by the selection event).</summary>
  private bool _selectionChangedSincePress;

  /// <summary>Whether the current press on a row selected it (it was not selected before the press).</summary>
  private bool _pressSelectedRow;

  /// <summary>Overlay root; null until built.</summary>
  private ContainerRuntime? _root;

  /// <summary>Animation list; null until built.</summary>
  private ListBox? _list;

  /// <summary>Text shown when the library is empty; null until built.</summary>
  private Label? _emptyText;

  /// <summary>Detail rows and their value labels; null until built.</summary>
  private DetailRow? _fileRow, _descriptionRow, _lengthRow, _tracksRow, _problemRow;

  /// <summary>Action buttons; null until built.</summary>
  private Button? _playButton, _deleteButton;

  /// <summary>
  /// Creates the panel. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="library">Animation files and selection.</param>
  /// <param name="playback">Playback requests.</param>
  /// <param name="confirmDialog">Confirmation dialog used before deleting.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public GumMachinimaPanel(MchLibrary library, MchPlaybackState playback, GumConfirmDialog confirmDialog)
  {
    _library = library ?? throw new ArgumentNullException(nameof(library));
    _playback = playback ?? throw new ArgumentNullException(nameof(playback));
    _confirmDialog = confirmDialog ?? throw new ArgumentNullException(nameof(confirmDialog));
  }

  /// <summary>
  /// Builds the overlay (hidden) and adds it to the Gum root.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">The panel was already built.</exception>
  public void Build()
  {
    if (_root != null) throw new InvalidOperationException("Machinima panel was already built.");

    ContainerRuntime card = GumUiFactory.CreatePanel();
    card.Visible = false;
    card.X = Margin + GumUiFactory.IconButtonSize + ToolbarGap;
    card.Y = GumViewToolbar.Bottom + Margin;
    card.Width = PanelPadding; // right padding added to the children's extent
    card.WidthUnits = DimensionUnitType.RelativeToChildren;
    card.Height = PanelPadding; // bottom padding added to the children's extent
    card.HeightUnits = DimensionUnitType.RelativeToChildren;

    var stack = new StackPanel
    {
      Orientation = Orientation.Vertical,
      X = PanelPadding,
      Y = PanelPadding,
      Spacing = ItemSpacing,
    };

    stack.AddChild(GumUiFactory.CreateTitleLabel(Title));
    stack.AddChild(GumUiFactory.CreateWrappedLabel(
      "Folder: " + MchLibraryPanelModel.ShortenPath(_library.FolderPath, ShownPathSegments), EditorTheme.Palette.TextMuted, ContentWidth));

    _list = CreateList();
    stack.AddChild(_list);
    _emptyText = GumUiFactory.CreateWrappedLabel(MchLibraryPanelModel.EmptyLibraryText, EditorTheme.Palette.TextMuted, ContentWidth);
    stack.AddChild(_emptyText);

    stack.AddChild(CreateButtons());

    _fileRow = new DetailRow(stack, "File");
    _descriptionRow = new DetailRow(stack, "Description");
    _lengthRow = new DetailRow(stack, "Length");
    _tracksRow = new DetailRow(stack, "Tracks");
    _problemRow = new DetailRow(stack, "Problem");
    GumUiFactory.ApplyTextColor(_problemRow.Value, EditorTheme.Palette.Danger);


    card.AddChild(stack.Visual);
    card.AddToRoot();
    _root = card;

    _library.Changed += OnLibraryChanged;
    Sync();
  }

  /// <inheritdoc />
  public void SetVisible(bool visible)
  {
    if (_root == null) return;
    if (!visible) ReleaseListFocus(); // an invisible list must not keep the keyboard
    _root.Visible = visible;
    if (visible) _library.Rescan(); // files may have changed meanwhile; Changed syncs the list
  }

  /// <summary>
  /// Stops following the library.
  /// </summary>
  public void Dispose()
  {
    _library.Changed -= OnLibraryChanged;
  }

  #region Building

  /// <summary>
  /// Creates the animation list: fixed size, editor scroll bar, selection forwarded to the library.
  /// </summary>
  /// <returns>List box.</returns>
  private ListBox CreateList()
  {
    var list = new ListBox
    {
      Width = ContentWidth,
      WidthUnits = DimensionUnitType.Absolute,
      Height = ListHeight,
      HeightUnits = DimensionUnitType.Absolute,
    };
    if (list.Visual is ListBoxVisual { VerticalScrollBarInstance.FormsControl: ScrollBar scrollBar })
      GumScrollBarSizing.ApplyThickness(scrollBar);

    list.SelectionChanged += (_, _) => OnListSelectionChanged();
    list.ItemPushed += (_, _) => OnListItemPushed();
    list.ItemClicked += (_, _) => OnListItemClicked();
    return list;
  }

  /// <summary>
  /// Creates the row of action buttons: Play, Delete, Refresh.
  /// </summary>
  /// <returns>Horizontal stack panel.</returns>
  private StackPanel CreateButtons()
  {
    var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = ButtonSpacing };

    _playButton = CreateButton("Play", OnPlayClicked);
    buttons.AddChild(_playButton);
    _deleteButton = CreateButton("Delete…", OnDeleteClicked);
    buttons.AddChild(_deleteButton);
    buttons.AddChild(CreateButton("Refresh", _library.Rescan));
    return buttons;
  }

  /// <summary>
  /// Creates one action button with a fixed width.
  /// </summary>
  /// <param name="text">Button text.</param>
  /// <param name="onClick">Action run on click.</param>
  /// <returns>Button.</returns>
  private static Button CreateButton(string text, Action onClick)
  {
    var button = new Button
    {
      Text = text,
      Width = ButtonWidth,
      WidthUnits = DimensionUnitType.Absolute,
    };
    button.Click += (_, _) => onClick();
    return button;
  }

  #endregion

  #region Actions

  /// <summary>
  /// Asks the player to play the selected animation; the UI hides by itself while it plays.
  /// </summary>
  private void OnPlayClicked()
  {
    if (_library.TryGetSelected(out var animation)) _playback.RequestPlay(animation);
  }

  /// <summary>
  /// Asks for confirmation, then deletes the selected file.
  /// </summary>
  private void OnDeleteClicked()
  {
    if (_library.SelectedEntry is not { } entry) return;
    string fileName = entry.FileName;
    _confirmDialog.Open(
      MchLibraryPanelModel.DeleteTitle, MchLibraryPanelModel.DeleteMessage(entry), MchLibraryPanelModel.DeleteConfirmText,
      () => _library.Delete(fileName));
  }

  /// <summary>
  /// Forwards a selection made in the list to the library, noting whether it really changed.
  /// </summary>
  /// <remarks>
  /// Gum raises the selection event on every press of a row, also of the row already selected (its single-select path
  /// always reports the pressed row as added), so only a change of the library's selection counts as selecting.
  /// </remarks>
  private void OnListSelectionChanged()
  {
    if (_syncing || _list == null) return;
    int index = _list.SelectedIndex;
    string? fileName = index >= 0 && index < _shownEntries.Count ? _shownEntries[index].FileName : null;
    _selectionChangedSincePress |= !string.Equals(fileName, _library.SelectedFileName, StringComparison.OrdinalIgnoreCase);
    _library.Select(fileName);
  }

  /// <summary>
  /// Notes whether this press selected the row. With the mouse, Gum selects a row when it is pressed, before raising
  /// the push event, so a selection change seen since the last press belongs to this press.
  /// </summary>
  private void OnListItemPushed()
  {
    _pressSelectedRow = _selectionChangedSincePress;
    _selectionChangedSincePress = false;
  }

  /// <summary>
  /// Finishes a click on a row: a click on the row that was already selected deselects it. Gum selects on click
  /// instead of press for touch input, before raising the click event; that counts as selecting too.
  /// </summary>
  private void OnListItemClicked()
  {
    bool clickSelectedRow = _pressSelectedRow || _selectionChangedSincePress;
    _pressSelectedRow = false;
    _selectionChangedSincePress = false;
    ReleaseListFocus();
    if (!clickSelectedRow) _library.Select(null);
  }

  /// <summary>
  /// Removes keyboard focus from the list, so camera keys keep working after a click.
  /// </summary>
  private void ReleaseListFocus()
  {
    if (_list != null) _list.IsFocused = false;
  }

  #endregion

  #region Sync

  /// <summary>
  /// Follows library changes (scan, selection).
  /// </summary>
  /// <param name="sender">Library.</param>
  /// <param name="e">Event data.</param>
  private void OnLibraryChanged(object? sender, EventArgs e) => Sync();

  /// <summary>
  /// Shows the library: list rows (rebuilt only when the entries changed), the selection, details and actions.
  /// </summary>
  private void Sync()
  {
    if (_list == null) return;

    _syncing = true;
    try
    {
      if (!ReferenceEquals(_shownEntries, _library.Entries)) RebuildRows();

      int selectedIndex = -1;
      for (int i = 0; i < _shownEntries.Count; i++)
      {
        if (string.Equals(_shownEntries[i].FileName, _library.SelectedFileName, StringComparison.OrdinalIgnoreCase)) selectedIndex = i;
      }
      if (_list.SelectedIndex != selectedIndex) _list.SelectedIndex = selectedIndex;
    }
    finally
    {
      _syncing = false;
    }

    MchLibraryEntry? selected = _library.SelectedEntry;
    MchEntryDetails? details = MchLibraryPanelModel.Details(selected);
    _fileRow?.Show(details?.File);
    _descriptionRow?.Show(details?.Description);
    _lengthRow?.Show(details?.Length);
    _tracksRow?.Show(details?.Tracks);
    _problemRow?.Show(details?.Problem);

    MchPanelActions actions = MchLibraryPanelModel.Actions(selected);
    if (_playButton != null) _playButton.IsEnabled = actions.CanPlay;
    if (_deleteButton != null) _deleteButton.IsEnabled = actions.CanDelete;
  }

  /// <summary>
  /// Replaces the list rows with the library's entries; invalid files are shown in the danger (red) color.
  /// </summary>
  private void RebuildRows()
  {
    if (_list == null) return;

    _shownEntries = _library.Entries;
    _list.Items.Clear();
    foreach (MchLibraryEntry entry in _shownEntries) _list.Items.Add(MchLibraryPanelModel.RowText(entry));

    for (int i = 0; i < _shownEntries.Count && i < _list.ListBoxItems.Count; i++)
    {
      if (!_shownEntries[i].IsValid && _list.ListBoxItems[i].Visual is ListBoxItemVisual itemVisual)
        itemVisual.ForegroundColor = EditorTheme.ToSkColor(EditorTheme.Palette.Danger);
    }

    if (_emptyText != null) _emptyText.IsVisible = _shownEntries.Count == 0;
  }

  #endregion

  /// <summary>
  /// One detail line: a fixed-width label and a wrapping value, hidden when there is no value. Both sit at the top of
  /// the row, so the label stays on the first line of a value that spans lines (wrapped, or with <c>\n</c>).
  /// </summary>
  private sealed class DetailRow
  {
    /// <summary>Row (label and value).</summary>
    private readonly StackPanel _row;

    /// <summary>
    /// Creates the row and adds it to a parent stack.
    /// </summary>
    /// <param name="parent">Stack the row is added to.</param>
    /// <param name="label">Label text.</param>
    public DetailRow(StackPanel parent, string label)
    {
      // Built here rather than with GumUiFactory.CreateFormRow, which centres both children vertically.
      _row = new StackPanel { Orientation = Orientation.Horizontal };
      Label name = GumUiFactory.CreateLabel(label, EditorTheme.Palette.TextPrimary);
      name.Width = DetailLabelWidth;
      name.WidthUnits = DimensionUnitType.Absolute;
      _row.AddChild(name);
      Value = GumUiFactory.CreateWrappedLabel(string.Empty, EditorTheme.Palette.TextPrimary, ContentWidth - DetailLabelWidth);
      _row.AddChild(Value);
      _row.IsVisible = false;
      parent.AddChild(_row);
    }

    /// <summary>Gets the value label.</summary>
    public Label Value { get; }

    /// <summary>
    /// Shows a value, or hides the row for null.
    /// </summary>
    /// <param name="value">Value text, or null.</param>
    public void Show(string? value)
    {
      _row.IsVisible = value != null;
      if (value != null) Value.Text = value;
    }
  }
}
