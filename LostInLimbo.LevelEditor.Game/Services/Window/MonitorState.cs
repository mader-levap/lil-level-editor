namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// A monitor and the desktop area it shows.
/// </summary>
/// <param name="Handle">Windows' monitor handle (HMONITOR).</param>
/// <param name="Bounds">Area on the desktop, in physical pixels.</param>
public readonly record struct MonitorArea(nint Handle, ScreenRect Bounds)
{
  /// <inheritdoc />
  public override string ToString() => $"{Bounds.Size} at ({Bounds.X}, {Bounds.Y})";
}

/// <summary>
/// Everything about the window's monitor that the window size and the Graphics tab depend on. Two readings that differ mean
/// that the window is on another monitor, or that the monitor itself changed (resolution, taskbar, display scale).
/// </summary>
/// <param name="Area">Monitor and its desktop area.</param>
/// <param name="WorkArea">Part of the area not covered by the taskbar and docked bars.</param>
/// <param name="Dpi">DPI of the window on this monitor (96 = 100 % display scale).</param>
public readonly record struct MonitorState(MonitorArea Area, ScreenRect WorkArea, int Dpi)
{
  /// <summary>Size of the monitor's desktop area.</summary>
  public WindowSize Size => Area.Bounds.Size;

  /// <inheritdoc />
  public override string ToString() => $"{Area}, work area {WorkArea.Size}, {Dpi} DPI";
}
