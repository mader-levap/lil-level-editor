using System;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Services.Settings;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelEditor.Ui.Gum.App.View;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ProgressBar;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;

/// <summary>
/// Gum level generation overlay: transport buttons (start/step/pause/stop/clear/loop) on the right, the
/// forms panel next to the toolbar (generation forms, replaced by a progress bar while a run is
/// in progress), and a scrollable status log along the bottom.
/// </summary>
/// <remarks>
/// Transport logic (commands, polling, loop, quick generation) lives in <see cref="LevelGenTransport"/>; button and
/// form logic in pure helpers (<see cref="LevelGenUiState"/>, <see cref="LevelGenPropsBuilder"/>,
/// <see cref="LevelGenStatusMessages"/>, <see cref="StatusLog"/>), the forms in <see cref="GumPropertiesPanel"/>,
/// <see cref="GumConfigPanel"/> and <see cref="GumStartPanel"/>, and the reusable <see cref="GumStatusLogView"/>; this class only
/// builds visuals and wires them to the transport.
/// </remarks>
public sealed class GumLevelGenPanel : IOverlayView, IDisposable, ILevelGenTransportView, IMapImportTarget
{
  /// <summary>Distance between panels and the window edge, in pixels.</summary>
  private const float Margin = 5;

  /// <summary>Gap between the editor toolbar and the forms panel, in pixels.</summary>
  private const float ToolbarGap = 10;

  /// <summary>Padding inside panels, in pixels.</summary>
  private const float PanelPadding = 8;

  /// <summary>Spacing between transport buttons, in pixels.</summary>
  private const float TransportSpacing = 4;

  /// <summary>Height of the status log panel, in percent of the window height.</summary>
  private const float StatusHeightPercent = 35;

  /// <summary>Height of the progress bar, in pixels.</summary>
  private const float ProgressBarHeight = 22;

  /// <summary>Spacing between the progress caption and the bar, in pixels.</summary>
  private const float ProgressSpacing = 6;

  /// <summary>Gap between forms: on each side of the separator, and between forms below each other, in pixels.</summary>
  private const float FormGap = 12;

  /// <summary>Progress caption while generation runs.</summary>
  private const string CaptionRunning = "Generating...";

  /// <summary>Progress caption while generation is paused.</summary>
  private const string CaptionPaused = "Paused";

  /// <summary>Loop button tooltip while no loop runs.</summary>
  private const string ToolTipLoopStart = "Start loop";

  /// <summary>Loop button tooltip while a loop runs.</summary>
  private const string ToolTipLoopStop = "Stop loop";

  /// <summary>Level generation service.</summary>
  private readonly ILevelGenService _levelGenService;

  /// <summary>Editor settings service (form state is loaded on build; <c>UiMain</c> saves the file).</summary>
  private readonly ISettingsService _settingsService;

  /// <summary>Settings loaded on build; members of the level generation section the forms do not own are kept.</summary>
  private DatEditorSettings _loadedSettings = DatEditorSettings.Default;

  /// <summary>Status log model.</summary>
  private readonly StatusLog _statusLog = new();

  /// <summary>Transport logic: commands, polling, loop and quick generation.</summary>
  private readonly LevelGenTransport _transport;

  /// <summary>Overlay root (full window, no events of its own).</summary>
  private ContainerRuntime? _root;

  /// <summary>
  /// Forms panel: holds the generation forms, or the progress view while a run is in progress.
  /// </summary>
  private ContainerRuntime? _formsPanel;

  /// <summary>Generation properties form inside <see cref="_formsPanel"/>.</summary>
  private readonly GumPropertiesPanel _propertiesPanel;

  /// <summary>Configuration overrides form, right of the properties form.</summary>
  private readonly GumConfigPanel _configPanel = new();

  /// <summary>Start form, below the configuration overrides: a third column would not fit into the smallest window.</summary>
  private readonly GumStartPanel _startPanel;

