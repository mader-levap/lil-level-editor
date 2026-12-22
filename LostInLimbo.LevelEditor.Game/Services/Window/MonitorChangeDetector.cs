namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Remembers the monitor the window is on and tells when it changed: the window moved to another monitor, or the monitor got
/// another resolution, work area or display scale. Engine-free part of <see cref="WindowService.Update"/>.
/// </summary>
public sealed class MonitorChangeDetector
{
  /// <summary>Last reading; null before the first one.</summary>
  public MonitorState? Current { get; private set; }

  /// <summary>
  /// Takes a reading of the monitor the window is on.
  /// </summary>
  /// <param name="monitor">Monitor; null when it could not be read.</param>
  /// <returns>
  /// True when the monitor differs from the last reading. The first reading only records the monitor. A failed reading is
  /// ignored (the last monitor still counts).
  /// </returns>
  public bool Update(MonitorState? monitor)
  {
    if (monitor == null) return false;

    bool changed = Current != null && monitor != Current;
    Current = monitor;
    return changed;
  }
}
