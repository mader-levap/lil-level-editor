using System;
using System.Collections.Generic;
using System.Linq;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using Stride.Core.Diagnostics;
using Stride.Input;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Info;

/// <summary>
/// Gum level information overlay: a translucent card with three columns side by side (the
/// generation status with, when a world is available, its phase, numeric seed and map steps;
/// the properties the run was started with; selected fields of the configuration it used);
/// below it, a large panel visualizing the level graph.
/// </summary>
/// <remarks>
/// Refreshes when shown, and while visible when the generation result changes or a new run
/// started (see <see cref="LevelInfoRefreshCheck"/>). It does not poll the world every frame,
/// because <see cref="ILevelGenService.World"/> copies the whole world whenever the state changed,
/// which a running generation does all the time. Runs can start while this
/// card is open (F5 works from any overlay) and can end within the same frame, so a result
/// change alone is not enough. While the shown run is unchanged (see
/// <see cref="LevelGraphSource"/>), the graph is not rebuilt on show: its physics resumes where
/// it paused, and selection, zoom, pan and dragged nodes stay.
/// </remarks>
public sealed class GumLevelInfoPanel : IOverlayView, IDisposable
{
  /// <summary>Logger for this class.</summary>
  private static readonly Logger Log = GlobalLogger.GetLogger(nameof(GumLevelInfoPanel));

  /// <summary>Padding inside the card, in pixels.</summary>
  private const float PanelPadding = 12;

  /// <summary>Spacing between rows, in pixels.</summary>
  private const float RowSpacing = 4;

  /// <summary>Horizontal gap on each side of a column separator, in pixels.</summary>
  private const float ColumnGap = 16;

  /// <summary>
  /// How much shorter a column separator is at each end than the columns row, in pixels. The
  /// row already sits inside the card's padding, so 0 leaves the line one padding short of the
  /// card's top and bottom edges.
  /// </summary>
  private const float SeparatorInset = 0;

  /// <summary>Width of the status column's labels, in pixels.</summary>
  private const float StatusLabelWidth = 130;

  /// <summary>Width of the properties column's labels, in pixels.</summary>
  private const float PropertiesLabelWidth = 140;

  /// <summary>Width of the configuration column's labels, in pixels.</summary>
  private const float ConfigurationLabelWidth = 130;

  /// <summary>
  /// Minimum width of the status column, in pixels: room for its labels and the longest numeric
  /// seed, so the card keeps its width when values change between runs.
  /// </summary>
  private const float StatusMinWidth = 350;

  /// <summary>Minimum width of the properties column, in pixels (see <see cref="StatusMinWidth"/>).</summary>
  private const float PropertiesMinWidth = 300;

  /// <summary>Minimum width of the configuration column, in pixels (see <see cref="StatusMinWidth"/>).</summary>
  private const float ConfigurationMinWidth = 240;

  /// <summary>Height of the lower area holding the graph panel, in percent of the window.</summary>
  private const float GraphAreaHeightPercent = 55f;

  /// <summary>Whole window, in percent.</summary>
  private const float FullPercent = 100f;

  /// <summary>Free space left, right and below the graph panel, in pixels.</summary>
  private const float GraphMargin = 12f;

  /// <summary>Level generation service.</summary>
  private readonly ILevelGenService _levelGenService;

  /// <summary>Graph visualization panel.</summary>
  private readonly GumGraphVisualizer _graphVisualizer;

  /// <summary>Overlay root (full window, no events of its own).</summary>
  private ContainerRuntime? _root;

  /// <summary>Status column (result, phase, seed, steps); null until built.</summary>
  private InfoColumn? _statusColumn;

  /// <summary>Properties column (run properties); null until built.</summary>
  private InfoColumn? _propertiesColumn;

  /// <summary>Configuration column (selected configuration fields); null until built.</summary>
  private InfoColumn? _configurationColumn;

  /// <summary>Generation result at the last refresh; null forces a refresh.</summary>
  private EnGenResult? _shownResult;

  /// <summary>Run inputs at the last refresh (identifies the run); null if there was no run.</summary>
  private LevelGenRunInputs? _shownRunInputs;

  /// <summary>Command version at the last refresh (see <c>ILevelGenService.CommandVersion</c>).</summary>
  private long _shownVersion;