  /// <summary>Progress view (caption + bar), centered in <see cref="_formsPanel"/>.</summary>
  private StackPanel? _progressView;

  /// <summary>Progress caption (running/paused).</summary>
  private Label? _progressCaption;

  /// <summary>Progress bar.</summary>
  private readonly GumProgressBar _progressBar = new();

  /// <summary>
  /// Whether <see cref="_formsPanel"/> was switched to a fixed size (measured with the forms
  /// shown), so it keeps its size when the forms are swapped for the progress view.
  /// </summary>
  private bool _formsPanelSizeFrozen;

  /// <summary>Start/resume button.</summary>
  private Button? _btnStart;
  /// <summary>Single step button.</summary>
  private Button? _btnStep;
  /// <summary>Pause button.</summary>
  private Button? _btnPause;
  /// <summary>Stop button.</summary>
  private Button? _btnStop;
  /// <summary>Clear button (discards the generated map).</summary>
  private Button? _btnClear;
  /// <summary>Loop button. Starts or stops loop.</summary>
  private Button? _btnLoop;

  /// <summary>View of <see cref="_statusLog"/>; null until built.</summary>
  private GumStatusLogView? _statusLogView;

  /// <summary>
  /// Creates the panel. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="levelGenService">Level generation service.</param>
  /// <param name="settingsService">Editor settings service.</param>
  /// <param name="levelRealService">
  /// Level realization service; null when there is none (a loop then starts the next run at once).
  /// </param>
  /// <exception cref="ArgumentNullException"><paramref name="levelGenService"/> or <paramref name="settingsService"/> is null.</exception>
  public GumLevelGenPanel(ILevelGenService levelGenService, ISettingsService settingsService, ILevelRealService? levelRealService)
  {
    _levelGenService = levelGenService ?? throw new ArgumentNullException(nameof(levelGenService));
    _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
    _propertiesPanel = new GumPropertiesPanel(_levelGenService.Catalogs);
    _startPanel = new GumStartPanel(_levelGenService.Catalogs);
    _propertiesPanel.CatalogPicked += (_, _) => _startPanel.Refresh();
    _transport = new LevelGenTransport(_levelGenService, levelRealService, _statusLog, this);
  }

  /// <summary>
  /// Builds the overlay (hidden) and adds it to the Gum root.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">The panel was already built.</exception>
  public void Build()
  {
    if (_root != null) throw new InvalidOperationException("Level generation panel was already built.");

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

    root.AddChild(CreateTransportPanel().Visual);
    _formsPanel = CreateFormsPanel();
    root.AddChild(_formsPanel);
    root.AddChild(CreateStatusPanel());

    root.AddToRoot();
    _root = root;

    // Restore the forms as they were when the editor was last closed.
    _loadedSettings = _settingsService.Load();
    _propertiesPanel.Apply(_loadedSettings.LevelGen.Properties);
    _configPanel.Apply(_loadedSettings.LevelGen.Configuration);
    _startPanel.Apply(_loadedSettings.LevelGen.Start);

    _transport.ApplyCurrentState();
  }

  /// <summary>
  /// Captures the forms' state as the level generation settings section (the caller saves the file, on
  /// shutdown).
  /// </summary>
  /// <returns>The section; null before <see cref="Build"/> (forms never built: nothing to save).</returns>
  public DatLevelGenSettings? CaptureSettings()
  {
    if (_root == null) return null;

    return _loadedSettings.LevelGen with
    {
      Catalog = _levelGenService.Catalogs.Selected.Id,
      Properties = _propertiesPanel.BuildProps(),
      Configuration = _configPanel.State,
      Start = _startPanel.State,
    };
  }

  /// <inheritdoc />
  public void SetVisible(bool visible)
  {
    if (_root == null) return;
    if (!visible)
    {
      // Release keyboard and close popups so nothing invisible keeps input.
      _propertiesPanel.ReleaseInput();
      _configPanel.ReleaseInput();
      _startPanel.ReleaseInput();
    }
    _root.Visible = visible;
  }

