using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Games;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// TEMPORARY research spike for the Options panel's Graphics tab (see <c>Docs/STRIDE-OPT-GRAPHICS.md</c> §6).
/// Shows a bottom-left Gum panel with a live readout of the window, back buffer, device manager and monitor state,
/// and buttons that change the resolution in the ways the doc describes, so each open question can be checked live.
/// </summary>
/// <remarks>
/// Added in code by <c>UiMain</c> (one marked line). Every action and the state a few frames later are logged.
/// Delete this folder and the marked lines in <c>UiMain</c> and <c>LostInLimboEditor</c> once the questions are answered.
/// </remarks>
public sealed class ResolutionSpike : SyncScript
{
  #region Constants

  /// <summary>Margin of the panel from the window edges, in pixels.</summary>
  private const float PanelMargin = 5;

  /// <summary>Padding inside the panel, in pixels.</summary>
  private const float PanelPadding = 8;

  /// <summary>Spacing between the readout and the buttons, in pixels.</summary>
  private const float ItemSpacing = 4;

  /// <summary>Width of the action buttons, in pixels.</summary>
  private const float ButtonWidth = 300;

  /// <summary>Frames to wait after an action before logging the resulting state (changes apply at frame boundaries).</summary>
  private const int AfterActionLogDelayFrames = 3;

  /// <summary>First test window size.</summary>
  private static readonly Int2 SmallWindowSize = new(1280, 720);

  /// <summary>Second test window size.</summary>
  private static readonly Int2 LargeWindowSize = new(1600, 900);

  /// <summary>Window size with a 4:3 aspect ratio, to see whether AdaptBackBufferToScreen changes SetSize results.</summary>
  private static readonly Int2 FourByThreeWindowSize = new(1024, 768);

  /// <summary>Back buffer size for the back-buffer-only test.</summary>
  private static readonly Int2 BackBufferTestSize = new(1024, 768);

  /// <summary>Display mode size requested for exclusive fullscreen (lower than the desktop, so a mode switch is visible).</summary>
  private static readonly Int2 ExclusiveModeSize = new(1280, 720);

  /// <summary>Output (monitor) index used for fullscreen.</summary>
  private const int OutputIndex = 0;

  #endregion

  #region State

  /// <summary>Game with window and device manager; set in <see cref="Start"/>.</summary>
  private Stride.Engine.Game _game = null!;

  /// <summary>Panel root; null until <see cref="Start"/>.</summary>
  private ContainerRuntime? _panel;

  /// <summary>Readout label; null until <see cref="Start"/>.</summary>
  private Label? _readout;

  /// <summary>Readout text shown last, to skip label updates when nothing changed.</summary>
  private string _shownReadout = string.Empty;

  /// <summary>Times the device manager raised DeviceCreated.</summary>
  private int _deviceCreatedCount;

  /// <summary>Times the device manager raised DeviceDisposing.</summary>
  private int _deviceDisposingCount;

  /// <summary>Last action and its result.</summary>
  private string _lastAction = "(none)";

  /// <summary>Frames left until the state after the last action is logged; 0 when nothing is pending.</summary>
  private int _framesUntilAfterLog;

  /// <summary>Window position before manual borderless fullscreen; null when not in it.</summary>
  private Int2? _framedPosition;

  /// <summary>Window client size before manual borderless fullscreen.</summary>
  private Int2 _framedSize;

  #endregion

  #region Script lifecycle

  /// <inheritdoc />
  public override void Start()
  {
    _game = Game as Stride.Engine.Game
      ?? throw new InvalidOperationException("ResolutionSpike needs a Stride.Engine.Game.");

    _game.GraphicsDeviceManager.DeviceCreated += OnDeviceCreated;
    _game.GraphicsDeviceManager.DeviceDisposing += OnDeviceDisposing;

    BuildPanel();
    Log.Info($"ResolutionSpike started.{Environment.NewLine}{BuildReadout()}");
  }

  /// <inheritdoc />
  public override void Cancel()
  {
    _game.GraphicsDeviceManager.DeviceCreated -= OnDeviceCreated;
    _game.GraphicsDeviceManager.DeviceDisposing -= OnDeviceDisposing;
    _panel?.RemoveFromRoot();
    _panel = null;
  }

  /// <inheritdoc />
  public override void Update()
  {
    string readout = BuildReadout();
    if (readout != _shownReadout && _readout != null)
    {
      _readout.Text = readout;
      _shownReadout = readout;
    }

    if (_framesUntilAfterLog > 0 && --_framesUntilAfterLog == 0)
    {
      Log.Info($"ResolutionSpike after \"{_lastAction}\":{Environment.NewLine}{readout}");
    }
  }

  #endregion

  #region Panel