  /// <summary>Source of the graph currently in the visualizer; null before the first refresh.</summary>
  private LevelGraphSource? _shownGraphSource;

  /// <summary>
  /// Creates the panel. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="levelGenService">Level generation service.</param>
  /// <param name="isKeyDown">Reports the raw down-state of a key (keyboard panning of the graph).</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public GumLevelInfoPanel(ILevelGenService levelGenService, Func<Keys, bool> isKeyDown)
  {
    _levelGenService = levelGenService ?? throw new ArgumentNullException(nameof(levelGenService));
    ArgumentNullException.ThrowIfNull(isKeyDown);
    _graphVisualizer = new GumGraphVisualizer(isKeyDown);
  }

  /// <summary>Whether the overlay is currently shown.</summary>
  public bool IsVisible => _root?.Visible == true;

  /// <summary>
  /// Builds the overlay (hidden) and adds it to the Gum root.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">The panel was already built.</exception>
  public void Build()
  {
    if (_root != null) throw new InvalidOperationException("Level information panel was already built.");

    // Full-window root without events, so empty areas still let the camera look around.
    var root = new ContainerRuntime
    {
      HasEvents = false,
      Visible = false,
      Width = 0,
      WidthUnits = DimensionUnitType.RelativeToParent,
      Height = 0,
      HeightUnits = DimensionUnitType.RelativeToParent,
    };

    // Upper area: the rest of the window above the graph panel; the card is centered in it.
    var upperArea = new ContainerRuntime
    {
      HasEvents = false,
      Width = 0,
      WidthUnits = DimensionUnitType.RelativeToParent,
      Height = FullPercent - GraphAreaHeightPercent,
      HeightUnits = DimensionUnitType.PercentageOfParent,
    };

    ContainerRuntime card = GumUiFactory.CreatePanel();
    card.Anchor(Anchor.Center);
    card.Width = PanelPadding; // right padding added to the children's extent
    card.WidthUnits = DimensionUnitType.RelativeToChildren;
    card.Height = PanelPadding; // bottom padding added to the children's extent
    card.HeightUnits = DimensionUnitType.RelativeToChildren;

    // Columns side by side, top-aligned, inside the card's padding.
    var content = new ContainerRuntime
    {
      X = PanelPadding,
      Y = PanelPadding,
      ChildrenLayout = ChildrenLayout.LeftToRightStack,
      StackSpacing = ColumnGap,
      Width = 0,
      WidthUnits = DimensionUnitType.RelativeToChildren,
      Height = 0,
      HeightUnits = DimensionUnitType.RelativeToChildren,
    };

    _statusColumn = new InfoColumn(content, LevelInfoSummary.StatusTitle, StatusLabelWidth, StatusMinWidth);
    content.AddChild(CreateColumnSeparator());
    _propertiesColumn = new InfoColumn(content, LevelInfoSummary.PropertiesTitle, PropertiesLabelWidth, PropertiesMinWidth);
    content.AddChild(CreateColumnSeparator());
    _configurationColumn = new InfoColumn(content, LevelInfoSummary.ConfigurationTitle, ConfigurationLabelWidth, ConfigurationMinWidth);

    card.AddChild(content);
    upperArea.AddChild(card);
    root.AddChild(upperArea);

    // Lower area: the graph panel across the window's width, with the same margin left, right
    // and below.
    var lowerArea = new ContainerRuntime
    {
      HasEvents = false,
      Width = 0,
      WidthUnits = DimensionUnitType.RelativeToParent,
      Height = GraphAreaHeightPercent,
      HeightUnits = DimensionUnitType.PercentageOfParent,
    };
    lowerArea.Anchor(Anchor.Bottom);
    ContainerRuntime graphPanel = _graphVisualizer.Build();
    graphPanel.X = GraphMargin;
    graphPanel.Width = -2 * GraphMargin;
    graphPanel.WidthUnits = DimensionUnitType.RelativeToParent;
    graphPanel.Height = -GraphMargin;
    graphPanel.HeightUnits = DimensionUnitType.RelativeToParent;
    lowerArea.AddChild(graphPanel);
    root.AddChild(lowerArea);

    root.AddToRoot();
    _root = root;
  }

