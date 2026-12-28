using System;
using System.Collections.Generic;
using System.Linq;
using Gum.Forms.Controls;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;

/// <summary>
/// Part "Map" of the configuration override (<see cref="GumConfigPanel"/>): what a new map starts with, which is its builder, size,
/// theme, subtheme, zone, tags, and whether it uses the level graph. Its lists follow the picked theme catalog.
/// </summary>
/// <remarks>
/// Only builds and reads visuals; what the lists offer and what the values mean is said by <see cref="StartForm"/>.
/// </remarks>
/// <param name="catalogs">Theme catalogs; the picked one decides what the lists offer.</param>
public sealed class GumMapSection(ICatalogLibrary catalogs)
{
  /// <summary>Header text.</summary>
  private const string Title = "Map";

  /// <summary>Entry of a list that leaves the choice to the library.</summary>
  private const string Automatic = "automatic";

  /// <summary>Spacing between form rows, in pixels.</summary>
  private const float RowSpacing = 6;

  /// <summary>Width of the form's label column, in pixels.</summary>
  private const float LabelWidth = 100;

  /// <summary>Width of the form's input column, in pixels.</summary>
  private const float InputWidth = 160;

  /// <summary>Graph choices in combo box order, with their texts.</summary>
  private static readonly (EnStartGraph Value, string Text)[] GraphChoices =
    [(EnStartGraph.Automatic, Automatic), (EnStartGraph.Yes, "yes"), (EnStartGraph.No, "no")];

  /// <summary>Form rows; null until built.</summary>
  private StackPanel? _rows;

  /// <summary>Builder choice.</summary>
  private ComboBox? _builderBox;

  /// <summary>Size input.</summary>
  private TextBox? _sizeBox;

  /// <summary>Theme choice.</summary>
  private ComboBox? _themeBox;

  /// <summary>Subtheme choice.</summary>
  private ComboBox? _subthemeBox;

  /// <summary>Zone choice.</summary>
  private ComboBox? _zoneBox;

  /// <summary>Tags input.</summary>
  private TextBox? _tagsBox;

  /// <summary>Graph choice.</summary>
  private ComboBox? _graphBox;

  /// <summary>
  /// Values picked in the lists; the texts are in their boxes. Kept apart from the lists, which show nothing while the files of the
  /// catalog can't be used.
  /// </summary>
  private DatStartFormSettings _picked = DatStartFormSettings.Default;

  /// <summary>Whether the lists are being filled, so that their changes are not the user's.</summary>
  private bool _isFilling;

  /// <summary>Backing field of <see cref="IsEnabled"/>.</summary>
  private bool _isEnabled;

  /// <summary>Whether the values can be changed. They are kept while they can't.</summary>
  public bool IsEnabled
  {
    get => _isEnabled;
    set
    {
      _isEnabled = value;
      if (!value) ReleaseInput();
      ApplyEnabled();
    }
  }

  /// <summary>
  /// Builds the section: a centered header above the form rows. The caller adds it to its form.
  /// </summary>
  /// <returns>Stack panel with the header and the form rows.</returns>
  /// <exception cref="InvalidOperationException">The section was already built.</exception>
  public StackPanel Build()
  {
    if (_rows != null) throw new InvalidOperationException("Map section was already built.");

    var rows = new StackPanel
    {
      Spacing = RowSpacing,
    };

    // Header centered above the rows (the stack is as wide as its widest row).
    rows.AddChild(GumUiFactory.CreateSubtitleLabel(Title));

    _builderBox = AddList(rows, "Builder:", value => _picked with { Builder = value });
    _sizeBox = AddText(rows, "Size:", "e.g. 4 x 7 x 3");
    _themeBox = AddList(rows, "Theme:", value => _picked with { Theme = value });
    _subthemeBox = AddList(rows, "Subtheme:", value => _picked with { Subtheme = value });
    _zoneBox = AddList(rows, "Zone:", value => _picked with { Zone = value });
    _tagsBox = AddText(rows, "Tags:", "e.g. m.washing");

    _graphBox = GumUiFactory.CreateComboBox(InputWidth);
    Fill(_graphBox, GraphChoices.Select(choice => choice.Text).ToArray(), selected: 0);
    rows.AddChild(CreateFormRow("Graph:", _graphBox));

    _rows = rows;
    Refresh();
    return rows;
  }

  /// <summary>
  /// Releases keyboard focus and closes popups, so a hidden form keeps no input.
  /// </summary>
  public void ReleaseInput()
  {
    foreach (TextBox? box in new[] { _sizeBox, _tagsBox })
    {
      if (box != null) box.IsFocused = false;
    }
    foreach (ComboBox? box in new[] { _builderBox, _themeBox, _subthemeBox, _zoneBox, _graphBox })
    {
      if (box != null) box.IsDropDownOpen = false;
    }
  }

  /// <summary>
  /// Current state of the form; defaults before <see cref="Build"/>.
  /// </summary>
  public DatStartFormSettings State
  {
    get
    {
      int graph = _graphBox?.SelectedIndex ?? -1;
      return _picked with
      {
        Size = _sizeBox?.Text ?? string.Empty,
        Tags = _tagsBox?.Text ?? string.Empty,
        Graph = graph >= 0 && graph < GraphChoices.Length ? GraphChoices[graph].Value : EnStartGraph.Automatic,
      };
    }
  }

