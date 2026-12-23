using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Window;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Tells and changes the options of the Options panel. A change takes effect and is saved at once, like Apply in the panel, and
/// only values that the panel offers are accepted.
/// </summary>
public sealed class InspectOptions : IInspectArea
{
  /// <summary>Route that tells the options.</summary>
  public const string OptionsRoute = "options";

  /// <summary>Route that changes options.</summary>
  public const string SetOptionsRoute = "set-options";

  /// <summary>Character between width and height of a resolution.</summary>
  private const char SizeSeparator = 'x';

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(OptionsRoute, "Options of the Controls and Graphics tabs, and the values to choose from."),
    InspectRoute.Change(SetOptionsRoute, "Changes options, takes effect and is saved at once. What isn't given stays. Only values " +
                                         $"that '{OptionsRoute}' offers are accepted. Answers like '{OptionsRoute}'.",
                        EnInspectBlock.Busy, "mouseSensitivityX", "mouseSensitivityY", "windowMode", "resolution", "fpsCap",
                        "limitOnDefocus", "vSync", "uiScale"),
  ];

  /// <summary>Way to the game thread.</summary>
  private readonly InspectGate _gate;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>
  /// Creates the area.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="host">Editor parts.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public InspectOptions(InspectGate gate, InspectHost host)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _host = host ?? throw new ArgumentNullException(nameof(host));
  }

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  /// <inheritdoc />
  public async Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    bool change = request.Route == SetOptionsRoute;
    if (change) request.RequireValues();
    return await _gate.RunAsync(route.BlockedBy, () =>
    {
      ILevelGenControl levelGen = InspectGate.Require(_host.FindLevelGen());
      if (change) Change(request, levelGen);
      return Describe();
    }).ConfigureAwait(false);
  }

  /// <summary>
  /// Changes what is given. Game thread.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="levelGen">Control with the status log.</param>
  /// <exception cref="InspectException">Bad parameter; nothing was changed.</exception>
  private void Change(InspectRequest request, ILevelGenControl levelGen)
  {
    DatOptions current = _host.Options.Current;
    DatOptions changed = current with
    {
      Controls = ReadControls(request, current.Controls),
      Graphics = ReadGraphics(request, current.Graphics),
    };
    if (changed == current) return; // nothing to tell the user, and no window to set up again

    // The user can't see most options, so the log says which ones.
    levelGen.ReportToolOptions(string.Join(", ", request.Query.Select(pair => $"{pair.Key} = {pair.Value.Trim()}")));
    _host.Options.Apply(changed);
  }

  /// <summary>
  /// Reads the options of the Controls tab.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="current">Options in effect.</param>
  /// <returns>Options with what is given.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private static DatControlsOptions ReadControls(InspectRequest request, DatControlsOptions current) => current with
  {
    MouseSensitivityX = ReadSensitivity(request, "mouseSensitivityX", current.MouseSensitivityX),
    MouseSensitivityY = ReadSensitivity(request, "mouseSensitivityY", current.MouseSensitivityY),
  };

  /// <summary>
  /// Reads a mouse sensitivity; only values the slider can be set to.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="name">Parameter name.</param>
  /// <param name="current">Value in effect.</param>
  /// <returns>Value.</returns>
  /// <exception cref="InspectException">Out of range or between two steps.</exception>
  private static float ReadSensitivity(InspectRequest request, string name, float current)
  {
    const float minimum = DatControlsOptions.MinMouseSensitivity;
    const float maximum = DatControlsOptions.MaxMouseSensitivity;
    const float step = DatControlsOptions.MouseSensitivityStep;

    float value = request.Float(name, current);
    // Compared exactly: both are the float nearest to the same decimal number.
    if (value == current || value == OptionSliderMath.Snap(value, minimum, maximum, step)) return value;
    throw new InspectException(string.Create(CultureInfo.InvariantCulture,
      $"Parameter '{name}' must be from {minimum} to {maximum} in steps of {step}, got {value}."));
  }

  /// <summary>
  /// Reads the options of the Graphics tab.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="current">Options in effect.</param>
  /// <returns>Options with what is given.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private DatGraphicsOptions ReadGraphics(InspectRequest request, DatGraphicsOptions current)
  {
    EnWindowMode mode = ReadWindowMode(request, current.WindowMode);
    WindowSize size = ReadResolution(request, mode, current);
    return current with
    {
      WindowMode = mode,
      WindowedWidth = size.Width,
      WindowedHeight = size.Height,
      FpsCap = ReadChoice(request, "fpsCap", current.FpsCap, DatGraphicsOptions.FpsCapChoices),
      LimitOnDefocus = request.Bool("limitOnDefocus", current.LimitOnDefocus),
      VSync = request.Bool("vSync", current.VSync),
      UiScalePercent = ReadChoice(request, "uiScale", current.UiScalePercent, DatGraphicsOptions.UiScaleChoices),
    };
  }

  /// <summary>
  /// Reads the window mode, by name only.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="current">Value in effect.</param>
  /// <returns>Value.</returns>
  /// <exception cref="InspectException">Unknown name.</exception>
  private static EnWindowMode ReadWindowMode(InspectRequest request, EnWindowMode current)
  {
    if (request.Text("windowMode") is not { } name) return current;
    foreach (EnWindowMode mode in Enum.GetValues<EnWindowMode>())
    {
      if (mode.ToString().Equals(name, StringComparison.OrdinalIgnoreCase)) return mode;
    }
    throw new InspectException($"Parameter 'windowMode' must be one of {string.Join(", ", Enum.GetNames<EnWindowMode>())}, got '{name}'.");
  }

  /// <summary>
  /// Reads a value that must be one of those offered.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="name">Parameter name.</param>
  /// <param name="current">Value in effect.</param>
  /// <param name="choices">Values offered.</param>
  /// <returns>Value.</returns>
  /// <exception cref="InspectException">Not offered.</exception>
  private static int ReadChoice(InspectRequest request, string name, int current, IReadOnlyList<int> choices)
  {
    int value = request.Int(name, current);
    return choices.Contains(value)
      ? value
      : throw new InspectException($"Parameter '{name}' must be one of {string.Join(", ", choices)}, got {value}.");
  }

  /// <summary>
  /// Reads the size of the window. In borderless mode it covers the monitor, so there is nothing to choose, as in the panel.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="mode">Window mode after the change.</param>
  /// <param name="current">Options in effect.</param>
  /// <returns>Size.</returns>
  /// <exception cref="InspectException">Not offered, or the window is borderless.</exception>
  private WindowSize ReadResolution(InspectRequest request, EnWindowMode mode, DatGraphicsOptions current)
  {
    var size = new WindowSize(current.WindowedWidth, current.WindowedHeight);
    if (request.Text("resolution") is not { } text) return size;
    if (mode != EnWindowMode.Windowed)
    {
      throw new InspectException($"'resolution' can only be chosen for a window. Give 'windowMode={EnWindowMode.Windowed}' too.",
                                 InspectResponse.Conflict);
    }

    IReadOnlyList<WindowSize> choices = OfferedSizes(current);
    foreach (WindowSize choice in choices)
    {
      if (Format(choice).Equals(text, StringComparison.OrdinalIgnoreCase)) return choice;
    }
    throw new InspectException($"Parameter 'resolution' must be one of {string.Join(", ", choices.Select(Format))}, got '{text}'.");
  }

  /// <summary>
  /// Gets the window sizes that the panel offers: those that fit the monitor, and the one in effect. Game thread.
  /// </summary>
  /// <param name="current">Options in effect.</param>
  /// <returns>Sizes, smallest first.</returns>
  private IReadOnlyList<WindowSize> OfferedSizes(DatGraphicsOptions current) =>
    WindowSizeMath.IncludeSize(_host.Window.GetSizeChoices(), new WindowSize(current.WindowedWidth, current.WindowedHeight));

  /// <summary>
  /// Formats a size as the parameter takes it.
  /// </summary>
  /// <param name="size">Size.</param>
  /// <returns>For example <c>1920x1080</c>.</returns>
  private static string Format(WindowSize size) =>
    string.Create(CultureInfo.InvariantCulture, $"{size.Width}{SizeSeparator}{size.Height}");

  /// <summary>
  /// Describes the options in effect. Game thread.
  /// </summary>
  /// <returns>Answer.</returns>
  private DatInspectOptions Describe()
  {
    DatControlsOptions controls = _host.Options.Current.Controls;
    DatGraphicsOptions graphics = _host.Options.Current.Graphics;
    return new DatInspectOptions(
      controls.MouseSensitivityX, controls.MouseSensitivityY, graphics.WindowMode,
      Format(new WindowSize(graphics.WindowedWidth, graphics.WindowedHeight)), graphics.FpsCap, graphics.LimitOnDefocus,
      graphics.VSync, graphics.UiScalePercent,
      new DatInspectOptionChoices(
        new DatInspectRange(DatControlsOptions.MinMouseSensitivity, DatControlsOptions.MaxMouseSensitivity,
                            DatControlsOptions.MouseSensitivityStep),
        Enum.GetValues<EnWindowMode>(), OfferedSizes(graphics).Select(Format).ToArray(), DatGraphicsOptions.FpsCapChoices,
        DatGraphicsOptions.UiScaleChoices),
      _host.Window.GetMonitorSize() is { } monitor ? Format(monitor) : null,
      _host.Window.DisplayScale);
  }
}