  /// <inheritdoc />
  public void SetVisible(bool visible)
  {
    if (_root == null) return;
    if (!visible) _graphVisualizer.CloseLayoutPicker(); // an invisible open list must not keep the keyboard
    _root.Visible = visible;
    if (visible) Refresh();
  }

  /// <summary>
  /// Refreshes the card if the generation result changed or a new run started while it is
  /// visible. Call every frame; cheap when nothing changed (status and run inputs reads, no
  /// world copy). Also advances the graph's node physics.
  /// </summary>
  /// <param name="deltaSeconds">Elapsed time since the last frame, in seconds.</param>
  public void Update(float deltaSeconds)
  {
    if (!IsVisible) return;
    RefreshIfStale();
    _graphVisualizer.Update(deltaSeconds);
  }

  /// <summary>
  /// Finds the way to operate the graph from outside, over the graph of the current level.
  /// </summary>
  /// <returns>Control of the graph view; null while the overlay is hidden.</returns>
  public IGraphViewControl? FindGraphView()
  {
    if (!IsVisible) return null;
    RefreshIfStale(); // the level may have changed since the last update
    return _graphVisualizer;
  }

  /// <summary>
  /// Refreshes the overlay when the generation result changed or a new run started.
  /// </summary>
  private void RefreshIfStale()
  {
    if (LevelInfoRefreshCheck.IsStale(
          _shownResult, _shownRunInputs, _shownVersion,
          _levelGenService.Status().Result, _levelGenService.RunInputs(), _levelGenService.CommandVersion))
      Refresh();
  }

  /// <summary>
  /// Hides the overlay and releases the graph's drawing resources. Safe to call twice.
  /// </summary>
  public void Dispose()
  {
    SetVisible(false);
    _graphVisualizer.Dispose();
  }

  /// <summary>
  /// Creates a thin vertical line between two columns: as tall as the columns row (less
  /// <see cref="SeparatorInset"/> at each end) and centered in it, with faded ends.
  /// </summary>
  /// <returns>Separator container.</returns>
  private static ContainerRuntime CreateColumnSeparator()
  {
    ContainerRuntime separator = GumUiFactory.CreateVerticalSeparator(
      EditorTheme.Palette.Separator, GumUiFactory.SeparatorThickness, fadeEnds: true);
    separator.Height = -2 * SeparatorInset; // the factory makes it as tall as the row, centered
    return separator;
  }

  /// <summary>
  /// Reads status, world and run inputs and updates the columns that changed.
  /// </summary>
  private void Refresh()
  {
    long version = _levelGenService.CommandVersion; // read first: what follows is at least this new
    GenerationStatus status = _levelGenService.Status();
    LilWorld? world = _levelGenService.World();
    LevelGenRunInputs? runInputs = _levelGenService.RunInputs(); // shown even without a world: what was attempted
    ImportedMap? imported = _levelGenService.Imported();
    LevelWorldFacts? facts = world == null ? null : LevelWorldFacts.Of(world, status, runInputs, imported);

    _shownResult = status.Result;
    _shownRunInputs = runInputs;
    _shownVersion = version;

    // Rebuild the graph only when it would differ: an unchanged run keeps the user's view.
    var graphSource = new LevelGraphSource(status.Result, runInputs, status.Seed, world?.Phase, world?.Stats.Steps,
                                           imported == null ? 0 : version);
    if (graphSource != _shownGraphSource)
    {
      _graphVisualizer.SetGraph(ConvertGraph(world));
      _shownGraphSource = graphSource;
    }

    _statusColumn?.Show(LevelInfoSummary.Build(status.Result, status.ValidationIssues, facts));
    _propertiesColumn?.Show(LevelInfoSummary.Properties(runInputs?.Props));
    _configurationColumn?.Show(LevelInfoSummary.Configuration(runInputs?.Config));
  }