  /// <summary>
  /// Builds the bottom-left panel with the readout and one button per action.
  /// </summary>
  private void BuildPanel()
  {
    ContainerRuntime panel = GumUiFactory.CreatePanel();
    panel.Anchor(Anchor.BottomLeft);
    panel.X = PanelMargin;
    panel.Y = -PanelMargin;
    panel.Width = 2 * PanelPadding;
    panel.WidthUnits = DimensionUnitType.RelativeToChildren;
    panel.Height = 2 * PanelPadding;
    panel.HeightUnits = DimensionUnitType.RelativeToChildren;

    var stack = new StackPanel
    {
      Orientation = Orientation.Vertical,
      X = PanelPadding,
      Y = PanelPadding,
      Spacing = ItemSpacing,
    };

    stack.AddChild(GumUiFactory.CreateSectionLabel("Resolution spike (TEMPORARY)"));
    _readout = GumUiFactory.CreateLabel(string.Empty, EditorTheme.Palette.TextPrimary);
    stack.AddChild(_readout);

    stack.AddChild(CreateButton($"1. SetSize {SmallWindowSize.X}x{SmallWindowSize.Y}", () => SetWindowSize(SmallWindowSize)));
    stack.AddChild(CreateButton($"2. SetSize {LargeWindowSize.X}x{LargeWindowSize.Y}", () => SetWindowSize(LargeWindowSize)));
    stack.AddChild(CreateButton($"3. Back buffer {BackBufferTestSize.X}x{BackBufferTestSize.Y} + Apply", SetBackBufferOnly));
    stack.AddChild(CreateButton("4. Borderless fullscreen", EnterBorderlessFullscreen));
    stack.AddChild(CreateButton("5. Exclusive fullscreen (may hang!)", EnterExclusiveFullscreen));
    stack.AddChild(CreateButton("6. Back to windowed", ReturnToWindowed));
    stack.AddChild(CreateButton("7. Dump display modes to log", DumpDisplayModes));
    stack.AddChild(CreateButton($"8. SetSize {FourByThreeWindowSize.X}x{FourByThreeWindowSize.Y} (4:3)", () => SetWindowSize(FourByThreeWindowSize)));
    stack.AddChild(CreateButton("9. Borderless via device manager", EnterBorderlessThroughDeviceManager));
    stack.AddChild(CreateButton("10. Manual borderless on current monitor", EnterManualBorderless));
    stack.AddChild(CreateButton("11. Restore framed window", RestoreFramedWindow));

    panel.AddChild(stack);
    panel.AddToRoot();
    _panel = panel;
  }

  /// <summary>
  /// Creates an action button that runs the action through <see cref="RunAction"/>.
  /// </summary>
  /// <param name="text">Button text, also the action name in the log.</param>
  /// <param name="action">Action.</param>
  /// <returns>Button.</returns>
  private Button CreateButton(string text, Action action)
  {
    var button = new Button
    {
      Text = text,
      Width = ButtonWidth,
      WidthUnits = DimensionUnitType.Absolute,
    };
    button.Click += (_, _) => RunAction(text, action);
    return button;
  }

  /// <summary>
  /// Runs one action: logs the state before, runs it, and schedules logging the state after.
  /// </summary>
  /// <param name="name">Action name.</param>
  /// <param name="action">Action.</param>
  /// <remarks>
  /// Exceptions are caught only to show and log them: in this spike a failing engine call is a result to report,
  /// and it must not end the test session.
  /// </remarks>
  private void RunAction(string name, Action action)
  {
    Log.Info($"ResolutionSpike before \"{name}\":{Environment.NewLine}{BuildReadout()}");
    try
    {
      action();
      _lastAction = $"{name}: OK";
    }
    catch (Exception exception)
    {
      _lastAction = $"{name}: FAILED {exception.GetType().Name}: {exception.Message}";
      Log.Error($"ResolutionSpike \"{name}\" failed.", exception);
    }

    _framesUntilAfterLog = AfterActionLogDelayFrames;
  }

  #endregion

  #region Actions

  /// <summary>
  /// Question 1: resizes the window through <see cref="GameWindow.SetSize"/>.
  /// </summary>
  /// <param name="size">New client size.</param>
  private void SetWindowSize(Int2 size)
  {
    _game.Window.SetSize(size);
  }

  /// <summary>
  /// Question 2: sets only the preferred back buffer size and applies it, in windowed mode.
  /// </summary>
  private void SetBackBufferOnly()
  {
    GraphicsDeviceManager deviceManager = _game.GraphicsDeviceManager;
    deviceManager.PreferredBackBufferWidth = BackBufferTestSize.X;
    deviceManager.PreferredBackBufferHeight = BackBufferTestSize.Y;
    deviceManager.ApplyChanges();
  }

