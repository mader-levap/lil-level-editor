using System;
using System.Linq;
using Gum.Forms.Controls;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelGen.Data.Config.Graph;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;

/// <summary>
/// Gum form with configuration fields that override the configuration generated from the
/// properties form: how the level graph is made, and what the map starts with (<see cref="GumMapSection"/>). Nothing is
/// overridden until the form is made active; the fields below the Active check box are disabled while it is not.
/// </summary>
/// <remarks>
/// Only builds and reads visuals; the overriding itself is done by
/// <see cref="LevelGenConfigOverrides"/>.
/// </remarks>
/// <param name="catalogs">Theme catalogs; the picked one decides what the map can start with.</param>
public sealed class GumConfigPanel(ICatalogLibrary catalogs)
{
  /// <summary>Form header text.</summary>
  private const string Title = "Config override";

  /// <summary>Header of the part about the level graph.</summary>
  private const string GraphTitle = "Graph";

  /// <summary>Entry of the builder list that leaves the choice to the library.</summary>
  private const string Automatic = "automatic";

  /// <summary>Spacing between form rows, in pixels.</summary>
  private const float RowSpacing = 6;

  /// <summary>Width of the form's label column, in pixels.</summary>
  private const float LabelWidth = 100;

  /// <summary>Width of the form's input column, in pixels.</summary>
  private const float InputWidth = 160;

  /// <summary>Width of the form's content (label and input columns), in pixels.</summary>
  public const float ContentWidth = LabelWidth + InputWidth;

  /// <summary>Graph builders in combo box order; null leaves the choice to the library.</summary>
  private static readonly EnGraphBuilder?[] GraphBuilders = [null, .. Enum.GetValues<EnGraphBuilder>().Cast<EnGraphBuilder?>()];

  /// <summary>Form rows; null until built.</summary>
  private StackPanel? _rows;

  /// <summary>Check box that turns the overrides on.</summary>
  private CheckBox? _activeBox;

  /// <summary>Graph builder choice.</summary>
  private ComboBox? _builderBox;

  /// <summary>What the map starts with.</summary>
  private readonly GumMapSection _map = new(catalogs);

  /// <summary>
  /// Whether the form rows are shown. Is <see langword="false"/> before <see cref="Build"/>.
  /// </summary>
  public bool IsVisible
  {
    get => _rows?.IsVisible == true;
    set
    {
      if (_rows != null) _rows.IsVisible = value;
    }
  }

  /// <summary>
  /// Builds the form: a centered header above the form rows. The caller adds it to its panel and
  /// positions it.
  /// </summary>
  /// <returns>Stack panel with the header and the form rows.</returns>
  /// <exception cref="InvalidOperationException">The form was already built.</exception>
  public StackPanel Build()
  {
    if (_rows != null) throw new InvalidOperationException("Configuration form was already built.");

    var rows = new StackPanel
    {
      Spacing = RowSpacing,
    };

    // Header centered above the rows (the stack is as wide as its widest row).
    rows.AddChild(GumUiFactory.CreateTitleLabel(Title));

    _activeBox = new CheckBox
    {
      Text = string.Empty,
      IsChecked = false,
    };
    _activeBox.Checked += (_, _) => ApplyActive();
    _activeBox.Unchecked += (_, _) => ApplyActive();
    rows.AddChild(CreateFormRow("Active:", _activeBox));

    rows.AddChild(GumUiFactory.CreateSubtitleLabel(GraphTitle));
    _builderBox = GumUiFactory.CreateComboBox(InputWidth);
    var builderItems = _builderBox.Items
      ?? throw new InvalidOperationException("Gum ComboBox has no item list.");
    foreach (EnGraphBuilder? builder in GraphBuilders) builderItems.Add(builder?.ToString() ?? Automatic);
    _builderBox.SelectedIndex = 0;
    rows.AddChild(CreateFormRow("Builder:", _builderBox));

    rows.AddChild(_map.Build());

    _rows = rows;
    ApplyActive();
    return rows;
  }

  /// <summary>
  /// Releases keyboard focus and closes popups, so a hidden form keeps no input.
  /// </summary>
  public void ReleaseInput()
  {
    if (_builderBox != null) _builderBox.IsDropDownOpen = false;
    _map.ReleaseInput();
  }

  /// <summary>
  /// Makes the lists offer what the picked theme catalog has. Does nothing before <see cref="Build"/>.
  /// </summary>
  public void Refresh() => _map.Refresh();

  /// <summary>
  /// What the map starts with, as the form has it (also while inactive); defaults before <see cref="Build"/>.
  /// </summary>
  public DatStartFormSettings Start => _map.State;

  /// <summary>
  /// Current state of the form apart from <see cref="Start"/> (also its values while inactive); defaults before <see cref="Build"/>.
  /// </summary>
  public DatConfigFormSettings State
  {
    get
    {
      int index = _builderBox?.SelectedIndex ?? -1;
      return new DatConfigFormSettings
      {
        Active = _activeBox?.IsChecked == true,
        GraphBuilder = index >= 0 && index < GraphBuilders.Length ? GraphBuilders[index] : DatConfigFormSettings.Default.GraphBuilder,
      };
    }
  }

  /// <summary>
  /// Shows the given state in the form. Does nothing before <see cref="Build"/>.
  /// </summary>
  /// <param name="state">State to show.</param>
  /// <param name="start">What the map starts with, shown as far as it fits the picked theme catalog.</param>
  /// <exception cref="ArgumentNullException"><paramref name="state"/> or <paramref name="start"/> is null.</exception>
  public void Apply(DatConfigFormSettings state, DatStartFormSettings start)
  {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(start);
    _map.Apply(start);
    if (_builderBox != null)
    {
      int index = Array.IndexOf(GraphBuilders, state.GraphBuilder);
      _builderBox.SelectedIndex = index >= 0 ? index : 0;
    }
    if (_activeBox != null) _activeBox.IsChecked = state.Active;
    ApplyActive(); // also when the check box value did not change
  }

  /// <summary>
  /// Builds the configuration overrides from the form, without what the map starts with (<see cref="Start"/>).
  /// </summary>
  /// <returns>
  /// Overrides; <see cref="LevelGenConfigOverrides.None"/> while the form is not active (or not
  /// built).
  /// </returns>
  public LevelGenConfigOverrides BuildOverrides() => State.ToOverrides();

  /// <summary>
  /// Enables the override fields only while the form is active.
  /// </summary>
  private void ApplyActive()
  {
    bool active = _activeBox?.IsChecked == true;
    _map.IsEnabled = active;
    if (_builderBox == null) return;
    if (!active) _builderBox.IsDropDownOpen = false;
    _builderBox.IsEnabled = active;
  }

  /// <summary>
  /// Creates one form row with this form's label column width.
  /// </summary>
  /// <param name="labelText">Label text.</param>
  /// <param name="input">Input control.</param>
  /// <returns>Horizontal stack panel.</returns>
  private static StackPanel CreateFormRow(string labelText, FrameworkElement input) =>
    GumUiFactory.CreateFormRow(labelText, input, LabelWidth);
}