  /// <summary>
  /// Polls generation status, animates progress and reports outcomes. Call every frame; cheap when idle.
  /// </summary>
  /// <param name="deltaSeconds">Elapsed time since the last frame, in seconds.</param>
  public void Update(float deltaSeconds)
  {
    _statusLogView?.Update();
    if (_progressView?.IsVisible == true) _progressBar.Update(deltaSeconds);

    _transport.Update();
  }

  /// <summary>
  /// Hides the overlay and stops the status log view from following the log. Visuals stay in
  /// the Gum tree. Safe to call twice.
  /// </summary>
  public void Dispose()
  {
    SetVisible(false);
    _statusLogView?.Dispose();
  }

  #region Building

  /// <summary>
  /// Creates the transport button column at the top-right.
  /// </summary>
  /// <returns>Stack panel.</returns>
  private StackPanel CreateTransportPanel()
  {
    var stack = new StackPanel
    {
      Spacing = TransportSpacing,
    };
    stack.Anchor(Anchor.TopRight);
    stack.X = -Margin;
    stack.Y = GumViewToolbar.Bottom + Margin; // same height as the overlay switch buttons and the forms panel

    _btnStart = GumUiFactory.CreateIconButton(GumIcons.Start, "Start / resume generation");
    _btnStart.Click += (_, _) => _transport.Start();
    stack.AddChild(_btnStart);

    _btnStep = GumUiFactory.CreateIconButton(GumIcons.Step, "One generation step");
    _btnStep.Click += (_, _) => _transport.Step();
    stack.AddChild(_btnStep);

    _btnPause = GumUiFactory.CreateIconButton(GumIcons.Pause, "Pause generation");
    _btnPause.Click += (_, _) => _transport.Pause();
    stack.AddChild(_btnPause);

    _btnStop = GumUiFactory.CreateIconButton(GumIcons.Stop, "Stop generation");
    _btnStop.Click += (_, _) => _transport.Stop();
    stack.AddChild(_btnStop);

    _btnClear = GumUiFactory.CreateIconButton(GumIcons.Clear, "Clear generated map");
    _btnClear.Click += (_, _) => _transport.Clear();
    stack.AddChild(_btnClear);

    _btnLoop = GumUiFactory.CreateIconButton(GumIcons.Loop, ToolTipLoopStart);
    _btnLoop.Click += (_, _) => _transport.ToggleLoop();
    stack.AddChild(_btnLoop);

    return stack;
  }

  /// <summary>
  /// Creates the forms panel next to the editor toolbar: the generation forms and the (hidden)
  /// progress view in the same panel.
  /// </summary>
  /// <returns>Panel container.</returns>
  private ContainerRuntime CreateFormsPanel()
  {
    ContainerRuntime panel = GumUiFactory.CreatePanel();
    panel.X = Margin + GumUiFactory.IconButtonSize + ToolbarGap;
    panel.Y = GumViewToolbar.Bottom + Margin;
    panel.Width = PanelPadding; // right padding added to the children's extent
    panel.WidthUnits = DimensionUnitType.RelativeToChildren;
    panel.Height = PanelPadding; // bottom padding added to the children's extent
    panel.HeightUnits = DimensionUnitType.RelativeToChildren;

    // Two columns, top-aligned, inside the panel's padding.
    var forms = new StackPanel
    {
      Orientation = Orientation.Horizontal,
      Spacing = FormGap,
      X = PanelPadding,
      Y = PanelPadding,
    };
    forms.AddChild(_propertiesPanel.Build());
    forms.AddChild(CreateFormSeparator());
    var overrides = new StackPanel
    {
      Spacing = FormGap,
    };
    overrides.AddChild(_configPanel.Build());
    overrides.AddChild(_startPanel.Build());
    forms.AddChild(overrides);
    panel.AddChild(forms.Visual);

    panel.AddChild(CreateProgressView().Visual);
    return panel;
  }