  /// <summary>
  /// Translates the world's graph for the visualizer.
  /// </summary>
  /// <param name="world">World, or null if none is available.</param>
  /// <returns>
  /// Graph to show; null when there is no world or its graph is malformed (logged), so the
  /// visualizer shows that no graph is available.
  /// </returns>
  private static GraphVisData? ConvertGraph(LilWorld? world)
  {
    if (world == null) return null;

    try
    {
      return LevelGraphVisAdapter.Convert(world.Graph);
    }
    catch (ArgumentException exception)
    {
      // A graph the generator left inconsistent (for example after a failed run) cannot be
      // drawn; the overlay must still open, so report it and show no graph.
      Log.Error($"Level graph cannot be visualized: {exception.Message}");
      return null;
    }
  }

  /// <summary>
  /// One titled column of label/value rows in the card.
  /// </summary>
  private sealed class InfoColumn
  {
    /// <summary>Container holding the row visuals.</summary>
    private readonly ContainerRuntime _rowsContainer;

    /// <summary>Width of the rows' label column, in pixels.</summary>
    private readonly float _labelWidth;

    /// <summary>Row visuals currently shown.</summary>
    private readonly List<StackPanel> _rowPanels = [];

    /// <summary>Centered "not available" text, shown instead of the rows while there are none.</summary>
    private readonly Label _notAvailable;

    /// <summary>Rows currently shown (to skip rebuilding when nothing changed).</summary>
    private IReadOnlyList<LevelInfoRow> _shownRows = [];

    /// <summary>
    /// Builds the column (a centered title above the rows) and adds it to <paramref name="parent"/>.
    /// </summary>
    /// <param name="parent">Container the column is added to.</param>
    /// <param name="title">Column title.</param>
    /// <param name="labelWidth">Width of the rows' label column, in pixels.</param>
    /// <param name="minWidth">
    /// Minimum width of the column, in pixels; it grows past this only for wider content, so the
    /// card does not change width with every run.
    /// </param>
    public InfoColumn(ContainerRuntime parent, string title, float labelWidth, float minWidth)
    {
      _labelWidth = labelWidth;

      var column = new ContainerRuntime
      {
        ChildrenLayout = ChildrenLayout.TopToBottomStack,
        StackSpacing = RowSpacing * 2,
        Width = 0,
        WidthUnits = DimensionUnitType.RelativeToChildren,
        MinWidth = minWidth,
        Height = 0,
        HeightUnits = DimensionUnitType.RelativeToChildren,
      };
      column.AddChild(GumUiFactory.CreateTitleLabel(title));

      _rowsContainer = new ContainerRuntime
      {
        ChildrenLayout = ChildrenLayout.TopToBottomStack,
        StackSpacing = RowSpacing,
        Width = 0,
        WidthUnits = DimensionUnitType.RelativeToChildren,
        Height = 0,
        HeightUnits = DimensionUnitType.RelativeToChildren,
      };
      column.AddChild(_rowsContainer);

      _notAvailable = GumUiFactory.CreateLabel(LevelInfoSummary.NotAvailable, EditorTheme.Palette.TextPrimary);
      _notAvailable.Anchor(Anchor.Top); // centers horizontally; the stack still controls the vertical position
      _notAvailable.IsVisible = true; // no rows yet (matches the initially empty _shownRows)
      column.AddChild(_notAvailable);

      parent.AddChild(column);
    }

    /// <summary>
    /// Replaces the shown rows; does nothing if they did not change. Without rows, a centered
    /// "not available" text is shown instead.
    /// </summary>
    /// <param name="rows">Rows to show.</param>
    public void Show(IReadOnlyList<LevelInfoRow> rows)
    {
      if (rows.SequenceEqual(_shownRows)) return; // nothing to redraw

      foreach (StackPanel rowPanel in _rowPanels) _rowsContainer.RemoveChild(rowPanel);
      _rowPanels.Clear();

      foreach (LevelInfoRow row in rows)
      {
        UiRgba color = row.Severity is { } severity
          ? EditorTheme.Palette.ForSeverity(severity)
          : EditorTheme.Palette.TextPrimary;
        Label value = GumUiFactory.CreateLabel(row.Value, color);
        StackPanel rowPanel = GumUiFactory.CreateFormRow(row.Label, value, _labelWidth);
        _rowsContainer.AddChild(rowPanel);
        _rowPanels.Add(rowPanel);
      }

      _notAvailable.IsVisible = rows.Count == 0;
      _shownRows = rows;
    }
  }
}