  /// <summary>
  /// Question 3: borderless fullscreen at desktop resolution.
  /// </summary>
  private void EnterBorderlessFullscreen()
  {
    _game.Window.FullscreenIsBorderlessWindow = true;
    _game.Window.IsFullscreen = true;
  }

  /// <summary>
  /// Question 3: borderless fullscreen through the device manager (the window flags alone did nothing in 4.4.3).
  /// </summary>
  private void EnterBorderlessThroughDeviceManager()
  {
    GraphicsDeviceManager deviceManager = _game.GraphicsDeviceManager;
    _game.Window.FullscreenIsBorderlessWindow = true;
    deviceManager.IsFullScreen = true;
    deviceManager.ApplyChanges();
  }

  /// <summary>
  /// Question 3: borderless fullscreen built from windowed calls only: frameless window moved to the top-left of the
  /// monitor the window is on and sized to that monitor's desktop area. Remembers the framed position and size.
  /// </summary>
  private void EnterManualBorderless()
  {
    GameWindow window = _game.Window;
    Rectangle desktop = FindCurrentOutput().DesktopBounds;
    if (_framedPosition == null)
    {
      _framedPosition = window.Position;
      _framedSize = new Int2(window.ClientBounds.Width, window.ClientBounds.Height);
    }

    Log.Info($"ResolutionSpike manual borderless: target desktop {desktop}.");
    window.IsBorderLess = true;
    window.Position = new Int2(desktop.X, desktop.Y);
    window.SetSize(new Int2(desktop.Width, desktop.Height));
  }

  /// <summary>
  /// Leaves manual borderless fullscreen: frame back on, previous position and size. Does nothing when not in it.
  /// </summary>
  private void RestoreFramedWindow()
  {
    if (_framedPosition is not { } position)
    {
      Log.Info("ResolutionSpike restore framed window: not in manual borderless; nothing to restore.");
      return;
    }

    GameWindow window = _game.Window;
    window.IsBorderLess = false;
    window.SetSize(_framedSize);
    window.Position = position;
    _framedPosition = null;
  }

  /// <summary>
  /// Finds the output (monitor) that contains the window's centre; output 0 when none does.
  /// </summary>
  /// <returns>Output of the adapter in use.</returns>
  private GraphicsOutput FindCurrentOutput()
  {
    GameWindow window = _game.Window;
    Rectangle client = window.ClientBounds;
    var centre = new Point(window.Position.X + client.Width / 2, window.Position.Y + client.Height / 2);
    GraphicsOutput[] outputs = GraphicsDevice.Adapter.Outputs.ToArray();
    return outputs.FirstOrDefault(output => output.DesktopBounds.Contains(centre)) ?? outputs[OutputIndex];
  }

  /// <summary>
  /// Question 3: exclusive fullscreen at the supported mode closest to <see cref="ExclusiveModeSize"/>.
  /// </summary>
  private void EnterExclusiveFullscreen()
  {
    GraphicsOutput output = GraphicsDevice.Adapter.Outputs[OutputIndex];
    var requested = new DisplayMode(
      GraphicsDevice.Presenter.Description.BackBufferFormat,
      ExclusiveModeSize.X,
      ExclusiveModeSize.Y,
      GraphicsDevice.Presenter.Description.RefreshRate);
    GraphicsProfile[] profiles = [GraphicsDevice.Features.CurrentProfile];
    DisplayMode mode = output.FindClosestMatchingDisplayMode(profiles, requested);
    Log.Info($"ResolutionSpike exclusive fullscreen: requested {Describe(requested)}, closest {Describe(mode)}.");

    GraphicsDeviceManager deviceManager = _game.GraphicsDeviceManager;
    _game.Window.FullscreenIsBorderlessWindow = false;
    deviceManager.PreferredFullScreenOutputIndex = OutputIndex;
    deviceManager.PreferredBackBufferWidth = mode.Width;
    deviceManager.PreferredBackBufferHeight = mode.Height;
    deviceManager.PreferredRefreshRate = mode.RefreshRate;
    deviceManager.IsFullScreen = true;
    deviceManager.ApplyChanges();
  }

  /// <summary>
  /// Leaves fullscreen (both device manager and window side).
  /// </summary>
  private void ReturnToWindowed()
  {
    GraphicsDeviceManager deviceManager = _game.GraphicsDeviceManager;
    deviceManager.IsFullScreen = false;
    deviceManager.ApplyChanges();
    _game.Window.IsFullscreen = false;
  }