  /// <summary>
  /// Creates the progress view (caption above the bar), centered in the forms panel and
  /// hidden until a run is in progress.
  /// </summary>
  /// <returns>Stack panel.</returns>
  private StackPanel CreateProgressView()
  {
    var view = new StackPanel
    {
      Spacing = ProgressSpacing,
      IsVisible = false,
    };
    view.Anchor(Anchor.Center);
    // Does not size the panel: the panel is sized by the forms (see FreezeFormsPanelSize).
    view.Visual.IgnoredByParentSize = true;

    _progressCaption = GumUiFactory.CreateLabel(CaptionRunning, EditorTheme.Palette.TextPrimary);
    _progressCaption.Anchor(Anchor.Top); // centers horizontally inside the stack
    view.AddChild(_progressCaption);

    // As wide as the forms row, less the padding on each side (the panel adds its own padding).
    float formsWidth = GumPropertiesPanel.ContentWidth
      + FormGap + GumUiFactory.SeparatorThickness + FormGap
      + GumConfigPanel.ContentWidth;
    ContainerRuntime bar = _progressBar.Build(formsWidth - 2 * PanelPadding, ProgressBarHeight);
    view.AddChild(bar);

    _progressView = view;
    return view;
  }

  /// <summary>
  /// Creates the thin vertical line between the two columns of forms: as tall as the forms row, centered in
  /// it, with faded ends.
  /// </summary>
  /// <returns>Separator container.</returns>
  private static ContainerRuntime CreateFormSeparator() =>
    GumUiFactory.CreateVerticalSeparator(EditorTheme.Palette.Separator, GumUiFactory.SeparatorThickness, fadeEnds: true);

  /// <summary>
  /// Fixes the forms panel at its current size (measured while the forms are shown), so it does
  /// not shrink when the forms are hidden. Does nothing until the panel has been laid out.
  /// </summary>
  private void FreezeFormsPanelSize()
  {
    if (_formsPanelSizeFrozen || _formsPanel == null) return;

    float width = _formsPanel.AbsoluteWidth;
    float height = _formsPanel.AbsoluteHeight;
    if (width <= 2 * PanelPadding || height <= 2 * PanelPadding) return; // not laid out yet

    _formsPanel.WidthUnits = DimensionUnitType.Absolute;
    _formsPanel.Width = width;
    _formsPanel.HeightUnits = DimensionUnitType.Absolute;
    _formsPanel.Height = height;
    _formsPanelSizeFrozen = true;
  }

  /// <summary>
  /// Creates the status log panel along the bottom of the window.
  /// </summary>
  /// <returns>Panel container.</returns>
  private ContainerRuntime CreateStatusPanel()
  {
    _statusLogView = new GumStatusLogView(_statusLog);
    ContainerRuntime panel = _statusLogView.Build();
    panel.Anchor(Anchor.Bottom);
    panel.Y = -Margin;
    panel.Width = -2 * Margin;
    panel.WidthUnits = DimensionUnitType.RelativeToParent;
    panel.Height = StatusHeightPercent;
    panel.HeightUnits = DimensionUnitType.PercentageOfParent;
    return panel;
  }

  #endregion

  #region Quick generate

  /// <summary>
  /// Generates one map (F5) (see <see cref="LevelGenTransport.QuickGenerate"/>). Works while the overlay is hidden;
  /// does nothing before <see cref="Build"/>.
  /// </summary>
  public void QuickGenerate()
  {
    if (_root == null) return; // not built
    _transport.QuickGenerate();
  }

  #endregion

  #region Maps

  /// <inheritdoc />
  public bool CanImport => _transport.CanImport;

  /// <inheritdoc />
  public bool Import(ImportedMap map) => _transport.Import(map);

  /// <inheritdoc />
  public void ReportExport(string filePath) => _transport.ReportExport(filePath);