  /// <summary>
  /// Shows the given state in the form, as far as it fits the picked theme catalog. Does nothing before <see cref="Build"/>.
  /// </summary>
  /// <param name="state">State to show.</param>
  /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
  public void Apply(DatStartFormSettings state)
  {
    ArgumentNullException.ThrowIfNull(state);
    if (_rows == null) return;
    _picked = state;
    _sizeBox!.Text = state.Size; // built with the rows, like all boxes
    _tagsBox!.Text = state.Tags;
    _graphBox!.SelectedIndex = Math.Max(0, Array.FindIndex(GraphChoices, choice => choice.Value == state.Graph));
    Refresh();
  }

  /// <summary>
  /// Makes the lists offer what the picked theme catalog has. A picked value it lacks goes back to automatic. Does nothing before
  /// <see cref="Build"/>.
  /// </summary>
  public void Refresh()
  {
    if (_rows == null) return;
    ThmCatalog? catalog = catalogs.Get(catalogs.Selected.Id).Catalog;
    _picked = StartForm.Fit(_picked, catalogs.Selected, catalog);
    StartFormChoices choices = StartForm.ChoicesOf(_picked, catalogs.Selected, catalog);

    Fill(_builderBox!, choices.Builders, Math.Max(0, IndexIn(choices.Builders, _picked.Builder))); // without a builder, the first one
    FillWithAutomatic(_themeBox!, choices.Themes, _picked.Theme);
    FillWithAutomatic(_subthemeBox!, choices.Subthemes, _picked.Subtheme);
    FillWithAutomatic(_zoneBox!, choices.Zones, _picked.Zone);
    ApplyEnabled();

    void FillWithAutomatic(ComboBox box, IReadOnlyList<string> keys, string picked)
    {
      // What the list lacks, because the files of the catalog can't be used, shows as automatic.
      Fill(box, [Automatic, .. keys], 1 + IndexIn(keys, picked));
    }

    static int IndexIn(IReadOnlyList<string> keys, string key) => keys.ToList().IndexOf(key);
  }

  /// <summary>
  /// Enables the inputs as <see cref="IsEnabled"/> says, but no list that offers nothing. Does nothing before <see cref="Build"/>.
  /// </summary>
  private void ApplyEnabled()
  {
    if (_rows == null) return;
    foreach (TextBox? box in new[] { _sizeBox, _tagsBox }) box!.IsEnabled = _isEnabled; // built with the rows, like all boxes
    _builderBox!.IsEnabled = _graphBox!.IsEnabled = _isEnabled;
    foreach (ComboBox? box in new[] { _themeBox, _subthemeBox, _zoneBox })
    {
      bool offersSomething = box!.Items!.Count > 1; // besides "automatic"
      if (!offersSomething) box.IsDropDownOpen = false;
      box.IsEnabled = _isEnabled && offersSomething;
    }
  }

  #region Building

  /// <summary>
  /// Adds a row with a list. Its first entry stands for an empty value.
  /// </summary>
  /// <param name="rows">Receives the row.</param>
  /// <param name="label">Label text.</param>
  /// <param name="pick">Makes the picked values with another value of this list.</param>
  /// <returns>The list, still empty.</returns>
  private ComboBox AddList(StackPanel rows, string label, Func<string, DatStartFormSettings> pick)
  {
    ComboBox box = GumUiFactory.CreateComboBox(InputWidth);
    box.SelectionChanged += (_, _) =>
    {
      if (_isFilling || box.SelectedIndex < 0) return;
      _picked = pick(box.SelectedIndex == 0 ? string.Empty : box.Items![box.SelectedIndex]!.ToString()!); // only filled with texts
      Refresh();
    };
    rows.AddChild(CreateFormRow(label, box));
    return box;
  }

  /// <summary>
  /// Adds a row with a text box.
  /// </summary>
  /// <param name="rows">Receives the row.</param>
  /// <param name="label">Label text.</param>
  /// <param name="example">Text shown while the box is empty.</param>
  /// <returns>The box.</returns>
  private static TextBox AddText(StackPanel rows, string label, string example)
  {
    TextBox box = GumUiFactory.CreateTextBox(InputWidth, example);
    rows.AddChild(CreateFormRow(label, box));
    return box;
  }

  /// <summary>
  /// Puts entries into a list and picks one. Entries that are there already stay.
  /// </summary>
  /// <param name="box">List.</param>
  /// <param name="entries">Entries.</param>
  /// <param name="selected">Index of the entry to pick.</param>
  /// <exception cref="InvalidOperationException">Gum's combo box has no item list.</exception>
  private void Fill(ComboBox box, IReadOnlyList<string> entries, int selected)
  {
    var items = box.Items ?? throw new InvalidOperationException("Gum ComboBox has no item list.");
    _isFilling = true;
    try
    {
      if (!items.Cast<object>().Select(item => item.ToString()).SequenceEqual(entries))
      {
        items.Clear();
        foreach (string entry in entries) items.Add(entry);
      }
      box.SelectedIndex = selected;
    }
    finally
    {
      _isFilling = false;
    }
  }

  /// <summary>
  /// Creates one form row with this form's label column width.
  /// </summary>
  /// <param name="labelText">Label text.</param>
  /// <param name="input">Input control.</param>
  /// <returns>Horizontal stack panel.</returns>
  private static StackPanel CreateFormRow(string labelText, FrameworkElement input) =>
    GumUiFactory.CreateFormRow(labelText, input, LabelWidth);

  #endregion
}