  /// <summary>
  /// Logs every adapter's outputs: desktop bounds, current mode and supported modes (one line per size, with refresh rates).
  /// </summary>
  private void DumpDisplayModes()
  {
    var text = new StringBuilder("ResolutionSpike display modes:").AppendLine();
    foreach (GraphicsAdapter adapter in GraphicsAdapterFactory.Adapters.ToArray())
    {
      text.AppendLine($"Adapter \"{adapter.Description}\" default={adapter.IsDefaultAdapter}");
      GraphicsOutput[] outputs = adapter.Outputs.ToArray();
      for (int index = 0; index < outputs.Length; index++)
      {
        GraphicsOutput output = outputs[index];
        string current = output.CurrentDisplayMode is { } mode ? Describe(mode) : "(none)";
        text.AppendLine($"  Output {index} \"{output.Description}\" desktop={output.DesktopBounds} current={current}");

        IEnumerable<IGrouping<(int Width, int Height), DisplayMode>> sizes = output.SupportedDisplayModes.ToArray()
          .GroupBy(m => (m.Width, m.Height))
          .OrderBy(group => group.Key.Width * group.Key.Height);
        foreach (IGrouping<(int Width, int Height), DisplayMode> size in sizes)
        {
          string rates = string.Join(", ", size.Select(m => $"{RefreshRateHz(m.RefreshRate):0.##}Hz {m.Format}").Distinct());
          text.AppendLine($"    {size.Key.Width}x{size.Key.Height}: {rates}");
        }
      }
    }

    Log.Info(text.ToString());
  }

  #endregion

  #region Readout

  /// <summary>
  /// Builds the readout text from the current window, presenter, device manager and monitor state.
  /// </summary>
  /// <returns>Multi-line text.</returns>
  private string BuildReadout()
  {
    GameWindow window = _game.Window;
    GraphicsDeviceManager deviceManager = _game.GraphicsDeviceManager;
    GraphicsPresenter? presenter = GraphicsDevice?.Presenter;

    var text = new StringBuilder();
    Rectangle client = window.ClientBounds;
    text.AppendLine($"Window client {client.Width}x{client.Height} at {window.Position}, fullscreen={window.IsFullscreen}, borderless={window.FullscreenIsBorderlessWindow}");
    text.AppendLine($"Window preferred windowed {window.PreferredWindowedSize}, fullscreen {window.PreferredFullscreenSize}, frameless={window.IsBorderLess}");
    if (presenter?.BackBuffer is { } backBuffer)
    {
      text.AppendLine($"Back buffer {backBuffer.Width}x{backBuffer.Height}, presenter fullscreen={presenter.IsFullScreen}, refresh {RefreshRateHz(presenter.Description.RefreshRate):0.##}Hz");
    }
    else
    {
      text.AppendLine("Back buffer (none)");
    }

    text.AppendLine($"Device manager preferred {deviceManager.PreferredBackBufferWidth}x{deviceManager.PreferredBackBufferHeight}, fullscreen={deviceManager.IsFullScreen}");
    if (GraphicsDevice?.Adapter is { } adapter && adapter.Outputs.Length > OutputIndex)
    {
      GraphicsOutput output = adapter.Outputs[OutputIndex];
      string current = output.CurrentDisplayMode is { } mode ? Describe(mode) : "(none)";
      text.AppendLine($"Output {OutputIndex} desktop {output.DesktopBounds}, current {current}");
    }

    int deviceHash = GraphicsDevice != null ? RuntimeHelpers.GetHashCode(GraphicsDevice) : 0;
    text.AppendLine($"Device created {_deviceCreatedCount}x, disposing {_deviceDisposingCount}x, device id {deviceHash:X8}");
    text.Append($"Last: {_lastAction}");
    return text.ToString();
  }

  /// <summary>
  /// Describes a display mode as "WxH @ rate Hz format".
  /// </summary>
  /// <param name="mode">Display mode.</param>
  /// <returns>Text.</returns>
  private static string Describe(DisplayMode mode) => $"{mode.Width}x{mode.Height} @ {RefreshRateHz(mode.RefreshRate):0.##}Hz {mode.Format}";

  /// <summary>
  /// Converts a refresh rate fraction to hertz.
  /// </summary>
  /// <param name="rate">Refresh rate.</param>
  /// <returns>Hertz; 0 when the denominator is 0.</returns>
  private static double RefreshRateHz(Rational rate) => rate.Denominator == 0 ? 0 : (double)rate.Numerator / rate.Denominator;

  /// <summary>
  /// Counts device creations.
  /// </summary>
  /// <param name="sender">Device manager.</param>
  /// <param name="e">Event data.</param>
  private void OnDeviceCreated(object? sender, EventArgs e)
  {
    _deviceCreatedCount++;
    Log.Info("ResolutionSpike: DeviceCreated.");
  }

  /// <summary>
  /// Counts device disposals.
  /// </summary>
  /// <param name="sender">Device manager.</param>
  /// <param name="e">Event data.</param>
  private void OnDeviceDisposing(object? sender, EventArgs e)
  {
    _deviceDisposingCount++;
    Log.Info("ResolutionSpike: DeviceDisposing.");
  }

  #endregion
}