  #endregion

  #region Tools

  /// <summary>Gets the control for callers that are not the UI. It refuses everything before <see cref="Build"/>.</summary>
  public ILevelGenControl Control => _transport;

  #endregion

  #region Form and state

  /// <summary>
  /// Applies button enable states and form visibility.
  /// </summary>
  /// <param name="state">UI state.</param>
  void ILevelGenTransportView.ApplyUiState(LevelGenUiState state)
  {
    if (_btnStart != null) _btnStart.IsEnabled = state.Start;
    if (_btnStep != null) _btnStep.IsEnabled = state.Step;
    if (_btnPause != null) _btnPause.IsEnabled = state.Pause;
    if (_btnStop != null) _btnStop.IsEnabled = state.Stop;
    if (_btnClear != null) _btnClear.IsEnabled = state.Clear;
    if (_btnLoop != null) _btnLoop.IsEnabled = state.Loop;

    if (!state.PropsVisible)
    {
      _propertiesPanel.ReleaseInput();
      _configPanel.ReleaseInput();
      _startPanel.ReleaseInput();
      FreezeFormsPanelSize(); // forms are still shown, so this measures their size
    }
    _propertiesPanel.IsVisible = state.PropsVisible;
    _configPanel.IsVisible = state.PropsVisible;
    _startPanel.IsVisible = state.PropsVisible;
    ApplyProgressState(state);
  }

  /// <summary>
  /// Shows the progress view while a run is in progress (form hidden) and sets its caption,
  /// value and animation from the current status.
  /// </summary>
  /// <param name="state">UI state.</param>
  private void ApplyProgressState(LevelGenUiState state)
  {
    if (_progressView == null) return;

    bool show = !state.PropsVisible;
    bool wasShown = _progressView.IsVisible;
    _progressView.IsVisible = show;
    if (!show) return;

    GenerationStatus status = _levelGenService.Status();
    bool paused = status.Result == EnGenResult.Paused;
    if (_progressCaption != null) _progressCaption.Text = paused ? CaptionPaused : CaptionRunning;
    _progressBar.SetAnimating(!paused); // animate only if not paused
    if (wasShown) _progressBar.SetTarget(status.Completion);
    else _progressBar.Reset(status.Completion); // fresh view: no easing from a stale value
  }

  #endregion

  #region Transport view

  /// <summary>
  /// Shows the loop button's start or stop icon.
  /// </summary>
  /// <param name="looping">Whether a loop runs (button stops it).</param>
  void ILevelGenTransportView.ShowLooping(bool looping)
  {
    if (_btnLoop == null) return;
    if (looping) GumUiFactory.SetIconButtonIcon(_btnLoop, GumIcons.LoopStop, ToolTipLoopStop);
    else GumUiFactory.SetIconButtonIcon(_btnLoop, GumIcons.Loop, ToolTipLoopStart);
  }

  /// <inheritdoc />
  string? ILevelGenTransportView.Seed
  {
    get => _propertiesPanel.Seed;
    set => _propertiesPanel.Seed = value;
  }

  /// <inheritdoc />
  PropMain ILevelGenTransportView.BuildProps() => _propertiesPanel.BuildProps();

  /// <inheritdoc />
  LevelGenConfigOverrides ILevelGenTransportView.BuildOverrides() => _configPanel.BuildOverrides();

  /// <inheritdoc />
  void ILevelGenTransportView.ShowSettings(DatLevelGenSettings settings)
  {
    _propertiesPanel.Apply(settings.Properties);
    _configPanel.Apply(settings.Configuration);
    _startPanel.Apply(settings.Start);
  }

  /// <inheritdoc />
  void ILevelGenTransportView.ResetProgress(float completion) => _progressBar.Reset(completion);

  /// <inheritdoc />
  void ILevelGenTransportView.SetProgressTarget(float completion) => _progressBar.SetTarget(completion);

  #endregion
}
